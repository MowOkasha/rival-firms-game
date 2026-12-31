using System;
using System.Collections.Generic;
using Mirror;
#if !DISABLESTEAMWORKS
using Steamworks;
#endif
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Everything about playing with Steam friends: opening an office (lobby), inviting friends, seeing who is
    /// playing, and joining by invite, friends list or code.
    /// Invites are sent straight from the game, so they work even when the Steam overlay isn't available,
    /// which is normal for a test build that wasn't started from the Steam library.
    /// </summary>
    public class SteamLobby : MonoBehaviour
    {
        private const string HostAddressKey = "HostAddress";
        private const string GameKey = "game";
        private const string GameValue = "stock-and-awe";
        private const string VersionKey = "version";
        private const float FriendRefreshSeconds = 3f;
        private const float InviteCooldownSeconds = 8f;
        private const float JoinTimeoutSeconds = 20f;

        public enum FriendStatus
        {
            /// <summary>In an office of this game that can be joined.</summary>
            InOffice = 0,
            /// <summary>Has the game open but isn't in an office.</summary>
            InMenu = 1,
            Online = 2
        }

        public sealed class Friend
        {
            public ulong Id;
            public string Name;
            public FriendStatus Status;
            public ulong LobbyId;
            public Texture2D Avatar;
        }

        [SerializeField] private RivalFirmsNetworkManager networkManager;
        [SerializeField] private int defaultMaxPlayers = 12;

        private readonly List<Friend> _friends = new List<Friend>();
        private readonly Dictionary<ulong, Texture2D> _avatars = new Dictionary<ulong, Texture2D>();
        private readonly Dictionary<ulong, float> _invitedUntil = new Dictionary<ulong, float>();
        private float _nextFriendRefresh;
        private float _busyUntil;
        private bool _launchLinkChecked;
        private ulong _queuedJoin;

#if !DISABLESTEAMWORKS
        private Callback<LobbyCreated_t> _lobbyCreated;
        private Callback<GameLobbyJoinRequested_t> _joinRequested;
        private Callback<LobbyEnter_t> _lobbyEntered;
        private Callback<LobbyInvite_t> _lobbyInvite;
        private CSteamID _currentLobbyId = CSteamID.Nil;
#endif

        public static SteamLobby Instance { get; private set; }

        /// <summary>Plain-language message for the menus. Empty when there is nothing to say.</summary>
        public string LastStatusMessage { get; private set; } = string.Empty;
        public bool LastStatusIsError { get; private set; }
        public string CurrentLobbyIdString { get; private set; } = string.Empty;

        /// <summary>Short code friends can type to join. Empty when not in a Steam lobby.</summary>
        public string JoinCode => ulong.TryParse(CurrentLobbyIdString, out ulong id) ? LobbyCode.Encode(id) : string.Empty;

        /// <summary>Waiting for Steam to create or open a lobby.</summary>
        public bool IsBusy => Time.unscaledTime < _busyUntil;

        /// <summary>A friend's invite waiting for an answer. Zero when there is none.</summary>
        public ulong PendingInviteLobby { get; private set; }
        public string PendingInviteName { get; private set; } = string.Empty;

        public IReadOnlyList<Friend> Friends => _friends;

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

        public string PersonaName
        {
            get
            {
#if !DISABLESTEAMWORKS
                return SteamManager.Initialized ? SteamFriends.GetPersonaName() : string.Empty;
#else
                return string.Empty;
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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                enabled = false; // the copy that comes with a reloaded office, about to be removed
                return;
            }

            Instance = this;
            if (networkManager == null)
            {
                networkManager = GetComponent<RivalFirmsNetworkManager>();
            }
        }

        private void Start()
        {
            RegisterCallbacks();
        }

        private void Update()
        {
            if (_queuedJoin != 0UL && !IsLeavingGame)
            {
                ulong lobby = _queuedJoin;
                _queuedJoin = 0UL;
                JoinLobby(lobby);
            }

            if (_busyUntil > 0f && Time.unscaledTime >= _busyUntil)
            {
                _busyUntil = 0f;
                if (!NetworkClient.active && !NetworkServer.active)
                {
                    Say("Steam didn't answer in time. Please try again.", true);
                }
            }
        }

        private void OnDestroy()
        {
            if (Instance != this)
            {
                return;
            }

            Instance = null;
#if !DISABLESTEAMWORKS
            LeaveLobby();
            _lobbyCreated?.Dispose();
            _joinRequested?.Dispose();
            _lobbyEntered?.Dispose();
            _lobbyInvite?.Dispose();
            _lobbyCreated = null;
            _joinRequested = null;
            _lobbyEntered = null;
            _lobbyInvite = null;
#endif
            foreach (Texture2D avatar in _avatars.Values)
            {
                Destroy(avatar);
            }

            _avatars.Clear();
        }

        /// <summary>Tries to connect to Steam again, for when it was opened after the game.</summary>
        public bool RetrySteam()
        {
#if !DISABLESTEAMWORKS
            if (!SteamManager.Initialized)
            {
                SteamManager old = FindAnyObjectByType<SteamManager>();
                if (old != null)
                {
                    DestroyImmediate(old);
                }
            }

            RegisterCallbacks();
            if (SteamManager.Initialized)
            {
                ClearStatus();
                return true;
            }
#endif
            Say("Still can't reach Steam. Make sure it's open and you're signed in.", true);
            return false;
        }

        public void ClearStatus()
        {
            LastStatusMessage = string.Empty;
            LastStatusIsError = false;
        }

        public void ReportConnectionLost(string message)
        {
            _busyUntil = 0f;
            LeaveLobby();
            Say(message, true);
        }

        public void ReportProblem(string message)
        {
            Say(message, true);
        }

        /// <summary>After reconnecting straight to the host, go back into the Steam lobby for its code and invites.</summary>
        public void ReturnToLobby(string lobbyId)
        {
#if !DISABLESTEAMWORKS
            if (SteamManager.Initialized && ulong.TryParse(lobbyId, out ulong id) && id != 0UL)
            {
                RegisterCallbacks();
                SteamMatchmaking.JoinLobby(new CSteamID(id));
            }
#endif
        }

        /// <summary>Opens an office that Steam friends can join.</summary>
        public void HostLobby(int maxPlayers = -1)
        {
#if !DISABLESTEAMWORKS
            if (IsBusy || !PrepareSteamTransport())
            {
                return;
            }

            RegisterCallbacks();
            _busyUntil = Time.unscaledTime + JoinTimeoutSeconds;
            Say("Opening your office...");
            SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypeFriendsOnly, maxPlayers > 0 ? maxPlayers : defaultMaxPlayers);
#else
            Say("Steam isn't supported on this computer.", true);
#endif
        }

        /// <summary>Joins with a short code or a full Steam lobby number.</summary>
        public void JoinLobbyById(string codeOrId)
        {
            if (!LobbyCode.TryDecode(codeOrId, out ulong lobbyId))
            {
                Say("That code doesn't look right. It should look like 3F7-K2QX.", true);
                return;
            }

            JoinLobby(lobbyId);
        }

        public void JoinLobby(ulong lobbyId)
        {
#if !DISABLESTEAMWORKS
            if (lobbyId == _currentLobbyId.m_SteamID && lobbyId != 0UL)
            {
                return;
            }

            DeclineInvite();
            if (RejoinService.Instance != null)
            {
                RejoinService.Instance.Stop();
            }

            LeaveCurrentGame();
            if (IsLeavingGame)
            {
                // Finish leaving the old game first.
                _queuedJoin = lobbyId;
                return;
            }

            if (!PrepareSteamTransport())
            {
                return;
            }

            RegisterCallbacks();
            _busyUntil = Time.unscaledTime + JoinTimeoutSeconds;
            Say("Joining...");
            SteamMatchmaking.JoinLobby(new CSteamID(lobbyId));
#else
            Say("Steam isn't supported on this computer.", true);
#endif
        }

        public void AcceptInvite()
        {
            ulong lobby = PendingInviteLobby;
            DeclineInvite();
            if (lobby != 0UL)
            {
                JoinLobby(lobby);
            }
        }

        public void DeclineInvite()
        {
            PendingInviteLobby = 0UL;
            PendingInviteName = string.Empty;
        }

        /// <summary>Sends a Steam invite. The friend sees it in this game if it's open, and in Steam chat.</summary>
        public bool InviteFriend(ulong friendId)
        {
#if !DISABLESTEAMWORKS
            if (!SteamManager.Initialized || _currentLobbyId == CSteamID.Nil || WasJustInvited(friendId))
            {
                return false;
            }

            if (SteamMatchmaking.InviteUserToLobby(_currentLobbyId, new CSteamID(friendId)))
            {
                _invitedUntil[friendId] = Time.unscaledTime + InviteCooldownSeconds;
                return true;
            }

            Say("Steam couldn't send that invite. Please try again.", true);
#endif
            return false;
        }

        public bool WasJustInvited(ulong friendId)
        {
            return _invitedUntil.TryGetValue(friendId, out float until) && Time.unscaledTime < until;
        }

        /// <summary>Steam's own invite window. Only appears when the game was started from Steam.</summary>
        public void OpenInviteOverlay()
        {
#if !DISABLESTEAMWORKS
            if (SteamManager.Initialized && _currentLobbyId != CSteamID.Nil)
            {
                SteamFriends.ActivateGameOverlayInviteDialog(_currentLobbyId);
            }
#endif
        }

        public bool IsOverlayAvailable
        {
            get
            {
#if !DISABLESTEAMWORKS
                return SteamManager.Initialized && SteamUtils.IsOverlayEnabled();
#else
                return false;
#endif
            }
        }

        public void LeaveLobby()
        {
#if !DISABLESTEAMWORKS
            if (_currentLobbyId != CSteamID.Nil && SteamManager.Initialized)
            {
                if (SteamMatchmaking.GetLobbyOwner(_currentLobbyId) == SteamUser.GetSteamID())
                {
                    // Steam would hand the lobby to another member, but the game itself ends with the host.
                    SteamMatchmaking.SetLobbyJoinable(_currentLobbyId, false);
                    SteamMatchmaking.DeleteLobbyData(_currentLobbyId, HostAddressKey);
                }

                SteamMatchmaking.LeaveLobby(_currentLobbyId);
            }

            _currentLobbyId = CSteamID.Nil;
#endif
            CurrentLobbyIdString = string.Empty;
        }

        /// <summary>Call while a friends list is on screen. Updates itself every few seconds.</summary>
        public void RefreshFriends(bool now = false)
        {
            if (!now && Time.unscaledTime < _nextFriendRefresh)
            {
                return;
            }

            _nextFriendRefresh = Time.unscaledTime + FriendRefreshSeconds;
            _friends.Clear();
#if !DISABLESTEAMWORKS
            if (!SteamManager.Initialized)
            {
                return;
            }

            AppId_t thisGame = SteamUtils.GetAppID();
            int count = SteamFriends.GetFriendCount(EFriendFlags.k_EFriendFlagImmediate);
            for (int i = 0; i < count; i++)
            {
                CSteamID id = SteamFriends.GetFriendByIndex(i, EFriendFlags.k_EFriendFlagImmediate);
                if (SteamFriends.GetFriendPersonaState(id) == EPersonaState.k_EPersonaStateOffline)
                {
                    continue;
                }

                Friend friend = new Friend { Id = id.m_SteamID, Name = SteamFriends.GetFriendPersonaName(id), Status = FriendStatus.Online };
                if (SteamFriends.GetFriendGamePlayed(id, out FriendGameInfo_t game) && game.m_gameID.AppID() == thisGame)
                {
                    friend.Status = FriendStatus.InMenu;
                    if (game.m_steamIDLobby.IsValid())
                    {
                        // The test game ID is shared with other developers, so check the lobby is really ours.
                        SteamMatchmaking.RequestLobbyData(game.m_steamIDLobby);
                        if (SteamMatchmaking.GetLobbyData(game.m_steamIDLobby, GameKey) == GameValue)
                        {
                            friend.Status = FriendStatus.InOffice;
                            friend.LobbyId = game.m_steamIDLobby.m_SteamID;
                        }
                    }
                }

                friend.Avatar = GetAvatar(id);
                _friends.Add(friend);
            }

            _friends.Sort((a, b) => a.Status != b.Status
                ? a.Status.CompareTo(b.Status)
                : string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
#endif
        }

        private bool IsLeavingGame => NetworkClient.active || NetworkServer.active || (networkManager != null && networkManager.IsResetting);

        private void Say(string message, bool isError = false)
        {
            LastStatusMessage = message;
            LastStatusIsError = isError;
            if (isError)
            {
                Debug.LogWarning($"[SteamLobby] {message}", this);
            }
        }

#if !DISABLESTEAMWORKS
        private void RegisterCallbacks()
        {
            if (!SteamManager.Initialized || _lobbyCreated != null)
            {
                return;
            }

            _lobbyCreated = Callback<LobbyCreated_t>.Create(OnLobbyCreated);
            _joinRequested = Callback<GameLobbyJoinRequested_t>.Create(OnJoinRequested);
            _lobbyEntered = Callback<LobbyEnter_t>.Create(OnLobbyEntered);
            _lobbyInvite = Callback<LobbyInvite_t>.Create(OnLobbyInvite);
            JoinFromLaunchLink();
        }

        /// <summary>When a friend accepts an invite with the game closed, Steam starts it with "+connect_lobby ID".</summary>
        private void JoinFromLaunchLink()
        {
            if (_launchLinkChecked)
            {
                return;
            }

            _launchLinkChecked = true;
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "+connect_lobby" && ulong.TryParse(args[i + 1], out ulong lobbyId) && lobbyId != 0UL)
                {
                    JoinLobby(lobbyId);
                    return;
                }
            }
        }

        private bool PrepareSteamTransport()
        {
            if (!SteamManager.Initialized)
            {
                Say("Steam isn't running. Open Steam, then try again.", true);
                return false;
            }

            if (networkManager == null)
            {
                networkManager = FindAnyObjectByType<RivalFirmsNetworkManager>();
            }

            if (networkManager == null || !networkManager.UseSteamTransport())
            {
                Say("Couldn't start the Steam connection.", true);
                return false;
            }

            return true;
        }

        private void LeaveCurrentGame()
        {
            LeaveLobby();
            if (networkManager != null)
            {
                networkManager.LeaveGame();
            }
        }

        private void OnLobbyCreated(LobbyCreated_t callback)
        {
            _busyUntil = 0f;
            if (callback.m_eResult != EResult.k_EResultOK)
            {
                Say($"Steam couldn't open an office ({callback.m_eResult}). Please try again.", true);
                return;
            }

            SetCurrentLobby(new CSteamID(callback.m_ulSteamIDLobby));
            SteamMatchmaking.SetLobbyData(_currentLobbyId, HostAddressKey, SteamUser.GetSteamID().ToString());
            SteamMatchmaking.SetLobbyData(_currentLobbyId, GameKey, GameValue);
            SteamMatchmaking.SetLobbyData(_currentLobbyId, VersionKey, Application.version);
            SteamMatchmaking.SetLobbyData(_currentLobbyId, "name", $"{SteamFriends.GetPersonaName()}'s Office");
            networkManager.StartHost();
            ClearStatus();
        }

        private void OnJoinRequested(GameLobbyJoinRequested_t callback)
        {
            JoinLobby(callback.m_steamIDLobby.m_SteamID);
        }

        private void OnLobbyInvite(LobbyInvite_t callback)
        {
            if (callback.m_ulGameID != SteamUtils.GetAppID().m_AppId || callback.m_ulSteamIDLobby == _currentLobbyId.m_SteamID)
            {
                return;
            }

            PendingInviteLobby = callback.m_ulSteamIDLobby;
            PendingInviteName = SteamFriends.GetFriendPersonaName(new CSteamID(callback.m_ulSteamIDUser));
        }

        private void OnLobbyEntered(LobbyEnter_t callback)
        {
            if (NetworkServer.active)
            {
                return;
            }

            CSteamID lobby = new CSteamID(callback.m_ulSteamIDLobby);
            if (NetworkClient.isConnected)
            {
                // Already playing: this is ReturnToLobby after a dropped connection.
                if ((EChatRoomEnterResponse)callback.m_EChatRoomEnterResponse == EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess)
                {
                    SetCurrentLobby(lobby);
                }

                return;
            }

            EChatRoomEnterResponse response = (EChatRoomEnterResponse)callback.m_EChatRoomEnterResponse;
            if (response != EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess)
            {
                _busyUntil = 0f;
                Say(response switch
                {
                    EChatRoomEnterResponse.k_EChatRoomEnterResponseFull => "That office is full.",
                    EChatRoomEnterResponse.k_EChatRoomEnterResponseNotAllowed => "Only the host's Steam friends can join that office.",
                    _ => "That office has closed, or the code is wrong."
                }, true);
                return;
            }

            if (SteamMatchmaking.GetLobbyOwner(lobby) == SteamUser.GetSteamID() && !NetworkClient.active && IsBusy)
            {
                // Our own new lobby: OnLobbyCreated starts the host.
                return;
            }

            SetCurrentLobby(lobby);
            string hostAddress = SteamMatchmaking.GetLobbyData(lobby, HostAddressKey);
            string version = SteamMatchmaking.GetLobbyData(lobby, VersionKey);
            _busyUntil = 0f;
            if (SteamMatchmaking.GetLobbyData(lobby, GameKey) != GameValue || string.IsNullOrEmpty(hostAddress))
            {
                LeaveLobby();
                Say("That office has closed, or the code is wrong.", true);
                return;
            }

            if (version != Application.version)
            {
                LeaveLobby();
                Say($"You have different versions of the game (theirs is {version}, yours is {Application.version}).", true);
                return;
            }

            if (!PrepareSteamTransport())
            {
                LeaveLobby();
                return;
            }

            networkManager.networkAddress = hostAddress;
            networkManager.StartClient();
            Say("Connecting to the host...");
        }

        private void SetCurrentLobby(CSteamID lobby)
        {
            _currentLobbyId = lobby;
            CurrentLobbyIdString = lobby != CSteamID.Nil ? lobby.m_SteamID.ToString() : string.Empty;
        }

        private Texture2D GetAvatar(CSteamID id)
        {
            if (_avatars.TryGetValue(id.m_SteamID, out Texture2D known))
            {
                return known;
            }

            int handle = SteamFriends.GetMediumFriendAvatar(id);
            if (handle <= 0 || !SteamUtils.GetImageSize(handle, out uint width, out uint height) || width == 0 || height == 0)
            {
                return null;
            }

            byte[] pixels = new byte[width * height * 4];
            if (!SteamUtils.GetImageRGBA(handle, pixels, pixels.Length))
            {
                return null;
            }

            // Steam's pictures are stored top row first, Unity's bottom row first.
            byte[] flipped = new byte[pixels.Length];
            int row = (int)width * 4;
            for (int y = 0; y < height; y++)
            {
                Buffer.BlockCopy(pixels, y * row, flipped, ((int)height - 1 - y) * row, row);
            }

            Texture2D avatar = new Texture2D((int)width, (int)height, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            avatar.LoadRawTextureData(flipped);
            avatar.Apply();
            _avatars[id.m_SteamID] = avatar;
            return avatar;
        }
#else
        private void RegisterCallbacks()
        {
        }
#endif
    }
}
