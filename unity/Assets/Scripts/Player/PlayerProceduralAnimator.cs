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
            _rider = GetComponent<LineRider>();
            _bonk = GetComponent<BonkIdentityController>();
            _emotes = GetComponent<HandEmoteController>();
            _breathOffset = Random.Range(0f, 6f);
            _lastPosition = transform.position;
            _headRest = body != null ? body.head.localScale : Vector3.one;
        }

        public CharacterVisual Body => body;

        private const float DrinkSeconds = PlayerInventory.DrinkSeconds + 0.2f;
        private const float BonkSeconds = 0.62f;
        private const float FallSeconds = 0.42f;
        private static readonly Vector3 OwnHandRest = new Vector3(0.27f, -0.24f, 0.44f);

        private float _drinkAt = -99f;
        private float _bonkAt = -99f;
        private float _fall;
        private Transform _stars;
        private CharacterVisual _own;
        private string _ownLook;
        private float _ownRight;
        private float _ownLeft;

        /// <summary>Cup up, head back, cup down.</summary>
        public void Drink() => _drinkAt = Time.time;

        /// <summary>Mallet back over the shoulder, then down on somebody's head.</summary>
        public void Bonk() => _bonkAt = Time.time;

        private bool IsDrinking => Time.time - _drinkAt < DrinkSeconds;

        private bool IsBonking => Time.time - _bonkAt < BonkSeconds;

        /// <summary>How far the mallet is drawn back and how far it has come down, 0 to 1 each.</summary>
        private void BonkPhase(out float back, out float down)
        {
            float t = Time.time - _bonkAt;
            const float hit = BonkIdentityController.SwingSeconds;
            back = Mathf.SmoothStep(0f, 1f, t / (hit * 0.65f)) * (1f - Mathf.Clamp01((t - hit * 0.65f) / (hit * 0.35f)));
            down = t < hit * 0.65f ? 0f : Mathf.Clamp01((t - hit * 0.65f) / (hit * 0.35f)) * (1f - Mathf.SmoothStep(0f, 1f, (t - hit - 0.14f) / (BonkSeconds - hit - 0.14f)));
        }

        /// <summary>How close the cup is to the mouth, and how far it is tipped.</summary>
        private void DrinkPhase(out float near, out float tip)
        {
            float t = (Time.time - _drinkAt) / DrinkSeconds;
            near = Mathf.SmoothStep(0f, 1f, t / 0.22f) * (1f - Mathf.SmoothStep(0f, 1f, (t - 0.80f) / 0.20f));
            tip = Mathf.SmoothStep(0f, 1f, (t - 0.20f) / 0.35f) * (1f - Mathf.SmoothStep(0f, 1f, (t - 0.76f) / 0.14f));
        }

        /// <summary>Quick arm swing, used by Boss Slap.</summary>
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
                ShowStars(false);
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

            bool down = _bonk != null && _bonk.isKnockedOut;
            _fall = Mathf.MoveTowards(_fall, down ? 1f : 0f, Time.deltaTime / FallSeconds);
            ShowStars(down && _fall >= 1f);
            if (down)
            {
                // Tips over backwards, bounces once and stays there.
                float tip = _fall * _fall;
                float bounce = _fall > 0.8f ? Mathf.Sin((_fall - 0.8f) / 0.2f * Mathf.PI) * 0.07f : 0f;
                body.PoseStanding(0f, 0f, breath);
                body.transform.localPosition = new Vector3(0f, 0.14f * tip + bounce, 0.7f * tip);
                body.transform.localRotation = Quaternion.Euler(-88f * tip, 0f, 0f);
                body.armUpperL.localRotation = Quaternion.Euler(0f, 0f, -62f - 50f * (1f - tip));
                body.armUpperR.localRotation = Quaternion.Euler(0f, 0f, 48f + 64f * (1f - tip));
                if (_bonk.isTased && Time.time - _downSince < 1.1f)
                {
                    body.transform.localRotation *= Quaternion.Euler(0f, Mathf.Sin(Time.time * 75f) * 7f, Mathf.Sin(Time.time * 61f) * 5f);
                }

                body.SetPointing(false, false);
                HoldInHand(0f);
                DrawOwnArms(false, breath);
                return;
            }

            _downSince = Time.time;
            bool outside = _player.IsSeenFromOutside;
            body.transform.localPosition = Vector3.zero;
            body.transform.localRotation = Quaternion.identity;

            bool seated = _player.isSeatedAtDesk && !_player.isLocalPlayer;
            if (seated)
            {
                body.PoseSeated(SeatHeight, breath);
                if (MeetingSeat.Of(_player) == null)
                {
                    float tap = Mathf.Sin(Time.time * 17f + _breathOffset) * 0.012f;
                    Vector3 keyboard = transform.position + transform.forward * 0.43f + Vector3.up * 0.84f;
                    body.ReachArm(true, keyboard - transform.right * 0.11f + Vector3.up * tap);
                    body.ReachArm(false, keyboard + transform.right * 0.11f - Vector3.up * tap);
                }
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
            if (_rider != null && _rider.hanging && outside)
            {
                // Both hands on the cable, legs dangling.
                body.ReachArm(true, transform.position + Vector3.up * 1.98f - transform.right * 0.07f);
                body.ReachArm(false, transform.position + Vector3.up * 1.98f + transform.right * 0.07f);
            }

            UpdateSwing();
            float tilt = outside ? UpdateDrinkAndBonk() : 0f;
            HoldInHand(tilt);
            DrawOwnArms(!outside && !_player.IsSeatedLocally, breath);
        }

        private float _downSince;
        private LineRider _rider;

        /// <summary>How much lower the shoulders are than when standing. Signs are made from there.</summary>
        public float SitDrop => body != null ? body.SitDrop : 0f;

        /// <summary>Acted out with the right arm for everybody watching. Returns how far the item is tipped.</summary>
        private float UpdateDrinkAndBonk()
        {
            if (IsBonking)
            {
                BonkPhase(out float back, out float down);
                Vector3 rest = new Vector3(0.21f, 1.06f, 0.34f);
                Vector3 hand = Vector3.Lerp(Vector3.Lerp(rest, new Vector3(0.27f, 1.72f, -0.10f), back), new Vector3(0.05f, 1.16f, 0.56f), down);
                body.torso.localRotation *= Quaternion.Euler(-10f * back + 20f * down, 16f * back - 14f * down, 0f);
                body.ReachArm(false, transform.TransformPoint(hand));
                return -60f * back + 92f * down;
            }

            if (IsDrinking)
            {
                DrinkPhase(out float near, out float tip);
                body.head.localRotation *= Quaternion.Euler(-16f * tip, 0f, 0f);
                Vector3 rest = transform.TransformPoint(new Vector3(0.21f, 1.06f, 0.34f));
                Vector3 mouth = body.head.TransformPoint(new Vector3(0.045f, 0.075f, 0.30f));
                body.ReachArm(false, Vector3.Lerp(rest, mouth, near));
                return -62f * tip;
            }

            return 0f;
        }

        /// <summary>Items sit in the hand of whoever you are looking at. Your own are placed by <see cref="DrawOwnArms"/>.</summary>
        private void HoldInHand(float tilt)
        {
            if (handAnchor != null && _player.IsSeenFromOutside)
            {
                handAnchor.SetPositionAndRotation(
                    body.handR.TransformPoint(new Vector3(0f, -0.07f, 0.02f)),
                    transform.rotation * Quaternion.Euler(tilt, 0f, 0f));
            }
        }

        /// <summary>
        /// What you see of yourself: the same arms everybody else sees you with, held up in front of the camera.
        /// </summary>
        private void DrawOwnArms(bool show, float breath)
        {
            if (!_player.isLocalPlayer)
            {
                return;
            }

            Transform eye = _player.HeadTransform;
            HandEmoteType emote = HandEmoteType.None;
            float elapsed = 0f;
            float weight = 0f;
            bool signing = show && _emotes != null && _emotes.TryGetShown(out emote, out elapsed, out weight);
            bool whole = signing && HandEmoteMetadata.IsWholeBody(emote);
            bool holding = _inventory != null && _inventory.visibleHandItem != ItemType.None;
            bool slapping = _swingTimer > 0f;
            _ownRight = Mathf.MoveTowards(_ownRight, show && (holding || slapping || whole) ? 1f : 0f, Time.deltaTime * (slapping ? 12f : 5f));
            _ownLeft = Mathf.MoveTowards(_ownLeft, show && signing ? 1f : 0f, Time.deltaTime * 8f);
            if (!show || _ownRight + _ownLeft <= 0f)
            {
                if (_own != null)
                {
                    _own.gameObject.SetActive(false);
                }

                if (handAnchor != null && !_player.IsSeenFromOutside)
                {
                    // Sitting or lying down: out of your own sight.
                    handAnchor.localPosition = Vector3.down * 4f;
                }

                return;
            }

            if (_own == null && !MakeOwnArms(eye))
            {
                return;
            }

            _own.gameObject.SetActive(true);
            if (_ownLook != _lookKey)
            {
                _ownLook = _lookKey;
                _own.ApplyLook(_look);
                foreach (Renderer part in _own.GetComponentsInChildren<Renderer>(true))
                {
                    part.enabled = part.transform.IsChildOf(_own.armUpperL) || part.transform.IsChildOf(_own.armUpperR);
                }
            }

            _own.PoseStanding(0f, 0f, 0f);
            _own.SetPointing(false, false);

            // Right hand: whatever you are holding.
            Vector3 hand = OwnHandRest + new Vector3(0f, breath * 0.004f + Mathf.Abs(Mathf.Sin(_stride * 0.5f)) * 0.012f * Mathf.Clamp01(_speed / SprintSpeed), 0f);
            float tilt = 0f;
            if (holding && _inventory.visibleHandItem == ItemType.FireExtinguisher)
            {
                hand += new Vector3(0.05f, -0.13f, 0.06f);
            }
            else if (holding && _inventory.visibleHandItem == ItemType.BonkMallet)
            {
                hand += new Vector3(0.07f, -0.11f, 0.05f);
                tilt = -12f;
            }

            if (IsBonking)
            {
                BonkPhase(out float back, out float down);
                hand = Vector3.Lerp(Vector3.Lerp(hand, new Vector3(0.30f, 0.10f, 0.33f), back), new Vector3(0.05f, -0.13f, 0.50f), down);
                tilt = -52f * back + 86f * down;
            }
            else if (IsDrinking)
            {
                DrinkPhase(out float near, out float tip);
                hand = Vector3.Lerp(hand, new Vector3(0.035f, -0.135f + 0.03f * tip, 0.25f), near);
                tilt = -66f * tip;
            }
            else if (slapping)
            {
                float t = 1f - _swingTimer / SwingDuration;
                hand = new Vector3(Mathf.Lerp(0.42f, -0.22f, Mathf.SmoothStep(0f, 1f, t)), -0.10f, 0.46f);
            }

            Vector3 left = new Vector3(-0.25f, -0.24f, 0.42f);
            if (whole)
            {
                OwnHandsFor(emote, elapsed, ref left, ref hand, holding);
            }

            hand += new Vector3(0.05f, -0.45f, -0.12f) * (1f - Mathf.SmoothStep(0f, 1f, _ownRight));
            Vector3 grip = eye.TransformPoint(hand);
            Vector3 shoulder = _own.armUpperR.position;
            _own.ReachArm(false, grip - (grip - shoulder).normalized * 0.075f);
            if (handAnchor != null)
            {
                handAnchor.SetPositionAndRotation(_own.handR.TransformPoint(new Vector3(0f, -0.07f, 0.02f)), eye.rotation * Quaternion.Euler(tilt, 0f, 0f));
            }

            // Left hand: signs.
            if (_emotes != null && _emotes.TryGetSignWrist(out Vector3 wrist, out float sign))
            {
                Vector3 low = eye.TransformPoint(new Vector3(-0.30f, -0.62f, 0.25f));
                _own.ReachArm(true, Vector3.Lerp(low, wrist, sign));
                _emotes.FitToArm(_own, sign);
            }
            else
            {
                left += new Vector3(-0.05f, -0.45f, -0.12f) * (1f - Mathf.SmoothStep(0f, 1f, whole ? weight : 0f));
                _own.ReachArm(true, eye.TransformPoint(left));
            }
        }

        private static void OwnHandsFor(HandEmoteType emote, float t, ref Vector3 left, ref Vector3 right, bool holding)
        {
            Vector3 other = right;
            switch (emote)
            {
                case HandEmoteType.Clap:
                    float gap = 0.03f + 0.12f * Mathf.Abs(Mathf.Sin(t * 8.5f));
                    left = new Vector3(-gap, -0.19f, 0.40f);
                    other = new Vector3(gap, -0.19f, 0.40f);
                    break;
                case HandEmoteType.Cheer:
                    left = new Vector3(-0.26f, 0.06f + Mathf.Sin(t * 12.4f) * 0.06f, 0.36f);
                    other = new Vector3(0.26f, 0.06f - Mathf.Sin(t * 12.4f) * 0.06f, 0.36f);
                    break;
                case HandEmoteType.Dance:
                    float beat = Mathf.Sin(t * 6.4f);
                    left = new Vector3(-0.24f, -0.10f + beat * 0.13f, 0.40f);
                    other = new Vector3(0.24f, -0.10f - beat * 0.13f, 0.40f);
                    break;
                case HandEmoteType.Cry:
                    float rub = Mathf.Sin(t * 7f) * 0.02f;
                    left = new Vector3(-0.10f + rub, -0.11f, 0.24f);
                    other = new Vector3(0.10f - rub, -0.11f, 0.24f);
                    break;
                case HandEmoteType.Facepalm:
                    left = new Vector3(-0.25f, -0.60f, 0.30f);
                    other = new Vector3(0.05f, -0.06f, 0.20f);
                    break;
            }

            if (!holding)
            {
                right = other;
            }
        }

        private bool MakeOwnArms(Transform eye)
        {
            _own = CharacterVisual.Spawn(eye);
            if (_own == null)
            {
                return false;
            }

            _own.name = "OwnArms";
            _own.transform.localScale = Vector3.one * 1.08f;
            // Shoulders just below and beside the camera.
            _own.transform.localPosition = new Vector3(0f, -1.265f * 1.08f - 0.30f, 0.01f);
            foreach (Renderer part in _own.GetComponentsInChildren<Renderer>(true))
            {
                part.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            return true;
        }

        /// <summary>Little stars going round over somebody who has been knocked out.</summary>
        private void ShowStars(bool show)
        {
            if (!show)
            {
                if (_stars != null)
                {
                    _stars.gameObject.SetActive(false);
                }

                return;
            }

            if (_stars == null)
            {
                _stars = new GameObject("Stars").transform;
                _stars.SetParent(transform, false);
                Material gold = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                gold.SetColor("_BaseColor", new Color(1f, 0.82f, 0.22f));
                gold.EnableKeyword("_EMISSION");
                gold.SetColor("_EmissionColor", new Color(1f, 0.70f, 0.15f) * 1.1f);
                for (int i = 0; i < 4; i++)
                {
                    GameObject star = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(star.GetComponent<Collider>());
                    star.transform.SetParent(_stars, false);
                    star.transform.localScale = Vector3.one * 0.065f;
                    star.GetComponent<Renderer>().sharedMaterial = gold;
                }
            }

            _stars.gameObject.SetActive(true);
            _stars.position = body.head.TransformPoint(new Vector3(0f, 0.2f, 0f)) + Vector3.up * 0.34f;
            for (int i = 0; i < _stars.childCount; i++)
            {
                float angle = Time.time * 3.2f + i * Mathf.PI * 0.5f;
                Transform star = _stars.GetChild(i);
                star.localPosition = new Vector3(Mathf.Cos(angle) * 0.24f, Mathf.Sin(angle * 2f) * 0.03f, Mathf.Sin(angle) * 0.24f);
                star.localRotation = Quaternion.Euler(45f, angle * Mathf.Rad2Deg * 2f, 45f);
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

            // Every other sign has its own detailed hand. The arm goes where the sign is made and wears it.
            if (_emotes != null && _player.IsSeenFromOutside && _emotes.TryGetSignWrist(out Vector3 wrist, out float weight))
            {
                body.ReachArm(true, wrist, weight);
                _emotes.FitToArm(body, weight);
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

        private CharacterLook _look;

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

            if (DayEventManager.InBattle)
            {
                look = new CharacterLook { name = _player.displayName, firm = _player.firmId, role = _player.role, team = true };
            }

            string key = $"{look.team}|{look.name}|{look.firm}|{look.role}|{undershirt}";
            if (key != _lookKey)
            {
                _lookKey = key;
                _look = look;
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
