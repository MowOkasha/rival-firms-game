using System;
using System.Collections;
using System.Collections.Generic;
using Mirror;
using RivalFirms.Voice;
#if !DISABLESTEAMWORKS
using Steamworks;
#endif
using Unity.Services.Vivox;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RivalFirms
{
    /// <summary>
    /// First-person networked player controller for Rival Firms.
    /// Uses Mirror NetworkTransformReliable, Unity Input System actions configured in code,
    /// server-validated proximity interaction, and firm-colored torso/badge visuals.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(NetworkTransformReliable))]
    public class NetworkedPlayerController : NetworkBehaviour
    {
        private static readonly int BaseColorPropertyId = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColorPropertyId = Shader.PropertyToID("_Color");

        private static readonly Color FirmAColor = new Color(0.1686f, 0.4235f, 0.6902f, 1f); // #2B6CB0
        private static readonly Color FirmBColor = new Color(0.7725f, 0.1882f, 0.1882f, 1f); // #C53030
        private static readonly Color UnassignedColor = new Color(0.5f, 0.5f, 0.5f, 1f);

        public static NetworkedPlayerController LocalPlayer { get; private set; }

        /// <summary>
        /// Set by modal UI overlays (such as ITHackerUI or BoardroomShopUI) to pause FPS look/movement.
        /// </summary>
        public static bool IsAnyUiModalOpen { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            LocalPlayer = null;
            IsAnyUiModalOpen = false;
            FilmCamera = null;
        }

        [Header("Networked Identity")]
        [SyncVar(hook = nameof(OnFirmChanged))]
        public FirmId firmId = FirmId.None;

        [SyncVar]
        public FirmRole role = FirmRole.Analyst;

        [SyncVar]
        public string displayName = "Employee";

        /// <summary>Personal pay earned this match: daily salary plus Employee of the Day bonuses.</summary>
        [SyncVar]
        public int careerEarnings = MarketManager.StartingPay;

        /// <summary>How the match ended for this player. Set only once it is over, when nothing is secret any more.</summary>
        [SyncVar]
        public MatchResult matchResult;

        /// <summary>A Double Agent nobody caught. Set only on the results stage.</summary>
        [SyncVar]
        public bool uncaughtMole;

        /// <summary>The firm this person left for the one they're at now, or None. Everybody heard about it.</summary>
        [SyncVar]
        public FirmId hiredFrom = FirmId.None;

        /// <summary>True for everyone else's body, and for your own while you watch it on the results stage.</summary>
        public bool IsSeenFromOutside => !isLocalPlayer || VictoryStage.IsShowing || FilmCamera != null;

        /// <summary>Set while the intro is being filmed, so everything faces that camera instead of the player's.</summary>
        public static Camera FilmCamera { get; set; }

        /// <summary>Lost connection during a match. The character is hidden and waits for its player.</summary>
        [SyncVar(hook = nameof(OnAwayChanged))]
        public bool isAway;

        /// <summary>Played by the computer. Shown in the waiting room, so everyone knows who is real.</summary>
        [SyncVar]
        public bool isBot;

        /// <summary>Host only: what moves this character when no person does.</summary>
        public BotBody Bot { get; set; }

        private readonly List<GameObject> _hiddenWhileAway = new List<GameObject>();

        [SyncVar(hook = nameof(OnVivoxIdChanged))]
        public string vivoxPlayerId = string.Empty;

        [SyncVar(hook = nameof(OnSeatedChanged))]
        public bool isSeatedAtDesk;

        /// <summary>
        /// Fired on the owning client when the server responds to a trade, email flag, or takeover request.
        /// </summary>
        public event Action<bool, string> OnTradeFeedback;

        [Header("References")]
        [SerializeField] private Transform headTransform;
        [SerializeField] private Camera playerCamera;
        [SerializeField] private AudioListener audioListener;
        [SerializeField] private Renderer[] firmVisualRenderers;
        [SerializeField] private GameObject firmAVisualRoot;
        [SerializeField] private GameObject firmBVisualRoot;

        [Header("Movement")]
        [SerializeField] private float walkSpeed = 4.5f;
        [SerializeField] private float sprintSpeed = 7.0f;
        [SerializeField] private float crouchSpeed = 2.4f;
        [SerializeField] private float gravity = -18f;
        [SerializeField] private float standingHeight = 1.8f;
        [SerializeField] private float crouchHeight = 1.15f;
        [SerializeField] private float standingHeadY = 1.6f;
        [SerializeField] private float crouchHeadY = 0.95f;
        [SerializeField] private float crouchLerpSpeed = 12f;
        [SerializeField] private float externalVelocityDrag = 6.5f;

        /// <summary>
        /// Runtime movement speed multiplier used by Boss Slap Productivity Boost and Premium Espresso buffs.
        /// </summary>
        public float speedMultiplier = 1f;

        [Header("Camera Trauma Shake")]
        [SerializeField] private float traumaDecay = 1.35f;
        [SerializeField] private float maxShakeAngle = 8.5f;
        [SerializeField] private float maxShakeOffset = 0.08f;

        [Header("Look")]
        [SerializeField] private float mouseSensitivity = 0.14f;
        [SerializeField] private float minPitch = -80f;
        [SerializeField] private float maxPitch = 80f;

        [Header("Seated Computer Mode")]
        [SerializeField] private float seatedHeadY = 1.18f;
        [SerializeField] private float seatedFov = 52f;
        [SerializeField] private float standingFov = 70f;
        [SerializeField] private float seatedMaxYaw = 75f;
        [SerializeField] private float seatedMaxPitch = 38f;
        [SerializeField] private float remoteSeatedVisualDropY = -0.35f;

        [Header("Interaction")]
        [SerializeField] private float interactRange = 3.5f;
        [SerializeField] private float serverMaxInteractDistance = 3.5f;
        [SerializeField] private LayerMask interactLayerMask = ~0;

        private CharacterController _characterController;
        private PlayerInventory _inventory;
        private BonkIdentityController _bonkController;
        private MaterialPropertyBlock _propertyBlock;

        private InputAction _moveAction;
        private InputAction _lookAction;
        private InputAction _sprintAction;
        private InputAction _crouchAction;
        private InputAction _interactAction;
        private InputAction _escapeAction;

        private float _pitch;
        private float _verticalVelocity;
        private Vector3 _externalVelocity;
        private float _cameraTrauma;
        private float _shakeTime;
        private Vector3 _cameraRestLocalPos;
        private Vector3 _cameraRestLocalEuler;
        private bool _cameraRestCached;
        private FirmId _disguiseFirmOverride = FirmId.None;
        private bool _cursorLocked;
        private bool _inputsInitialized;
        private Coroutine _vivoxIdSyncCoroutine;

        // Seated computer mode state (local player)
        private Vector3 _preSeatPosition;
        private Quaternion _preSeatRotation;
        private Vector3 _seatTargetPosition;
        private Quaternion _seatTargetRotation;
        private Vector3 _seatMonitorWorldPos;
        private MonitorScreen _seatScreen;
        private float _leanIn;
        private bool _leanApplied;
        private Vector3 _leanRestLocalPos;
        private Quaternion _leanRestLocalRot;
        private float _leanRestNearClip;
        private Action _onStandUpCallback;
        private float _seatedLookYawOffset;
        private float _seatedLookPitchOffset;
        private bool _isReturningFromSeat;
        private float _standUpElapsed;
        private int _seatExitFrame = -1;

        // Cached rest local positions for remote seated visual drop
        private Vector3 _firmAVisualRestLocalPos;
        private Vector3 _firmBVisualRestLocalPos;
        private bool _visualRestCached;

        /// <summary>
        /// True while the local player is physically seated at a desk or server terminal.
        /// </summary>
        public bool IsSeatedLocally { get; private set; }

        /// <summary>
        /// True while seated and holding Right-Click to peek around the office.
        /// </summary>
        public bool IsLookingAroundWhileSeated { get; private set; }

        /// <summary>
        /// Head/camera pivot transform used for Vivox 3D voice positioning and occlusion raycasts.
        /// </summary>
        public Transform HeadTransform => headTransform != null ? headTransform : transform;

        /// <summary>
        /// Currently targeted interactable on the local client, if any.
        /// </summary>
        public IInteractable HoveredInteractable { get; private set; }

        /// <summary>
        /// Context prompt for the currently targeted interactable on the local client.
        /// </summary>
        public string HoveredPrompt { get; private set; } = string.Empty;

        public bool IsCursorLocked => _cursorLocked;

        public Camera ViewCamera => FilmCamera != null ? FilmCamera : isLocalPlayer && VictoryStage.IsShowing ? VictoryStage.Instance.lens : playerCamera;

        /// <summary>
        /// Effective firm identity shown to doors/scanners/UI: disguised firm when active, otherwise real firmId.
        /// </summary>
        public FirmId EffectiveFirm
        {
            get
            {
                if (_inventory == null)
                {
                    _inventory = GetComponent<PlayerInventory>();
                }

                return _inventory != null && _inventory.disguisedAsFirm != FirmId.None
                    ? _inventory.disguisedAsFirm
                    : firmId;
            }
        }

        /// <summary>
        /// Effective display name shown to UI/boards: stolen identity name when active, otherwise real displayName.
        /// </summary>
        public string EffectiveDisplayName
        {
            get
            {
                if (_inventory == null)
                {
                    _inventory = GetComponent<PlayerInventory>();
                }

                return _inventory != null && !string.IsNullOrEmpty(_inventory.disguisedDisplayName)
                    ? _inventory.disguisedDisplayName
                    : displayName;
            }
        }

        /// <summary>
        /// True when the local player has FPS control (cursor locked, not seated, not knocked out, and no modal UI open).
        /// </summary>
        public bool CanControlCharacter =>
            _cursorLocked &&
            !IsSeatedLocally &&
            !_isReturningFromSeat &&
            !IsAnyUiModalOpen &&
            !RoleIntro.IsShowing &&
            (_bonkController == null || !_bonkController.isKnockedOut) &&
            (MatchHud.Instance == null || !MatchHud.Instance.IsBoardroomPanelOpen) &&
            (DeskTerminalUI.Instance == null || !DeskTerminalUI.Instance.IsOpen) &&
            (PoachOfferUI.Instance == null || !PoachOfferUI.Instance.IsOpen) &&
            (BurnerPhoneUI.Instance == null || !BurnerPhoneUI.Instance.IsOpen);

        /// <summary>
        /// Transitions the local player into Seated Computer Mode at a desk or server terminal.
        /// </summary>
        public void EnterSeatedComputerMode(
            Vector3 seatPos,
            Quaternion seatRot,
            Vector3 monitorWorldPos,
            MonitorScreen monitorScreen,
            Action onStandUpCallback)
        {
            if (!isLocalPlayer)
            {
                return;
            }

            if (!IsSeatedLocally && !_isReturningFromSeat)
            {
                _preSeatPosition = transform.position;
                _preSeatRotation = transform.rotation;
            }

            _seatTargetPosition = seatPos;
            _seatTargetRotation = seatRot;
            _seatMonitorWorldPos = monitorWorldPos;
            _seatScreen = monitorScreen;
            _onStandUpCallback = onStandUpCallback;
            _seatedLookYawOffset = 0f;
            _seatedLookPitchOffset = 0f;
            _isReturningFromSeat = false;
            _standUpElapsed = 0f;
            IsSeatedLocally = true;

            _verticalVelocity = 0f;
            _externalVelocity = Vector3.zero;
            HoveredInteractable = null;
            HoveredPrompt = string.Empty;

            if (_characterController != null)
            {
                _characterController.enabled = false;
            }

            SetCursorLocked(false);

            if (NetworkClient.active)
            {
                CmdSetSeatedAtDesk(true);
            }
        }

        /// <summary>
        /// Smoothly stands the local player back up from Seated Computer Mode, restores FOV/head height,
        /// invokes any stand-up UI close callback, and re-locks the cursor.
        /// </summary>
        public void ExitSeatedComputerMode()
        {
            if (!isLocalPlayer || !IsSeatedLocally)
            {
                return;
            }

            IsSeatedLocally = false;
            IsLookingAroundWhileSeated = false;
            _seatExitFrame = Time.frameCount;
            _isReturningFromSeat = true;
            _standUpElapsed = 0f;
            _seatedLookYawOffset = 0f;
            _seatedLookPitchOffset = 0f;

            Action callback = _onStandUpCallback;
            _onStandUpCallback = null;

            if (NetworkClient.active)
            {
                CmdSetSeatedAtDesk(false);
            }

            SetCursorLocked(true);
            callback?.Invoke();
        }

        [Server]
        public void ServerSetAway(bool away)
        {
            if (away)
            {
                isSeatedAtDesk = false;
                vivoxPlayerId = string.Empty;
                if (TryGetComponent(out HackSessionController hack))
                {
                    hack.ServerEndSession();
                }

                if (TryGetComponent(out HandEmoteController hands))
                {
                    hands.activeEmote = HandEmoteType.None;
                }
            }

            isAway = away;
        }

        /// <summary>Sends a returning player the private things only they are allowed to know.</summary>
        [Server]
        public void ServerWelcomeBack()
        {
            if (TryGetComponent(out PlayerInventory inventory))
            {
                inventory.ServerResendPocket();
            }

            if (SecretRoleManager.Instance != null)
            {
                SecretRoleManager.Instance.ServerResendRole(this);
            }

            if (DemotionPoachingManager.Instance != null)
            {
                DemotionPoachingManager.Instance.ServerResendOffer(this);
            }

            MatchLoopManager match = MatchLoopManager.Instance;
            if (match != null && match.currentPhase == MatchPhase.Boardroom)
            {
                match.ServerPlaceAtMeeting(this, (int)netId);
            }

            if (MeetingManager.Instance != null)
            {
                MeetingManager.Instance.ServerResend(this);
            }

            string job = role switch
            {
                FirmRole.Boss => "Boss",
                FirmRole.ITHacker => "IT",
                FirmRole.Intern => "an Intern",
                _ => "an Analyst"
            };
            TargetTradeFeedback(connectionToClient, true, $"Welcome back! You're {job} at {FirmNames.Get(firmId)}.");
        }

        private void OnAwayChanged(bool oldValue, bool newValue)
        {
            ApplyAway();
        }

        private void ApplyAway()
        {
            if (isAway && _hiddenWhileAway.Count == 0)
            {
                foreach (Transform child in transform)
                {
                    if (child.gameObject.activeSelf)
                    {
                        _hiddenWhileAway.Add(child.gameObject);
                        child.gameObject.SetActive(false);
                    }
                }
            }
            else if (!isAway)
            {
                foreach (GameObject part in _hiddenWhileAway)
                {
                    if (part != null)
                    {
                        part.SetActive(true);
                    }
                }

                _hiddenWhileAway.Clear();
            }

            if (_characterController != null)
            {
                _characterController.enabled = !isAway;
            }
        }

        [Command]
        public void CmdSetSeatedAtDesk(bool seated)
        {
            isSeatedAtDesk = seated;
        }

        /// <summary>
        /// Applies an external knockback velocity impulse (e.g. from Boss Slap) blended smoothly into movement.
        /// </summary>
        public void ApplyExternalImpulse(Vector3 velocityImpulse)
        {
            _externalVelocity += new Vector3(velocityImpulse.x, 0f, velocityImpulse.z);
            if (velocityImpulse.y > 0f)
            {
                _verticalVelocity = Mathf.Max(_verticalVelocity, velocityImpulse.y);
            }
            else if (velocityImpulse.y < 0f)
            {
                _verticalVelocity += velocityImpulse.y;
            }
        }

        /// <summary>
        /// Adds quadratic-falloff trauma to the local FPS camera (decays in unscaled time).
        /// </summary>
        public void AddCameraTrauma(float amount)
        {
            _cameraTrauma = Mathf.Clamp01(_cameraTrauma + Mathf.Max(0f, amount));
        }

        /// <summary>
        /// Overrides the visible torso/badge firm color while a Temp Disguise Badge is active.
        /// Pass FirmId.None to restore the player's actual firm color.
        /// </summary>
        public void SetDisguiseOverride(FirmId disguisedFirm)
        {
            _disguiseFirmOverride = disguisedFirm;
            ApplyEffectiveFirmVisualColor();
        }

        /// <summary>
        /// Re-applies the player's effective firm torso/badge color (unless overridden by a stolen-suit undershirt).
        /// </summary>
        public void RefreshFirmVisualColor()
        {
            ApplyEffectiveFirmVisualColor();
        }

        private void Awake()
        {
            _characterController = GetComponent<CharacterController>();
            _inventory = GetComponent<PlayerInventory>();
            _bonkController = GetComponent<BonkIdentityController>();
            _propertyBlock = new MaterialPropertyBlock();

            ResolveOptionalReferences();
            CacheVisualRestPositions();
        }

        private void Start()
        {
            ApplyEffectiveFirmVisualColor();

            if (!isLocalPlayer)
            {
                SetLocalRigActive(false);
            }
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            ApplyEffectiveFirmVisualColor();
            ApplyAway();

            if (!isLocalPlayer)
            {
                SetLocalRigActive(false);
                ApplyRemoteSeatedVisual(isSeatedAtDesk);

                if (!string.IsNullOrEmpty(vivoxPlayerId))
                {
                    VoiceOcclusionController occlusion = FindAnyObjectByType<VoiceOcclusionController>();
                    if (occlusion != null)
                    {
                        occlusion.RegisterRemotePlayer(vivoxPlayerId, HeadTransform);
                    }
                }
            }
        }

        public override void OnStartLocalPlayer()
        {
            base.OnStartLocalPlayer();
            LocalPlayer = this;

            SetLocalRigActive(true);
            InitializeInputActions();
            SetCursorLocked(true);
            ApplyEffectiveFirmVisualColor();

            if (VivoxProximityVoiceManager.Instance != null)
            {
                VivoxProximityVoiceManager.Instance.SetLocalPlayerTransform(HeadTransform);
            }

            TrySyncLocalVivoxPlayerId();
            if (string.IsNullOrEmpty(vivoxPlayerId))
            {
                _vivoxIdSyncCoroutine = StartCoroutine(SyncVivoxIdWhenReadyRoutine());
            }

            string preferredName = ResolvePreferredDisplayName();
            if (!string.IsNullOrEmpty(preferredName))
            {
                CmdSetDisplayName(preferredName);
            }
        }

        public override void OnStopLocalPlayer()
        {
            base.OnStopLocalPlayer();
            if (LocalPlayer == this)
            {
                LocalPlayer = null;
            }

            if (IsSeatedLocally || _isReturningFromSeat)
            {
                IsSeatedLocally = false;
                _isReturningFromSeat = false;
                _onStandUpCallback = null;
                if (_characterController != null)
                {
                    _characterController.enabled = true;
                }
            }

            if (_vivoxIdSyncCoroutine != null)
            {
                StopCoroutine(_vivoxIdSyncCoroutine);
                _vivoxIdSyncCoroutine = null;
            }

            if (VivoxProximityVoiceManager.Instance != null)
            {
                VivoxProximityVoiceManager.Instance.ClearLocalPlayerTransform(HeadTransform);
            }

            DisposeInputActions();
            SetLocalRigActive(false);
            SetCursorLocked(false);
        }

        private void OnDestroy()
        {
            if (LocalPlayer == this)
            {
                LocalPlayer = null;
            }

            if (IsSeatedLocally || _isReturningFromSeat)
            {
                IsSeatedLocally = false;
                _isReturningFromSeat = false;
                _onStandUpCallback = null;
                if (_characterController != null)
                {
                    _characterController.enabled = true;
                }
            }

            if (_vivoxIdSyncCoroutine != null)
            {
                StopCoroutine(_vivoxIdSyncCoroutine);
                _vivoxIdSyncCoroutine = null;
            }

            if (isLocalPlayer && VivoxProximityVoiceManager.Instance != null)
            {
                VivoxProximityVoiceManager.Instance.ClearLocalPlayerTransform(HeadTransform);
            }

            if (!isLocalPlayer && !string.IsNullOrEmpty(vivoxPlayerId))
            {
                VoiceOcclusionController occlusion = FindAnyObjectByType<VoiceOcclusionController>();
                if (occlusion != null)
                {
                    occlusion.UnregisterRemotePlayer(vivoxPlayerId);
                }
            }

            DisposeInputActions();
        }

        private void Update()
        {
            if (!isLocalPlayer)
            {
                return;
            }

            RestoreCameraFromLean();
            HandleCursorToggle();

            if (IsSeatedLocally)
            {
                UpdateSeatedComputerMode();
            }
            else if (_isReturningFromSeat)
            {
                UpdateStandUpTransition();
            }
            else if (CanControlCharacter)
            {
                HandleLook();
                HandleMovement();
                UpdateHoveredInteractable();
                HandleInteractInput();
                RestoreStandingCameraFov();
            }
            else
            {
                ApplyGravityOnly();
                HoveredInteractable = null;
                HoveredPrompt = string.Empty;
                RestoreStandingCameraFov();
            }

            UpdateCameraTraumaShake();
        }

        /// <summary>
        /// While seated, eases the camera from the player's head to right in front of the monitor glass.
        /// Holding Right-Click to look around eases it back out.
        /// </summary>
        private void LateUpdate()
        {
            if (!isLocalPlayer || playerCamera == null)
            {
                return;
            }

            bool leaning = IsSeatedLocally && !IsLookingAroundWhileSeated && _seatScreen != null && _seatScreen.mainScreen != null;
            _leanIn = Mathf.MoveTowards(_leanIn, leaning ? 1f : 0f, Time.deltaTime * 3.2f);
            if (_leanIn <= 0f || _seatScreen == null || _seatScreen.mainScreen == null)
            {
                return;
            }

            Transform cam = playerCamera.transform;
            _leanRestLocalPos = cam.localPosition;
            _leanRestLocalRot = cam.localRotation;
            _leanApplied = true;

            _seatScreen.GetViewPose(playerCamera.fieldOfView, playerCamera.aspect, out Vector3 position, out Quaternion rotation);
            float eased = Mathf.SmoothStep(0f, 1f, _leanIn);

            // Clip desk clutter, monitor arms and floating labels that sit between the player and the glass.
            float distance = Vector3.Distance(position, _seatScreen.mainScreen.transform.position);
            _leanRestNearClip = playerCamera.nearClipPlane;
            playerCamera.nearClipPlane = Mathf.Lerp(_leanRestNearClip, distance * 0.88f, eased * eased);
            cam.SetPositionAndRotation(
                Vector3.Lerp(cam.position, position, eased),
                Quaternion.Slerp(cam.rotation, rotation, eased));
        }

        private void RestoreCameraFromLean()
        {
            if (!_leanApplied || playerCamera == null)
            {
                return;
            }

            _leanApplied = false;
            playerCamera.nearClipPlane = _leanRestNearClip;
            playerCamera.transform.localPosition = _leanRestLocalPos;
            playerCamera.transform.localRotation = _leanRestLocalRot;
        }

        private void ResolveOptionalReferences()
        {
            if (playerCamera == null)
            {
                playerCamera = GetComponentInChildren<Camera>(true);
            }

            if (playerCamera != null && !_cameraRestCached)
            {
                _cameraRestLocalPos = playerCamera.transform.localPosition;
                _cameraRestLocalEuler = playerCamera.transform.localEulerAngles;
                _cameraRestCached = true;
            }

            if (audioListener == null)
            {
                audioListener = GetComponentInChildren<AudioListener>(true);
            }

            if (headTransform == null)
            {
                Transform foundHead = transform.Find("Head") ?? transform.Find("CameraPivot");
                if (foundHead != null)
                {
                    headTransform = foundHead;
                }
                else if (playerCamera != null)
                {
                    headTransform = playerCamera.transform;
                }
            }

            if (firmVisualRenderers == null || firmVisualRenderers.Length == 0)
            {
                Transform torso = transform.Find("Torso") ?? transform.Find("Badge") ?? transform.Find("Body");
                if (torso != null && torso.TryGetComponent(out Renderer torsoRenderer))
                {
                    firmVisualRenderers = new[] { torsoRenderer };
                }
                else
                {
                    Renderer fallback = GetComponentInChildren<Renderer>(true);
                    if (fallback != null)
                    {
                        firmVisualRenderers = new[] { fallback };
                    }
                }
            }
        }

        private void SetLocalRigActive(bool active)
        {
            if (playerCamera != null)
            {
                playerCamera.enabled = active;
            }

            if (audioListener != null)
            {
                audioListener.enabled = active;
            }

            // Hide own head/visor meshes in first-person so they never clip into the camera,
            // while keeping the player's held item visual under HandAnchor visible.
            Transform head = HeadTransform;
            if (head != null && head != transform)
            {
                foreach (Renderer r in head.GetComponentsInChildren<Renderer>(true))
                {
                    if (IsHandVisualTransform(r.transform))
                    {
                        continue;
                    }

                    r.enabled = !active;
                }
            }

            // Hide local player's full-body 3D character mesh from own first-person camera (still casts shadows)
            SetCharacterRootLocalVisibility(firmAVisualRoot, active);
            SetCharacterRootLocalVisibility(firmBVisualRoot, active);

            // Other players spawning must not switch this client back to the lobby view.
            if (!active && LocalPlayer != null && LocalPlayer != this)
            {
                return;
            }

            // Toggle scene LobbyCamera + its AudioListener so there is always exactly one AudioListener.
            GameObject lobbyCamObj = GameObject.Find("LobbyCamera");
            if (lobbyCamObj != null)
            {
                if (lobbyCamObj.TryGetComponent(out Camera lobbyCam))
                {
                    lobbyCam.enabled = !active;
                }
                if (lobbyCamObj.TryGetComponent(out AudioListener lobbyListener))
                {
                    lobbyListener.enabled = !active;
                }
            }
        }

        private static void SetCharacterRootLocalVisibility(GameObject charRoot, bool isLocalFirstPerson)
        {
            if (charRoot == null) return;
            foreach (Renderer r in charRoot.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = isLocalFirstPerson
                    ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly
                    : UnityEngine.Rendering.ShadowCastingMode.On;
            }
        }

        private void InitializeInputActions()
        {
            if (_inputsInitialized)
            {
                return;
            }

            _moveAction = new InputAction("Move", InputActionType.Value);
            _moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            _moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow")
                .With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow")
                .With("Right", "<Keyboard>/rightArrow");

            _lookAction = new InputAction("Look", InputActionType.Value, "<Mouse>/delta");

            _sprintAction = new InputAction("Sprint", InputActionType.Button, "<Keyboard>/leftShift");

            _crouchAction = new InputAction("Crouch", InputActionType.Button);
            _crouchAction.AddBinding("<Keyboard>/leftCtrl");
            _crouchAction.AddBinding("<Keyboard>/c");

            _interactAction = new InputAction("Interact", InputActionType.Button, "<Keyboard>/e");
            _escapeAction = new InputAction("Escape", InputActionType.Button, "<Keyboard>/escape");

            _moveAction.Enable();
            _lookAction.Enable();
            _sprintAction.Enable();
            _crouchAction.Enable();
            _interactAction.Enable();
            _escapeAction.Enable();

            _inputsInitialized = true;
        }

        private void DisposeInputActions()
        {
            if (!_inputsInitialized)
            {
                return;
            }

            _moveAction?.Disable();
            _lookAction?.Disable();
            _sprintAction?.Disable();
            _crouchAction?.Disable();
            _interactAction?.Disable();
            _escapeAction?.Disable();

            _moveAction?.Dispose();
            _lookAction?.Dispose();
            _sprintAction?.Dispose();
            _crouchAction?.Dispose();
            _interactAction?.Dispose();
            _escapeAction?.Dispose();

            _moveAction = null;
            _lookAction = null;
            _sprintAction = null;
            _crouchAction = null;
            _interactAction = null;
            _escapeAction = null;

            _inputsInitialized = false;
        }

        public void SetCursorLocked(bool locked)
        {
            _cursorLocked = locked;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private void HandleCursorToggle()
        {
            if (_escapeAction == null || !_escapeAction.WasPressedThisFrame() || TalkBox.IsTyping)
            {
                return;
            }

            if (Time.frameCount == _seatExitFrame)
            {
                return;
            }

            if (IsSeatedLocally)
            {
                ExitSeatedComputerMode();
                return;
            }

            SetCursorLocked(!_cursorLocked);
        }

        private void UpdateSeatedComputerMode()
        {
            float dt = Time.deltaTime;
            float moveT = 1f - Mathf.Exp(-10f * dt);
            float lookT = 1f - Mathf.Exp(-14f * dt);
            float fovT = 1f - Mathf.Exp(-8f * dt);

            transform.position = Vector3.Lerp(transform.position, _seatTargetPosition, moveT);
            transform.rotation = Quaternion.Slerp(transform.rotation, _seatTargetRotation, moveT);

            if (headTransform != null && headTransform != transform)
            {
                Vector3 headLocalPos = headTransform.localPosition;
                headLocalPos.y = Mathf.Lerp(headLocalPos.y, seatedHeadY, moveT);
                headTransform.localPosition = headLocalPos;
            }

            if (playerCamera != null)
            {
                playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, seatedFov, fovT);
            }

            // Compute base monitor aim direction relative to seated player transform
            Vector3 eyeWorldPos = headTransform != null
                ? headTransform.position
                : transform.position + Vector3.up * seatedHeadY;
            Vector3 toMonitor = _seatMonitorWorldPos - eyeWorldPos;

            float baseYaw = 0f;
            float basePitch = 0f;
            if (toMonitor.sqrMagnitude > 0.0001f)
            {
                Vector3 localDir = transform.InverseTransformDirection(toMonitor.normalized);
                baseYaw = Mathf.Clamp(Mathf.Atan2(localDir.x, localDir.z) * Mathf.Rad2Deg, -45f, 45f);
                basePitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(localDir.y, -1f, 1f)) * Mathf.Rad2Deg, -35f, 35f);
            }

            // Hold Right Mouse Button to freely look around the office while seated
            bool isFreeLooking = Mouse.current != null && Mouse.current.rightButton.isPressed;
            IsLookingAroundWhileSeated = isFreeLooking;

            if (playerCamera != null)
            {
                float targetFov = isFreeLooking ? 64f : 38f;
                playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, targetFov, fovT);
            }
            if (isFreeLooking)
            {
                Vector2 lookDelta = _lookAction != null
                    ? _lookAction.ReadValue<Vector2>() * mouseSensitivity
                    : Mouse.current.delta.ReadValue() * mouseSensitivity;

                _seatedLookYawOffset = Mathf.Clamp(_seatedLookYawOffset + lookDelta.x, -seatedMaxYaw, seatedMaxYaw);
                _seatedLookPitchOffset = Mathf.Clamp(_seatedLookPitchOffset - lookDelta.y, -seatedMaxPitch, seatedMaxPitch);
            }
            else
            {
                float relaxT = 1f - Mathf.Exp(-6f * dt);
                _seatedLookYawOffset = Mathf.Lerp(_seatedLookYawOffset, 0f, relaxT);
                _seatedLookPitchOffset = Mathf.Lerp(_seatedLookPitchOffset, 0f, relaxT);
            }

            float finalPitch = Mathf.Clamp(basePitch + _seatedLookPitchOffset, minPitch, maxPitch);
            float finalYaw = baseYaw + _seatedLookYawOffset;
            _pitch = finalPitch;

            if (headTransform != null && headTransform != transform)
            {
                Quaternion targetLocalRot = Quaternion.Euler(finalPitch, finalYaw, 0f);
                headTransform.localRotation = Quaternion.Slerp(headTransform.localRotation, targetLocalRot, lookT);
            }
        }

        private void UpdateStandUpTransition()
        {
            float dt = Time.deltaTime;
            _standUpElapsed += dt;
            float t = 1f - Mathf.Exp(-14f * dt);

            transform.position = Vector3.Lerp(transform.position, _preSeatPosition, t);
            transform.rotation = Quaternion.Slerp(transform.rotation, _preSeatRotation, t);

            if (headTransform != null && headTransform != transform)
            {
                Vector3 headLocalPos = headTransform.localPosition;
                headLocalPos.y = Mathf.Lerp(headLocalPos.y, standingHeadY, t);
                headTransform.localPosition = headLocalPos;
                headTransform.localRotation = Quaternion.Slerp(headTransform.localRotation, Quaternion.identity, t);
            }

            if (playerCamera != null)
            {
                playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, standingFov, t);
            }

            bool closeEnough =
                (transform.position - _preSeatPosition).sqrMagnitude < 0.0004f &&
                Quaternion.Angle(transform.rotation, _preSeatRotation) < 0.5f;

            if (closeEnough || _standUpElapsed >= 0.28f)
            {
                transform.SetPositionAndRotation(_preSeatPosition, _preSeatRotation);
                if (headTransform != null && headTransform != transform)
                {
                    Vector3 headLocalPos = headTransform.localPosition;
                    headLocalPos.y = standingHeadY;
                    headTransform.localPosition = headLocalPos;
                    headTransform.localRotation = Quaternion.identity;
                }
                _pitch = 0f;

                if (_characterController != null)
                {
                    _characterController.enabled = true;
                }

                _isReturningFromSeat = false;
            }
        }

        private void RestoreStandingCameraFov()
        {
            if (playerCamera == null || Mathf.Approximately(playerCamera.fieldOfView, standingFov))
            {
                return;
            }

            playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, standingFov, 1f - Mathf.Exp(-10f * Time.deltaTime));
            if (Mathf.Abs(playerCamera.fieldOfView - standingFov) < 0.05f)
            {
                playerCamera.fieldOfView = standingFov;
            }
        }

        private void HandleLook()
        {
            if (_lookAction == null)
            {
                return;
            }

            Vector2 lookDelta = _lookAction.ReadValue<Vector2>() * mouseSensitivity;
            transform.Rotate(Vector3.up, lookDelta.x);

            _pitch = Mathf.Clamp(_pitch - lookDelta.y, minPitch, maxPitch);
            if (headTransform != null && headTransform != transform)
            {
                Vector3 euler = headTransform.localEulerAngles;
                euler.x = _pitch;
                euler.z = 0f;
                headTransform.localEulerAngles = euler;
            }
        }

        private Vector3 _glide;

        private void HandleMovement()
        {
            Vector2 moveInput = _moveAction != null && !DayEventManager.FeetAreFrozen ? _moveAction.ReadValue<Vector2>() : Vector2.zero;
            bool isCrouching = _crouchAction != null && _crouchAction.IsPressed();
            bool isSprinting = !isCrouching && _sprintAction != null && _sprintAction.IsPressed();
            if (_sittingInMeeting && (moveInput.sqrMagnitude > 0.1f || MatchLoopManager.Instance == null || MatchLoopManager.Instance.currentPhase != MatchPhase.Boardroom))
            {
                StandUpFromMeeting();
            }

            float targetHeight = isCrouching ? crouchHeight : standingHeight;
            _characterController.height = Mathf.Lerp(_characterController.height, targetHeight, Time.deltaTime * crouchLerpSpeed);
            _characterController.center = new Vector3(0f, _characterController.height * 0.5f, 0f);

            if (headTransform != null && headTransform != transform)
            {
                Vector3 headLocalPos = headTransform.localPosition;
                float targetHeadY = _sittingInMeeting ? seatedHeadY : isCrouching ? crouchHeadY : standingHeadY;
                headLocalPos.y = Mathf.Lerp(headLocalPos.y, targetHeadY, Time.deltaTime * crouchLerpSpeed);
                headTransform.localPosition = headLocalPos;
            }

            float speed = (isCrouching ? crouchSpeed : (isSprinting ? sprintSpeed : walkSpeed)) * Mathf.Max(0.1f, speedMultiplier) * DayEventManager.SpeedFactor * (_bonkController != null && _bonkController.DraggingNetId != 0u ? BonkIdentityController.DragSpeed : 1f);
            Vector3 moveDir = transform.right * moveInput.x + transform.forward * moveInput.y;
            if (moveDir.sqrMagnitude > 1f)
            {
                moveDir.Normalize();
            }

            if (_characterController == null || !_characterController.enabled)
            {
                return;
            }

            if (_characterController.isGrounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = -2f;
            }

            _verticalVelocity += gravity * Time.deltaTime;

            // On a wet floor you go where you were going, not where you want to.
            _glide = DayEventManager.Is(DayEvent.WetFloor) || FirmSystemsManager.IsWet(transform.position) ? Vector3.Lerp(_glide, moveDir * speed * 1.25f, 1f - Mathf.Exp(-1.5f * Time.deltaTime)) : moveDir * speed;
            Vector3 velocity = _glide + _externalVelocity;
            velocity.y = _verticalVelocity;
            _characterController.Move(velocity * Time.deltaTime);

            DecayExternalVelocity();
        }

        private void ApplyGravityOnly()
        {
            if (_characterController == null || !_characterController.enabled)
            {
                return;
            }

            if (_characterController.isGrounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = -2f;
            }

            _verticalVelocity += gravity * Time.deltaTime;
            Vector3 velocity = _externalVelocity;
            velocity.y = _verticalVelocity;
            _characterController.Move(velocity * Time.deltaTime);

            DecayExternalVelocity();
        }

        private void DecayExternalVelocity()
        {
            if (_externalVelocity.sqrMagnitude <= 0.0001f)
            {
                _externalVelocity = Vector3.zero;
                return;
            }

            _externalVelocity = Vector3.Lerp(_externalVelocity, Vector3.zero, Time.deltaTime * externalVelocityDrag);
            if (_externalVelocity.sqrMagnitude < 0.01f)
            {
                _externalVelocity = Vector3.zero;
            }
        }

        private void UpdateCameraTraumaShake()
        {
            if (playerCamera == null)
            {
                return;
            }

            bool separateCameraTransform = headTransform != null && playerCamera.transform != headTransform;

            if (_cameraTrauma <= 0f)
            {
                if (separateCameraTransform && _cameraRestCached)
                {
                    playerCamera.transform.localPosition = _cameraRestLocalPos;
                    playerCamera.transform.localEulerAngles = _cameraRestLocalEuler;
                }
                else if (!IsSeatedLocally && !_isReturningFromSeat && headTransform != null && headTransform != transform)
                {
                    Vector3 euler = headTransform.localEulerAngles;
                    euler.x = _pitch;
                    euler.z = 0f;
                    headTransform.localEulerAngles = euler;
                }
                return;
            }

            float dt = Time.unscaledDeltaTime;
            _cameraTrauma = Mathf.Max(0f, _cameraTrauma - traumaDecay * dt);
            float shake = _cameraTrauma * _cameraTrauma;
            _shakeTime += dt * 32f;

            float pitchShake = Mathf.Sin(_shakeTime * 1.7f) * maxShakeAngle * shake;
            float yawShake = Mathf.Sin(_shakeTime * 2.3f) * maxShakeAngle * 0.65f * shake;
            float rollShake = Mathf.Sin(_shakeTime * 1.3f) * maxShakeAngle * 0.9f * shake;

            if (separateCameraTransform && _cameraRestCached)
            {
                Vector3 posOffset = new Vector3(
                    Mathf.Sin(_shakeTime * 2.1f),
                    Mathf.Sin(_shakeTime * 2.9f),
                    0f) * (maxShakeOffset * shake);
                playerCamera.transform.localPosition = _cameraRestLocalPos + posOffset;
                playerCamera.transform.localEulerAngles = _cameraRestLocalEuler + new Vector3(pitchShake, yawShake, rollShake);
            }
            else if (headTransform != null && headTransform != transform)
            {
                headTransform.localEulerAngles = new Vector3(_pitch + pitchShake, yawShake, rollShake);
            }
        }

        private static bool IsHandVisualTransform(Transform t)
        {
            Transform current = t;
            while (current != null)
            {
                if (current.name == "HandAnchor" || current.name == "HandItemVisual" || current.name == HandEmoteController.RigObjectName)
                {
                    return true;
                }
                current = current.parent;
            }
            return false;
        }

        private void UpdateHoveredInteractable()
        {
            HoveredInteractable = null;
            HoveredPrompt = string.Empty;
            _choices.Clear();
            if (DayEventManager.InBattle)
            {
                return;
            }

            Transform origin = HeadTransform;
            Ray ray = new Ray(origin.position, origin.forward);
            if (!Physics.Raycast(ray, out RaycastHit hit, interactRange, interactLayerMask, QueryTriggerInteraction.Collide))
            {
                return;
            }

            IInteractable interactable = hit.collider.GetComponentInParent<IInteractable>();
            if (interactable == null || !interactable.CanInteract(this))
            {
                return;
            }

            HoveredInteractable = interactable;
            HoveredPrompt = interactable.GetInteractionPrompt(this);
            if (interactable is IMultiInteractable multi)
            {
                multi.AddChoices(this, _choices);
                if (_choices.Count > 0)
                {
                    HoveredPrompt = _choices.Count > 1 ? $"{_choices[0].Label}   (hold for more)" : _choices[0].Label;
                }
            }
        }

        /// <summary>How long E has to be held before the wheel opens. A shorter press does the first thing on it.</summary>
        private const float WheelAfter = 0.18f;

        private readonly List<Choice> _choices = new List<Choice>();
        private NetworkIdentity _choosing;
        private float _pressedAt;

        /// <summary>True when what you look at is used with the wheel instead of the plain way.</summary>
        private bool HandleChoices(NetworkIdentity target)
        {
            if (_choices.Count == 0)
            {
                _choosing = null;
                return false;
            }

            if (_interactAction.WasPressedThisFrame())
            {
                if (_choices.Count == 1)
                {
                    CmdChoose(target, _choices[0].Id);
                    return true;
                }

                _choosing = target;
                _pressedAt = Time.unscaledTime;
            }

            if (_choosing != target)
            {
                _choosing = null;
                return true;
            }

            if (!_interactAction.IsPressed())
            {
                CmdChoose(target, _choices[0].Id);
                _choosing = null;
            }
            else if (Time.unscaledTime - _pressedAt >= WheelAfter)
            {
                InteractWheel.Open(target, _choices);
                _choosing = null;
            }

            return true;
        }

        [Command]
        public void CmdChoose(NetworkIdentity target, int id) => ServerChoose(target, id);

        /// <summary>Only what the wheel would really offer this player right now.</summary>
        [Server]
        public bool ServerChoose(NetworkIdentity target, int id)
        {
            if (!ServerCanReach(target, out IInteractable thing) || !(thing is IMultiInteractable multi))
            {
                return false;
            }

            List<Choice> offered = new List<Choice>();
            multi.AddChoices(this, offered);
            if (!offered.Exists(c => c.Id == id))
            {
                return false;
            }

            multi.ServerChoose(this, id);
            return true;
        }

        /// <summary>0 to 1 while the local player is holding E on something slow.</summary>
        public float HoldProgress { get; private set; }

        private NetworkIdentity _holding;
        private float _heldFor;
        private NetworkIdentity _serverHolding;
        private double _serverHoldStarted;

        private void HandleInteractInput()
        {
            NetworkIdentity target = HoveredInteractable is Component component ? component.GetComponentInParent<NetworkIdentity>() : null;
            if (_interactAction == null || target == null)
            {
                StopHolding();
                return;
            }

            if (HandleChoices(target))
            {
                StopHolding();
                return;
            }

            float seconds = HoveredInteractable is IHoldInteractable slow ? slow.HoldSeconds(this) : 0f;
            if (_interactAction.WasPressedThisFrame())
            {
                if (seconds <= 0f)
                {
                    CmdTryInteract(target);
                    return;
                }

                _holding = target;
                _heldFor = 0f;
                CmdBeginHold(target);
            }

            if (_holding != target || seconds <= 0f || !_interactAction.IsPressed())
            {
                StopHolding();
                return;
            }

            _heldFor += Time.deltaTime;
            HoldProgress = Mathf.Clamp01(_heldFor / seconds);
            if (HoldProgress >= 1f)
            {
                CmdTryInteract(target);
                StopHolding();
            }
        }

        private void StopHolding()
        {
            _holding = null;
            _heldFor = 0f;
            HoldProgress = 0f;
        }

        [Command]
        private void CmdBeginHold(NetworkIdentity target)
        {
            _serverHolding = target;
            _serverHoldStarted = NetworkTime.time;
        }

        [Command]
        private void CmdTryInteract(NetworkIdentity targetNetId)
        {
            IHoldInteractable slow = targetNetId != null ? targetNetId.GetComponentInChildren<IHoldInteractable>() : null;
            float seconds = slow != null ? slow.HoldSeconds(this) : 0f;
            if (seconds > 0f && (_serverHolding != targetNetId || NetworkTime.time - _serverHoldStarted < seconds * 0.85f))
            {
                return;
            }

            _serverHolding = null;
            ServerTryInteract(targetNetId);
        }

        [Server]
        public void ServerTryInteract(NetworkIdentity targetNetId)
        {
            if (ServerCanReach(targetNetId, out IInteractable interactable))
            {
                interactable.ServerInteract(this);
            }
        }

        [Server]
        private bool ServerCanReach(NetworkIdentity targetNetId, out IInteractable interactable)
        {
            interactable = null;
            if (targetNetId == null || DayEventManager.InBattle || (_bonkController != null && _bonkController.isKnockedOut))
            {
                return false;
            }

            Vector3 playerPos = HeadTransform.position;
            Vector3 targetPos = targetNetId.transform.position;

            // Measure to the closest point on the target's collider bounds if present so wide doors/blinds remain reachable.
            Collider targetCollider = targetNetId.GetComponent<Collider>() ?? targetNetId.GetComponentInChildren<Collider>();
            if (targetCollider != null)
            {
                targetPos = targetCollider.bounds.ClosestPoint(playerPos);
            }

            float distance = Vector3.Distance(playerPos, targetPos);
            if (distance > serverMaxInteractDistance)
            {
                return false;
            }

            interactable = targetNetId.GetComponent<IInteractable>()
                ?? targetNetId.GetComponentInChildren<IInteractable>();
            return interactable != null && interactable.CanInteract(this);
        }

        [Command]
        public void CmdRequestTrade(int stockIndex, bool isBuy, float dollarAmount)
        {
            if (MarketManager.Instance == null)
            {
                TargetTradeFeedback(connectionToClient, false, "Market system is not available.");
                return;
            }

            bool success = MarketManager.Instance.ServerExecuteTrade(
                this,
                stockIndex,
                isBuy,
                dollarAmount,
                out string feedback);

            TargetTradeFeedback(connectionToClient, success, feedback);
        }

        [Command]
        public void CmdPlaceOption(int stockIndex, OptionKind kind, float stake)
        {
            if (MarketManager.Instance != null)
            {
                bool placed = MarketManager.Instance.ServerPlaceOption(this, stockIndex, kind, stake, out string feedback);
                TargetTradeFeedback(connectionToClient, placed, feedback);
            }
        }

        [Command]
        public void CmdCashOutOption(int betId)
        {
            if (MarketManager.Instance != null)
            {
                bool done = MarketManager.Instance.ServerCashOutOption(this, betId, out string feedback);
                TargetTradeFeedback(connectionToClient, done, feedback);
            }
        }

        [Command]
        public void CmdFlagEmail(int emailId)
        {
            if (MarketManager.Instance == null)
            {
                TargetTradeFeedback(connectionToClient, false, "Market system is not available.");
                return;
            }

            bool success = MarketManager.Instance.ServerFlagEmailForIT(this, emailId);
            string feedback = success
                ? "Email flagged for IT Header Scan."
                : "Unable to flag email.";

            TargetTradeFeedback(connectionToClient, success, feedback);
        }

        [Command]
        public void CmdAttemptHostileTakeover()
        {
            if (MatchLoopManager.Instance == null)
            {
                TargetTradeFeedback(connectionToClient, false, "Match loop is not available.");
                return;
            }

            if (role != FirmRole.Boss)
            {
                TargetTradeFeedback(connectionToClient, false, "Only the Boss can initiate a Hostile Takeover.");
                return;
            }

            bool success = MatchLoopManager.Instance.ServerTryHostileTakeover(firmId, out string feedback);
            TargetTradeFeedback(connectionToClient, success, feedback);
        }

        [Command]
        public void CmdVerifyEmail(int emailId)
        {
            if (MarketManager.Instance == null)
            {
                TargetTradeFeedback(connectionToClient, false, "Market system is not available.");
                return;
            }

            bool success = MarketManager.Instance.ServerVerifyEmailByIT(this, emailId, out string feedback);
            TargetTradeFeedback(connectionToClient, success, feedback);
        }

        [Command]
        public void CmdPurchaseUpgrade(string upgradeId)
        {
            if (FirmSystemsManager.Instance == null)
            {
                TargetTradeFeedback(connectionToClient, false, "Firm systems manager is not available.");
                return;
            }

            bool success = FirmSystemsManager.Instance.ServerPurchaseUpgrade(this, upgradeId, out string feedback);
            TargetTradeFeedback(connectionToClient, success, feedback);
        }

        [Command]
        public void CmdAssignSaboteur(uint targetNetId)
        {
            if (FirmSystemsManager.Instance == null)
            {
                TargetTradeFeedback(connectionToClient, false, "Firm systems manager is not available.");
                return;
            }

            bool success = FirmSystemsManager.Instance.ServerAssignSaboteur(this, targetNetId, out string feedback);
            TargetTradeFeedback(connectionToClient, success, feedback);
        }

        /// <summary>0 shows the next one they have.</summary>
        [Command]
        public void CmdPresentEvidencePhoto(int photoId)
        {
            if (EvidencePhotoManager.Instance == null)
            {
                TargetTradeFeedback(connectionToClient, false, "Evidence photo system is not available.");
                return;
            }

            bool success = photoId > 0 ? EvidencePhotoManager.Instance.ServerPresentPhoto(this, photoId, out string feedback) : EvidencePhotoManager.Instance.ServerShowNext(this, out feedback);
            TargetTradeFeedback(connectionToClient, success, feedback);
        }

        [Command]
        public void CmdSay(string line)
        {
            if (TryGetComponent(out PlayerSpeech speech))
            {
                speech.ServerSayNearby(line);
            }
        }

        [Command]
        public void CmdOpenLink(int emailId)
        {
            if (MarketManager.Instance != null)
            {
                bool opened = MarketManager.Instance.ServerOpenLink(this, emailId, DeskTerminalInteractable.DeskOf(this), out string feedback);
                TargetTradeFeedback(connectionToClient, opened, feedback);
            }
        }

        [Command]
        public void CmdSendBurnerMessage(string message)
        {
            if (SecretRoleManager.Instance == null)
            {
                TargetTradeFeedback(connectionToClient, false, "Burner network unavailable.");
                return;
            }

            SecretRoleManager.Instance.ServerSendBurnerMessage(this, message);
            PlayerTasks.Done(this, TaskId.TextRivalBoss);
        }

        [Command]
        public void CmdToggleBurnerSilent()
        {
            if (SecretRoleManager.Instance == null)
            {
                return;
            }

            SecretRoleManager.Instance.ServerToggleBurnerSilent(this);
        }

        [Command]
        public void CmdDemotePlayer(uint targetNetId)
        {
            if (DemotionPoachingManager.Instance == null)
            {
                TargetTradeFeedback(connectionToClient, false, "HR & Poaching manager is not available.");
                return;
            }

            bool ok = DemotionPoachingManager.Instance.ServerDemotePlayer(this, targetNetId, out string feedback);
            TargetTradeFeedback(connectionToClient, ok, feedback);
        }

        [Command]
        public void CmdReinstatePlayer(uint targetNetId)
        {
            if (DemotionPoachingManager.Instance == null)
            {
                TargetTradeFeedback(connectionToClient, false, "HR & Poaching manager is not available.");
                return;
            }

            if (role != FirmRole.Boss)
            {
                TargetTradeFeedback(connectionToClient, false, "Only the Firm Boss can reinstate Interns.");
                return;
            }

            if (!NetworkServer.spawned.TryGetValue(targetNetId, out NetworkIdentity targetIdentity) || targetIdentity == null)
            {
                TargetTradeFeedback(connectionToClient, false, "Target player not found.");
                return;
            }

            NetworkedPlayerController target = targetIdentity.GetComponent<NetworkedPlayerController>();
            if (target == null || target.firmId != firmId)
            {
                TargetTradeFeedback(connectionToClient, false, "You can only reinstate Interns in your own firm.");
                return;
            }

            bool ok = DemotionPoachingManager.Instance.ServerReinstatePlayer(target, "Reinstated by Boss", out string feedback);
            TargetTradeFeedback(connectionToClient, ok, feedback);
        }

        [Command]
        public void CmdSendPoachOffer(uint targetNetId)
        {
            if (DemotionPoachingManager.Instance == null)
            {
                TargetTradeFeedback(connectionToClient, false, "HR & Poaching manager is not available.");
                return;
            }

            // Open offers happen in the Boardroom. During the workday it has to be done in person at the café.
            if (MatchLoopManager.Instance != null && MatchLoopManager.Instance.currentPhase != MatchPhase.Boardroom)
            {
                TargetTradeFeedback(connectionToClient, false, "Poach offers go out in the Boardroom, or in person in the lobby and café.");
                return;
            }

            bool ok = DemotionPoachingManager.Instance.ServerSendPoachOffer(this, targetNetId, out string feedback);
            TargetTradeFeedback(connectionToClient, ok, feedback);
        }

        /// <summary>The Boss's yes or no to somebody asking for a job or a deal.</summary>
        [Command]
        public void CmdAnswerAsk(bool yes)
        {
            DemotionPoachingManager.Instance?.ServerAnswerAsk(this, yes);
        }

        [Command]
        public void CmdRespondToPoachOffer(int choice)
        {
            if (DemotionPoachingManager.Instance == null)
            {
                return;
            }

            DemotionPoachingManager.Instance.ServerRespondToPoachOffer(this, choice);
        }

        [Command]
        public void CmdDevToggleDoubleAgent()
        {
            if (!NetworkServer.active || SecretRoleManager.Instance == null)
            {
                return;
            }

            // Restrict dev toggle to host connection for solo testing.
            if (connectionToClient != NetworkServer.localConnection)
            {
                return;
            }

            bool currentlyLoyal = SecretRoleManager.Instance.ServerIsPlayerLoyalToCurrentFirm(this);
            FirmId oppositeFirm = firmId == FirmId.FirmA ? FirmId.FirmB : FirmId.FirmA;

            if (currentlyLoyal)
            {
                SecretRoleManager.Instance.ServerSetPlayerAllegiance(
                    this,
                    isDoubleAgent: true,
                    isDoubleDoubleAgent: false,
                    trueFirm: oppositeFirm,
                    giveBurnerPhone: true);
                TargetTradeFeedback(connectionToClient, true, $"[Dev] Double Agent ENABLED (True Allegiance: {oppositeFirm}). Press [B] for Burner Phone!");
            }
            else
            {
                SecretRoleManager.Instance.ServerSetPlayerAllegiance(
                    this,
                    isDoubleAgent: false,
                    isDoubleDoubleAgent: false,
                    trueFirm: firmId,
                    giveBurnerPhone: false);
                TargetTradeFeedback(connectionToClient, true, "[Dev] Double Agent DISABLED (Restored loyal allegiance).");
            }
        }

        /// <summary>People move themselves, so they are told where to go. Bots are simply put there.</summary>
        [Server]
        public void ServerTeleport(Vector3 pos, Quaternion rot)
        {
            if (Bot != null)
            {
                Bot.Teleport(pos, rot);
            }
            else if (connectionToClient != null)
            {
                TargetTeleport(connectionToClient, pos, rot);
            }
        }

        [Server]
        public void ServerSitInMeeting(Vector3 pos, Quaternion rot)
        {
            isSeatedAtDesk = true;
            if (Bot != null)
            {
                Bot.SitAt(pos, rot);
            }
            else if (connectionToClient != null)
            {
                TargetSitInMeeting(connectionToClient, pos, rot);
            }
        }

        [TargetRpc]
        public void TargetTeleport(NetworkConnectionToClient target, Vector3 pos, Quaternion rot)
        {
            StartCoroutine(TeleportNextFrameRoutine(pos, rot));
        }

        /// <summary>Gets up from whatever this player was doing and stands them on the results stage.</summary>
        [Server]
        public void ServerGoOnStage(Vector3 pos, Quaternion rot, MatchResult result, bool mole)
        {
            uncaughtMole = mole;
            matchResult = result;
            isSeatedAtDesk = false;
            if (Bot != null)
            {
                Bot.Teleport(pos, rot);
            }
            else if (connectionToClient != null)
            {
                TargetGoOnStage(connectionToClient, pos, rot);
            }
        }

        [TargetRpc]
        private void TargetGoOnStage(NetworkConnectionToClient target, Vector3 pos, Quaternion rot)
        {
            LeaveSeatAtOnce();
            StartCoroutine(TeleportNextFrameRoutine(pos, rot));
        }

        /// <summary>Stands up without walking the camera back first.</summary>
        public void LeaveSeatAtOnce()
        {
            _sittingInMeeting = false;
            if (IsSeatedLocally)
            {
                ExitSeatedComputerMode();
            }

            if (_isReturningFromSeat)
            {
                _isReturningFromSeat = false;
                _leanIn = 0f;
                if (_characterController != null)
                {
                    _characterController.enabled = true;
                }
            }
        }

        /// <summary>Your own body is normally only a shadow, because the camera is inside its head.</summary>
        public void WatchFromStage(bool show)
        {
            _pitch = 0f;
            playerCamera.enabled = !show;
            SetCharacterRootLocalVisibility(firmAVisualRoot, !show);
            SetCharacterRootLocalVisibility(firmBVisualRoot, !show);
        }

        private bool _sittingInMeeting;

        /// <summary>Sit at the meeting table. Moving stands you up again.</summary>
        [TargetRpc]
        public void TargetSitInMeeting(NetworkConnectionToClient target, Vector3 pos, Quaternion rot)
        {
            StartCoroutine(TeleportNextFrameRoutine(pos, rot));
            _sittingInMeeting = true;
        }

        private void StandUpFromMeeting()
        {
            _sittingInMeeting = false;
            if (NetworkClient.active && !IsSeatedLocally)
            {
                CmdSetSeatedAtDesk(false);
            }
        }

        private IEnumerator TeleportNextFrameRoutine(Vector3 pos, Quaternion rot)
        {
            _pitch = 0f;
            if (_characterController != null)
            {
                _characterController.enabled = false;
            }

            _verticalVelocity = 0f;
            _externalVelocity = Vector3.zero;
            transform.SetPositionAndRotation(pos, rot);

            yield return null;

            if (_characterController != null)
            {
                _characterController.enabled = true;
            }
        }

        [TargetRpc]
        public void TargetSetSpeedMultiplier(NetworkConnectionToClient target, float multiplier)
        {
            speedMultiplier = multiplier;
        }

        [TargetRpc]
        public void TargetTradeFeedback(NetworkConnectionToClient target, bool success, string message)
        {
            OnTradeFeedback?.Invoke(success, message);
        }

        [Command]
        public void CmdSetVivoxPlayerId(string id)
        {
            string cleaned = string.IsNullOrWhiteSpace(id) ? string.Empty : id.Trim();
            if (cleaned.Length > 128)
            {
                cleaned = cleaned.Substring(0, 128);
            }

            vivoxPlayerId = cleaned;
        }

        [Command]
        public void CmdSetDisplayName(string newName)
        {
            if (string.IsNullOrWhiteSpace(newName))
            {
                return;
            }

            string cleaned = newName.Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ').Trim();
            if (string.IsNullOrEmpty(cleaned))
            {
                return;
            }

            if (cleaned.Length > 24)
            {
                cleaned = cleaned.Substring(0, 24).TrimEnd();
            }

            if (!string.IsNullOrEmpty(cleaned))
            {
                displayName = cleaned;
            }
        }

        [Command]
        public void CmdSwitchFirm(FirmId desiredFirm)
        {
            if (desiredFirm != FirmId.FirmA && desiredFirm != FirmId.FirmB)
            {
                return;
            }

            if (MatchLoopManager.Instance != null && MatchLoopManager.Instance.currentPhase != MatchPhase.Lobby)
            {
                if (connectionToClient != null)
                {
                    TargetTradeFeedback(connectionToClient, false, "You can only switch firms during the Lobby phase.");
                }
                return;
            }

            if (firmId == desiredFirm)
            {
                return;
            }

            firmId = desiredFirm;
            role = ServerPickRoleForFirm(desiredFirm, netId);

            Transform spawnPoint = ServerFindFirmSpawnPoint(desiredFirm, netId);
            if (spawnPoint != null && connectionToClient != null)
            {
                ServerTeleport(spawnPoint.position, spawnPoint.rotation);
            }
        }

        /// <summary>A firm of five or more gets a second pair of hands in IT.</summary>
        public static int ITNeeded(int staff) => staff >= 5 ? 2 : 1;

        [Server]
        private static FirmRole ServerPickRoleForFirm(FirmId targetFirm, uint excludeNetId)
        {
            bool hasBoss = false;
            int itStaff = 0;
            int staff = 1;

            foreach (NetworkIdentity identity in NetworkServer.spawned.Values)
            {
                if (identity == null || identity.netId == excludeNetId)
                {
                    continue;
                }

                if (!identity.TryGetComponent(out NetworkedPlayerController other) || other.firmId != targetFirm)
                {
                    continue;
                }

                staff++;
                hasBoss |= other.role == FirmRole.Boss;
                itStaff += other.role == FirmRole.ITHacker ? 1 : 0;
            }

            if (!hasBoss)
            {
                return FirmRole.Boss;
            }

            if (itStaff < ITNeeded(staff))
            {
                return FirmRole.ITHacker;
            }

            return FirmRole.Analyst;
        }

        [Server]
        private static Transform ServerFindFirmSpawnPoint(FirmId targetFirm, uint seedNetId)
        {
            string prefix = targetFirm == FirmId.FirmA ? "Spawn_FirmA_" : "Spawn_FirmB_";
            string tagName = targetFirm == FirmId.FirmA ? "Spawn_FirmA" : "Spawn_FirmB";

            Transform[] allTransforms = FindObjectsByType<Transform>();
            List<Transform> matches = new List<Transform>(6);

            for (int i = 0; i < allTransforms.Length; i++)
            {
                Transform t = allTransforms[i];
                if (t == null)
                {
                    continue;
                }

                if (t.name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(t.gameObject.tag, tagName, StringComparison.OrdinalIgnoreCase))
                {
                    matches.Add(t);
                }
            }

            if (matches.Count == 0)
            {
                return null;
            }

            matches.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            int index = (int)(seedNetId % (uint)matches.Count);
            return matches[index];
        }

        private void TrySyncLocalVivoxPlayerId()
        {
            if (!isLocalPlayer)
            {
                return;
            }

            string signedInId = VivoxService.Instance != null ? VivoxService.Instance.SignedInPlayerId : string.Empty;
            if (!string.IsNullOrEmpty(signedInId) && signedInId != vivoxPlayerId)
            {
                CmdSetVivoxPlayerId(signedInId);
            }
        }

        private IEnumerator SyncVivoxIdWhenReadyRoutine()
        {
            WaitForSecondsRealtime wait = new WaitForSecondsRealtime(1f);
            while (isLocalPlayer && string.IsNullOrEmpty(vivoxPlayerId))
            {
                TrySyncLocalVivoxPlayerId();
                if (!string.IsNullOrEmpty(vivoxPlayerId))
                {
                    break;
                }

                yield return wait;
            }

            _vivoxIdSyncCoroutine = null;
        }

        private static string ResolvePreferredDisplayName()
        {
#if !DISABLESTEAMWORKS
            if (SteamManager.Initialized)
            {
                string persona = SteamFriends.GetPersonaName();
                if (!string.IsNullOrWhiteSpace(persona))
                {
                    return persona;
                }
            }
#endif
            string saved = PlayerPrefs.GetString("RF_PlayerName", string.Empty);
            return !string.IsNullOrWhiteSpace(saved) ? saved : string.Empty;
        }

        private void OnVivoxIdChanged(string oldId, string newId)
        {
            if (isLocalPlayer)
            {
                return;
            }

            VoiceOcclusionController occlusion = FindAnyObjectByType<VoiceOcclusionController>();
            if (occlusion == null)
            {
                return;
            }

            if (!string.IsNullOrEmpty(oldId))
            {
                occlusion.UnregisterRemotePlayer(oldId);
            }

            if (!string.IsNullOrEmpty(newId))
            {
                occlusion.RegisterRemotePlayer(newId, HeadTransform);
            }
        }

        private void OnSeatedChanged(bool oldVal, bool newVal)
        {
            ApplyRemoteSeatedVisual(newVal);
        }

        private void CacheVisualRestPositions()
        {
            if (_visualRestCached)
            {
                return;
            }

            if (firmAVisualRoot != null)
            {
                _firmAVisualRestLocalPos = firmAVisualRoot.transform.localPosition;
            }

            if (firmBVisualRoot != null)
            {
                _firmBVisualRestLocalPos = firmBVisualRoot.transform.localPosition;
            }

            _visualRestCached = true;
        }

        private void ApplyRemoteSeatedVisual(bool seated)
        {
            if (isLocalPlayer)
            {
                return;
            }

            CacheVisualRestPositions();
            Vector3 offset = seated ? new Vector3(0f, remoteSeatedVisualDropY, 0f) : Vector3.zero;

            if (firmAVisualRoot != null)
            {
                firmAVisualRoot.transform.localPosition = _firmAVisualRestLocalPos + offset;
            }

            if (firmBVisualRoot != null)
            {
                firmBVisualRoot.transform.localPosition = _firmBVisualRestLocalPos + offset;
            }
        }

        private void OnFirmChanged(FirmId oldFirm, FirmId newFirm)
        {
            ApplyEffectiveFirmVisualColor();
        }

        private void ApplyEffectiveFirmVisualColor()
        {
            if (_bonkController == null)
            {
                _bonkController = GetComponent<BonkIdentityController>();
            }

            if (_bonkController != null && _bonkController.hasSuitStolen)
            {
                return;
            }

            FirmId effectiveFirm = _disguiseFirmOverride != FirmId.None ? _disguiseFirmOverride : firmId;
            ApplyFirmVisualColor(effectiveFirm);
        }

        private void ApplyFirmVisualColor(FirmId firm)
        {
            if (firmAVisualRoot != null && firmBVisualRoot != null)
            {
                bool showFirmB = firm == FirmId.FirmB;
                firmAVisualRoot.SetActive(!showFirmB);
                firmBVisualRoot.SetActive(showFirmB);
            }

            if (firmVisualRenderers == null || firmVisualRenderers.Length == 0)
            {
                return;
            }

            Color color = firm switch
            {
                FirmId.FirmA => FirmAColor,
                FirmId.FirmB => FirmBColor,
                _ => UnassignedColor
            };

            if (_propertyBlock == null)
            {
                _propertyBlock = new MaterialPropertyBlock();
            }

            for (int i = 0; i < firmVisualRenderers.Length; i++)
            {
                Renderer r = firmVisualRenderers[i];
                if (r == null)
                {
                    continue;
                }

                r.GetPropertyBlock(_propertyBlock);
                _propertyBlock.SetColor(BaseColorPropertyId, color);
                _propertyBlock.SetColor(LegacyColorPropertyId, color);
                r.SetPropertyBlock(_propertyBlock);
            }
        }
    }
}
