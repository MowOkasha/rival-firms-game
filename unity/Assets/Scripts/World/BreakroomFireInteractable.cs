using System.Collections;
using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Breakroom coffee counter & fire hazard interactable.
    /// Supports igniting fires with a Lighter, extinguishing with a Fire Extinguisher,
    /// and drinking Breakroom Coffee (with Premium Espresso speed buff or spiked slowdown).
    /// </summary>
    public class BreakroomFireInteractable : NetworkBehaviour, IHoldInteractable
    {
        private static readonly int BaseColorPropertyId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorPropertyId = Shader.PropertyToID("_EmissionColor");

        private const float EspressoSpeedMultiplier = 1.35f;
        private const float EspressoDurationSeconds = 15f;
        private const float SpikedSpeedMultiplier = 0.65f;
        private const float SpikedDurationSeconds = 8f;

        [Header("Breakroom Configuration")]
        [SerializeField] public FirmId ownerFirm = FirmId.FirmA;
        [SerializeField] public GameObject fireVisualRoot;

        [Header("Synced State")]
        [SyncVar(hook = nameof(OnFireChanged))]
        public bool isOnFire;

        [SyncVar]
        public bool coffeeSpiked;

        private readonly Dictionary<uint, Coroutine> _activeSpeedBuffs = new Dictionary<uint, Coroutine>();
        private Light _fireLight;
        private Transform[] _flameCubes;

        private void Start()
        {
            EnsureFireVisual();
            ApplyFireVisual(isOnFire);
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            EnsureFireVisual();
            ApplyFireVisual(isOnFire);
        }

        private void Update()
        {
            if (!isOnFire || fireVisualRoot == null || !fireVisualRoot.activeSelf)
            {
                return;
            }

            float pulse = Mathf.Sin(Time.time * 11f) * 0.14f + Mathf.Cos(Time.time * 17f) * 0.08f;

            if (_flameCubes != null)
            {
                for (int i = 0; i < _flameCubes.Length; i++)
                {
                    Transform cube = _flameCubes[i];
                    if (cube == null)
                    {
                        continue;
                    }

                    float phase = Time.time * (10f + i * 2.5f) + i * 1.3f;
                    float yScale = 0.45f + Mathf.Abs(Mathf.Sin(phase)) * 0.35f;
                    float xzScale = 0.32f + Mathf.Sin(phase * 0.7f) * 0.06f;
                    cube.localScale = new Vector3(xzScale, yScale, xzScale);
                    cube.Rotate(Vector3.up, (45f + i * 20f) * Time.deltaTime, Space.Self);
                }
            }

            if (_fireLight != null)
            {
                _fireLight.intensity = 2.6f + pulse * 4.5f;
            }
        }

        public float HoldSeconds(NetworkedPlayerController interactor)
        {
            return isOnFire && FireVisual.Holds(interactor, ItemType.FireExtinguisher) ? FireVisual.PutOutSeconds : 0f;
        }

        public bool CanInteract(NetworkedPlayerController interactor)
        {
            return interactor != null;
        }

        public string GetInteractionPrompt(NetworkedPlayerController interactor)
        {
            PlayerInventory inventory = interactor != null ? interactor.GetComponent<PlayerInventory>() : null;
            ItemType held = inventory != null ? inventory.visibleHandItem : ItemType.None;

            if (isOnFire)
            {
                return held == ItemType.FireExtinguisher
                    ? "Extinguish Breakroom Fire"
                    : "Breakroom on Fire! (Need Fire Extinguisher)";
            }

            if (held == ItemType.Lighter)
            {
                return "Start Breakroom Fire (Lighter)";
            }

            bool hasEspresso = FirmSystemsManager.Instance != null && FirmSystemsManager.Instance.HasEspresso(ownerFirm);
            return hasEspresso ? "Drink Premium Espresso (+Speed)" : "Drink Breakroom Coffee";
        }

        [Server]
        public void ServerInteract(NetworkedPlayerController interactor)
        {
            if (interactor == null)
            {
                return;
            }

            PlayerInventory inventory = interactor.GetComponent<PlayerInventory>();
            ItemType held = inventory != null ? inventory.visibleHandItem : ItemType.None;

            if (!isOnFire && held == ItemType.Lighter)
            {
                isOnFire = true;
                BotWitness.Saw(interactor, Deed.StartedFire);
                if (MarketManager.Instance != null)
                {
                    MarketManager.Instance.ServerRecordDailyStat("fire");
                    MeetingManager.RecordFail(ownerFirm, "The breakroom was on fire. The coffee survived.");
                }

                if (GameplaySfxManager.Instance != null)
                {
                    GameplaySfxManager.Instance.RpcPlayFireAlarm(transform.position);
                }

                if (interactor.connectionToClient != null)
                {
                    interactor.TargetTradeFeedback(interactor.connectionToClient, true, $"Started a Breakroom fire in {ownerFirm}!");
                }
                return;
            }

            if (isOnFire)
            {
                if (held == ItemType.FireExtinguisher)
                {
                    isOnFire = false;
                    if (interactor.connectionToClient != null)
                    {
                        interactor.TargetTradeFeedback(interactor.connectionToClient, true, "Breakroom fire extinguished!");
                    }

                    if (interactor.role == FirmRole.Intern && DemotionPoachingManager.Instance != null)
                    {
                        DemotionPoachingManager.Instance.ServerReinstatePlayer(interactor, "Heroic office redemption!", out _);
                    }
                }
                else if (interactor.connectionToClient != null)
                {
                    interactor.TargetTradeFeedback(interactor.connectionToClient, false, "Need a Fire Extinguisher to put out this fire!");
                }
                return;
            }

            // Drink Breakroom Coffee
            if (coffeeSpiked)
            {
                ServerApplyTemporarySpeed(interactor, SpikedSpeedMultiplier, SpikedDurationSeconds);
                if (interactor.connectionToClient != null)
                {
                    interactor.TargetTradeFeedback(interactor.connectionToClient, false, "Ugh! The coffee was spiked! (-35% speed)");
                }
                return;
            }

            bool hasEspresso = FirmSystemsManager.Instance != null && FirmSystemsManager.Instance.HasEspresso(ownerFirm);
            if (hasEspresso)
            {
                ServerApplyTemporarySpeed(interactor, EspressoSpeedMultiplier, EspressoDurationSeconds);
                if (interactor.connectionToClient != null)
                {
                    interactor.TargetTradeFeedback(interactor.connectionToClient, true, "Premium Espresso! +35% speed for 15s.");
                }
            }
            else if (interactor.connectionToClient != null)
            {
                interactor.TargetTradeFeedback(interactor.connectionToClient, true, "Drank standard breakroom coffee. (Buy Premium Espresso for a speed buff!)");
            }
        }

        [Server]
        private void ServerApplyTemporarySpeed(NetworkedPlayerController player, float multiplier, float duration)
        {
            if (player == null)
            {
                return;
            }

            uint netId = player.netId;
            if (_activeSpeedBuffs.TryGetValue(netId, out Coroutine existing) && existing != null)
            {
                StopCoroutine(existing);
            }

            _activeSpeedBuffs[netId] = StartCoroutine(SpeedModifierCoroutine(player, netId, multiplier, duration));
        }

        private IEnumerator SpeedModifierCoroutine(NetworkedPlayerController player, uint netId, float multiplier, float duration)
        {
            if (player != null)
            {
                player.speedMultiplier = multiplier;
                if (player.connectionToClient != null)
                {
                    player.TargetSetSpeedMultiplier(player.connectionToClient, multiplier);
                }
            }

            yield return new WaitForSeconds(duration);

            if (player != null)
            {
                player.speedMultiplier = 1f;
                if (player.connectionToClient != null)
                {
                    player.TargetSetSpeedMultiplier(player.connectionToClient, 1f);
                }
            }

            _activeSpeedBuffs.Remove(netId);
        }

        private void OnFireChanged(bool oldValue, bool newValue)
        {
            EnsureFireVisual();
            ApplyFireVisual(newValue);
        }

        private void EnsureFireVisual()
        {
            if (fireVisualRoot != null)
            {
                if (_fireLight == null)
                {
                    _fireLight = fireVisualRoot.GetComponentInChildren<Light>(true);
                }
                return;
            }

            fireVisualRoot = new GameObject("BreakroomFireVisual");
            fireVisualRoot.transform.SetParent(transform, false);
            fireVisualRoot.transform.localPosition = new Vector3(0f, 0.9f, 0f);

            Color[] flameColors =
            {
                new Color(1f, 0.25f, 0.05f, 1f),
                new Color(1f, 0.52f, 0.06f, 1f),
                new Color(1f, 0.78f, 0.14f, 1f)
            };

            Vector3[] offsets =
            {
                new Vector3(0f, 0.15f, 0f),
                new Vector3(-0.18f, 0.08f, 0.12f),
                new Vector3(0.18f, 0.10f, -0.10f)
            };

            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _flameCubes = new Transform[flameColors.Length];

            for (int i = 0; i < flameColors.Length; i++)
            {
                GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.name = $"Flame_{i}";
                cube.transform.SetParent(fireVisualRoot.transform, false);
                cube.transform.localPosition = offsets[i];
                cube.transform.localScale = new Vector3(0.35f, 0.55f, 0.35f);

                if (cube.TryGetComponent(out Collider col))
                {
                    Destroy(col);
                }

                if (shader != null && cube.TryGetComponent(out Renderer rend))
                {
                    Material mat = new Material(shader);
                    mat.SetColor(BaseColorPropertyId, flameColors[i]);
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor(EmissionColorPropertyId, flameColors[i] * 2.5f);
                    rend.material = mat;
                }

                _flameCubes[i] = cube.transform;
            }

            GameObject lightObj = new GameObject("FirePointLight");
            lightObj.transform.SetParent(fireVisualRoot.transform, false);
            lightObj.transform.localPosition = new Vector3(0f, 0.5f, 0f);
            _fireLight = lightObj.AddComponent<Light>();
            _fireLight.type = LightType.Point;
            _fireLight.color = new Color(1f, 0.45f, 0.12f, 1f);
            _fireLight.range = 6f;
            _fireLight.intensity = 2.6f;
        }

        private void ApplyFireVisual(bool active)
        {
            if (fireVisualRoot != null)
            {
                fireVisualRoot.SetActive(active);
            }
        }
    }
}
