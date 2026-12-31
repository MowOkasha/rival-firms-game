using Mirror;
#if !DISABLESTEAMWORKS
using Steamworks;
#endif
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Minimal IMGUI connection and in-game HUD overlay for Rival Firms.
    /// Provides Player Name entry, Host (Local), Join Localhost, Host Steam Lobby,
    /// Join Steam Lobby by ID, Steam Invite/Copy Lobby ID controls,
    /// connected Firm indicator, controls legend, and interaction prompt.
    /// </summary>
    public class ConnectionHud : MonoBehaviour
    {
        public const string PlayerNamePrefKey = "RF_PlayerName";

        [SerializeField] private RivalFirmsNetworkManager networkManager;
        [SerializeField] private SteamLobby steamLobby;
        [SerializeField] private string addressInput = "localhost";

        private string _playerNameInput = string.Empty;
        private string _lobbyIdInput = string.Empty;
        private float _copiedNoticeUntil;

        private GUIStyle _headerStyle;
        private GUIStyle _promptStyle;
        private GUIStyle _firmLabelStyle;
        private GUIStyle _tooltipStyle;

        private void Awake()
        {
            if (networkManager == null)
            {
                networkManager = GetComponent<RivalFirmsNetworkManager>();
            }

            if (steamLobby == null)
            {
                steamLobby = GetComponent<SteamLobby>();
            }
        }

        private void Start()
        {
            if (networkManager == null)
            {
                networkManager = FindAnyObjectByType<RivalFirmsNetworkManager>();
            }

            if (steamLobby == null)
            {
                steamLobby = FindAnyObjectByType<SteamLobby>();
            }

            if (networkManager != null && !string.IsNullOrWhiteSpace(networkManager.networkAddress))
            {
                addressInput = networkManager.networkAddress;
            }

            InitializePlayerName();
        }

        private void InitializePlayerName()
        {
            string defaultName = string.Empty;
#if !DISABLESTEAMWORKS
            if (SteamManager.Initialized)
            {
                string persona = SteamFriends.GetPersonaName();
                if (!string.IsNullOrWhiteSpace(persona))
                {
                    defaultName = persona.Trim();
                }
            }
#endif
            string savedName = PlayerPrefs.GetString(PlayerNamePrefKey, defaultName);
            _playerNameInput = string.IsNullOrWhiteSpace(savedName) ? defaultName : savedName.Trim();
        }

        private void SavePlayerName()
        {
            string trimmed = string.IsNullOrWhiteSpace(_playerNameInput) ? string.Empty : _playerNameInput.Trim();
            if (trimmed.Length > 24)
            {
                trimmed = trimmed.Substring(0, 24);
            }

            _playerNameInput = trimmed;
            PlayerPrefs.SetString(PlayerNamePrefKey, trimmed);
            PlayerPrefs.Save();
        }

        private void EnsureStyles()
        {
            if (_headerStyle == null)
            {
                _headerStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 18,
                    fontStyle = FontStyle.Normal
                };
                UiTheme.ApplyDisplayFont(_headerStyle);
            }

            if (_promptStyle == null)
            {
                _promptStyle = new GUIStyle(GUI.skin.box)
                {
                    fontSize = 14,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                UiTheme.ApplyBodyFont(_promptStyle);
            }

            if (_firmLabelStyle == null)
            {
                _firmLabelStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 14,
                    fontStyle = FontStyle.Bold
                };
                UiTheme.ApplyBodyFont(_firmLabelStyle);
            }

            if (_tooltipStyle == null)
            {
                _tooltipStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 11,
                    wordWrap = true
                };
                _tooltipStyle.normal.textColor = new Color(0.85f, 0.85f, 0.85f, 1f);
                UiTheme.ApplyBodyFont(_tooltipStyle);
            }
        }

        private void OnGUI()
        {
            if (SplashAndTitleScreenUI.Instance != null && SplashAndTitleScreenUI.Instance.IsBlockingConnectionHud)
            {
                return;
            }

            UiTheme.ApplyDefaultSkinFont();
            EnsureStyles();

            if (networkManager == null)
            {
                networkManager = FindAnyObjectByType<RivalFirmsNetworkManager>();
                if (networkManager == null)
                {
                    return;
                }
            }

            bool isConnected = NetworkClient.isConnected || NetworkServer.active;
            if (!isConnected)
            {
                DrawDisconnectedPanel();
            }
            else
            {
                bool terminalFocused =
                    (DeskTerminalUI.Instance != null && DeskTerminalUI.Instance.IsOpen) ||
                    (ITHackerUI.Instance != null && ITHackerUI.Instance.IsOpen);
                if (!terminalFocused)
                {
                    DrawConnectedHud();
                    DrawCrosshairAndPrompt();
                }
            }
        }

        private void DrawDisconnectedPanel()
        {
            const float width = 300f;
            const float height = 548f;
            Rect panelRect = new Rect(16f, 16f, width, height);

            GUI.Box(panelRect, string.Empty);
            GUILayout.BeginArea(new Rect(panelRect.x + 12f, panelRect.y + 10f, width - 24f, height - 20f));

            GUILayout.Label("Rival Firms — Connect", _headerStyle);
            GUILayout.Space(6f);

            if (NetworkClient.active)
            {
                GUILayout.Label($"Connecting to {networkManager.networkAddress}...");
                GUILayout.Space(6f);
                if (GUILayout.Button("Cancel", GUILayout.Height(28f)))
                {
                    networkManager.StopClient();
                }
                GUILayout.EndArea();
                return;
            }

            GUILayout.Label("Player Name:");
            _playerNameInput = GUILayout.TextField(_playerNameInput, 24);
            GUILayout.Space(8f);

            if (GUILayout.Button("Host (Local)", GUILayout.Height(28f)))
            {
                SavePlayerName();
                if (networkManager.UseLocalTransport())
                {
                    networkManager.StartHost();
                }
            }

            GUILayout.Space(8f);
            GUILayout.Label("Server IP / Address:");
            addressInput = GUILayout.TextField(addressInput);

            if (GUILayout.Button("Join Localhost", GUILayout.Height(28f)))
            {
                SavePlayerName();
                if (networkManager.UseLocalTransport())
                {
                    networkManager.networkAddress = string.IsNullOrWhiteSpace(addressInput)
                        ? "localhost"
                        : addressInput.Trim();
                    networkManager.StartClient();
                }
            }

            GUILayout.Space(10f);

            bool steamReady = steamLobby != null && steamLobby.IsSteamAvailable;
            bool prevEnabled = GUI.enabled;
            GUI.enabled = steamReady;

            GUIContent steamButtonContent = new GUIContent(
                "Host Steam Lobby",
                steamReady
                    ? "Create a Friends-Only Steam Lobby via FizzySteamworks."
                    : "Disabled: Steam client is not running or AppID 480 is not initialized.");

            if (GUILayout.Button(steamButtonContent, GUILayout.Height(28f)))
            {
                SavePlayerName();
                steamLobby.HostLobby();
            }

            GUILayout.Space(6f);
            GUILayout.Label("Steam Lobby ID:");
            _lobbyIdInput = GUILayout.TextField(_lobbyIdInput);

            GUIContent joinLobbyButtonContent = new GUIContent(
                "Join Steam Lobby",
                steamReady
                    ? "Join an active Steam Lobby using its 64-bit Lobby ID."
                    : "Disabled: Steam client is not running or AppID 480 is not initialized.");

            if (GUILayout.Button(joinLobbyButtonContent, GUILayout.Height(28f)))
            {
                SavePlayerName();
                steamLobby.JoinLobbyById(_lobbyIdInput);
            }

            GUI.enabled = prevEnabled;

            if (!steamReady)
            {
                GUILayout.Label("Steam unavailable — start Steam client (AppID 480) to enable Steam lobbies.", _tooltipStyle);
            }
            else if (!string.IsNullOrEmpty(GUI.tooltip))
            {
                GUILayout.Label(GUI.tooltip, _tooltipStyle);
            }
            else if (steamLobby != null && !string.IsNullOrEmpty(steamLobby.LastStatusMessage))
            {
                GUILayout.Label(steamLobby.LastStatusMessage, _tooltipStyle);
            }

            GUILayout.Space(8f);
            DrawAudioSettingsSection();

            GUILayout.EndArea();
        }

        private void DrawConnectedHud()
        {
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            bool showSteamControls = networkManager.IsUsingSteamTransport && steamLobby != null;
            bool showPauseControls = local == null || !local.IsCursorLocked;
            const float width = 320f;
            float height = showSteamControls ? 225f : 165f;
            if (showPauseControls)
            {
                height += 136f;
            }
            Rect panelRect = new Rect(16f, 16f, width, height);

            GUI.Box(panelRect, string.Empty);
            GUILayout.BeginArea(new Rect(panelRect.x + 12f, panelRect.y + 10f, width - 24f, height - 20f));

            FirmId firm = local != null ? local.firmId : FirmId.None;

            string firmText = firm == FirmId.None ? "Assigning Firm..." : FirmNames.Get(firm);

            Color prevColor = _firmLabelStyle.normal.textColor;
            _firmLabelStyle.normal.textColor = FirmNames.GetUiTextColor(firm);

            GUILayout.Label($"Your Firm: {firmText}", _firmLabelStyle);
            _firmLabelStyle.normal.textColor = prevColor;

            string mode = NetworkServer.active && NetworkClient.isConnected
                ? "Host"
                : (NetworkServer.active ? "Server" : "Client");
            string transportLabel = networkManager.IsUsingSteamTransport ? "FizzySteamworks" : "KcpTransport";
            GUILayout.Label($"Status: Connected ({mode} / {transportLabel})");

            GUILayout.Space(6f);
            GUILayout.Label("Controls: WASD Move | Shift Sprint | Ctrl/C Crouch");
            GUILayout.Label("E Interact | M Mute Voice | Esc Cursor");

            if (showSteamControls)
            {
                GUILayout.Space(6f);
                bool hasLobbyId = !string.IsNullOrEmpty(steamLobby.CurrentLobbyIdString);
                string lobbyDisplay = hasLobbyId ? steamLobby.CurrentLobbyIdString : "Pending...";
                GUILayout.Label($"Steam Lobby: {lobbyDisplay}", _tooltipStyle);

                GUILayout.BeginHorizontal();
                bool prevEnabled = GUI.enabled;
                GUI.enabled = steamLobby.IsInLobby;
                if (GUILayout.Button("Invite Steam Friends", GUILayout.Height(24f)))
                {
                    steamLobby.OpenInviteOverlay();
                }

                GUI.enabled = hasLobbyId;
                string copyLabel = Time.unscaledTime < _copiedNoticeUntil ? "Copied!" : "Copy Lobby ID";
                if (GUILayout.Button(copyLabel, GUILayout.Height(24f)))
                {
                    GUIUtility.systemCopyBuffer = steamLobby.CurrentLobbyIdString;
                    _copiedNoticeUntil = Time.unscaledTime + 2f;
                }
                GUI.enabled = prevEnabled;
                GUILayout.EndHorizontal();
            }

            GUILayout.Space(6f);
            if (showPauseControls)
            {
                DrawAudioSettingsSection();
                GUILayout.Space(6f);

                GUILayout.BeginHorizontal();
                if (local != null && GUILayout.Button("Resume", GUILayout.Height(24f)))
                {
                    local.SetCursorLocked(true);
                }

                if (GUILayout.Button(NetworkServer.active ? "Stop Host" : "Disconnect", GUILayout.Height(24f)))
                {
                    if (NetworkServer.active && NetworkClient.isConnected)
                    {
                        networkManager.StopHost();
                    }
                    else if (NetworkClient.isConnected)
                    {
                        networkManager.StopClient();
                    }
                    else if (NetworkServer.active)
                    {
                        networkManager.StopServer();
                    }

                    if (steamLobby != null)
                    {
                        steamLobby.LeaveLobby();
                    }
                }
                GUILayout.EndHorizontal();
            }

            GUILayout.EndArea();
        }

        private void DrawAudioSettingsSection()
        {
            OfficeAmbienceAndFoleyManager audioMgr = OfficeAmbienceAndFoleyManager.EnsureInstance();
            GameMusicManager musicMgr = GameMusicManager.EnsureInstance();

            float master = audioMgr.MasterVolume;
            float sfx = audioMgr.SfxVolume;
            float ambience = audioMgr.AmbienceVolume;
            float music = musicMgr != null ? musicMgr.MusicVolume : GameMusicManager.DefaultMusicVolume;

            GUILayout.Label("Audio Volume", _tooltipStyle);

            float newMaster = DrawVolumeSliderRow("Master", master);
            float newSfx = DrawVolumeSliderRow("SFX", sfx);
            float newAmbience = DrawVolumeSliderRow("Ambience", ambience);
            float newMusic = DrawVolumeSliderRow("Music", music);

            if (!Mathf.Approximately(newMaster, master)
                || !Mathf.Approximately(newSfx, sfx)
                || !Mathf.Approximately(newAmbience, ambience))
            {
                audioMgr.SetVolumes(newMaster, newSfx, newAmbience);
            }

            if (musicMgr != null && !Mathf.Approximately(newMusic, music))
            {
                musicMgr.SetMusicVolume(newMusic);
            }
        }

        private float DrawVolumeSliderRow(string label, float value)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, _tooltipStyle, GUILayout.Width(62f));
            float nextValue = GUILayout.HorizontalSlider(value, 0f, 1f);
            GUILayout.Label($"{Mathf.RoundToInt(nextValue * 100f)}%", _tooltipStyle, GUILayout.Width(34f));
            GUILayout.EndHorizontal();
            return nextValue;
        }

        private void DrawCrosshairAndPrompt()
        {
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            if (local == null || !local.IsCursorLocked)
            {
                return;
            }

            float cx = Screen.width * 0.5f;
            float cy = Screen.height * 0.5f;

            GUI.Box(new Rect(cx - 2f, cy - 2f, 4f, 4f), string.Empty);

            if (!string.IsNullOrEmpty(local.HoveredPrompt))
            {
                string prompt = $"[E] {local.HoveredPrompt}";
                GUI.Box(new Rect(cx - 120f, cy + 20f, 240f, 28f), prompt, _promptStyle);
            }
        }
    }
}
