using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Vivox;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace RivalFirms.Voice
{
    /// <summary>
    /// Manages Unity Services + Vivox v16+ 3D proximity voice chat lifecycle for Rival Firms.
    /// Follows strict Vivox v16+ initialization order:
    /// UnityServices.InitializeAsync -> AuthenticationService.SignInAnonymouslyAsync ->
    /// VivoxService.InitializeAsync -> VivoxService.LoginAsync -> JoinPositionalChannelAsync.
    /// Fails gracefully if Unity Cloud / Vivox credentials are not yet linked.
    /// </summary>
    public class VivoxProximityVoiceManager : MonoBehaviour
    {
        public static VivoxProximityVoiceManager Instance { get; private set; }

        [Header("Lifecycle")]
        [SerializeField] private bool persistAcrossScenes = true;
        [SerializeField] private bool autoInitializeOnStart = true;

        [Header("Channel Settings")]
        [SerializeField] private string proximityChannelName = "rival-firms-office";
        [SerializeField] private string defaultDisplayNamePrefix = "Employee";

        [Header("3D Office Audio Properties")]
        [Tooltip("Maximum distance (meters) at which another player can be heard.")]
        [SerializeField] private int audibleDistance = 22;

        [Tooltip("Distance (meters) within which another player is heard at full volume.")]
        [SerializeField] private int conversationalDistance = 3;

        [Tooltip("Falloff intensity beyond conversational distance (1.0 = natural).")]
        [SerializeField] private float audioFadeIntensityByDistance = 1.0f;

        [Tooltip("Distance attenuation curve model.")]
        [SerializeField] private AudioFadeModel audioFadeModel = AudioFadeModel.InverseByDistance;

        [Header("Spatial Update & Controls")]
        [Tooltip("Rate (Hz) at which local 3D head position is sent to Vivox.")]
        [SerializeField] private float positionUpdateRateHz = 10f;

        [Tooltip("Allow pressing M to toggle local microphone mute.")]
        [SerializeField] private bool enableMuteHotkey = true;

        public bool IsVoiceReady { get; private set; }
        public bool IsMuted { get; private set; }
        public string StatusMessage { get; private set; } = "Voice not initialized.";
        public string ActiveChannelName => _activeChannelName;
        public Transform LocalHeadTransform => _localHeadTransform;
        public string LocalPlayerId =>
            VivoxService.Instance != null && !string.IsNullOrEmpty(VivoxService.Instance.SignedInPlayerId)
                ? VivoxService.Instance.SignedInPlayerId
                : (AuthenticationService.Instance != null && AuthenticationService.Instance.IsSignedIn
                    ? AuthenticationService.Instance.PlayerId
                    : string.Empty);

        public event Action<bool> MuteStateChanged;
        public event Action<string> StatusChanged;
        public event Action<VivoxParticipant> ParticipantAdded;
        public event Action<VivoxParticipant> ParticipantRemoved;

        private Transform _localHeadTransform;
        private string _activeChannelName;
        private bool _eventsSubscribed;
        private bool _isInitializing;
        private bool _isJoiningChannel;
        private bool _isChannelJoined;
        private bool _isShuttingDown;
        private float _nextPositionUpdateTime;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            if (persistAcrossScenes)
            {
                DontDestroyOnLoad(gameObject);
            }
        }

        private async void Start()
        {
            if (autoInitializeOnStart)
            {
                await InitializeAndJoinAsync();
            }
        }

        private void Update()
        {
            if (enableMuteHotkey && WasMuteHotkeyPressedThisFrame())
            {
                ToggleMute();
            }

            if (!IsVoiceReady || !_isChannelJoined || _localHeadTransform == null || string.IsNullOrEmpty(_activeChannelName))
            {
                return;
            }

            if (Time.unscaledTime < _nextPositionUpdateTime)
            {
                return;
            }

            float interval = positionUpdateRateHz > 0f ? 1f / positionUpdateRateHz : 0.1f;
            _nextPositionUpdateTime = Time.unscaledTime + interval;

            if (VivoxService.Instance != null && VivoxService.Instance.IsLoggedIn)
            {
                VivoxService.Instance.Set3DPosition(_localHeadTransform.gameObject, _activeChannelName);
            }
        }

        /// <summary>
        /// Initializes UGS, signs in anonymously, initializes Vivox, logs in, and joins the 3D positional channel.
        /// Catches missing Unity Cloud project link or Vivox credentials gracefully without crashing gameplay.
        /// </summary>
        public async Task InitializeAndJoinAsync(string displayName = null, string channelNameOverride = null)
        {
            if (_isInitializing || _isShuttingDown)
            {
                return;
            }

            _isInitializing = true;
            IsVoiceReady = false;

            if (!string.IsNullOrWhiteSpace(channelNameOverride))
            {
                proximityChannelName = channelNameOverride;
            }

            try
            {
                SetStatus("Initializing Unity Services...");
                if (UnityServices.State == ServicesInitializationState.Uninitialized)
                {
                    await UnityServices.InitializeAsync();
                }

                if (_isShuttingDown) return;

                SetStatus("Signing in to Unity Authentication...");
                if (!AuthenticationService.Instance.IsSignedIn)
                {
                    await AuthenticationService.Instance.SignInAnonymouslyAsync();
                }

                if (_isShuttingDown) return;

                if (VivoxService.Instance == null)
                {
                    SetStatus("Voice offline: VivoxService.Instance is unavailable.");
                    Debug.LogWarning("[VivoxProximityVoiceManager] VivoxService.Instance is null. Continuing without voice.");
                    return;
                }

                SetStatus("Initializing Vivox SDK...");
                if (VivoxService.Instance.InitializationState != VivoxInitializationState.Initialized &&
                    VivoxService.Instance.InitializationState != VivoxInitializationState.Initializing)
                {
                    await VivoxService.Instance.InitializeAsync();
                }

                if (_isShuttingDown) return;

                SubscribeVivoxEvents();

                if (!VivoxService.Instance.IsLoggedIn)
                {
                    SetStatus("Logging in to Vivox...");
                    string resolvedDisplayName = BuildDisplayName(displayName);
                    var loginOptions = new LoginOptions
                    {
                        DisplayName = resolvedDisplayName,
                        EnableTTS = false
                    };
                    await VivoxService.Instance.LoginAsync(loginOptions);
                }
                else
                {
                    await JoinProximityChannelInternalAsync();
                }
            }
            catch (Exception ex)
            {
                IsVoiceReady = false;
                _isChannelJoined = false;
                SetStatus($"Voice offline (UGS/Vivox not configured or unreachable): {ex.Message}");
                Debug.LogWarning($"[VivoxProximityVoiceManager] Voice initialization skipped gracefully: {ex.Message}");
            }
            finally
            {
                _isInitializing = false;
            }
        }

        /// <summary>
        /// Assigns the local player's head/camera transform used to drive 3D positional audio updates.
        /// </summary>
        public void SetLocalPlayerTransform(Transform headTransform)
        {
            _localHeadTransform = headTransform;
            _nextPositionUpdateTime = 0f;
        }

        /// <summary>
        /// Clears the local player head transform if it matches the provided transform.
        /// </summary>
        public void ClearLocalPlayerTransform(Transform headTransform)
        {
            if (_localHeadTransform == headTransform)
            {
                _localHeadTransform = null;
            }
        }

        /// <summary>
        /// Toggles local microphone mute via VivoxService.Instance.
        /// </summary>
        public void ToggleMute()
        {
            SetMuted(!IsMuted);
        }

        /// <summary>
        /// Sets local microphone mute state via VivoxService.Instance.
        /// </summary>
        public void SetMuted(bool muted)
        {
            IsMuted = muted;

            if (VivoxService.Instance != null &&
                VivoxService.Instance.InitializationState == VivoxInitializationState.Initialized)
            {
                if (IsMuted)
                {
                    VivoxService.Instance.MuteInputDevice();
                }
                else
                {
                    VivoxService.Instance.UnmuteInputDevice();
                }

                IsMuted = VivoxService.Instance.IsInputDeviceMuted;
            }

            MuteStateChanged?.Invoke(IsMuted);
        }

        /// <summary>
        /// Returns the current Vivox participants in the active proximity channel, if joined.
        /// </summary>
        public bool TryGetActiveChannelParticipants(out ReadOnlyCollection<VivoxParticipant> participants)
        {
            participants = null;

            if (!IsVoiceReady ||
                string.IsNullOrEmpty(_activeChannelName) ||
                VivoxService.Instance == null ||
                VivoxService.Instance.ActiveChannels == null)
            {
                return false;
            }

            return VivoxService.Instance.ActiveChannels.TryGetValue(_activeChannelName, out participants);
        }

        private async Task JoinProximityChannelInternalAsync()
        {
            if (_isShuttingDown || _isJoiningChannel || _isChannelJoined)
            {
                return;
            }

            if (VivoxService.Instance == null || !VivoxService.Instance.IsLoggedIn)
            {
                return;
            }

            _isJoiningChannel = true;
            try
            {
                SetStatus($"Joining 3D voice channel '{proximityChannelName}'...");
                var channel3DProperties = new Channel3DProperties(
                    audibleDistance,
                    conversationalDistance,
                    audioFadeIntensityByDistance,
                    audioFadeModel);

                await VivoxService.Instance.JoinPositionalChannelAsync(
                    proximityChannelName,
                    ChatCapability.AudioOnly,
                    channel3DProperties);
            }
            catch (Exception ex)
            {
                IsVoiceReady = false;
                _isChannelJoined = false;
                SetStatus($"Failed to join 3D voice channel '{proximityChannelName}': {ex.Message}");
                Debug.LogWarning($"[VivoxProximityVoiceManager] Failed to join positional channel: {ex.Message}");
            }
            finally
            {
                _isJoiningChannel = false;
            }
        }

        private void SubscribeVivoxEvents()
        {
            if (_eventsSubscribed || VivoxService.Instance == null)
            {
                return;
            }

            VivoxService.Instance.LoggedIn += OnVivoxLoggedIn;
            VivoxService.Instance.LoggedOut += OnVivoxLoggedOut;
            VivoxService.Instance.ChannelJoined += OnVivoxChannelJoined;
            VivoxService.Instance.ChannelLeft += OnVivoxChannelLeft;
            VivoxService.Instance.ParticipantAddedToChannel += OnVivoxParticipantAdded;
            VivoxService.Instance.ParticipantRemovedFromChannel += OnVivoxParticipantRemoved;
            _eventsSubscribed = true;
        }

        private void UnsubscribeVivoxEvents()
        {
            if (!_eventsSubscribed || VivoxService.Instance == null)
            {
                _eventsSubscribed = false;
                return;
            }

            VivoxService.Instance.LoggedIn -= OnVivoxLoggedIn;
            VivoxService.Instance.LoggedOut -= OnVivoxLoggedOut;
            VivoxService.Instance.ChannelJoined -= OnVivoxChannelJoined;
            VivoxService.Instance.ChannelLeft -= OnVivoxChannelLeft;
            VivoxService.Instance.ParticipantAddedToChannel -= OnVivoxParticipantAdded;
            VivoxService.Instance.ParticipantRemovedFromChannel -= OnVivoxParticipantRemoved;
            _eventsSubscribed = false;
        }

        private async void OnVivoxLoggedIn()
        {
            if (_isShuttingDown)
            {
                return;
            }

            SetStatus("Logged in to Vivox.");
            await JoinProximityChannelInternalAsync();
        }

        private void OnVivoxLoggedOut()
        {
            IsVoiceReady = false;
            _isChannelJoined = false;
            _activeChannelName = null;
            SetStatus("Logged out of Vivox.");
        }

        private void OnVivoxChannelJoined(string channelName)
        {
            if (_isShuttingDown)
            {
                return;
            }

            _activeChannelName = channelName;
            _isChannelJoined = true;
            IsVoiceReady = true;
            _nextPositionUpdateTime = 0f;

            // Sync desired mute state onto the newly joined audio session.
            if (IsMuted)
            {
                VivoxService.Instance?.MuteInputDevice();
            }
            else
            {
                VivoxService.Instance?.UnmuteInputDevice();
            }

            if (VivoxService.Instance != null)
            {
                IsMuted = VivoxService.Instance.IsInputDeviceMuted;
            }

            SetStatus($"Connected to 3D voice channel '{channelName}'.");
        }

        private void OnVivoxChannelLeft(string channelName)
        {
            if (channelName == _activeChannelName)
            {
                _activeChannelName = null;
                _isChannelJoined = false;
                IsVoiceReady = false;
                SetStatus($"Left voice channel '{channelName}'.");
            }
        }

        private void OnVivoxParticipantAdded(VivoxParticipant participant)
        {
            ParticipantAdded?.Invoke(participant);
        }

        private void OnVivoxParticipantRemoved(VivoxParticipant participant)
        {
            ParticipantRemoved?.Invoke(participant);
        }

        private string BuildDisplayName(string requestedDisplayName)
        {
            if (!string.IsNullOrWhiteSpace(requestedDisplayName))
            {
                return requestedDisplayName.Trim();
            }

            string playerId = AuthenticationService.Instance != null && AuthenticationService.Instance.IsSignedIn
                ? AuthenticationService.Instance.PlayerId
                : Guid.NewGuid().ToString("N");

            string suffix = playerId.Length > 6 ? playerId.Substring(0, 6) : playerId;
            return $"{defaultDisplayNamePrefix}-{suffix}";
        }

        private void SetStatus(string message)
        {
            StatusMessage = message;
            StatusChanged?.Invoke(message);
        }

        private static bool WasMuteHotkeyPressedThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && !RivalFirms.TalkBox.IsTyping && Keyboard.current.mKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.M);
#else
            return false;
#endif
        }

        private async Task ShutdownVoiceAsync()
        {
            if (_isShuttingDown)
            {
                return;
            }

            _isShuttingDown = true;
            IsVoiceReady = false;
            _isChannelJoined = false;

            UnsubscribeVivoxEvents();

            var vivox = VivoxService.Instance;
            if (vivox == null)
            {
                return;
            }

            try
            {
                if (vivox.IsLoggedIn)
                {
                    await vivox.LeaveAllChannelsAsync();
                    await vivox.LogoutAsync();
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[VivoxProximityVoiceManager] Exception during voice shutdown: {ex.Message}");
            }
        }

        private void OnApplicationQuit()
        {
            _ = ShutdownVoiceAsync();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            _ = ShutdownVoiceAsync();
        }
    }
}
