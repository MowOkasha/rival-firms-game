using System.Collections;
using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RivalFirms
{
    /// <summary>
    /// The taser, for keeping people out of your office. It only works inside the office of whoever holds it. An
    /// intruder who gets hit stays down until a friend comes for them. Anybody who was allowed to be there gets up
    /// again in a few seconds, and the shooter pays for it.
    /// </summary>
    public class TaserController : NetworkBehaviour
    {
        public const float Reach = 8f;
        public const float RechargeSeconds = 12f;
        public const float MistakeSeconds = 5f;
        public const int MistakeFee = 250;
        private const float Thickness = 0.18f;

        [SyncVar] private double _readyAt;

        private NetworkedPlayerController _player;
        private PlayerInventory _bag;
        private BonkIdentityController _bonk;
        private static AudioClip _zap;

        /// <summary>0 just fired, 1 ready.</summary>
        public float Charge => Mathf.Clamp01(1f - (float)(_readyAt - NetworkTime.time) / RechargeSeconds);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _zap = null;

        private void Awake()
        {
            _player = GetComponent<NetworkedPlayerController>();
            _bag = GetComponent<PlayerInventory>();
            _bonk = GetComponent<BonkIdentityController>();
        }

        private void Update()
        {
            if (isLocalPlayer && _bag.visibleHandItem == ItemType.Taser && _player.CanControlCharacter && !DayEventManager.InBattle
                && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && Charge >= 1f)
            {
                CmdFire(_player.HeadTransform.forward);
            }
        }

        [Command]
        private void CmdFire(Vector3 aim) => ServerFire(aim);

        private void Tell(NetworkedPlayerController who, bool good, string text)
        {
            if (who.connectionToClient != null)
            {
                who.TargetTradeFeedback(who.connectionToClient, good, text);
            }
        }

        /// <summary>True if it hit somebody.</summary>
        [Server]
        public bool ServerFire(Vector3 aim)
        {
            if (_bag.visibleHandItem != ItemType.Taser || _bonk.isKnockedOut || DayEventManager.InBattle || Charge < 1f
                || float.IsNaN(aim.sqrMagnitude) || aim.sqrMagnitude < 0.5f
                || MatchLoopManager.Instance == null || MatchLoopManager.Instance.currentPhase != MatchPhase.Workday)
            {
                return false;
            }

            if (!OfficeZones.IsInsideOffice(_player.firmId, transform.position))
            {
                Tell(_player, false, "The taser only works in your own office. Insurance reasons.");
                return false;
            }

            aim.Normalize();
            _readyAt = NetworkTime.time + RechargeSeconds;
            Vector3 eye = _player.HeadTransform.position;
            NetworkedPlayerController victim = null;
            float best = Reach;
            foreach (RaycastHit hit in Physics.SphereCastAll(eye, Thickness, aim, Reach, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.distance >= best || hit.collider.transform.IsChildOf(transform))
                {
                    continue;
                }

                NetworkedPlayerController who = hit.collider.GetComponentInParent<NetworkedPlayerController>();
                if (who != null && who.TryGetComponent(out BonkIdentityController down) && down.isKnockedOut)
                {
                    continue;
                }

                best = hit.distance;
                victim = who;
            }

            RpcZap(eye + aim * best, victim != null);
            if (victim == null)
            {
                return false;
            }

            BonkIdentityController body = victim.GetComponent<BonkIdentityController>();
            PlayerInventory pockets = victim.GetComponent<PlayerInventory>();
            bool guest = DayEventManager.Is(DayEvent.OpenDay)
                || (pockets.disguisedAsFirm == FirmId.None && !ItemMetadata.IsLoot(pockets.visibleHandItem) && !ItemMetadata.IsSabotageTool(pockets.visibleHandItem) && pockets.HasValidVisitorPassFor(_player.firmId));
            if (victim.firmId == _player.firmId || guest)
            {
                int fee = Mathf.Min(MistakeFee, Mathf.Max(0, _player.careerEarnings));
                _player.careerEarnings -= fee;
                victim.careerEarnings += fee;
                body.ServerDaze(MistakeSeconds, keepItem: true);
                Tell(_player, false, victim.firmId == _player.firmId ? $"They work here! You pay them ${fee}." : $"They were allowed to be here! You pay them ${fee}.");
                Tell(victim, true, $"{_player.EffectiveDisplayName} tased you by mistake. Here's ${fee} of their pay.");
                return true;
            }

            body.ServerTase(_player);
            string place = FirmNames.Get(_player.firmId);
            MarketManager.Instance?.ServerRecordDrama($"{_player.displayName} tased {victim.displayName} in {place}'s office.");
            Tell(_player, true, $"ZAP! {victim.displayName} stays down until a friend comes for them.");
            foreach (NetworkedPlayerController mate in BotManager.Everyone)
            {
                if (mate != null && mate != victim && mate.firmId == victim.firmId)
                {
                    Tell(mate, false, $"{victim.displayName} got tased in {place}'s office! Somebody has to go and wake them up.");
                }
            }

            if (_player.role == FirmRole.Intern)
            {
                DemotionPoachingManager.Instance?.ServerReinstatePlayer(_player, "Tased an intruder!", out _);
            }

            return true;
        }

        // ------------------------------------------------------------------
        // Sparks
        // ------------------------------------------------------------------

        [ClientRpc]
        private void RpcZap(Vector3 end, bool hit)
        {
            StartCoroutine(Sparks(end, hit ? 0.55f : 0.22f));
            _zap ??= MakeZap();
            GameObject speaker = new GameObject("TaserZap");
            speaker.transform.position = transform.position + Vector3.up * 1.2f;
            AudioSource source = speaker.AddComponent<AudioSource>();
            source.clip = _zap;
            source.spatialBlend = 1f;
            source.minDistance = 3f;
            source.maxDistance = 26f;
            source.volume = 0.9f;
            source.Play();
            Destroy(speaker, _zap.length + 0.05f);
        }

        private IEnumerator Sparks(Vector3 end, float seconds)
        {
            Material source = Resources.Load<Material>("FX/Water");
            if (source == null)
            {
                yield break;
            }

            Material glow = new Material(source);
            glow.SetColor("_BaseColor", new Color(0.62f, 0.88f, 1f, 0.95f));
            LineRenderer[] wires = new LineRenderer[2];
            for (int i = 0; i < wires.Length; i++)
            {
                wires[i] = new GameObject("TaserWire").AddComponent<LineRenderer>();
                wires[i].sharedMaterial = glow;
                wires[i].startWidth = wires[i].endWidth = 0.022f;
                wires[i].positionCount = 14;
                wires[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            for (float until = Time.time + seconds; Time.time < until;)
            {
                Vector3 start = _bag.handAnchor != null ? _bag.handAnchor.position : transform.position + Vector3.up * 1.2f;
                Vector3 side = Vector3.Cross(Vector3.up, end - start).normalized;
                for (int i = 0; i < wires.Length; i++)
                {
                    for (int p = 0; p < 14; p++)
                    {
                        float along = p / 13f;
                        float loose = Mathf.Sin(along * Mathf.PI) * 0.09f;
                        wires[i].SetPosition(p, Vector3.Lerp(start, end, along) + side * ((i == 0 ? -0.05f : 0.05f) * along) + Random.insideUnitSphere * loose);
                    }
                }

                yield return null;
            }

            foreach (LineRenderer wire in wires)
            {
                Destroy(wire.gameObject);
            }

            Destroy(glow);
        }

        private static AudioClip MakeZap()
        {
            const int rate = 22050;
            float[] data = new float[(int)(rate * 0.6f)];
            System.Random random = new System.Random(5);
            float held = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate;
                if (i % 5 == 0)
                {
                    held = (float)random.NextDouble() * 2f - 1f;
                }

                float crackle = Mathf.Sin(t * 62f * Mathf.PI * 2f) > 0.1f ? 1f : 0.12f;
                data[i] = held * crackle * Mathf.Clamp01((0.6f - t) * 5f) * 0.55f;
            }

            AudioClip clip = AudioClip.Create("TaserZap", data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
