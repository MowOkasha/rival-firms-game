using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// The in-game menu (waiting room before the match, pause menu during it) plus the crosshair and key prompt.
    /// The screens before joining a game are in <see cref="SplashAndTitleScreenUI"/>.
    /// </summary>
    public class ConnectionHud : MonoBehaviour
    {
        public const string PlayerNamePrefKey = "RF_PlayerName";

        [SerializeField] private RivalFirmsNetworkManager networkManager;
        [SerializeField] private SteamLobby steamLobby;

        private readonly List<NetworkedPlayerController> _players = new List<NetworkedPlayerController>();
        private float _nextRosterRefresh;
        private bool _showSettings;
        private float _leaveAskedUntil;
        private bool _greetedLocalPlayer;
        private bool _wasLobby;
        private GUIStyle _promptStyle;
        private Texture2D _crosshairTex;

        private void Awake()
        {
            FindReferences();
        }

        private void Start()
        {
            FindReferences();
        }

        private void FindReferences()
        {
            if (networkManager == null && !TryGetComponent(out networkManager))
            {
                networkManager = FindAnyObjectByType<RivalFirmsNetworkManager>();
            }

            if (steamLobby == null && !TryGetComponent(out steamLobby))
            {
                steamLobby = FindAnyObjectByType<SteamLobby>();
            }
        }

        private static bool InWaitingRoom => MatchLoopManager.Instance != null && MatchLoopManager.Instance.currentPhase == MatchPhase.Lobby;

        /// <summary>True while the menu is on screen: the cursor is free and nothing else is using it.</summary>
        public static bool IsMenuOpen
        {
            get
            {
                NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
                return local != null
                    && !local.IsCursorLocked
                    && !local.IsSeatedLocally
                    && !NetworkedPlayerController.IsAnyUiModalOpen
                    && (MatchLoopManager.Instance == null || MatchLoopManager.Instance.currentPhase != MatchPhase.MatchOver)
                    && (MatchHud.Instance == null || !MatchHud.Instance.IsBoardroomPanelOpen)
                    && (DeskTerminalUI.Instance == null || !DeskTerminalUI.Instance.IsOpen)
                    && (ITHackerUI.Instance == null || !ITHackerUI.Instance.IsOpen)
                    && (SecurityCameraUI.Instance == null || !SecurityCameraUI.Instance.IsOpen)
                    && (EmoteWheelUI.Instance == null || !EmoteWheelUI.Instance.IsOpen)
                    && (PoachOfferUI.Instance == null || !PoachOfferUI.Instance.IsOpen)
                    && (BurnerPhoneUI.Instance == null || !BurnerPhoneUI.Instance.IsOpen)
                    && (ControlsCheatSheetUI.Instance == null || !ControlsCheatSheetUI.Instance.IsOpen)
                    && (TestingSandboxHud.Instance == null || !TestingSandboxHud.Instance.IsOpen);
            }
        }

        private void Update()
        {
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            if (local == null)
            {
                _greetedLocalPlayer = false;
                _wasLobby = false;
                _showSettings = false;
                return;
            }

            // Arriving before the match starts opens the waiting room straight away.
            bool lobby = InWaitingRoom;
            if (!_greetedLocalPlayer && MatchLoopManager.Instance != null)
            {
                _greetedLocalPlayer = true;
                if (lobby)
                {
                    local.SetCursorLocked(false);
                }
            }

            if (_wasLobby && !lobby && IsMenuOpen)
            {
                local.SetCursorLocked(true);
            }

            _wasLobby = lobby;
            if (Time.unscaledTime >= _nextRosterRefresh)
            {
                _nextRosterRefresh = Time.unscaledTime + 0.5f;
                _players.Clear();
                _players.AddRange(FindObjectsByType<NetworkedPlayerController>());
                _players.Sort((a, b) => a.netId.CompareTo(b.netId));
            }
        }

        private void OnGUI()
        {
            if (SplashAndTitleScreenUI.Instance != null && SplashAndTitleScreenUI.Instance.IsBlockingConnectionHud)
            {
                return;
            }

            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            if (networkManager == null || local == null)
            {
                return;
            }

            UiTheme.ApplyDefaultSkinFont();
            if (IsMenuOpen)
            {
                GUI.depth = -50;
                MenuGui.Begin();
                DrawMenu(local);
                MenuPages.DrawInviteCard(steamLobby);
                return;
            }

            if ((DeskTerminalUI.Instance == null || !DeskTerminalUI.Instance.IsOpen)
                && (ITHackerUI.Instance == null || !ITHackerUI.Instance.IsOpen))
            {
                DrawCrosshairAndPrompt(local);
            }

            if (steamLobby != null && steamLobby.PendingInviteLobby != 0UL)
            {
                MenuGui.Begin();
                MenuPages.DrawInviteCard(steamLobby);
            }
        }

        // ------------------------------------------------------------------
        // Waiting room and pause menu
        // ------------------------------------------------------------------

        private void DrawMenu(NetworkedPlayerController local)
        {
            bool lobby = InWaitingRoom;
            bool host = NetworkServer.active;
            const float width = 1180f;
            const float height = 860f;
            MenuGui.Fill(new Rect(0f, 0f, MenuGui.Width, MenuGui.Height), new Color(0.03f, 0.04f, 0.06f, 0.55f));
            Rect sheet = new Rect((MenuGui.Width - width) * 0.5f, (MenuGui.Height - height) * 0.5f + 30f, width, height);
            MenuGui.Sheet(sheet, lobby ? "WAITING ROOM" : "PAUSED", local.firmId == FirmId.FirmB ? MenuGui.Wine : MenuGui.Navy);
            Rect left = new Rect(sheet.x + 36f, sheet.y + 106f, 530f, height - 140f);
            Rect right = new Rect(left.xMax + 48f, left.y, width - 72f - 530f - 48f, left.height);

            DrawRosters(left, local, lobby);

            // Buttons sit at the bottom of the left side.
            float y = left.yMax - 140f;
            bool devTools = host && DevMode.Enabled;
            if (devTools)
            {
                DrawDevTools(new Rect(left.x, y - 66f, left.width, 48f), local, lobby);
            }

            if (lobby && host)
            {
                if (MenuGui.Button(new Rect(left.x, y, left.width, 70f), "Start the first day", MenuGui.ButtonKind.Primary, 28))
                {
                    MatchLoopManager.Instance.ServerStartMatch();
                    local.SetCursorLocked(true);
                }
            }
            else if (MenuGui.Button(new Rect(left.x, y, left.width, 70f), lobby ? "Walk around while you wait" : "Back to work", MenuGui.ButtonKind.Primary, 28))
            {
                local.SetCursorLocked(true);
            }

            float third = (left.width - 24f) / 3f;
            y += 86f;
            if (lobby && host)
            {
                if (MenuGui.Button(new Rect(left.x, y, third, 54f), "Look around", MenuGui.ButtonKind.Secondary, 20))
                {
                    local.SetCursorLocked(true);
                }
            }
            else if (MenuGui.Button(new Rect(left.x, y, third, 54f), "Controls", MenuGui.ButtonKind.Secondary, 20) && ControlsCheatSheetUI.Instance != null)
            {
                ControlsCheatSheetUI.Instance.Open();
            }

            if (MenuGui.Button(new Rect(left.x + third + 12f, y, third, 54f), _showSettings ? "Friends" : "Settings", MenuGui.ButtonKind.Secondary, 20))
            {
                _showSettings = !_showSettings;
            }

            // Two presses, so nobody leaves by accident.
            bool asked = Time.unscaledTime < _leaveAskedUntil;
            string leaveLabel = asked ? "Press again" : host ? "Close office" : "Leave";
            if (MenuGui.Button(new Rect(left.x + (third + 12f) * 2f, y, third, 54f), leaveLabel, MenuGui.ButtonKind.Danger, 20))
            {
                if (asked)
                {
                    _leaveAskedUntil = 0f;
                    Leave();
                    return;
                }

                _leaveAskedUntil = Time.unscaledTime + 3f;
            }

            if (asked)
            {
                string warning = host ? "This ends the game for everyone." : lobby ? "You'll go back to the home screen." : "You can come back with Rejoin until the match ends.";
                MenuGui.Text(new Rect(left.x, y + 58f, left.width, 30f), warning, 17, MenuGui.Wine, anchor: TextAnchor.MiddleRight);
            }

            if (_showSettings)
            {
                MenuGui.Text(new Rect(right.x, right.y, right.width, 40f), "Settings", 32, MenuGui.Ink, MenuGui.Face.Display);
                MenuPages.DrawSettings(new Rect(right.x, right.y + 54f, right.width, right.height - 54f));
            }
            else
            {
                DrawInvites(right);
            }
        }

        private void DrawRosters(Rect r, NetworkedPlayerController local, bool lobby)
        {
            float half = (r.width - 18f) * 0.5f;
            for (int i = 0; i < 2; i++)
            {
                FirmId firm = i == 0 ? FirmId.FirmA : FirmId.FirmB;
                Color brand = i == 0 ? MenuGui.Navy : MenuGui.Wine;
                Rect box = new Rect(r.x + i * (half + 18f), r.y, half, 350f);
                MenuGui.Fill(box, MenuGui.Hex(0xE9E1CE), 6f);
                MenuGui.Fill(new Rect(box.x, box.y, box.width, 46f), brand, 6f);
                MenuGui.Text(new Rect(box.x, box.y + 2f, box.width, 46f), FirmNames.GetUpper(firm), 28, MenuGui.Cream, MenuGui.Face.Display, TextAnchor.MiddleCenter);
                float y = box.y + 56f;
                int count = 0;
                foreach (NetworkedPlayerController player in _players)
                {
                    if (player == null || player.firmId != firm)
                    {
                        continue;
                    }

                    count++;
                    if (count > 6)
                    {
                        break;
                    }

                    string name = player.displayName.Length > 16 ? player.displayName.Substring(0, 15) + "…" : player.displayName;
                    bool me = player == local;
                    if (me)
                    {
                        MenuGui.Fill(new Rect(box.x + 6f, y, box.width - 12f, 44f), new Color(MenuGui.Gold.r, MenuGui.Gold.g, MenuGui.Gold.b, 0.35f), 5f);
                    }

                    MenuGui.Text(new Rect(box.x + 16f, y, box.width - 32f, 44f), name, 20, player.isAway ? MenuGui.InkSoft : MenuGui.Ink, anchor: TextAnchor.MiddleLeft);
                    MenuGui.Text(new Rect(box.x + 16f, y, box.width - 30f, 44f), player.isAway ? "Away" : player.isBot && lobby ? $"Bot · {RoleName(player.role)}" : RoleName(player.role), 15, MenuGui.InkSoft, anchor: TextAnchor.MiddleRight);
                    y += 47f;
                }

                if (count == 0)
                {
                    MenuGui.Text(new Rect(box.x, box.y + 46f, box.width, 240f), "Nobody yet", 20, MenuGui.InkSoft, anchor: TextAnchor.MiddleCenter);
                }
            }

            float belowY = r.y + 364f;
            if (lobby)
            {
                FirmId other = local.firmId == FirmId.FirmA ? FirmId.FirmB : FirmId.FirmA;
                if (NetworkServer.active)
                {
                    DrawBotSettings(new Rect(r.x, belowY + 58f, r.width, 48f));
                }

                if (MenuGui.Button(new Rect(r.x, belowY, r.width, 48f), $"Switch to {FirmNames.Get(other)}", MenuGui.ButtonKind.Secondary, 20))
                {
                    local.CmdSwitchFirm(other);
                }
            }
            else
            {
                MatchLoopManager match = MatchLoopManager.Instance;
                string day = match != null ? $"Day {Mathf.Max(1, match.currentDay)} of {Mathf.Max(1, match.totalDays)}. The game keeps going while this is open." : string.Empty;
                MenuGui.Text(new Rect(r.x, belowY, r.width, 48f), day, 19, MenuGui.InkSoft, anchor: TextAnchor.MiddleCenter);
            }
        }

        /// <summary>Two buttons that step through the choices: how big each team is, and how nasty the bots are.</summary>
        private static void DrawBotSettings(Rect r)
        {
            float half = (r.width - 12f) * 0.5f;
            int size = BotManager.TeamSize;
            string fill = size == 0 ? "Bots: off" : $"Bots: fill to {size} v {size}";
            if (MenuGui.Button(new Rect(r.x, r.y, half, r.height), fill, MenuGui.ButtonKind.Secondary, 19))
            {
                BotManager.TeamSize = size == 0 ? 3 : size >= 6 ? 0 : size + 1;
            }

            bool before = GUI.enabled;
            GUI.enabled = before && size > 0;
            if (MenuGui.Button(new Rect(r.x + half + 12f, r.y, half, r.height), $"Bot skill: {BotManager.Skill}", MenuGui.ButtonKind.Secondary, 19))
            {
                BotManager.Skill = (BotSkill)(((int)BotManager.Skill + 1) % 3);
            }

            GUI.enabled = before;
        }

        private static string RoleName(FirmRole role)
        {
            return role switch
            {
                FirmRole.Boss => "Boss",
                FirmRole.ITHacker => "IT",
                FirmRole.Intern => "Intern",
                _ => "Analyst"
            };
        }

        private static void DrawDevTools(Rect r, NetworkedPlayerController local, bool lobby)
        {
            float half = (r.width - 98f) * 0.5f;
            MenuGui.Text(new Rect(r.x, r.y, 80f, r.height), "DEV", 24, MenuGui.InkSoft, MenuGui.Face.Display, TextAnchor.MiddleLeft);
            if (MenuGui.Button(new Rect(r.x + 60f, r.y, half + 13f, r.height), "Test Double Agent", MenuGui.ButtonKind.Quiet, 19))
            {
                local.CmdDevToggleDoubleAgent();
            }

            bool before = GUI.enabled;
            GUI.enabled = before && !lobby;
            if (MenuGui.Button(new Rect(r.xMax - half - 13f, r.y, half + 13f, r.height), "Skip to next phase", MenuGui.ButtonKind.Quiet, 19))
            {
                MatchLoopManager.Instance.ServerAdvancePhaseNow();
            }

            GUI.enabled = before;
        }

        private void DrawInvites(Rect r)
        {
            bool steamGame = networkManager.IsUsingSteamTransport && steamLobby != null && steamLobby.IsInLobby;
            if (!steamGame)
            {
                MenuGui.Text(new Rect(r.x, r.y, r.width, 40f), "Local test", 32, MenuGui.Ink, MenuGui.Face.Display);
                MenuGui.Text(
                    new Rect(r.x, r.y + 50f, r.width, 160f),
                    NetworkServer.active
                        ? "This office isn't on Steam, so friends can't be invited. Anyone on the same Wi-Fi can join with this address:"
                        : "You joined over the local network.",
                    21, MenuGui.InkSoft, wrap: true);
                if (NetworkServer.active)
                {
                    string address = MenuPages.LocalAddress();
                    Rect box = new Rect(r.x, r.y + 160f, r.width, 74f);
                    MenuGui.Fill(box, Color.white, 6f);
                    MenuGui.Text(new Rect(box.x + 20f, box.y, box.width, box.height), address, 34, MenuGui.Ink, MenuGui.Face.Mono, TextAnchor.MiddleLeft);
                    MenuPages.CopyButton(new Rect(box.xMax - 128f, box.y + 11f, 116f, 52f), "Copy", address);
                }

                return;
            }

            MenuGui.Text(new Rect(r.x, r.y, r.width, 40f), "Invite friends", 32, MenuGui.Ink, MenuGui.Face.Display);
            Rect code = new Rect(r.x, r.y + 50f, r.width, 74f);
            MenuGui.Fill(code, Color.white, 6f);
            MenuGui.Text(new Rect(code.x + 20f, code.y, 90f, code.height), "Code", 20, MenuGui.InkSoft, anchor: TextAnchor.MiddleLeft);
            MenuGui.Text(new Rect(code.x + 84f, code.y, code.width, code.height), steamLobby.JoinCode, 36, MenuGui.Ink, MenuGui.Face.Mono, TextAnchor.MiddleLeft);
            MenuPages.CopyButton(new Rect(code.xMax - 128f, code.y + 11f, 116f, 52f), "Copy", steamLobby.JoinCode);

            bool overlay = steamLobby.IsOverlayAvailable;
            MenuPages.DrawFriends(new Rect(r.x, r.y + 140f, r.width, r.height - 140f - (overlay ? 124f : 58f)), steamLobby, inviting: true);
            if (overlay && MenuGui.Button(new Rect(r.x, r.yMax - 112f, r.width, 50f), "Open Steam's invite window", MenuGui.ButtonKind.Secondary, 20))
            {
                steamLobby.OpenInviteOverlay();
            }

            bool problem = steamLobby.LastStatusIsError && !string.IsNullOrEmpty(steamLobby.LastStatusMessage);
            string note = problem ? steamLobby.LastStatusMessage
                : DevMode.Available ? "Friends need this same build open to get the invite. Steam shows it as Spacewar."
                : "Friends get a Steam message with a button to join.";
            MenuGui.Text(new Rect(r.x, r.yMax - 50f, r.width, 54f), note, 18, problem ? MenuGui.Wine : MenuGui.InkSoft, wrap: true);
        }

        public void Leave()
        {
            if (steamLobby != null)
            {
                steamLobby.LeaveLobby();
                steamLobby.ClearStatus();
            }

            networkManager.LeaveGame();
        }

        // ------------------------------------------------------------------
        // Crosshair and prompt
        // ------------------------------------------------------------------

        /// <summary>Thin ring broken into four arcs.</summary>
        private static Texture2D CreateCrosshair()
        {
            const int size = 48;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - (size - 1) * 0.5f;
                    float dy = y - (size - 1) * 0.5f;
                    float ring = Mathf.Clamp01(2.6f - Mathf.Abs(Mathf.Sqrt(dx * dx + dy * dy) - 19f));
                    bool gap = Mathf.Min(Mathf.Abs(dx), Mathf.Abs(dy)) < 5f;
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, gap ? 0f : ring));
                }
            }

            texture.Apply();
            return texture;
        }

        private void DrawCrosshairAndPrompt(NetworkedPlayerController local)
        {
            if (!local.IsCursorLocked)
            {
                return;
            }

            if (_promptStyle == null)
            {
                _promptStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 16,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                UiTheme.ApplyBodyFont(_promptStyle);
            }

            Matrix4x4 unscaled = GUI.matrix;
            UiTheme.BeginZoom();
            float cx = UiTheme.W * 0.5f;
            float cy = UiTheme.H * 0.5f;
            if (_crosshairTex == null)
            {
                _crosshairTex = CreateCrosshair();
            }

            bool hasTarget = !string.IsNullOrEmpty(local.HoveredPrompt);
            Color previousColor = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, hasTarget ? 1f : 0.55f);
            GUI.DrawTexture(new Rect(cx - 12f, cy - 12f, 24f, 24f), _crosshairTex);
            GUI.color = previousColor;
            if (!hasTarget)
            {
                GUI.matrix = unscaled;
                return;
            }

            // Key cap followed by what it does.
            Vector2 size = _promptStyle.CalcSize(new GUIContent(local.HoveredPrompt));
            float x = cx - (size.x + 34f) * 0.5f;
            Rect key = new Rect(x, cy + 26f, 26f, 26f);
            GUI.color = new Color(0.55f, 0.54f, 0.50f);
            GUI.DrawTexture(new Rect(key.x, key.y + 3f, key.width, key.height), Texture2D.whiteTexture);
            GUI.color = new Color(0.93f, 0.92f, 0.88f);
            GUI.DrawTexture(key, Texture2D.whiteTexture);
            GUI.color = Color.white;
            _promptStyle.normal.textColor = new Color(0.12f, 0.12f, 0.12f);
            GUI.Label(key, "E", _promptStyle);
            Rect text = new Rect(key.xMax + 8f, key.y, size.x + 8f, key.height);
            _promptStyle.normal.textColor = new Color(0f, 0f, 0f, 0.85f);
            GUI.Label(new Rect(text.x + 1.5f, text.y + 1.5f, text.width, text.height), local.HoveredPrompt, _promptStyle);
            _promptStyle.normal.textColor = Color.white;
            GUI.Label(text, local.HoveredPrompt, _promptStyle);
            GUI.color = previousColor;
            GUI.matrix = unscaled;
        }
    }
}
