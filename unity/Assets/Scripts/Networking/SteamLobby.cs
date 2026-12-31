using Mirror;
#if !DISABLESTEAMWORKS
using Steamworks;
#endif
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Handles Steamworks.NET lobby hosting and friend-invite joining over FizzySteamworks.
    /// Safely guards all Steam API calls with SteamManager.Initialized so local offline
    /// development never throws when the Steam client is not running.
    /// </summary>
    public class SteamLobby : MonoBehaviour
    {
        private const string HostAddressKey = "HostAddress";

        [SerializeField] private RivalFirmsNetworkManager networkManager;
        [SerializeField] private int defaultMaxPlayers = 12;

#if !DISABLESTEAMWORKS
        private Callback<LobbyCreated_t> _lobbyCreated;
        private Callback<GameLobbyJoinRequested_t> _joinRequested;
        private Callback<LobbyEnter_t> _lobbyEntered;
        private CSteamID _currentLobbyId = CSteamID.Nil;
#endif

        public string LastStatusMessage { get; private set; } = string.Empty;
        public string CurrentLobbyIdString { get; private set; } = string.Empty;

        public bool IsSteamAvailable
        {
            get
            {
#if !DISABLESTEAMWORKS
                return SteamManager.Initialized;
#else
                return false;
#endif
            }
        }

        public bool IsInLobby
        {
            get
            {
#if !DISABLESTEAMWORKS
                return _currentLobbyId != CSteamID.Nil;
#else
                return false;
#endif
            }
        }

        private void Awake()
        {
            if (networkManager == null)
            {
                networkManager = GetComponent<RivalFirmsNetworkManager>();
            }
        }

        private void Start()
        {
            if (networkManager == null)
            {
                networkManager = FindAnyObjectByType<RivalFirmsNetworkManager>();
            }

#if !DISABLESTEAMWORKS
            if (!SteamManager.Initialized)
            {
                LastStatusMessage = "Steam client not initialized.";
                return;
            }

            _lobbyCreated = Callback<LobbyCreated_t>.Create(OnLobbyCreated);
            _joinRequested = Callback<GameLobbyJoinRequested_t>.Create(OnJoinRequested);
            _lobbyEntered = Callback<LobbyEnter_t>.Create(OnLobbyEntered);
            LastStatusMessage = "Steam ready.";
#else
            LastStatusMessage = "Steamworks disabled on this platform.";
#endif
        }

        private void OnDestroy()
        {
#if !DISABLESTEAMWORKS
            LeaveLobby();
            _lobbyCreated?.Dispose();
            _joinRequested?.Dispose();
            _lobbyEntered?.Dispose();
            _lobbyCreated = null;
            _joinRequested = null;
            _lobbyEntered = null;
#endif
        }

        /// <summary>
        /// Creates a Friends-Only Steam lobby and starts hosting over FizzySteamworks.
        /// </summary>
        public void HostLobby(int maxPlayers = -1)
        {
#if !DISABLESTEAMWORKS
            if (!SteamManager.Initialized)
            {
                LastStatusMessage = "Cannot host Steam lobby: Steam is not running.";
                Debug.LogWarning($"[SteamLobby] {LastStatusMessage}", this);
                return;
            }

            if (networkManager == null)
            {
                networkManager = FindAnyObjectByType<RivalFirmsNetworkManager>();
            }

            if (networkManager == null || !networkManager.UseSteamTransport())
            {
                LastStatusMessage = "Failed to activate FizzySteamworks transport.";
                return;
            }

            int capacity = maxPlayers > 0 ? maxPlayers : defaultMaxPlayers;
            LastStatusMessage = "Creating Steam lobby...";
            SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypeFriendsOnly, capacity);
#else
            LastStatusMessage = "Steamworks is disabled on this platform.";
            Debug.LogWarning($"[SteamLobby] {LastStatusMessage}", this);
#endif
        }

        /// <summary>
        /// Opens the Steam Friends invite dialog for the active lobby.
        /// </summary>
        public void OpenInviteOverlay()
        {
#if !DISABLESTEAMWORKS
            if (!SteamManager.Initialized)
            {
                LastStatusMessage = "Cannot open invite overlay: Steam is not running.";
                Debug.LogWarning($"[SteamLobby] {LastStatusMessage}", this);
                return;
            }

            if (_currentLobbyId == CSteamID.Nil)
            {
                LastStatusMessage = "Cannot open invite overlay: not currently in a Steam lobby.";
                Debug.LogWarning($"[SteamLobby] {LastStatusMessage}", this);
                return;
            }

            SteamFriends.ActivateGameOverlayInviteDialog(_currentLobbyId);
            LastStatusMessage = "Opened Steam invite overlay.";
#else
            LastStatusMessage = "Steamworks is disabled on this platform.";
            Debug.LogWarning($"[SteamLobby] {LastStatusMessage}", this);
#endif
        }

        /// <summary>
        /// Joins a Steam lobby directly by its numeric 64-bit Steam Lobby ID.
        /// </summary>
        public void JoinLobbyById(string lobbyIdText)
        {
#if !DISABLESTEAMWORKS
            if (!SteamManager.Initialized)
            {
                LastStatusMessage = "Cannot join Steam lobby: Steam is not running.";
                Debug.LogWarning($"[SteamLobby] {LastStatusMessage}", this);
                return;
            }

            string trimmed = string.IsNullOrWhiteSpace(lobbyIdText) ? string.Empty : lobbyIdText.Trim();
            if (!ulong.TryParse(trimmed, out ulong parsedId) || parsedId == 0UL)
            {
                LastStatusMessage = "Invalid Steam Lobby ID. Enter a numeric Steam Lobby ID.";
                Debug.LogWarning($"[SteamLobby] {LastStatusMessage}", this);
                return;
            }

            if (networkManager == null)
            {
                networkManager = FindAnyObjectByType<RivalFirmsNetworkManager>();
            }

            if (networkManager == null || !networkManager.UseSteamTransport())
            {
                LastStatusMessage = "Failed to activate FizzySteamworks transport.";
                Debug.LogWarning($"[SteamLobby] {LastStatusMessage}", this);
                return;
            }

            LastStatusMessage = $"Joining Steam lobby {parsedId}...";
            SteamMatchmaking.JoinLobby(new CSteamID(parsedId));
#else
            LastStatusMessage = "Steamworks is disabled on this platform.";
            Debug.LogWarning($"[SteamLobby] {LastStatusMessage}", this);
#endif
        }

        /// <summary>
        /// Leaves the current Steam lobby if joined.
        /// </summary>
        public void LeaveLobby()
        {
#if !DISABLESTEAMWORKS
            if (_currentLobbyId != CSteamID.Nil && SteamManager.Initialized)
            {
                SteamMatchmaking.LeaveLobby(_currentLobbyId);
            }

            _currentLobbyId = CSteamID.Nil;
#endif
            CurrentLobbyIdString = string.Empty;
        }

#if !DISABLESTEAMWORKS
        private void OnLobbyCreated(LobbyCreated_t callback)
        {
            if (callback.m_eResult != EResult.k_EResultOK)
            {
                LastStatusMessage = $"Steam lobby creation failed ({callback.m_eResult}).";
                Debug.LogError($"[SteamLobby] {LastStatusMessage}", this);
                return;
            }

            if (networkManager == null)
            {
                networkManager = FindAnyObjectByType<RivalFirmsNetworkManager>();
            }

            if (networkManager == null)
            {
                Debug.LogError("[SteamLobby] RivalFirmsNetworkManager not found.", this);
                return;
            }

            _currentLobbyId = new CSteamID(callback.m_ulSteamIDLobby);
            CurrentLobbyIdString = _currentLobbyId != CSteamID.Nil
                ? _currentLobbyId.m_SteamID.ToString()
                : string.Empty;
            networkManager.StartHost();

            SteamMatchmaking.SetLobbyData(
                _currentLobbyId,
                HostAddressKey,
                SteamUser.GetSteamID().ToString());

            SteamMatchmaking.SetLobbyData(
                _currentLobbyId,
                "name",
                $"{SteamFriends.GetPersonaName()}'s Rival Firms Office");

            LastStatusMessage = "Steam lobby created.";
        }

        private void OnJoinRequested(GameLobbyJoinRequested_t callback)
        {
            if (!SteamManager.Initialized)
            {
                return;
            }

            LastStatusMessage = "Joining Steam lobby...";
            SteamMatchmaking.JoinLobby(callback.m_steamIDLobby);
        }

        private void OnLobbyEntered(LobbyEnter_t callback)
        {
            _currentLobbyId = new CSteamID(callback.m_ulSteamIDLobby);
            CurrentLobbyIdString = _currentLobbyId != CSteamID.Nil
                ? _currentLobbyId.m_SteamID.ToString()
                : string.Empty;

            if (NetworkServer.active)
            {
                return;
            }

            if (networkManager == null)
            {
                networkManager = FindAnyObjectByType<RivalFirmsNetworkManager>();
            }

            if (networkManager == null || !networkManager.UseSteamTransport())
            {
                LastStatusMessage = "Failed to switch to FizzySteamworks for lobby join.";
                return;
            }

            string hostAddress = SteamMatchmaking.GetLobbyData(_currentLobbyId, HostAddressKey);
            if (string.IsNullOrEmpty(hostAddress))
            {
                LastStatusMessage = "Steam lobby missing HostAddress.";
                Debug.LogError($"[SteamLobby] {LastStatusMessage}", this);
                return;
            }

            networkManager.networkAddress = hostAddress;
            networkManager.StartClient();
            LastStatusMessage = "Connecting to Steam host...";
        }
#endif
    }
}
