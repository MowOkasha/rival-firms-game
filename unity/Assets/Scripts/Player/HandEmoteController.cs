using System;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Networked 3D stylized articulated hand rig and emote controller for NYSE open-outcry hand signs
    /// and comedic office gestures. Visible in both first-person and third-person, attached to the left side
    /// of <see cref="NetworkedPlayerController.HeadTransform"/> so it never collides with right-hand held items.
    /// </summary>
    [RequireComponent(typeof(NetworkedPlayerController))]
    public class HandEmoteController : NetworkBehaviour
    {
        public const string RigObjectName = "EmoteHandRig";

        private static readonly Vector3 RigRestLocalPosition = new Vector3(-0.34f, -0.22f, 0.56f);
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

        // Procedural rig references
        private GameObject _rigRoot;
        private Transform _handRoot;
        private Transform _forearmCuff;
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
        private Material _cuffMaterial;
        private Material _sleeveMaterial;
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
            DestroyMaterial(ref _cuffMaterial);
            DestroyMaterial(ref _sleeveMaterial);
            DestroyMaterial(ref _censorMaterial);
            DestroyMaterial(ref _calloutMaterial);
        }

        /// <summary>
        /// Requests the server to perform a networked hand emote (or cancel with <see cref="HandEmoteType.None"/>).
        /// </summary>
        [Command]
        public void CmdPerformEmote(HandEmoteType emote)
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

            activeEmote = emote;
            emoteEndsAt = NetworkTime.time + HandEmoteMetadata.GetDuration(emote);
            _emoteSequence++;
        }

        private void Update()
        {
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
                _handRoot.localScale = Vector3.one * easedScale;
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

            _handRoot.localPosition = Vector3.Lerp(_handRoot.localPosition, pose.HandOffset, blend);
            _handRoot.localRotation = Quaternion.Slerp(_handRoot.localRotation, Quaternion.Euler(pose.HandEuler), blend);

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
                    // Fist rotated 180 degrees with thumb pointing straight down!
                    float jab = Mathf.Sin(t * 6.5f);
                    pose.HandOffset = new Vector3(0.04f, 0.02f - Mathf.Abs(jab) * 0.03f, 0.05f);
                    pose.HandEuler = new Vector3(0f, 82f, -94f + jab * 10f);
                    pose.ThumbEuler = new Vector3(-8f, 0f, -52f);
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
            if (isLocalPlayer)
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
            Vector3 anchorLocal = _handRoot != null ? _handRoot.localPosition : Vector3.zero;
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
            _rigRoot.transform.localPosition = RigRestLocalPosition;
            _rigRoot.transform.localRotation = Quaternion.identity;
            _rigRoot.transform.localScale = Vector3.one;

            GameObject handRootObj = new GameObject("HandRoot");
            handRootObj.transform.SetParent(_rigRoot.transform, false);
            _handRoot = handRootObj.transform;

            // ForearmCuff: crisp white shirt cuff + dark suit sleeve base
            GameObject cuffPivot = new GameObject("ForearmCuff");
            cuffPivot.transform.SetParent(_handRoot, false);
            cuffPivot.transform.localPosition = new Vector3(0f, -0.095f, 0f);
            _forearmCuff = cuffPivot.transform;

            CreatePart(
                "CuffWhite",
                PrimitiveType.Cube,
                _forearmCuff,
                new Vector3(0f, 0.015f, 0f),
                new Vector3(0.082f, 0.055f, 0.044f),
                _cuffMaterial);

            CreatePart(
                "SleeveDark",
                PrimitiveType.Cube,
                _forearmCuff,
                new Vector3(0f, -0.048f, 0f),
                new Vector3(0.092f, 0.082f, 0.052f),
                _sleeveMaterial);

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
                new Vector3(0f, -0.052f, 0f),
                new Vector3(0.062f, 0.028f, 0.030f),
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
                _skinMaterial = CreateLitMaterial(litShader, new Color(0.93f, 0.76f, 0.63f, 1f), 0.25f);
            }

            if (_cuffMaterial == null)
            {
                _cuffMaterial = CreateLitMaterial(litShader, new Color(0.95f, 0.96f, 0.98f, 1f), 0.15f);
            }

            if (_sleeveMaterial == null)
            {
                _sleeveMaterial = CreateLitMaterial(litShader, new Color(0.14f, 0.16f, 0.21f, 1f), 0.18f);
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
