using System;
using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RivalFirms
{
    /// <summary>
    /// Networked 3D stylized articulated hand rig and emote controller for NYSE open-outcry hand signs
    /// and comedic office gestures. The detailed hand takes the place of the body's own left hand for as long as the
    /// sign lasts: <see cref="FitToArm"/> puts it on the end of the arm, in the same skin colour.
    /// </summary>
    [RequireComponent(typeof(NetworkedPlayerController))]
    public class HandEmoteController : NetworkBehaviour
    {
        public const string RigObjectName = "EmoteHandRig";

        private static readonly Vector3 RigRestLocalPosition = new Vector3(-0.25f, -0.17f, 0.42f);
        private static readonly int BaseColorPropertyId = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColorPropertyId = Shader.PropertyToID("_Color");
        private static readonly int SmoothnessPropertyId = Shader.PropertyToID("_Smoothness");

        private const float PopInDuration = 0.18f;
        private const float PopOutDuration = 0.16f;
        private const float PoseBlendSpeed = 16f;
        private const float CalloutMaxVisibleDistance = 24f;
        private const float CalloutBillboardSpeed = 18f;

        [Header("Networked Emote State")]
        [SyncVar(hook = nameof(OnEmoteChanged))]
        public HandEmoteType activeEmote = HandEmoteType.None;

        [SyncVar]
        public double emoteEndsAt;

        [SyncVar(hook = nameof(OnEmoteSequenceChanged))]
        private int _emoteSequence;

        [SyncVar]
        private Vector3 _pointTarget;

        private const float MaxPointDistance = 60f;
        private const float PointSendInterval = 0.1f;
        private Vector3 _smoothedPointTarget;
        private float _nextPointSend;
        private bool _pointKeyHeld;

        /// <summary>World position this player is pointing at, smoothed for remote viewers.</summary>
        public Vector3 SmoothedPointTarget => _smoothedPointTarget;

        /// <summary>Palm centre to wrist joint.</summary>
        private const float WristDrop = 0.060f;
        private const float MostBend = 72f;

        private Vector3 _poseOffset;
        private Quaternion _poseRotation = Quaternion.identity;

        /// <summary>
        /// Where the arm should bring its wrist while a one-handed sign is showing, and how far it has got (0 to 1).
        /// Pointing counts only in your own view: everybody else sees the whole arm point.
        /// </summary>
        public bool TryGetSignWrist(out Vector3 wrist, out float weight)
        {
            bool showing = _rigBuilt && _popProgress > 0f && _displayedEmote != HandEmoteType.None && !HandEmoteMetadata.IsWholeBody(_displayedEmote)
                && (_displayedEmote != HandEmoteType.Point || !_player.IsSeenFromOutside);
            wrist = showing ? _rigRoot.transform.TransformPoint(_poseOffset + _poseRotation * (Vector3.down * WristDrop)) : default;
            weight = Mathf.SmoothStep(0f, 1f, _popProgress);
            return showing;
        }

        /// <summary>Called once the arm is in place. Swaps the plain hand for the detailed one, joined at the wrist.</summary>
        public void FitToArm(CharacterVisual body, float weight)
        {
            Vector3 along = -body.armLowerL.up;
            Quaternion wanted = _rigRoot.transform.rotation * _poseRotation;
            Quaternion relaxed = Quaternion.FromToRotation(wanted * Vector3.up, along) * wanted;
            Quaternion turned = Quaternion.Slerp(relaxed, wanted, weight);
            Vector3 up = turned * Vector3.up;
            if (Vector3.Angle(along, up) > MostBend)
            {
                // Wrists only go so far.
                turned = Quaternion.FromToRotation(up, Vector3.RotateTowards(along, up, MostBend * Mathf.Deg2Rad, 0f)) * turned;
            }

            float scale = body.transform.lossyScale.y;
            _handRoot.localScale = Vector3.one * scale;
            _handRoot.SetPositionAndRotation(body.handL.position + turned * (Vector3.up * (WristDrop * scale)), turned);
            if (_skinMaterial != null)
            {
                _skinMaterial.SetColor(BaseColorPropertyId, body.SkinColor);
            }

            body.SetHandVisible(true, false);
        }

        /// <summary>The sign on show, how long it has run and how far it has eased in (0 to 1).</summary>
        public bool TryGetShown(out HandEmoteType emote, out float elapsed, out float weight)
        {
            emote = _displayedEmote;
            elapsed = _emoteElapsed;
            weight = _popProgress;
            return _rigBuilt && _popProgress > 0f && _displayedEmote != HandEmoteType.None;
        }

        private static readonly Vector3 RigOutsideLocalPosition = new Vector3(-0.30f, -0.26f, 0.36f);

        /// <summary>
        /// Raised locally on all clients when a non-None emote begins or retriggers on this player.
        /// </summary>
        public event Action<HandEmoteType> OnEmoteStarted;

        /// <summary>
        /// True while an emote is currently active.
        /// </summary>
        public bool IsEmoteActive => activeEmote != HandEmoteType.None;

        /// <summary>
        /// Remaining seconds for the active emote, or 0 if idle.
        /// </summary>
        public float EmoteTimeRemaining =>
            activeEmote != HandEmoteType.None ? Mathf.Max(0f, (float)(emoteEndsAt - NetworkTime.time)) : 0f;

        private NetworkedPlayerController _player;
        private BonkIdentityController _bonkController;
        private PlayerProceduralAnimator _animator;

        // Procedural rig references
        private GameObject _rigRoot;
        private Transform _handRoot;
        private Transform _palm;
        private Transform _thumbPivot;
        private Transform _indexPivot;
        private Transform _middlePivot;
        private Transform _ringPivot;
        private Transform _pinkyPivot;
        private GameObject _censorBar;

        // Floating world-space callout
        private TextMesh _calloutTextMesh;
        private Transform _calloutTransform;
        private MeshRenderer _calloutRenderer;
        private Camera _cachedViewerCamera;
        private NetworkedPlayerController _cachedLocalPlayer;

        // Runtime materials (cleaned up in OnDestroy)
        private Material _skinMaterial;
        private Material _censorMaterial;
        private Material _calloutMaterial;

        // Animation state
        private HandEmoteType _displayedEmote = HandEmoteType.None;
        private int _lastHandledSequence = -1;
        private float _emoteElapsed;
        private float _popProgress;
        private bool _isPoppingIn;
        private bool _rigBuilt;

        private struct HandPose
        {
            public Vector3 HandOffset;
            public Vector3 HandEuler;
            public Vector3 ThumbEuler;
            public Vector3 IndexEuler;
            public Vector3 MiddleEuler;
            public Vector3 RingEuler;
            public Vector3 PinkyEuler;
        }

        private void Awake()
        {
            _player = GetComponent<NetworkedPlayerController>();
            _bonkController = GetComponent<BonkIdentityController>();
            _animator = GetComponent<PlayerProceduralAnimator>();
        }

        private void Start()
        {
            EnsureRigBuilt();
            SyncVisualStateFromCurrentEmote(instant: true);
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            EnsureRigBuilt();
            SyncVisualStateFromCurrentEmote(instant: true);
        }

        private void OnDestroy()
        {
            DestroyMaterial(ref _skinMaterial);
            DestroyMaterial(ref _censorMaterial);
            DestroyMaterial(ref _calloutMaterial);
        }

        /// <summary>
        /// Requests the server to perform a networked hand emote (or cancel with <see cref="HandEmoteType.None"/>).
        /// </summary>
        [Command]
        public void CmdPerformEmote(HandEmoteType emote)
        {
            ServerPerformEmote(emote);
        }

        [Server]
        public void ServerPerformEmote(HandEmoteType emote)
        {
            if (!Enum.IsDefined(typeof(HandEmoteType), emote))
            {
                return;
            }

            if (emote == HandEmoteType.None)
            {
                activeEmote = HandEmoteType.None;
                emoteEndsAt = 0d;
                return;
            }

            if (_bonkController != null && _bonkController.isKnockedOut)
            {
                return;
            }

            if (emote == HandEmoteType.Dance && DayEventManager.Instance != null)
            {
                DayEventManager.Instance.ServerNoteDance(GetComponent<NetworkedPlayerController>());
            }

            if (emote == HandEmoteType.Dance || emote == HandEmoteType.ThumbsUp)
            {
                PlayerTasks.Done(GetComponent<NetworkedPlayerController>(), emote == HandEmoteType.Dance ? TaskId.Dance : TaskId.ThumbsUp);
            }

            if (emote == HandEmoteType.Point)
            {
                _pointTarget = transform.position + transform.forward * 5f + Vector3.up * 1.4f;
            }

            if (emote == HandEmoteType.Point)
            {
                PlayerTasks.Done(_player, TaskId.PointAtSomething);
            }

            activeEmote = emote;
            emoteEndsAt = NetworkTime.time + HandEmoteMetadata.GetDuration(emote);
            _emoteSequence++;
        }

        /// <summary>Sent by the owner while pointing so everyone sees the arm follow their aim.</summary>
        [Command(channel = Channels.Unreliable)]
        private void CmdAimPoint(Vector3 target)
        {
            Vector3 offset = target - transform.position;
            if (activeEmote != HandEmoteType.Point || float.IsNaN(offset.sqrMagnitude) || offset.sqrMagnitude > MaxPointDistance * MaxPointDistance * 1.2f)
            {
                return;
            }

            _pointTarget = target;
        }

        /// <summary>Points at a place for a few seconds, for characters without a mouse.</summary>
        [Server]
        public void ServerPointAt(Vector3 target)
        {
            ServerPerformEmote(HandEmoteType.Point);
            _pointTarget = target;
            emoteEndsAt = NetworkTime.time + 2.2d;
        }

        public Vector3 PointTarget => _pointTarget;

        /// <summary>Keeps the point going while the key is held.</summary>
        [Command]
        private void CmdHoldPoint()
        {
            if (activeEmote == HandEmoteType.Point)
            {
                emoteEndsAt = NetworkTime.time + 0.6d;
            }
        }

        private void UpdateLocalPointing()
        {
            // At the end of a match the cursor is free, so pointing follows it.
            bool onStage = _player != null && _player.IsSeenFromOutside && !NetworkedPlayerController.IsAnyUiModalOpen;
            bool canPoint = _player != null && (_player.CanControlCharacter || onStage);
            bool held = canPoint && Mouse.current != null && Mouse.current.middleButton.isPressed;
            if (held && !_pointKeyHeld)
            {
                CmdPerformEmote(HandEmoteType.Point);
            }

            _pointKeyHeld = held;
            if (activeEmote != HandEmoteType.Point)
            {
                return;
            }

            Transform eye = _player.HeadTransform;
            Ray ray = onStage && Mouse.current != null
                ? _player.ViewCamera.ScreenPointToRay(Mouse.current.position.ReadValue())
                : new Ray(eye.position, eye.forward);
            Vector3 target = ray.GetPoint(MaxPointDistance);
            foreach (RaycastHit hit in Physics.RaycastAll(ray, MaxPointDistance, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!hit.transform.IsChildOf(transform)
                    && (hit.point - ray.origin).sqrMagnitude < (target - ray.origin).sqrMagnitude)
                {
                    target = hit.point;
                }
            }

            _smoothedPointTarget = target;
            if (Time.unscaledTime >= _nextPointSend)
            {
                _nextPointSend = Time.unscaledTime + PointSendInterval;
                CmdAimPoint(target);
                if (held)
                {
                    CmdHoldPoint();
                }
            }
        }

        private void Update()
        {
            if (isLocalPlayer && NetworkedPlayerController.FilmCamera == null)
            {
                UpdateLocalPointing();
            }
            else if (activeEmote == HandEmoteType.Point)
            {
                _smoothedPointTarget = Vector3.Lerp(_smoothedPointTarget, _pointTarget, 1f - Mathf.Exp(-14f * Time.deltaTime));
            }

            if (!isServer)
            {
                return;
            }

            if (activeEmote != HandEmoteType.None)
            {
                bool knockedOut = _bonkController != null && _bonkController.isKnockedOut;
                if (knockedOut || NetworkTime.time >= emoteEndsAt)
                {
                    activeEmote = HandEmoteType.None;
                    emoteEndsAt = 0d;
                }
            }
        }

        private void LateUpdate()
        {
            if (!_rigBuilt)
            {
                if (activeEmote == HandEmoteType.None)
                {
                    return;
                }

                EnsureRigBuilt();
                if (!_rigBuilt)
                {
                    return;
                }
            }

            float dt = Time.deltaTime;

            if (_isPoppingIn)
            {
                _popProgress = Mathf.MoveTowards(_popProgress, 1f, dt / PopInDuration);
                _emoteElapsed += dt;
            }
            else
            {
                _popProgress = Mathf.MoveTowards(_popProgress, 0f, dt / PopOutDuration);
                if (_popProgress > 0f)
                {
                    _emoteElapsed += dt;
                }
            }

            if (_popProgress <= 0.0001f && !_isPoppingIn)
            {
                if (_rigRoot != null && _rigRoot.activeSelf)
                {
                    _rigRoot.SetActive(false);
                }

                _displayedEmote = HandEmoteType.None;
                return;
            }

            if (_rigRoot != null && !_rigRoot.activeSelf)
            {
                _rigRoot.SetActive(true);
            }

            float easedScale = _isPoppingIn
                ? EaseOutBack(_popProgress)
                : EaseInCubic(_popProgress);
            easedScale = Mathf.Max(0.001f, easedScale);

            if (_handRoot != null)
            {
                // The arm and its own hand act these out.
                bool outside = _player.IsSeenFromOutside;
                bool armShowsIt = (outside && _displayedEmote == HandEmoteType.Point) || HandEmoteMetadata.IsWholeBody(_displayedEmote);
                _rigRoot.transform.localPosition = outside ? RigOutsideLocalPosition : RigRestLocalPosition;
                if (outside && _animator != null)
                {
                    // Only your own view really sinks into the chair, so do it here for everybody watching.
                    _rigRoot.transform.position += Vector3.down * _animator.SitDrop;
                }

                _handRoot.localScale = Vector3.one * (armShowsIt ? 0.0001f : 1f);
                ApplyAnimatedPose(_displayedEmote, _emoteElapsed, dt);
            }

            UpdateCalloutVisual(easedScale, dt);
        }

        private void OnEmoteChanged(HandEmoteType oldEmote, HandEmoteType newEmote)
        {
            if (newEmote == HandEmoteType.None)
            {
                HandleEmoteTransition(HandEmoteType.None, restartTimer: false);
                return;
            }

            if (_lastHandledSequence == _emoteSequence)
            {
                return;
            }

            _lastHandledSequence = _emoteSequence;
            HandleEmoteTransition(newEmote, restartTimer: true);
        }

        private void OnEmoteSequenceChanged(int oldSeq, int newSeq)
        {
            // Allows re-triggering the same emote (e.g. spamming NYSE Buy) to replay its pop-in punch
            // without firing duplicate transitions when activeEmote also changed in the same tick.
            if (activeEmote == HandEmoteType.None || _lastHandledSequence == newSeq)
            {
                return;
            }

            _lastHandledSequence = newSeq;
            HandleEmoteTransition(activeEmote, restartTimer: true);
        }

        private void HandleEmoteTransition(HandEmoteType emote, bool restartTimer)
        {
            EnsureRigBuilt();

            if (emote == HandEmoteType.None)
            {
                _isPoppingIn = false;
                return;
            }

            bool switchingEmote = _displayedEmote != emote;
            _displayedEmote = emote;
            _isPoppingIn = true;

            if (restartTimer || switchingEmote)
            {
                _emoteElapsed = 0f;
                // Slight dip when re-triggering mid-emote gives a crisp pop-in overshoot.
                _popProgress = Mathf.Min(_popProgress, 0.2f);
            }

            if (_rigRoot != null && !_rigRoot.activeSelf)
            {
                _rigRoot.SetActive(true);
            }

            ConfigureEmoteExtras(emote);
            OnEmoteStarted?.Invoke(emote);
        }

        private void SyncVisualStateFromCurrentEmote(bool instant)
        {
            if (activeEmote == HandEmoteType.None)
            {
                _displayedEmote = HandEmoteType.None;
                _isPoppingIn = false;
                _popProgress = 0f;
                if (_rigRoot != null)
                {
                    _rigRoot.SetActive(false);
                }
                return;
            }

            _displayedEmote = activeEmote;
            _isPoppingIn = true;
            _emoteElapsed = 0f;
            _popProgress = instant ? 1f : 0f;

            if (_rigRoot != null)
            {
                _rigRoot.SetActive(true);
            }

            ConfigureEmoteExtras(activeEmote);
        }

        private void ConfigureEmoteExtras(HandEmoteType emote)
        {
            if (_censorBar != null)
            {
                _censorBar.SetActive(emote == HandEmoteType.MiddleFinger);
            }

            if (_calloutTextMesh != null)
            {
                _calloutTextMesh.text = HandEmoteMetadata.GetCalloutText(emote);
                Color accent = HandEmoteMetadata.GetAccentColor(emote);
                _calloutTextMesh.color = accent;
                if (_calloutMaterial != null)
                {
                    _calloutMaterial.color = accent;
                }
            }
        }

        private void ApplyAnimatedPose(HandEmoteType emote, float t, float dt)
        {
            HandPose pose = EvaluatePose(emote, t);
            float blend = 1f - Mathf.Exp(-PoseBlendSpeed * dt);

            _poseOffset = Vector3.Lerp(_poseOffset, pose.HandOffset, blend);
            _poseRotation = Quaternion.Slerp(_poseRotation, Quaternion.Euler(pose.HandEuler), blend);
            _handRoot.localPosition = _poseOffset;
            _handRoot.localRotation = _poseRotation;

            _thumbPivot.localRotation = Quaternion.Slerp(_thumbPivot.localRotation, Quaternion.Euler(pose.ThumbEuler), blend);
            _indexPivot.localRotation = Quaternion.Slerp(_indexPivot.localRotation, Quaternion.Euler(pose.IndexEuler), blend);
            _middlePivot.localRotation = Quaternion.Slerp(_middlePivot.localRotation, Quaternion.Euler(pose.MiddleEuler), blend);
            _ringPivot.localRotation = Quaternion.Slerp(_ringPivot.localRotation, Quaternion.Euler(pose.RingEuler), blend);
            _pinkyPivot.localRotation = Quaternion.Slerp(_pinkyPivot.localRotation, Quaternion.Euler(pose.PinkyEuler), blend);

            if (_censorBar != null && _censorBar.activeSelf)
            {
                float jitterZ = Mathf.Sin(t * 28f) * 3.5f;
                _censorBar.transform.localRotation = Quaternion.Euler(0f, 0f, jitterZ);
            }
        }

        private static HandPose EvaluatePose(HandEmoteType emote, float t)
        {
            HandPose pose = new HandPose();

            switch (emote)
            {
                case HandEmoteType.NyseBuy:
                {
                    // Palms inward toward chest, all 4 fingers open, rapid inward waving!
                    float wave = Mathf.Sin(t * 11f);
                    float fingerWave = (wave * 0.5f + 0.5f) * 34f;
                    pose.HandOffset = new Vector3(0.04f, 0.03f + wave * 0.015f, -0.04f + wave * 0.055f);
                    pose.HandEuler = new Vector3(-16f + wave * 18f, 175f, 8f);
                    pose.ThumbEuler = new Vector3(14f, -24f, -22f);
                    pose.IndexEuler = new Vector3(8f + fingerWave, 0f, -4f);
                    pose.MiddleEuler = new Vector3(8f + fingerWave * 1.05f, 0f, 0f);
                    pose.RingEuler = new Vector3(10f + fingerWave * 1.1f, 0f, 4f);
                    pose.PinkyEuler = new Vector3(12f + fingerWave * 1.15f, 0f, 8f);
                    break;
                }

                case HandEmoteType.NyseSell:
                {
                    // Palms outward away from player, all 4 fingers open, shoving away!
                    float shove = Mathf.Sin(t * 10.5f);
                    float push = Mathf.Max(0f, shove);
                    pose.HandOffset = new Vector3(0f, 0.04f + push * 0.02f, 0.03f + shove * 0.085f);
                    pose.HandEuler = new Vector3(-14f - push * 16f, -8f, -6f);
                    pose.ThumbEuler = new Vector3(6f, -18f, -34f);
                    pose.IndexEuler = new Vector3(-8f - push * 10f, 0f, -6f);
                    pose.MiddleEuler = new Vector3(-8f - push * 10f, 0f, 0f);
                    pose.RingEuler = new Vector3(-8f - push * 10f, 0f, 6f);
                    pose.PinkyEuler = new Vector3(-8f - push * 10f, 0f, 12f);
                    break;
                }

                case HandEmoteType.NyseHold:
                {
                    // Flat upright open palm held high & steady ("STOP / HOLD!").
                    float bob = Mathf.Sin(t * 3.5f) * 0.012f;
                    pose.HandOffset = new Vector3(0.02f, 0.12f + bob, 0.06f);
                    pose.HandEuler = new Vector3(-6f, -4f, 0f);
                    pose.ThumbEuler = new Vector3(4f, -15f, -30f);
                    pose.IndexEuler = new Vector3(-2f, 0f, -5f);
                    pose.MiddleEuler = new Vector3(-2f, 0f, 0f);
                    pose.RingEuler = new Vector3(-2f, 0f, 5f);
                    pose.PinkyEuler = new Vector3(-2f, 0f, 10f);
                    break;
                }

                case HandEmoteType.NyseMoon:
                {
                    // Index finger straight up, others curled into fist, energetic upward jab!
                    float pump = Mathf.Abs(Mathf.Sin(t * 8.5f));
                    pose.HandOffset = new Vector3(0.02f, 0.04f + pump * 0.095f, 0.04f);
                    pose.HandEuler = new Vector3(-8f + pump * 8f, 12f, -4f);
                    pose.ThumbEuler = new Vector3(52f, -48f, 22f);
                    pose.IndexEuler = new Vector3(-4f, 0f, 0f);
                    pose.MiddleEuler = new Vector3(112f, 0f, 0f);
                    pose.RingEuler = new Vector3(115f, 0f, 0f);
                    pose.PinkyEuler = new Vector3(118f, 0f, 0f);
                    break;
                }

                case HandEmoteType.ThumbsUp:
                {
                    // Fist sideways with thumb extended straight up!
                    float nod = Mathf.Sin(t * 6.5f);
                    pose.HandOffset = new Vector3(0.04f, 0.04f + nod * 0.022f, 0.05f);
                    pose.HandEuler = new Vector3(0f, 82f, 86f + nod * 10f);
                    pose.ThumbEuler = new Vector3(-8f, 0f, -52f);
                    pose.IndexEuler = new Vector3(115f, 0f, 0f);
                    pose.MiddleEuler = new Vector3(118f, 0f, 0f);
                    pose.RingEuler = new Vector3(120f, 0f, 0f);
                    pose.PinkyEuler = new Vector3(122f, 0f, 0f);
                    break;
                }

                case HandEmoteType.ThumbsDown:
                {
                    // Fist across the body, thumb at the floor, palm and curled fingers towards whoever is watching.
                    float jab = Mathf.Sin(t * 6.5f);
                    pose.HandOffset = new Vector3(0.15f, 0.03f - Mathf.Abs(jab) * 0.045f, 0.04f);
                    pose.HandEuler = new Vector3(0f, 0f, -97f + jab * 5f);
                    pose.ThumbEuler = new Vector3(-6f, 0f, -84f);
                    pose.IndexEuler = new Vector3(115f, 0f, 0f);
                    pose.MiddleEuler = new Vector3(118f, 0f, 0f);
                    pose.RingEuler = new Vector3(120f, 0f, 0f);
                    pose.PinkyEuler = new Vector3(122f, 0f, 0f);
                    break;
                }

                case HandEmoteType.Shhh:
                {
                    // Index finger vertical centered in front of lips (x = 0 relative to head), gentle hush!
                    float hush = Mathf.Sin(t * 4.5f) * 0.01f;
                    pose.HandOffset = new Vector3(-RigRestLocalPosition.x, 0.02f + hush, -0.08f);
                    pose.HandEuler = new Vector3(-6f, 172f, 0f);
                    pose.ThumbEuler = new Vector3(54f, -45f, 20f);
                    pose.IndexEuler = new Vector3(-4f, 0f, 0f);
                    pose.MiddleEuler = new Vector3(114f, 0f, 0f);
                    pose.RingEuler = new Vector3(116f, 0f, 0f);
                    pose.PinkyEuler = new Vector3(118f, 0f, 0f);
                    break;
                }

                case HandEmoteType.MiddleFinger:
                {
                    // Fist with middle finger extended straight up + floating black CensorBar!
                    float thrust = Mathf.Sin(t * 7.5f);
                    pose.HandOffset = new Vector3(0.03f, 0.05f + thrust * 0.025f, 0.06f + thrust * 0.02f);
                    pose.HandEuler = new Vector3(-10f + thrust * 8f, 168f, 0f);
                    pose.ThumbEuler = new Vector3(55f, -48f, 24f);
                    pose.IndexEuler = new Vector3(116f, 0f, 0f);
                    pose.MiddleEuler = new Vector3(-4f, 0f, 0f);
                    pose.RingEuler = new Vector3(116f, 0f, 0f);
                    pose.PinkyEuler = new Vector3(120f, 0f, 0f);
                    break;
                }

                case HandEmoteType.Point:
                {
                    // Index finger straight ahead at whatever the crosshair is on.
                    float settle = Mathf.Sin(t * 5f) * 0.004f;
                    pose.HandOffset = new Vector3(0.10f, 0.03f + settle, 0.02f);
                    pose.HandEuler = new Vector3(80f, 14f, 0f);
                    pose.ThumbEuler = new Vector3(48f, -40f, 18f);
                    pose.IndexEuler = new Vector3(-2f, 0f, 0f);
                    pose.MiddleEuler = new Vector3(112f, 0f, 0f);
                    pose.RingEuler = new Vector3(115f, 0f, 0f);
                    pose.PinkyEuler = new Vector3(118f, 0f, 0f);
                    break;
                }

                // What you see of your own hand for the whole-body signs.
                case HandEmoteType.Cheer:
                case HandEmoteType.Dance:
                {
                    float pump = Mathf.Abs(Mathf.Sin(t * 6.3f));
                    float sway = emote == HandEmoteType.Dance ? Mathf.Sin(t * 3.2f) : 0f;
                    pose.HandOffset = new Vector3(0.03f + sway * 0.12f, 0.05f + pump * 0.12f, 0.05f);
                    pose.HandEuler = new Vector3(-8f, 12f, -4f - sway * 24f);
                    pose.ThumbEuler = new Vector3(52f, -48f, 22f);
                    pose.IndexEuler = new Vector3(emote == HandEmoteType.Dance ? -4f : 112f, 0f, 0f);
                    pose.MiddleEuler = new Vector3(112f, 0f, 0f);
                    pose.RingEuler = new Vector3(115f, 0f, 0f);
                    pose.PinkyEuler = new Vector3(118f, 0f, 0f);
                    break;
                }

                case HandEmoteType.Clap:
                {
                    float beat = Mathf.Abs(Mathf.Sin(t * 8.5f));
                    pose.HandOffset = new Vector3(0.28f - beat * 0.16f, 0.03f, 0.04f);
                    pose.HandEuler = new Vector3(-20f, 84f, 0f);
                    pose.ThumbEuler = new Vector3(4f, -15f, -30f);
                    break;
                }

                case HandEmoteType.Cry:
                case HandEmoteType.Facepalm:
                {
                    float shake = Mathf.Sin(t * (emote == HandEmoteType.Cry ? 14f : 3.4f)) * 0.018f;
                    pose.HandOffset = new Vector3(0.22f + shake, 0.10f, -0.12f);
                    pose.HandEuler = new Vector3(8f, 176f, -24f);
                    pose.ThumbEuler = new Vector3(4f, -15f, -30f);
                    pose.IndexEuler = new Vector3(8f, 0f, -5f);
                    pose.MiddleEuler = new Vector3(8f, 0f, 0f);
                    pose.RingEuler = new Vector3(8f, 0f, 5f);
                    pose.PinkyEuler = new Vector3(8f, 0f, 10f);
                    break;
                }

                default:
                    break;
            }

            return pose;
        }

        private void UpdateCalloutVisual(float easedScale, float dt)
        {
            if (_calloutRenderer == null || _calloutTransform == null)
            {
                return;
            }

            // Keep first-person view crisp for the local player; show the world-space callout to everyone across the hall.
            if (!_player.IsSeenFromOutside || VictoryStage.IsShowing)
            {
                _calloutRenderer.enabled = false;
                return;
            }

            Camera viewerCam = ResolveViewerCamera();
            if (viewerCam == null)
            {
                _calloutRenderer.enabled = false;
                return;
            }

            Vector3 toCallout = _calloutTransform.position - viewerCam.transform.position;
            if (toCallout.sqrMagnitude > CalloutMaxVisibleDistance * CalloutMaxVisibleDistance)
            {
                _calloutRenderer.enabled = false;
                return;
            }

            _calloutRenderer.enabled = true;

            float bob = Mathf.Sin(_emoteElapsed * 5.5f) * 0.015f;
            Vector3 anchorLocal = _poseOffset;
            _calloutTransform.localPosition = anchorLocal + new Vector3(0f, 0.30f + bob, 0f);
            _calloutTransform.localScale = Vector3.one * easedScale;

            if (toCallout.sqrMagnitude > 0.0001f)
            {
                // Unity TextMesh front faces -Z, so +Z points away from the viewer camera.
                Quaternion targetRot = Quaternion.LookRotation(toCallout.normalized, Vector3.up);
                float blend = 1f - Mathf.Exp(-CalloutBillboardSpeed * dt);
                _calloutTransform.rotation = Quaternion.Slerp(_calloutTransform.rotation, targetRot, blend);
            }
        }

        private Camera ResolveViewerCamera()
        {
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            if (local != null)
            {
                if (_cachedLocalPlayer != local || _cachedViewerCamera == null)
                {
                    _cachedLocalPlayer = local;
                    _cachedViewerCamera = local.GetComponentInChildren<Camera>(true);
                }

                if (_cachedViewerCamera != null && _cachedViewerCamera.enabled)
                {
                    return _cachedViewerCamera;
                }
            }

            return Camera.main;
        }

        private void EnsureRigBuilt()
        {
            if (_rigBuilt && _rigRoot != null)
            {
                return;
            }

            if (_player == null)
            {
                _player = GetComponent<NetworkedPlayerController>();
                if (_player == null)
                {
                    return;
                }
            }

            Transform head = _player.HeadTransform;
            if (head == null)
            {
                return;
            }

            EnsureMaterials();

            Transform existing = head.Find(RigObjectName);
            if (existing != null)
            {
                Destroy(existing.gameObject);
            }

            _rigRoot = new GameObject(RigObjectName);
            _rigRoot.transform.SetParent(head, false);
            // Within arm's reach of the body on everyone else's screen.
            _rigRoot.transform.localPosition = isLocalPlayer ? RigRestLocalPosition : RigOutsideLocalPosition;
            _rigRoot.transform.localRotation = Quaternion.identity;
            _rigRoot.transform.localScale = Vector3.one;

            GameObject handRootObj = new GameObject("HandRoot");
            handRootObj.transform.SetParent(_rigRoot.transform, false);
            _handRoot = handRootObj.transform;

            // Palm: stylized hand palm + wrist bridge
            _palm = CreatePart(
                "Palm",
                PrimitiveType.Cube,
                _handRoot,
                new Vector3(0f, 0.005f, 0f),
                new Vector3(0.096f, 0.098f, 0.032f),
                _skinMaterial).transform;

            CreatePart(
                "Wrist",
                PrimitiveType.Capsule,
                _handRoot,
                new Vector3(0f, -0.056f, 0f),
                new Vector3(0.068f, 0.034f, 0.046f),
                _skinMaterial);

            // Fingers on left hand: Thumb on +X (inner side), Index -> Pinky from +X to -X
            _thumbPivot = CreateFingerPivot(
                "ThumbPivot",
                new Vector3(0.052f, -0.008f, 0.006f),
                length: 0.062f,
                thickness: 0.022f);

            _indexPivot = CreateFingerPivot(
                "IndexPivot",
                new Vector3(0.034f, 0.054f, 0f),
                length: 0.078f,
                thickness: 0.019f);

            _middlePivot = CreateFingerPivot(
                "MiddlePivot",
                new Vector3(0.011f, 0.056f, 0f),
                length: 0.086f,
                thickness: 0.020f);

            _ringPivot = CreateFingerPivot(
                "RingPivot",
                new Vector3(-0.013f, 0.053f, 0f),
                length: 0.076f,
                thickness: 0.019f);

            _pinkyPivot = CreateFingerPivot(
                "PinkyPivot",
                new Vector3(-0.036f, 0.047f, 0f),
                length: 0.062f,
                thickness: 0.017f);

            // Comedic floating cartoon black censor bar over the middle finger tip (enabled ONLY during MiddleFinger)
            _censorBar = CreatePart(
                "CensorBar",
                PrimitiveType.Cube,
                _middlePivot,
                new Vector3(0f, 0.068f, 0f),
                new Vector3(0.095f, 0.042f, 0.042f),
                _censorMaterial);
            _censorBar.SetActive(false);

            // Floating world-space TextMesh callout above the hand
            CreateCalloutTextMesh();

            _rigRoot.SetActive(false);
            _rigBuilt = true;
        }

        private Transform CreateFingerPivot(string pivotName, Vector3 localPos, float length, float thickness)
        {
            GameObject pivotObj = new GameObject(pivotName);
            pivotObj.transform.SetParent(_handRoot, false);
            pivotObj.transform.localPosition = localPos;
            pivotObj.transform.localRotation = Quaternion.identity;

            // Capsule primitive is 2 units tall at scale 1, so Y scale = length * 0.5f.
            CreatePart(
                pivotName + "_Mesh",
                PrimitiveType.Capsule,
                pivotObj.transform,
                new Vector3(0f, length * 0.5f, 0f),
                new Vector3(thickness, length * 0.5f, thickness),
                _skinMaterial);

            return pivotObj.transform;
        }

        private static GameObject CreatePart(
            string partName,
            PrimitiveType primitiveType,
            Transform parent,
            Vector3 localPos,
            Vector3 localScale,
            Material material)
        {
            GameObject part = GameObject.CreatePrimitive(primitiveType);
            part.name = partName;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPos;
            part.transform.localRotation = Quaternion.identity;
            part.transform.localScale = localScale;

            // Visual-only rig: never attach colliders to procedural emote geometry.
            Collider col = part.GetComponent<Collider>();
            if (col != null)
            {
                Destroy(col);
            }

            if (part.TryGetComponent(out Renderer renderer) && material != null)
            {
                renderer.sharedMaterial = material;
            }

            return part;
        }

        private void CreateCalloutTextMesh()
        {
            GameObject calloutObj = new GameObject("EmoteCallout");
            calloutObj.transform.SetParent(_rigRoot.transform, false);
            calloutObj.transform.localPosition = new Vector3(0f, 0.30f, 0f);
            calloutObj.transform.localRotation = Quaternion.identity;
            calloutObj.transform.localScale = Vector3.one;

            _calloutTextMesh = calloutObj.AddComponent<TextMesh>();
            _calloutTextMesh.text = string.Empty;
            _calloutTextMesh.anchor = TextAnchor.MiddleCenter;
            _calloutTextMesh.alignment = TextAlignment.Center;
            _calloutTextMesh.characterSize = 0.042f;
            _calloutTextMesh.fontSize = 44;
            _calloutTextMesh.fontStyle = FontStyle.Bold;
            _calloutTextMesh.color = Color.white;

            _calloutTransform = calloutObj.transform;
            _calloutRenderer = calloutObj.GetComponent<MeshRenderer>();

            Shader depthTestedShader = Shader.Find("RivalFirms/WorldTextDepthTested");
            if (_calloutRenderer != null && depthTestedShader != null)
            {
                _calloutMaterial = new Material(depthTestedShader);
                if (_calloutTextMesh.font != null && _calloutTextMesh.font.material != null)
                {
                    _calloutMaterial.mainTexture = _calloutTextMesh.font.material.mainTexture;
                }
                _calloutMaterial.color = Color.white;
                _calloutRenderer.sharedMaterial = _calloutMaterial;
            }

            if (_calloutRenderer != null)
            {
                _calloutRenderer.enabled = false;
            }
        }

        private void EnsureMaterials()
        {
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (litShader == null)
            {
                return;
            }

            if (_skinMaterial == null)
            {
                _skinMaterial = CreateLitMaterial(litShader, new Color(0.89f, 0.75f, 0.56f, 1f), 0.15f);
            }

            if (_censorMaterial == null)
            {
                _censorMaterial = CreateLitMaterial(litShader, new Color(0.02f, 0.02f, 0.02f, 1f), 0.05f);
            }
        }

        private static Material CreateLitMaterial(Shader shader, Color color, float smoothness)
        {
            Material mat = new Material(shader);
            if (mat.HasProperty(BaseColorPropertyId))
            {
                mat.SetColor(BaseColorPropertyId, color);
            }
            if (mat.HasProperty(LegacyColorPropertyId))
            {
                mat.SetColor(LegacyColorPropertyId, color);
            }
            if (mat.HasProperty(SmoothnessPropertyId))
            {
                mat.SetFloat(SmoothnessPropertyId, smoothness);
            }
            return mat;
        }

        private static void DestroyMaterial(ref Material mat)
        {
            if (mat != null)
            {
                Destroy(mat);
                mat = null;
            }
        }

        private static float EaseOutBack(float x)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float xm1 = x - 1f;
            return 1f + c3 * xm1 * xm1 * xm1 + c1 * xm1 * xm1;
        }

        private static float EaseInCubic(float x)
        {
            return x * x * x;
        }
    }
}
