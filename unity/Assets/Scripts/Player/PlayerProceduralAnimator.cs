using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Dresses and animates the player's body on every client: walking, sitting at a desk, holding items,
    /// hand signs, pointing, slapping and being knocked out. Purely visual.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class PlayerProceduralAnimator : MonoBehaviour
    {
        private const float SwingDuration = 0.26f;
        private const float SeatHeight = 0.47f;
        private const float TeleportDistance = 3f;
        private const float SprintSpeed = 7f;

        [SerializeField] private CharacterVisual body;
        [SerializeField] private Transform handAnchor;

        private NetworkedPlayerController _player;
        private PlayerInventory _inventory;
        private BonkIdentityController _bonk;
        private HandEmoteController _emotes;

        private Vector3 _lastPosition;
        private float _speed;
        private float _stride;
        private float _breathOffset;
        private float _swingTimer;
        private float _pointWeight;
        private string _lookKey;
        private Vector3 _headRest = Vector3.one;

        private void Awake()
        {
            _player = GetComponent<NetworkedPlayerController>();
            _inventory = GetComponent<PlayerInventory>();
            _bonk = GetComponent<BonkIdentityController>();
            _emotes = GetComponent<HandEmoteController>();
            _breathOffset = Random.Range(0f, 6f);
            _lastPosition = transform.position;
            _headRest = body != null ? body.head.localScale : Vector3.one;
        }

        /// <summary>Quick arm swing, used by Boss Slap and Bonk.</summary>
        public void TriggerActionSwing()
        {
            if (_bonk == null || !_bonk.isKnockedOut)
            {
                _swingTimer = SwingDuration;
            }
        }

        private void LateUpdate()
        {
            if (body == null || _player == null || Time.deltaTime <= 0f)
            {
                return;
            }

            bool stuffedAway = _bonk != null && _bonk.IsHidden;
            if (body.gameObject.activeSelf == stuffedAway)
            {
                body.gameObject.SetActive(!stuffedAway);
            }

            if (stuffedAway)
            {
                _lastPosition = transform.position;
                return;
            }

            UpdateOutfit();
            UpdateShape();

            Vector3 delta = transform.position - _lastPosition;
            _lastPosition = transform.position;
            delta.y = 0f;
            float speedNow = delta.magnitude > TeleportDistance ? 0f : delta.magnitude / Time.deltaTime;
            _speed = Mathf.Lerp(_speed, speedNow, 1f - Mathf.Exp(-12f * Time.deltaTime));
            float move = Mathf.Clamp01(_speed / SprintSpeed);
            _stride += Time.deltaTime * Mathf.Lerp(5f, 12.5f, move);
            float breath = Mathf.Sin(Time.time * 2.1f + _breathOffset);

            if (_bonk != null && _bonk.isKnockedOut)
            {
                // Flat on their back.
                body.PoseStanding(0f, 0f, breath);
                body.transform.localPosition = new Vector3(0f, 0.14f, 0.7f);
                body.transform.localRotation = Quaternion.Euler(-88f, 0f, 0f);
                body.armUpperL.localRotation = Quaternion.Euler(0f, 0f, -62f);
                body.armUpperR.localRotation = Quaternion.Euler(0f, 0f, 48f);
                body.SetPointing(false, false);
                HoldInHand();
                return;
            }

            bool outside = _player.IsSeenFromOutside;
            body.transform.localPosition = Vector3.zero;
            body.transform.localRotation = Quaternion.identity;

            bool seated = _player.isSeatedAtDesk && !_player.isLocalPlayer;
            if (seated)
            {
                body.PoseSeated(SeatHeight, breath);
                float tap = Mathf.Sin(Time.time * 17f + _breathOffset) * 0.012f;
                Vector3 keyboard = transform.position + transform.forward * 0.43f + Vector3.up * 0.84f;
                body.ReachArm(true, keyboard - transform.right * 0.11f + Vector3.up * tap);
                body.ReachArm(false, keyboard + transform.right * 0.11f - Vector3.up * tap);
            }
            else
            {
                body.PoseStanding(_stride, move, breath);
            }

            UpdateMood(seated, outside);
            bool holding = _inventory != null && _inventory.visibleHandItem != ItemType.None;
            if (holding && outside)
            {
                body.ReachArm(false, transform.position + transform.forward * 0.34f + transform.right * 0.21f + Vector3.up * 1.06f);
            }

            UpdateEmoteArms(holding);
            UpdateSwing();

            HoldInHand();
        }

        /// <summary>Other people's items sit in their hand. Your own stay in front of the camera.</summary>
        private void HoldInHand()
        {
            if (handAnchor != null && !_player.isLocalPlayer)
            {
                handAnchor.SetPositionAndRotation(
                    body.handR.TransformPoint(new Vector3(0f, -0.07f, 0.02f)),
                    transform.rotation);
            }
        }

        /// <summary>Faces, the winners' bounce, the losers' slump and the signs that use the whole body.</summary>
        private void UpdateMood(bool seated, bool outside)
        {
            Mood mood = _player.matchResult switch
            {
                MatchResult.Won => Mood.Happy,
                MatchResult.Lost => Mood.Sad,
                _ => Mood.Neutral
            };
            HandEmoteType emote = HandEmoteType.None;
            float elapsed = 0f;
            float weight = 0f;
            bool signing = _emotes != null && _emotes.TryGetShown(out emote, out elapsed, out weight);
            bool wholeBody = signing && HandEmoteMetadata.IsWholeBody(emote);
            if (!seated && !wholeBody)
            {
                body.AddMood(mood, Time.time + _breathOffset);
            }

            if (wholeBody && outside)
            {
                body.AddEmote(emote, elapsed, weight);
            }

            // Losers clap too, but not with a smile.
            bool bitter = mood == Mood.Sad && emote == HandEmoteType.Clap;
            body.SetMood(signing && !bitter ? HandEmoteMetadata.FaceFor(emote) ?? mood : mood);
        }

        private void UpdateEmoteArms(bool holding)
        {
            bool pointing = _emotes != null && _emotes.activeEmote == HandEmoteType.Point;
            _pointWeight = Mathf.MoveTowards(_pointWeight, pointing ? 1f : 0f, Time.deltaTime * 6f);
            bool pointLeft = holding;
            if (_pointWeight > 0f)
            {
                Vector3 target = _emotes.SmoothedPointTarget;
                body.PointArm(pointLeft, target, Mathf.SmoothStep(0f, 1f, _pointWeight));
                body.LookAt(target, _pointWeight * 0.85f);
            }

            bool fingerOut = _pointWeight > 0.4f;
            body.SetPointing(fingerOut && pointLeft, fingerOut && !pointLeft);

            // Every other hand sign has its own detailed hand; the arm reaches up to meet it.
            if (_emotes != null && _player.IsSeenFromOutside && _emotes.TryGetSignWrist(out Vector3 wrist))
            {
                body.ReachArm(true, wrist);
                body.SetHandVisible(true, false);
            }
        }

        private void UpdateSwing()
        {
            if (_swingTimer <= 0f)
            {
                return;
            }

            _swingTimer = Mathf.Max(0f, _swingTimer - Time.deltaTime);
            float t = 1f - _swingTimer / SwingDuration;
            float sweep = Mathf.Lerp(0.75f, -0.45f, Mathf.SmoothStep(0f, 1f, t));
            Vector3 target = transform.position + transform.forward * 0.55f + transform.right * sweep + Vector3.up * 1.42f;
            body.PointArm(false, target, Mathf.Sin(Mathf.Clamp01(t * 1.15f) * Mathf.PI));
            body.torso.localRotation *= Quaternion.Euler(8f, Mathf.Lerp(24f, -24f, t), 0f);
        }

        /// <summary>Big heads and small Bosses.</summary>
        private void UpdateShape()
        {
            float head = DayEventManager.Is(DayEvent.BigHeads) ? 2.2f : 1f;
            float size = DayEventManager.Is(DayEvent.TinyBosses) && _player.role == FirmRole.Boss ? 0.5f : 1f;
            float ease = 1f - Mathf.Exp(-5f * Time.deltaTime);
            body.head.localScale = Vector3.Lerp(body.head.localScale, _headRest * head, ease);
            body.transform.localScale = Vector3.Lerp(body.transform.localScale, Vector3.one * size, ease);
        }

        private void UpdateOutfit()
        {
            bool disguised = _inventory != null && _inventory.disguisedAsFirm != FirmId.None;
            bool undershirt = _bonk != null && _bonk.hasSuitStolen;
            bool dave = DayEventManager.Is(DayEvent.EveryoneIsDave);
            CharacterLook look = new CharacterLook
            {
                name = dave ? PlayerNameplate.Dave : _player.EffectiveDisplayName,
                firm = _player.EffectiveFirm,
                role = dave ? FirmRole.Analyst : disguised ? RoleOfOwner(_player.EffectiveDisplayName) : _player.role,
                undershirt = undershirt
            };

            string key = $"{look.name}|{look.firm}|{look.role}|{undershirt}";
            if (key != _lookKey)
            {
                _lookKey = key;
                body.ApplyLook(look);
            }
        }

        /// <summary>A stolen suit has to look like the victim's job, not the thief's.</summary>
        private FirmRole RoleOfOwner(string ownerName)
        {
            foreach (NetworkedPlayerController other in FindObjectsByType<NetworkedPlayerController>())
            {
                if (other != _player && other.displayName == ownerName)
                {
                    return other.role;
                }
            }

            return FirmRole.Analyst;
        }
    }
}
