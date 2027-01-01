using System.Collections;
using System.Collections.Generic;
using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RivalFirms
{
    /// <summary>
    /// Comedic Boss Slap controller with game-feel knockback, trauma-based camera shake,
    /// Slap Drop Rule enforcement, same-firm Productivity Boost, and procedural audio/VFX.
    /// </summary>
    [RequireComponent(typeof(NetworkedPlayerController))]
    public class SlapController : NetworkBehaviour
    {
        private const float SlapCooldown = 1.5f;
        private const float SlapRange = 2.5f;
        private const float SlapRadius = 0.45f;
        private const float KnockbackHorizontal = 7.5f;
        private const float KnockbackUp = 2.5f;
        private const float SlapCameraTrauma = 0.45f;
        private const float ProductivityBoostDuration = 10f;
        private const float ProductivityBoostMultiplier = 1.25f;
        private const float OverSlapWindowSeconds = 30f;
        private const int OverSlapThreshold = 3;
        private const float MoraleDrainDuration = 12f;
        private const float MoraleDrainMultiplier = 0.80f;
        private const float CoffeeSpillLifetimeSeconds = 20f;
        private const float ImpactFlashDuration = 0.22f;

        private static readonly int BaseColorPropertyId = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColorPropertyId = Shader.PropertyToID("_Color");

        private static AudioClip _proceduralSlapClip;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            if (_proceduralSlapClip != null)
            {
                Destroy(_proceduralSlapClip);
                _proceduralSlapClip = null;
            }
        }

        [SerializeField] private LayerMask slapTargetMask = ~0;

        private NetworkedPlayerController _playerController;
        private PlayerInventory _inventory;
        private PlayerProceduralAnimator _proceduralAnimator;
        private double _serverNextSlapTime;
        private float _localNextSlapTime;

        // Server-side over-slap tracking keyed by target netId (timestamps within 30s).
        private readonly Dictionary<uint, List<double>> _serverRecentSlapsByTarget = new Dictionary<uint, List<double>>();
        private readonly Dictionary<uint, Coroutine> _serverMoraleDrainCoroutines = new Dictionary<uint, Coroutine>();

        private float _productivityBoostRemaining;
        private float _flashTimer;
        private bool _flashWasSameFirm;
        private Texture2D _flashTexture;

        /// <summary>
        /// Remaining seconds of the Boss Slap Productivity Boost on the local player.
        /// </summary>
        public float ProductivityBoostRemaining => Mathf.Max(0f, _productivityBoostRemaining);

        private void Awake()
        {
            _playerController = GetComponent<NetworkedPlayerController>();
            _inventory = GetComponent<PlayerInventory>();
            _proceduralAnimator = GetComponent<PlayerProceduralAnimator>();
        }

        private void OnDestroy()
        {
            if (_flashTexture != null)
            {
                Destroy(_flashTexture);
                _flashTexture = null;
            }
        }

        private void Update()
        {
            if (!isLocalPlayer)
            {
                return;
            }

            // Decay impact flash using unscaled delta so juice never freezes.
            if (_flashTimer > 0f)
            {
                _flashTimer = Mathf.Max(0f, _flashTimer - Time.unscaledDeltaTime);
            }

            // Update Productivity Boost speed multiplier.
            if (_productivityBoostRemaining > 0f)
            {
                _productivityBoostRemaining = Mathf.Max(0f, _productivityBoostRemaining - Time.deltaTime);
                if (_playerController != null)
                {
                    _playerController.speedMultiplier = _productivityBoostRemaining > 0f
                        ? ProductivityBoostMultiplier
                        : 1f;
                }
            }

            if (_playerController == null || !_playerController.CanControlCharacter)
            {
                return;
            }

            if (!MaySlap)
            {
                return;
            }

            // If holding a Bonk Mallet or Boss Spy Camera, yield F / LMB to that item's controller.
            if (_inventory != null
                && (_inventory.visibleHandItem == ItemType.BonkMallet || _inventory.visibleHandItem == ItemType.SpyCamera))
            {
                return;
            }

            bool click = _inventory == null || !ItemMetadata.HasClickAction(_inventory.visibleHandItem);
            bool slapPressed =
                (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame) ||
                (click && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);

            if (slapPressed && Time.unscaledTime >= _localNextSlapTime)
            {
                _localNextSlapTime = Time.unscaledTime + SlapCooldown;
                if (_proceduralAnimator != null)
                {
                    _proceduralAnimator.TriggerActionSwing();
                }
                CmdAttemptSlap();
            }
        }

        private void OnGUI()
        {
            if (!isLocalPlayer || _flashTimer <= 0.001f)
            {
                return;
            }

            if (_flashTexture == null)
            {
                _flashTexture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                _flashTexture.SetPixel(0, 0, Color.white);
                _flashTexture.Apply();
            }

            // Smooth single-pulse fade-out tint (stays well under WCAG 2.3.1 flash limits).
            float t = _flashTimer / ImpactFlashDuration;
            float alpha = t * t * 0.34f;
            Color prevColor = GUI.color;
            GUI.color = _flashWasSameFirm
                ? new Color(1f, 0.94f, 0.78f, alpha)
                : new Color(1f, 0.28f, 0.22f, alpha);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), _flashTexture);
            GUI.color = prevColor;
        }

        private bool MaySlap => !DayEventManager.InBattle && (_playerController.role == FirmRole.Boss || DayEventManager.Is(DayEvent.SlapDay));

        [Command]
        private void CmdAttemptSlap()
        {
            ServerAttemptSlap();
        }

        [Server]
        public void ServerAttemptSlap()
        {
            if (_playerController == null || !MaySlap)
            {
                return;
            }

            if (_inventory != null
                && (_inventory.visibleHandItem == ItemType.BonkMallet || _inventory.visibleHandItem == ItemType.SpyCamera))
            {
                return;
            }

            if (NetworkTime.time < _serverNextSlapTime)
            {
                return;
            }

            _serverNextSlapTime = NetworkTime.time + SlapCooldown;

            Transform head = _playerController.HeadTransform;
            Ray ray = new Ray(head.position, head.forward);
            RaycastHit[] hits = Physics.SphereCastAll(
                ray,
                SlapRadius,
                SlapRange,
                slapTargetMask,
                QueryTriggerInteraction.Ignore);

            NetworkedPlayerController closestTarget = null;
            Vector3 hitPoint = head.position + head.forward * 1.2f;
            float closestDist = float.MaxValue;

            for (int i = 0; i < hits.Length; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.collider == null)
                {
                    continue;
                }

                NetworkedPlayerController candidate = hit.collider.GetComponentInParent<NetworkedPlayerController>();
                // A bot's hand never lands on its own team, even if somebody steps in the way.
                if (candidate == null || candidate == _playerController || (_playerController.isBot && candidate.firmId == _playerController.firmId))
                {
                    continue;
                }

                if (hit.distance < closestDist)
                {
                    closestDist = hit.distance;
                    closestTarget = candidate;
                    hitPoint = hit.point != Vector3.zero ? hit.point : candidate.HeadTransform.position;
                }
            }

            if (closestTarget == null)
            {
                return;
            }

            Vector3 slapDir = closestTarget.transform.position - transform.position;
            slapDir.y = 0f;
            if (slapDir.sqrMagnitude < 0.001f)
            {
                slapDir = head.forward;
                slapDir.y = 0f;
            }
            slapDir.Normalize();

            // Slap Drop Rule & Coffee Spill: spill coffee cup or knock Visible Hand item onto the floor.
            if (closestTarget.TryGetComponent(out PlayerInventory targetInventory))
            {
                if (targetInventory.visibleHandItem == ItemType.CoffeeCup)
                {
                    targetInventory.ServerConsumeVisibleHandItem(ItemType.CoffeeCup);
                    RpcSpawnCoffeeSpill(closestTarget.transform.position);

                    if (connectionToClient != null)
                    {
                        _playerController.TargetTradeFeedback(
                            connectionToClient,
                            true,
                            "Slapped coffee right out of their hands!");
                    }

                    if (closestTarget.connectionToClient != null)
                    {
                        closestTarget.TargetTradeFeedback(
                            closestTarget.connectionToClient,
                            false,
                            "The Boss slapped your coffee right out of your hands!");
                    }
                }
                else
                {
                    targetInventory.ServerForceDropVisibleHand(slapDir);
                }

                // Boss Slap blows any active disguise (including stolen identities) and restores the victim's suit.
                if (targetInventory.disguisedAsFirm != FirmId.None)
                {
                    uint victimNetId = targetInventory.disguisedVictimNetId;
                    targetInventory.ServerBlowDisguise();

                    if (victimNetId != 0
                        && NetworkServer.spawned.TryGetValue(victimNetId, out NetworkIdentity victimIdentity)
                        && victimIdentity != null
                        && victimIdentity.TryGetComponent(out BonkIdentityController victimBonk))
                    {
                        victimBonk.hasSuitStolen = false;
                    }

                    if (connectionToClient != null)
                    {
                        _playerController.TargetTradeFeedback(
                            connectionToClient,
                            true,
                            $"You slapped the disguise right off {closestTarget.displayName}! Saboteur exposed!");
                    }

                    if (closestTarget.connectionToClient != null)
                    {
                        closestTarget.TargetTradeFeedback(
                            closestTarget.connectionToClient,
                            false,
                            "Your disguise was slapped off by the Boss! Your cover is blown!");
                    }
                }
            }

            bool isSameFirm = _playerController.firmId != FirmId.None
                && _playerController.firmId == closestTarget.firmId;

            // Over-Slap Morale Penalty: 3+ slaps on the same loyal same-firm employee within 30s.
            bool isOverSlapped = false;
            if (isSameFirm)
            {
                int recentCount = ServerRecordRecentSlap(closestTarget.netId, NetworkTime.time);
                if (recentCount >= OverSlapThreshold)
                {
                    isOverSlapped = true;
                    ServerApplyMoraleDrain(closestTarget);

                    if (connectionToClient != null)
                    {
                        _playerController.TargetTradeFeedback(
                            connectionToClient,
                            false,
                            $"HR WARNING: Over-slapping {closestTarget.displayName}! Morale drained (-20% speed for 12s).");
                    }

                    if (closestTarget.connectionToClient != null)
                    {
                        closestTarget.TargetTradeFeedback(
                            closestTarget.connectionToClient,
                            false,
                            "HR Alert: Over-slapped by your Boss! Morale drained (-20% speed for 12s).");
                    }
                }
            }

            Vector3 knockbackImpulse = (slapDir * KnockbackHorizontal + Vector3.up * KnockbackUp) * (DayEventManager.Is(DayEvent.TinyBosses) || DayEventManager.Is(DayEvent.SlapDay) ? 2.2f : 1f);
            if (closestTarget.TryGetComponent(out SlapController targetSlap) && closestTarget.connectionToClient != null)
            {
                closestTarget.Bot?.Push(knockbackImpulse);
                targetSlap.TargetReceiveSlap(closestTarget.connectionToClient, knockbackImpulse, isSameFirm, isOverSlapped);
            }

            BotWitness.Saw(_playerController, Deed.Slapped, closestTarget);
            PlayerTasks.Done(_playerController, TaskId.SlapSomeone);
            RpcPlaySlapEffect(hitPoint);
        }

        [Server]
        private int ServerRecordRecentSlap(uint targetNetId, double now)
        {
            if (!_serverRecentSlapsByTarget.TryGetValue(targetNetId, out List<double> timestamps))
            {
                timestamps = new List<double>();
                _serverRecentSlapsByTarget[targetNetId] = timestamps;
            }

            double cutoff = now - OverSlapWindowSeconds;
            for (int i = timestamps.Count - 1; i >= 0; i--)
            {
                if (timestamps[i] < cutoff)
                {
                    timestamps.RemoveAt(i);
                }
            }

            timestamps.Add(now);
            return timestamps.Count;
        }

        [Server]
        private void ServerApplyMoraleDrain(NetworkedPlayerController target)
        {
            if (target == null)
            {
                return;
            }

            uint targetNetId = target.netId;
            if (_serverMoraleDrainCoroutines.TryGetValue(targetNetId, out Coroutine existing) && existing != null)
            {
                StopCoroutine(existing);
            }

            _serverMoraleDrainCoroutines[targetNetId] = StartCoroutine(ServerMoraleDrainRoutine(target, targetNetId));
        }

        private IEnumerator ServerMoraleDrainRoutine(NetworkedPlayerController target, uint targetNetId)
        {
            if (target != null)
            {
                target.speedMultiplier = MoraleDrainMultiplier;
                if (target.connectionToClient != null)
                {
                    target.TargetSetSpeedMultiplier(target.connectionToClient, MoraleDrainMultiplier);
                }
            }

            yield return new WaitForSeconds(MoraleDrainDuration);

            if (target != null)
            {
                target.speedMultiplier = 1f;
                if (target.connectionToClient != null)
                {
                    target.TargetSetSpeedMultiplier(target.connectionToClient, 1f);
                }
            }

            _serverMoraleDrainCoroutines.Remove(targetNetId);
        }

        [TargetRpc]
        public void TargetReceiveSlap(NetworkConnectionToClient target, Vector3 knockbackImpulse, bool isSameFirm, bool isOverSlapped)
        {
            if (_playerController == null)
            {
                _playerController = GetComponent<NetworkedPlayerController>();
            }

            if (_playerController != null)
            {
                _playerController.ApplyExternalImpulse(knockbackImpulse);
                _playerController.AddCameraTrauma(SlapCameraTrauma);
            }

            _flashWasSameFirm = isSameFirm && !isOverSlapped;
            _flashTimer = ImpactFlashDuration;

            if (isOverSlapped)
            {
                _productivityBoostRemaining = 0f;
            }
            else if (isSameFirm)
            {
                _productivityBoostRemaining = ProductivityBoostDuration;
                if (_playerController != null)
                {
                    _playerController.speedMultiplier = ProductivityBoostMultiplier;
                }
            }
        }

        [ClientRpc]
        private void RpcSpawnCoffeeSpill(Vector3 worldPosition)
        {
            Vector3 puddlePos = worldPosition + Vector3.up * 0.015f;
            if (Physics.Raycast(worldPosition + Vector3.up * 0.6f, Vector3.down, out RaycastHit hit, 3.0f, ~0, QueryTriggerInteraction.Ignore))
            {
                puddlePos = hit.point + Vector3.up * 0.01f;
            }

            GameObject puddle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            puddle.name = "CoffeeSpillPuddle";
            puddle.transform.position = puddlePos;
            puddle.transform.localScale = new Vector3(0.85f, 0.012f, 0.85f);

            if (puddle.TryGetComponent(out Collider col))
            {
                Destroy(col);
            }

            if (puddle.TryGetComponent(out Renderer rend))
            {
                Color coffeeBrown = new Color(0.20f, 0.11f, 0.05f, 1f);
                MaterialPropertyBlock block = new MaterialPropertyBlock();
                rend.GetPropertyBlock(block);
                block.SetColor(BaseColorPropertyId, coffeeBrown);
                block.SetColor(LegacyColorPropertyId, coffeeBrown);
                rend.SetPropertyBlock(block);
            }

            Destroy(puddle, CoffeeSpillLifetimeSeconds);
        }

        [ClientRpc]
        private void RpcPlaySlapEffect(Vector3 hitPosition)
        {
            if (!isLocalPlayer && _proceduralAnimator != null)
            {
                _proceduralAnimator.TriggerActionSwing();
            }

            PlayProceduralSlapSound(hitPosition);
            SpawnSlapPopBurst(hitPosition);
        }

        private static void PlayProceduralSlapSound(Vector3 position)
        {
            AudioClip clip = GetOrCreateSlapClip();
            if (clip == null)
            {
                return;
            }

            GameObject audioObj = new GameObject("SlapSFX");
            audioObj.transform.position = position;
            AudioSource source = audioObj.AddComponent<AudioSource>();
            source.clip = clip;
            source.spatialBlend = 1f;
            source.minDistance = 2f;
            source.maxDistance = 18f;
            source.volume = 0.85f;
            source.pitch = Random.Range(0.92f, 1.08f);
            source.Play();
            Destroy(audioObj, clip.length + 0.05f);
        }

        private static AudioClip GetOrCreateSlapClip()
        {
            if (_proceduralSlapClip != null)
            {
                return _proceduralSlapClip;
            }

            const int sampleRate = 22050;
            const float duration = 0.13f;
            int sampleCount = Mathf.CeilToInt(sampleRate * duration);
            float[] samples = new float[sampleCount];

            // Deterministic pseudo-random crisp slap transient + low comedic thump.
            uint state = 0x51A9C11Fu;
            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)sampleRate;
                float env = Mathf.Exp(-t * 36f);
                float snapEnv = Mathf.Exp(-t * 75f);

                state = state * 1664525u + 1013904223u;
                float noise = ((state & 0xFFFFu) / 32767.5f) - 1f;

                float thump = Mathf.Sin(2f * Mathf.PI * 165f * t) * env * 0.45f;
                float crack = noise * snapEnv * 0.95f;
                samples[i] = Mathf.Clamp(thump + crack, -1f, 1f);
            }

            _proceduralSlapClip = AudioClip.Create("ProceduralBossSlap", sampleCount, 1, sampleRate, false);
            _proceduralSlapClip.SetData(samples, 0);
            return _proceduralSlapClip;
        }

        private static void SpawnSlapPopBurst(Vector3 hitPosition)
        {
            GameObject burstRoot = new GameObject("SlapPopBurst");
            burstRoot.transform.position = hitPosition;
            SlapPopVfx vfx = burstRoot.AddComponent<SlapPopVfx>();
            vfx.Initialize();
        }

        /// <summary>
        /// Lightweight visual-only comic impact burst that expands and self-destructs in 0.25s.
        /// </summary>
        private sealed class SlapPopVfx : MonoBehaviour
        {
            private const int SparkCount = 6;
            private const float Lifetime = 0.25f;

            private Transform[] _sparks;
            private Vector3[] _directions;
            private float _elapsed;

            public void Initialize()
            {
                _sparks = new Transform[SparkCount];
                _directions = new Vector3[SparkCount];

                for (int i = 0; i < SparkCount; i++)
                {
                    GameObject spark = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    spark.name = "SlapSpark";
                    if (spark.TryGetComponent(out Collider col))
                    {
                        Destroy(col);
                    }

                    spark.transform.SetParent(transform, false);
                    spark.transform.localScale = Vector3.one * 0.08f;

                    float angle = (i / (float)SparkCount) * Mathf.PI * 2f;
                    _directions[i] = new Vector3(
                        Mathf.Cos(angle),
                        Random.Range(0.15f, 0.75f),
                        Mathf.Sin(angle)).normalized;
                    _sparks[i] = spark.transform;
                }
            }

            private void Update()
            {
                _elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(_elapsed / Lifetime);
                float easeOut = 1f - (1f - t) * (1f - t);
                float scale = Mathf.Lerp(0.09f, 0.001f, t);

                if (_sparks != null)
                {
                    for (int i = 0; i < _sparks.Length; i++)
                    {
                        if (_sparks[i] == null)
                        {
                            continue;
                        }

                        _sparks[i].localPosition = _directions[i] * (easeOut * 0.55f);
                        _sparks[i].localScale = Vector3.one * scale;
                        _sparks[i].Rotate(Vector3.one, 360f * Time.unscaledDeltaTime);
                    }
                }

                if (_elapsed >= Lifetime)
                {
                    Destroy(gameObject);
                }
            }
        }
    }
}
