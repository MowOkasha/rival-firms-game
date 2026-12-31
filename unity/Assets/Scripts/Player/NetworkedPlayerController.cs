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
        }

        [Header("Networked Identity")]
        [SyncVar(hook = nameof(OnFirmChanged))]
        public FirmId firmId = FirmId.None;

        [SyncVar]
        public FirmRole role = FirmRole.Analyst;

        [SyncVar]
        public string displayName = "Employee";

        [SyncVar(hook = nameof(OnVivoxIdChanged))]
        public string vivoxPlayerId = string.Empty;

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
        /// True when the local player has FPS control (cursor locked, not knocked out, and no modal UI open).
        /// </summary>
        public bool CanControlCharacter =>
            _cursorLocked &&
            !IsAnyUiModalOpen &&
            (_bonkController == null || !_bonkController.isKnockedOut) &&
            (MatchHud.Instance == null || !MatchHud.Instance.IsBoardroomPanelOpen) &&
            (DeskTerminalUI.Instance == null || !DeskTerminalUI.Instance.IsOpen) &&
            (PoachOfferUI.Instance == null || !PoachOfferUI.Instance.IsOpen) &&
            (BurnerPhoneUI.Instance == null || !BurnerPhoneUI.Instance.IsOpen);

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

            if (!isLocalPlayer)
            {
                SetLocalRigActive(false);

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

            HandleCursorToggle();

            if (CanControlCharacter)
            {
                HandleLook();
                HandleMovement();
                UpdateHoveredInteractable();
                HandleInteractInput();
            }
            else
            {
                ApplyGravityOnly();
                HoveredInteractable = null;
                HoveredPrompt = string.Empty;
            }

            UpdateCameraTraumaShake();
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
            if (_escapeAction != null && _escapeAction.WasPressedThisFrame())
            {
                SetCursorLocked(!_cursorLocked);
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

        private void HandleMovement()
        {
            Vector2 moveInput = _moveAction != null ? _moveAction.ReadValue<Vector2>() : Vector2.zero;
            bool isCrouching = _crouchAction != null && _crouchAction.IsPressed();
            bool isSprinting = !isCrouching && _sprintAction != null && _sprintAction.IsPressed();

            float targetHeight = isCrouching ? crouchHeight : standingHeight;
            _characterController.height = Mathf.Lerp(_characterController.height, targetHeight, Time.deltaTime * crouchLerpSpeed);
            _characterController.center = new Vector3(0f, _characterController.height * 0.5f, 0f);

            if (headTransform != null && headTransform != transform)
            {
                Vector3 headLocalPos = headTransform.localPosition;
                float targetHeadY = isCrouching ? crouchHeadY : standingHeadY;
                headLocalPos.y = Mathf.Lerp(headLocalPos.y, targetHeadY, Time.deltaTime * crouchLerpSpeed);
                headTransform.localPosition = headLocalPos;
            }

            float speed = (isCrouching ? crouchSpeed : (isSprinting ? sprintSpeed : walkSpeed)) * Mathf.Max(0.1f, speedMultiplier);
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

            Vector3 velocity = moveDir * speed + _externalVelocity;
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
                else if (headTransform != null && headTransform != transform)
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
        }

        private void HandleInteractInput()
        {
            if (_interactAction == null || !_interactAction.WasPressedThisFrame())
            {
                return;
            }

            if (HoveredInteractable is Component component)
            {
                NetworkIdentity targetNetId = component.GetComponentInParent<NetworkIdentity>();
                if (targetNetId != null)
                {
                    CmdTryInteract(targetNetId);
                }
            }
        }

        [Command]
        private void CmdTryInteract(NetworkIdentity targetNetId)
        {
            if (targetNetId == null)
            {
                return;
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
                return;
            }

            IInteractable interactable = targetNetId.GetComponent<IInteractable>()
                ?? targetNetId.GetComponentInChildren<IInteractable>();
            if (interactable == null || !interactable.CanInteract(this))
            {
                return;
            }

            interactable.ServerInteract(this);
        }

        [Command]
        public void CmdRequestTrade(int stockIndex, bool isBuy, float dollarAmount, bool isMegaBet)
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
                isMegaBet,
                out string feedback);

            TargetTradeFeedback(connectionToClient, success, feedback);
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
            if (success && string.Equals(upgradeId?.Trim(), "saboteur_kit", StringComparison.OrdinalIgnoreCase))
            {
                PlayerInventory inventory = GetComponent<PlayerInventory>();
                if (inventory != null)
                {
                    inventory.ServerGrantSaboteurKit();
                }
            }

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

        [Command]
        public void CmdGiveSpyCamera(uint targetNetId)
        {
            if (EvidencePhotoManager.Instance == null)
            {
                TargetTradeFeedback(connectionToClient, false, "Evidence photo system is not available.");
                return;
            }

            bool success = EvidencePhotoManager.Instance.ServerGiveSpyCamera(this, targetNetId, out string feedback);
            TargetTradeFeedback(connectionToClient, success, feedback);
        }

        [Command]
        public void CmdPresentEvidencePhoto(int photoId)
        {
            if (EvidencePhotoManager.Instance == null)
            {
                TargetTradeFeedback(connectionToClient, false, "Evidence photo system is not available.");
                return;
            }

            bool success = EvidencePhotoManager.Instance.ServerPresentPhotoInBoardroom(this, photoId, out string feedback);
            TargetTradeFeedback(connectionToClient, success, feedback);
        }

        [Command]
        public void CmdReportHackIntrusion(FirmId victimFirm)
        {
            if (FirmSystemsManager.Instance == null)
            {
                return;
            }

            if (victimFirm != FirmId.FirmA && victimFirm != FirmId.FirmB)
            {
                return;
            }

            FirmSystemsManager.Instance.ServerTriggerIntrusionAlert(victimFirm, netId);
        }

        [Command]
        public void CmdTraceAndKickHacker()
        {
            if (FirmSystemsManager.Instance == null)
            {
                TargetTradeFeedback(connectionToClient, false, "Firm systems manager is not available.");
                return;
            }

            if (role != FirmRole.ITHacker && role != FirmRole.Boss)
            {
                TargetTradeFeedback(connectionToClient, false, "Only IT/Hacker (or Boss) can trace and kick intruders.");
                return;
            }

            FirmSystemsManager.Instance.ServerTraceAndKickHacker(firmId);
            TargetTradeFeedback(connectionToClient, true, "Intruder traced and kicked from firm network!");
        }

        [Command]
        public void CmdAuditRivalBooks(FirmId targetFirm)
        {
            if (MarketManager.Instance == null)
            {
                TargetTradeFeedback(connectionToClient, false, "Market system is not available.");
                return;
            }

            if (role != FirmRole.ITHacker && role != FirmRole.Boss)
            {
                TargetTradeFeedback(connectionToClient, false, "Only IT/Hacker (or Boss) can audit rival books.");
                return;
            }

            bool leaked = MarketManager.Instance.ServerAuditAndLeakScandal(this, targetFirm, out string feedback);
            TargetTradeFeedback(connectionToClient, leaked, feedback);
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

            bool ok = DemotionPoachingManager.Instance.ServerSendPoachOffer(this, targetNetId, out string feedback);
            TargetTradeFeedback(connectionToClient, ok, feedback);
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

        [TargetRpc]
        public void TargetTeleport(NetworkConnectionToClient target, Vector3 pos, Quaternion rot)
        {
            StartCoroutine(TeleportNextFrameRoutine(pos, rot));
        }

        private IEnumerator TeleportNextFrameRoutine(Vector3 pos, Quaternion rot)
        {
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
        public void TargetKickedFromHack(NetworkConnectionToClient target)
        {
            if (ITHackerUI.Instance != null)
            {
                ITHackerUI.Instance.ForceKickFromHack();
            }

            OnTradeFeedback?.Invoke(false, "You were traced and kicked out of the rival network!");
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
                TargetTeleport(connectionToClient, spawnPoint.position, spawnPoint.rotation);
            }
        }

        [Server]
        private static FirmRole ServerPickRoleForFirm(FirmId targetFirm, uint excludeNetId)
        {
            bool hasBoss = false;
            bool hasIT = false;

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

                if (other.role == FirmRole.Boss)
                {
                    hasBoss = true;
                }
                else if (other.role == FirmRole.ITHacker)
                {
                    hasIT = true;
                }
            }

            if (!hasBoss)
            {
                return FirmRole.Boss;
            }

            if (!hasIT)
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
