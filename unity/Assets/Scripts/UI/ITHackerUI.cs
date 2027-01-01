using System;
using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RivalFirms
{
    /// <summary>
    /// Interactive IT / Hacker Server Room Terminal UI (IMGUI), a Retro Windows 95 / Corporate OS desktop
    /// drawn onto the glass of the 3D monitor. Hacks run on the server in HackSessionController.
    /// App 1 (NetSec.exe): Network Defense &amp; Header Scan (Power, Firewall, Backdoor Alarm, Intrusion Trace &amp; Kick, Flagged Email Verification).
    /// App 2 (RivalHack.exe): Rival Network Hack (Timed breach progress bar + 2-button hex calibration minigame -> Live Rival Inbox, Portfolio spy &amp; Scandal Audit).
    /// </summary>
    public class ITHackerUI : MonoBehaviour
    {
        private enum TerminalTab
        {
            NetworkDefense = 0,
            RivalHack = 1
        }

        public static ITHackerUI Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        public bool IsOpen { get; private set; }

        private FirmId _activeFirm = FirmId.None;
        private TerminalTab _activeTab = TerminalTab.NetworkDefense;
        private TerminalTab _pendingTab = TerminalTab.NetworkDefense;
        private bool _pendingClose;
        private bool _drawingIdle;
        private MonitorScreen _monitor;
        private RenderTexture _liveTexture;

        private Vector2 _defenseScrollPos;
        private Vector2 _rivalInboxScrollPos;

        private NetworkedPlayerController _subscribedPlayer;
        private string _feedbackMessage = string.Empty;
        private bool _feedbackSuccess = true;
        private float _feedbackExpiresAt;

        // Cached IMGUI textures (created lazily on first OnGUI, destroyed in OnDestroy)
        private bool _stylesInitialized;
        private Texture2D _wallpaperFirmATex;
        private Texture2D _wallpaperFirmBTex;
        private Texture2D _winBodyTex;
        private Texture2D _winContentBgTex;
        private Texture2D _cardBgTex;
        private Texture2D _bevelWhiteTex;
        private Texture2D _bevelDarkTex;
        private Texture2D _bevelMidTex;
        private Texture2D _titleBarNavyTex;
        private Texture2D _titleBarPurpleTex;
        private Texture2D _taskbarBgTex;
        private Texture2D _taskbarBtnTex;
        private Texture2D _taskbarActiveTex;
        private Texture2D _iconNetSecTex;
        private Texture2D _iconRivalHackTex;
        private Texture2D _iconStandUpTex;
        private Texture2D _iconSelectedBgTex;
        private Texture2D _badgeRedTex;
        private Texture2D _actionBtnTex;
        private Texture2D _dangerBtnTex;
        private Texture2D _alertBgTex;
        private Texture2D _progressBgTex;
        private Texture2D _progressFillTex;
        private Texture2D _feedbackOkTex;
        private Texture2D _feedbackErrTex;

        // Cached IMGUI styles
        private GUIStyle _bezelBrandStyle;
        private GUIStyle _winTitleStyle;
        private GUIStyle _closeBtnStyle;
        private GUIStyle _desktopIconGlyphStyle;
        private GUIStyle _desktopIconLabelStyle;
        private GUIStyle _desktopBadgeStyle;
        private GUIStyle _taskbarStartStyle;
        private GUIStyle _taskbarTabStyle;
        private GUIStyle _taskbarHintStyle;
        private GUIStyle _taskbarClockStyle;
        private GUIStyle _subHeaderStyle;
        private GUIStyle _sectionStyle;
        private GUIStyle _alertSectionStyle;
        private GUIStyle _cardStyle;
        private GUIStyle _paneStyle;
        private GUIStyle _bodyStyle;
        private GUIStyle _metaStyle;
        private GUIStyle _badgeStyle;
        private GUIStyle _actionBtnStyle;
        private GUIStyle _dangerBtnStyle;
        private GUIStyle _alertBannerStyle;
        private GUIStyle _feedbackOkStyle;
        private GUIStyle _feedbackErrStyle;
        private GUIStyle _hexPromptStyle;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
        }

        private void OnDestroy()
        {
            UnsubscribePlayerFeedback();
            DetachMonitor();

            if (Instance == this)
            {
                Instance = null;
            }

            DestroyTexture(ref _wallpaperFirmATex);
            DestroyTexture(ref _wallpaperFirmBTex);
            DestroyTexture(ref _winBodyTex);
            DestroyTexture(ref _winContentBgTex);
            DestroyTexture(ref _cardBgTex);
            DestroyTexture(ref _bevelWhiteTex);
            DestroyTexture(ref _bevelDarkTex);
            DestroyTexture(ref _bevelMidTex);
            DestroyTexture(ref _titleBarNavyTex);
            DestroyTexture(ref _titleBarPurpleTex);
            DestroyTexture(ref _taskbarBgTex);
            DestroyTexture(ref _taskbarBtnTex);
            DestroyTexture(ref _taskbarActiveTex);
            DestroyTexture(ref _iconNetSecTex);
            DestroyTexture(ref _iconRivalHackTex);
            DestroyTexture(ref _iconStandUpTex);
            DestroyTexture(ref _iconSelectedBgTex);
            DestroyTexture(ref _badgeRedTex);
            DestroyTexture(ref _actionBtnTex);
            DestroyTexture(ref _dangerBtnTex);
            DestroyTexture(ref _alertBgTex);
            DestroyTexture(ref _progressBgTex);
            DestroyTexture(ref _progressFillTex);
            DestroyTexture(ref _feedbackOkTex);
            DestroyTexture(ref _feedbackErrTex);
        }

        private void Update()
        {
            if (!IsOpen)
            {
                return;
            }

            if (!NetworkClient.isConnected && !NetworkServer.active)
            {
                Close(relockCursor: false);
                return;
            }

            EnsurePlayerFeedbackSubscription();

            // A cut breaker kills the terminal even while someone is using it.
            if (FirmSystemsManager.Instance != null && FirmSystemsManager.Instance.IsPowerCut(_activeFirm))
            {
                Close(relockCursor: true);
                return;
            }

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                Close(relockCursor: true);
            }
        }

        public void Open(FirmId firm, MonitorScreen monitor = null)
        {
            AttachMonitor(monitor);
            _activeFirm = firm;
            _activeTab = TerminalTab.NetworkDefense;
            _pendingTab = TerminalTab.NetworkDefense;
            _pendingClose = false;
            IsOpen = true;
            NetworkedPlayerController.IsAnyUiModalOpen = true;

            EnsurePlayerFeedbackSubscription();

            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            if (local != null)
            {
                local.SetCursorLocked(false);
            }
        }

        public void Close(bool relockCursor = true)
        {
            IsOpen = false;
            _pendingClose = false;
            NetworkedPlayerController.IsAnyUiModalOpen = false;
            DetachMonitor();
            Disconnect();

            if (relockCursor)
            {
                NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
                if (local != null)
                {
                    if (local.IsSeatedLocally)
                    {
                        local.ExitSeatedComputerMode();
                    }
                    else
                    {
                        local.SetCursorLocked(true);
                    }
                }
            }
        }

        private static HackSessionController Hack
        {
            get
            {
                NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
                return local != null ? local.GetComponent<HackSessionController>() : null;
            }
        }

        private static void Disconnect()
        {
            HackSessionController hack = Hack;
            if (hack != null && hack.Phase != HackPhase.Idle && NetworkClient.active)
            {
                hack.CmdDisconnect();
            }
        }

        private FirmId GetRivalFirm()
        {
            return _activeFirm == FirmId.FirmA ? FirmId.FirmB : FirmId.FirmA;
        }

        private void EnsurePlayerFeedbackSubscription()
        {
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            if (local == _subscribedPlayer)
            {
                return;
            }

            UnsubscribePlayerFeedback();
            if (local != null)
            {
                _subscribedPlayer = local;
                _subscribedPlayer.OnTradeFeedback += ShowFeedback;
            }
        }

        private void UnsubscribePlayerFeedback()
        {
            if (_subscribedPlayer != null)
            {
                _subscribedPlayer.OnTradeFeedback -= ShowFeedback;
                _subscribedPlayer = null;
            }
        }

        private void ShowFeedback(bool success, string message)
        {
            _feedbackSuccess = success;
            _feedbackMessage = message ?? string.Empty;
            _feedbackExpiresAt = Time.unscaledTime + 5f;
        }

        private void OnGUI()
        {
            if (!IsOpen)
            {
                return;
            }

            // Apply tab/close changes at the start of Layout so Layout & Repaint draw identical controls.
            if (Event.current.type == EventType.Layout)
            {
                _activeTab = _pendingTab;
                if (_pendingClose)
                {
                    Close(relockCursor: true);
                    return;
                }
            }

            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
            {
                _pendingClose = true;
                Event.current.Use();
            }

            UiTheme.ApplyDefaultSkinFont();

            if (_monitor != null && _liveTexture != null)
            {
                if (Event.current.type == EventType.Layout)
                {
                    RenderTexture before = _liveTexture;
                    MonitorGui.EnsureTexture(ref _liveTexture, _monitor.Aspect, "LiveMonitorSession");
                    if (_liveTexture != before)
                    {
                        _monitor.SetLiveTexture(_liveTexture);
                    }
                }

                NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
                Rect glass = MonitorGui.Begin(_liveTexture, _monitor.Aspect, _monitor, local != null ? local.ViewCamera : null);
                DrawDesktop(glass);
                MonitorGui.End(_liveTexture);
                return;
            }

            // Terminals without a 3D monitor fall back to a plain window.
            float height = Mathf.Clamp(Screen.height * 0.84f, 520f, 860f);
            float width = Mathf.Min(Screen.width - 120f, height * 1.24f);
            DrawDesktop(new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height));
        }

        private void AttachMonitor(MonitorScreen monitor)
        {
            DetachMonitor();
            if (monitor == null || monitor.mainScreen == null)
            {
                return;
            }

            _monitor = monitor;
            _liveTexture = MonitorGui.CreateTexture(monitor.Aspect, "LiveMonitorSession");
            _monitor.SetLiveTexture(_liveTexture);
        }

        private void DetachMonitor()
        {
            if (_monitor != null)
            {
                _monitor.SetLiveTexture(null);
                _monitor = null;
            }

            if (_liveTexture != null)
            {
                _liveTexture.Release();
                Destroy(_liveTexture);
                _liveTexture = null;
            }
        }

        /// <summary>Draws the unattended defense desktop. Never shows mail or messages.</summary>
        public void DrawIdle(Rect screenRect, FirmId firm)
        {
            (FirmId activeFirm, TerminalTab tab, TerminalTab pendingTab, bool pendingClose, Vector2 scroll, string message) =
                (_activeFirm, _activeTab, _pendingTab, _pendingClose, _defenseScrollPos, _feedbackMessage);

            _activeFirm = firm;
            _activeTab = TerminalTab.NetworkDefense;
            _defenseScrollPos = Vector2.zero;
            _feedbackMessage = string.Empty;
            _drawingIdle = true;

            DrawDesktop(screenRect);

            _drawingIdle = false;
            (_activeFirm, _activeTab, _pendingTab, _pendingClose, _defenseScrollPos, _feedbackMessage) =
                (activeFirm, tab, pendingTab, pendingClose, scroll, message);
        }

        private void DrawDesktop(Rect screenRect)
        {
            EnsureStyles();
            bool isColdman = _activeFirm == FirmId.FirmB;
            GUI.DrawTexture(screenRect, isColdman ? _wallpaperFirmBTex : _wallpaperFirmATex);

            // 4. Desktop work area & bottom taskbar (32px tall)
            const float taskbarH = 32f;
            Rect desktopAreaRect = new Rect(screenRect.x, screenRect.y, screenRect.width, screenRect.height - taskbarH);
            Rect taskbarRect = new Rect(screenRect.x, screenRect.yMax - taskbarH, screenRect.width, taskbarH);

            int flaggedCount = CountFlaggedEmails(_activeFirm);

            // 5. Left Desktop Icons Column (86px wide)
            DrawDesktopIcons(desktopAreaRect, flaggedCount);

            // 6. Active Application Window (classic Win95 beveled window)
            const float iconColWidth = 86f;
            Rect appWindowRect = new Rect(
                desktopAreaRect.x + iconColWidth + 10f,
                desktopAreaRect.y + 10f,
                desktopAreaRect.width - iconColWidth - 20f,
                desktopAreaRect.height - 20f);
            if (_drawingIdle)
            {
                MonitorGui.DrawFirmLogo(appWindowRect, _activeFirm);
            }
            else
            {
                DrawApplicationWindow(appWindowRect, flaggedCount);
            }

            // 7. Classic Bottom Taskbar
            DrawTaskbar(taskbarRect, flaggedCount);
        }

        private void DrawDesktopIcons(Rect desktopAreaRect, int flaggedCount)
        {
            float colX = desktopAreaRect.x + 6f;
            float colY = desktopAreaRect.y + 12f;
            const float slotW = 78f;
            const float slotH = 74f;
            const float slotGap = 10f;

            if (DrawDesktopIcon(
                    new Rect(colX, colY, slotW, slotH),
                    "SEC",
                    "NetSec.exe",
                    _iconNetSecTex,
                    _activeTab == TerminalTab.NetworkDefense,
                    flaggedCount))
            {
                _pendingTab = TerminalTab.NetworkDefense;
            }

            if (DrawDesktopIcon(
                    new Rect(colX, colY + (slotH + slotGap), slotW, slotH),
                    ">_",
                    "RivalHack.exe",
                    _iconRivalHackTex,
                    _activeTab == TerminalTab.RivalHack,
                    0))
            {
                _pendingTab = TerminalTab.RivalHack;
            }

            if (DrawDesktopIcon(
                    new Rect(colX, colY + (slotH + slotGap) * 2f, slotW, slotH),
                    "OFF",
                    "StandUp.exe",
                    _iconStandUpTex,
                    false,
                    0))
            {
                _pendingClose = true;
            }
        }

        private bool DrawDesktopIcon(Rect slotRect, string glyph, string label, Texture2D iconBg, bool isSelected, int badgeCount)
        {
            bool clicked = GUI.Button(slotRect, GUIContent.none, GUIStyle.none);

            if (isSelected)
            {
                GUI.DrawTexture(slotRect, _iconSelectedBgTex);
            }

            const float iconSize = 40f;
            Rect iconRect = new Rect(slotRect.x + (slotRect.width - iconSize) * 0.5f, slotRect.y + 4f, iconSize, iconSize);
            GUI.DrawTexture(iconRect, iconBg);
            DrawBevel(iconRect, _bevelWhiteTex, _bevelDarkTex, 2f);
            GUI.Label(iconRect, glyph, _desktopIconGlyphStyle);

            if (badgeCount > 0)
            {
                string badgeText = badgeCount > 99 ? "99+" : badgeCount.ToString();
                Rect badgeRect = new Rect(iconRect.xMax - 16f, iconRect.y - 4f, 22f, 16f);
                GUI.DrawTexture(badgeRect, _badgeRedTex);
                GUI.Label(badgeRect, badgeText, _desktopBadgeStyle);
            }

            Rect labelRect = new Rect(slotRect.x, iconRect.yMax + 3f, slotRect.width, 22f);
            GUI.Label(labelRect, label, _desktopIconLabelStyle);

            return clicked;
        }

        private void DrawApplicationWindow(Rect winRect, int flaggedCount)
        {
            // Light silver-gray window body (#D4D0C8) with classic 3D Win95 bevel borders
            GUI.DrawTexture(winRect, _winBodyTex);
            DrawBevel(winRect, _bevelWhiteTex, _bevelDarkTex, 2f);
            DrawBevel(
                new Rect(winRect.x + 2f, winRect.y + 2f, winRect.width - 4f, winRect.height - 4f),
                _winBodyTex,
                _bevelMidTex,
                1f);

            // Bold classic title bar (#000080 navy for NetSec, #6A1B9A purple for RivalHack)
            const float titleH = 28f;
            Rect titleRect = new Rect(winRect.x + 4f, winRect.y + 4f, winRect.width - 8f, titleH);
            bool isDefense = _activeTab == TerminalTab.NetworkDefense;
            GUI.DrawTexture(titleRect, isDefense ? _titleBarNavyTex : _titleBarPurpleTex);

            string firmLabel = _activeFirm == FirmId.None ? "CORPORATE" : FirmNames.GetUpper(_activeFirm);
            string appTitle = isDefense
                ? $"NetSec.exe — {firmLabel} NETWORK DEFENSE ({flaggedCount} FLAGGED)"
                : $"RivalHack.exe — {firmLabel} OFFENSIVE SUITE";

            Rect titleTextRect = new Rect(titleRect.x + 8f, titleRect.y, titleRect.width - 36f, titleRect.height);
            GUI.Label(titleTextRect, appTitle, _winTitleStyle);

            // Classic raised silver [X] close button on the right
            Rect closeRect = new Rect(titleRect.xMax - 24f, titleRect.y + 4f, 20f, 20f);
            GUI.DrawTexture(closeRect, _taskbarBtnTex);
            DrawBevel(closeRect, _bevelWhiteTex, _bevelDarkTex, 1.5f);
            if (GUI.Button(closeRect, "X", _closeBtnStyle))
            {
                _pendingClose = true;
            }

            // Interior area below title bar
            Rect innerRect = new Rect(
                winRect.x + 8f,
                titleRect.yMax + 6f,
                winRect.width - 16f,
                winRect.height - titleH - 16f);

            GUILayout.BeginArea(innerRect);

            GUILayout.BeginHorizontal();
            GUILayout.Label(
                isDefense ? "MODULE: DEFENSE & HEADER SCAN" : $"MODULE: RIVAL INTRUSION ({FirmNames.GetUpper(GetRivalFirm())})",
                _metaStyle);
            GUILayout.FlexibleSpace();
            GUILayout.Label("NETSEC OS v4.2", _subHeaderStyle);
            GUILayout.EndHorizontal();

            GUILayout.Space(4f);

            if (!string.IsNullOrEmpty(_feedbackMessage) && Time.unscaledTime < _feedbackExpiresAt)
            {
                GUILayout.Label(_feedbackMessage, _feedbackSuccess ? _feedbackOkStyle : _feedbackErrStyle, GUILayout.Height(24f));
                GUILayout.Space(5f);
            }

            // Sunken light/white content pane (#F8F7F2)
            GUILayout.BeginVertical(_paneStyle, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            if (_activeTab == TerminalTab.NetworkDefense)
            {
                DrawNetworkDefenseTab();
            }
            else
            {
                DrawRivalHackTab();
            }
            GUILayout.EndVertical();
            if (Event.current.type == EventType.Repaint)
            {
                DrawBevel(GUILayoutUtility.GetLastRect(), _bevelMidTex, _bevelWhiteTex, 2f);
            }

            GUILayout.EndArea();
        }

        private void DrawTaskbar(Rect taskbarRect, int flaggedCount)
        {
            GUI.DrawTexture(taskbarRect, _taskbarBgTex);
            GUI.DrawTexture(new Rect(taskbarRect.x, taskbarRect.y, taskbarRect.width, 2f), _bevelWhiteTex);

            // [Start] button (stands up / closes terminal)
            Rect startRect = new Rect(taskbarRect.x + 4f, taskbarRect.y + 4f, 68f, taskbarRect.height - 8f);
            GUI.DrawTexture(startRect, _taskbarBtnTex);
            DrawBevel(startRect, _bevelWhiteTex, _bevelDarkTex, 1.5f);
            if (GUI.Button(startRect, "Start", _taskbarStartStyle))
            {
                _pendingClose = true;
            }

            // Active app window tab pill
            string activePillText = _activeTab == TerminalTab.NetworkDefense
                ? $"NetSec.exe ({flaggedCount})"
                : "RivalHack.exe";
            Rect tabPillRect = new Rect(startRect.xMax + 8f, taskbarRect.y + 4f, 142f, taskbarRect.height - 8f);
            GUI.DrawTexture(tabPillRect, _taskbarActiveTex);
            DrawBevel(tabPillRect, _bevelDarkTex, _bevelWhiteTex, 1.5f);
            GUI.Label(tabPillRect, activePillText, _taskbarTabStyle);

            // Clock tray on the far right
            string clockText = GetTaskbarClockText();
            const float clockW = 92f;
            Rect clockRect = new Rect(taskbarRect.xMax - clockW - 5f, taskbarRect.y + 4f, clockW, taskbarRect.height - 8f);
            GUI.DrawTexture(clockRect, _taskbarBgTex);
            DrawBevel(clockRect, _bevelMidTex, _bevelWhiteTex, 1.5f);
            GUI.Label(clockRect, clockText, _taskbarClockStyle);

            // Status hint text between active tab pill and clock
            Rect hintRect = new Rect(tabPillRect.xMax + 10f, taskbarRect.y + 4f, clockRect.x - tabPillRect.xMax - 18f, taskbarRect.height - 8f);
            if (hintRect.width > 90f)
            {
                GUI.Label(hintRect, "Hold [Right-Click] to look around", _taskbarHintStyle);
            }
        }

        private static string GetTaskbarClockText()
        {
            MatchLoopManager match = MatchLoopManager.Instance;
            if (match != null && (match.currentPhase == MatchPhase.Workday || match.currentPhase == MatchPhase.Boardroom))
            {
                int day = Mathf.Max(1, match.currentDay);
                int clamped = Mathf.Max(0, Mathf.FloorToInt(match.phaseTimeRemaining));
                int mins = clamped / 60;
                int secs = clamped % 60;
                return $"D{day} {mins:00}:{secs:00}";
            }

            return DateTime.Now.ToString("HH:mm");
        }

        private void DrawNetworkDefenseTab()
        {
            FirmSystemsManager systems = FirmSystemsManager.Instance;
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;

            bool powerCut = systems != null && systems.IsPowerCut(_activeFirm);
            bool hasFirewall = systems != null && systems.HasFirewall(_activeFirm);
            bool hasBackdoorAlarm = systems != null && systems.HasBackdoorAlarm(_activeFirm);
            bool intrusionAlert = systems != null && systems.HasIntrusionAlert(_activeFirm);
            bool backdoorAlert = systems != null && systems.HasBackdoorAlert(_activeFirm);

            // Status strip
            GUILayout.BeginHorizontal(_cardStyle);
            DrawStatusPill("POWER", powerCut ? "CUT!" : "ONLINE", powerCut ? HexColor(0xB8, 0x16, 0x16) : HexColor(0x0B, 0x6E, 0x31));
            GUILayout.Space(18f);
            DrawStatusPill("FIREWALL", hasFirewall ? "ACTIVE" : "NONE", hasFirewall ? HexColor(0x0B, 0x6E, 0x31) : HexColor(0x52, 0x56, 0x5C));
            GUILayout.Space(18f);
            DrawStatusPill("BACKDOOR ALARM", hasBackdoorAlarm ? "ARMED" : "NONE", hasBackdoorAlarm ? HexColor(0x0B, 0x6E, 0x31) : HexColor(0x52, 0x56, 0x5C));
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);

            HackSessionController hack = Hack;
            if (!_drawingIdle && hack != null && hack.Phase == HackPhase.Defending)
            {
                DrawDuel(hack);
                return;
            }

            if (intrusionAlert)
            {
                GUILayout.BeginHorizontal(_alertBannerStyle);
                GUILayout.Label("SOMEBODY IS HACKING US RIGHT NOW!", _alertSectionStyle);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("DEFEND", _dangerBtnStyle, GUILayout.Width(190f), GUILayout.Height(38f)) && hack != null)
                {
                    hack.CmdStartDefence();
                }
                GUILayout.EndHorizontal();
                GUILayout.Space(6f);
            }

            // Active Backdoor Alarm Banner
            if (backdoorAlert)
            {
                GUILayout.BeginHorizontal(_alertBannerStyle);
                GUILayout.Label("SECURITY ALERT: MAINTENANCE BACKDOOR WAS JUST OPENED!", _alertSectionStyle);
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
                GUILayout.Space(6f);
            }

            GUILayout.Label("FLAGGED EMAILS — DEEP HEADER SCAN", _sectionStyle);
            GUILayout.Space(4f);

            MarketManager market = MarketManager.Instance;
            _defenseScrollPos = GUILayout.BeginScrollView(_defenseScrollPos);

            int shown = 0;
            if (!_drawingIdle && market != null && market.Emails != null)
            {
                for (int i = market.Emails.Count - 1; i >= 0; i--)
                {
                    MarketEmail email = market.Emails[i];
                    if ((email.targetFirm != _activeFirm && email.targetFirm != FirmId.None) || !email.isFlaggedForIT)
                    {
                        continue;
                    }

                    shown++;
                    GUILayout.BeginVertical(_cardStyle);
                    GUILayout.BeginHorizontal();
                    GUILayout.Label(email.subject ?? "(No Subject)", _sectionStyle);
                    GUILayout.FlexibleSpace();

                    if (email.isVerifiedByIT)
                    {
                        if (email.verifiedResultIsForged)
                        {
                            DrawBadge("VERIFIED FORGED", HexColor(0xB8, 0x16, 0x16));
                        }
                        else
                        {
                            DrawBadge("VERIFIED LEGIT", HexColor(0x0B, 0x6E, 0x31));
                        }
                    }
                    else
                    {
                        DrawBadge("PENDING SCAN", HexColor(0x9E, 0x5B, 0x00));
                    }
                    GUILayout.EndHorizontal();

                    GUILayout.Label($"From: {email.sender}   |   Day {email.daySent}", _metaStyle);
                    GUILayout.Space(3f);
                    GUILayout.Label(email.body ?? string.Empty, _bodyStyle);
                    GUILayout.Space(6f);

                    GUILayout.BeginHorizontal();
                    GUILayout.FlexibleSpace();
                    bool prevEnabled = GUI.enabled;
                    GUI.enabled = !email.isVerifiedByIT && local != null;
                    string btnLabel = email.isVerifiedByIT ? "Header Scan Complete" : "Run Header Scan";
                    if (GUILayout.Button(btnLabel, _actionBtnStyle, GUILayout.Width(170f), GUILayout.Height(28f)))
                    {
                        local.CmdVerifyEmail(email.emailId);
                    }
                    GUI.enabled = prevEnabled;
                    GUILayout.EndHorizontal();

                    GUILayout.EndVertical();
                    GUILayout.Space(6f);
                }
            }

            if (shown == 0)
            {
                GUILayout.Label(_drawingIdle ? "Sign in to view flagged mail." : "No emails have been flagged for IT Header Scan yet. Analysts can flag suspicious tips from their Desk PC.", _metaStyle);
            }

            GUILayout.EndScrollView();
        }

        private void DrawRivalHackTab()
        {
            FirmId rivalFirm = GetRivalFirm();
            bool rivalFirewall = FirmSystemsManager.Instance != null && FirmSystemsManager.Instance.HasFirewall(rivalFirm);
            HackSessionController hack = Hack;
            HackPhase phase = hack != null ? hack.Phase : HackPhase.Idle;
            string rivalName = FirmNames.GetUpper(rivalFirm);

            GUILayout.BeginVertical(_cardStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label($"TARGET: {rivalName} CORPORATE NETWORK", _sectionStyle);
            GUILayout.FlexibleSpace();
            DrawBadge(
                rivalFirewall ? "RIVAL FIREWALL DETECTED (SLOWER BREACH)" : "STANDARD SECURITY",
                rivalFirewall ? HexColor(0xB3, 0x47, 0x00) : HexColor(0x10, 0x4E, 0x8B));
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();

            GUILayout.Space(8f);

            if (phase == HackPhase.Idle)
            {
                GUILayout.BeginVertical(_cardStyle);
                GUILayout.Label($"Break in and the whole firm sees {FirmNames.Get(rivalFirm)}'s money for {MarketManager.RevealSeconds:0} seconds. You also get their email.", _bodyStyle);
                GUILayout.Label($"They are warned the moment you start. If their IT beats you, we pay ${HackSessionController.CaughtFine:N0}, lose our connection, and they see OUR money.", _bodyStyle);
                GUILayout.Label("Click the code that matches. Wrong clicks cost a second.", _metaStyle);
                GUILayout.Space(12f);
                if (GUILayout.Button("START THE HACK", _actionBtnStyle, GUILayout.Height(44f)) && hack != null)
                {
                    hack.CmdStartBreach();
                }

                GUILayout.EndVertical();
                return;
            }

            if (phase == HackPhase.Breaching || phase == HackPhase.Defending)
            {
                DrawDuel(hack);
                return;
            }

            // Connected: Show Rival Firm's Live Inbox + Auto-Alert Countdown + Audit Books for Scandal
            GUILayout.BeginHorizontal(_cardStyle);
            DrawBadge($"CONNECTED: {hack.SecondsLeft:0}s LEFT", HexColor(0x0B, 0x6E, 0x31));
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("LOOK FOR FAKE TRADES", _dangerBtnStyle, GUILayout.Width(190f), GUILayout.Height(26f)))
            {
                hack.CmdAuditBooks();
            }
            GUILayout.Space(6f);
            if (GUILayout.Button("DISCONNECT", _dangerBtnStyle, GUILayout.Width(105f), GUILayout.Height(26f)))
            {
                Disconnect();
                ShowFeedback(true, "Disconnected from rival network.");
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);

            MarketManager market = MarketManager.Instance;

            // Compact RIVAL PORTFOLIO & RECENT TRADES spy panel
            DrawRivalPortfolioPanel(market, rivalFirm);

            GUILayout.Space(6f);
            GUILayout.Label($"{rivalName} LIVE INBOX (INTERCEPTED)", _sectionStyle);

            _rivalInboxScrollPos = GUILayout.BeginScrollView(_rivalInboxScrollPos);

            int shown = 0;
            if (market != null && market.Emails != null)
            {
                for (int i = market.Emails.Count - 1; i >= 0; i--)
                {
                    MarketEmail email = market.Emails[i];
                    if (email.targetFirm != rivalFirm)
                    {
                        continue;
                    }

                    shown++;
                    GUILayout.BeginVertical(_cardStyle);
                    GUILayout.BeginHorizontal();
                    GUILayout.Label(email.subject ?? "(No Subject)", _sectionStyle);
                    GUILayout.FlexibleSpace();
                    if (email.isVerifiedByIT && email.verifiedResultIsForged)
                    {
                        DrawBadge("THEIR IT CAUGHT A FORGERY", HexColor(0xB8, 0x16, 0x16));
                    }
                    else if (email.isInsiderTip)
                    {
                        DrawBadge("INSIDER TIP", HexColor(0x9E, 0x5B, 0x00));
                    }
                    GUILayout.EndHorizontal();

                    GUILayout.Label($"From: {email.sender}   |   Day {email.daySent}", _metaStyle);
                    GUILayout.Space(3f);
                    GUILayout.Label(email.body ?? string.Empty, _bodyStyle);
                    GUILayout.EndVertical();
                    GUILayout.Space(6f);
                }
            }

            if (shown == 0)
            {
                GUILayout.Label($"No messages found in {rivalName}'s inbox yet.", _metaStyle);
            }

            GUILayout.EndScrollView();
        }

        /// <summary>Attacker and defender see the same meter and play the same game with different codes.</summary>
        private void DrawDuel(HackSessionController hack)
        {
            bool attacking = hack.Phase == HackPhase.Breaching;
            GUILayout.BeginVertical(_cardStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label(attacking ? "BREAKING IN" : "KEEP THEM OUT", _sectionStyle);
            GUILayout.FlexibleSpace();
            GUILayout.Label($"{hack.SecondsLeft:0}s", _sectionStyle);
            GUILayout.EndHorizontal();
            GUILayout.Label(
                attacking ? (hack.HasOpponent ? "Their IT is fighting back. Be faster than them!" : "Nobody is defending yet. Hurry!") : "Push the bar back to zero to trace them. They pay, and we see their money.",
                _bodyStyle);
            GUILayout.Space(10f);

            Rect bar = GUILayoutUtility.GetRect(10f, 34f, GUILayout.ExpandWidth(true));
            Color before = GUI.color;
            GUI.color = HexColor(0x1F, 0x3F, 0xB5);
            GUI.DrawTexture(bar, Texture2D.whiteTexture);
            GUI.color = HexColor(0xC0, 0x22, 0x22);
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * hack.Meter, bar.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(bar.x + bar.width * hack.Meter - 2f, bar.y - 4f, 4f, bar.height + 8f), Texture2D.whiteTexture);
            GUI.color = before;
            DrawBevel(bar, _bevelMidTex, _bevelWhiteTex, 1.5f);
            GUILayout.BeginHorizontal();
            GUILayout.Label(attacking ? "YOU (attacker)" : "ATTACKER", _metaStyle);
            GUILayout.FlexibleSpace();
            GUILayout.Label(attacking ? "THEIR IT" : "YOU (defender)", _metaStyle);
            GUILayout.EndHorizontal();
            GUILayout.Space(16f);

            bool frozen = Time.time < hack.FrozenUntil;
            GUILayout.Label(frozen ? "WRONG! Rebooting..." : $"FIND THIS CODE:   {hack.TargetCode}", _hexPromptStyle);
            GUILayout.Space(10f);
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && !frozen;
            for (int row = 0; row < 2; row++)
            {
                GUILayout.BeginHorizontal();
                for (int column = 0; column < 2; column++)
                {
                    int option = row * 2 + column;
                    if (GUILayout.Button(hack.Options[option] ?? string.Empty, _actionBtnStyle, GUILayout.Height(64f), GUILayout.ExpandWidth(true)))
                    {
                        hack.CmdPick(option);
                    }

                    GUILayout.Space(column == 0 ? 10f : 0f);
                }

                GUILayout.EndHorizontal();
                GUILayout.Space(10f);
            }

            GUI.enabled = enabled;
            if (GUILayout.Button(attacking ? "GIVE UP" : "RUN AWAY", _dangerBtnStyle, GUILayout.Width(150f), GUILayout.Height(28f)))
            {
                hack.CmdDisconnect();
            }

            GUILayout.EndVertical();
        }

        private void DrawRivalPortfolioPanel(MarketManager market, FirmId rivalFirm)
        {
            GUILayout.BeginVertical(_cardStyle);
            GUILayout.Label($"RIVAL PORTFOLIO & RECENT TRADES ({FirmNames.GetUpper(rivalFirm)})", _sectionStyle);

            if (market == null)
            {
                GUILayout.Label("Market feed unavailable.", _metaStyle);
                GUILayout.EndVertical();
                return;
            }

            bool foundFinance = market.RivalLive;
            FirmFinanceState rivalFinance = market.RivalBooks;
            if (foundFinance)
            {
                GUILayout.Label(
                    $"Liquid Cash: {MarketManager.Money(rivalFinance.liquidCash)}   |   Net Worth: ${rivalFinance.netWorth:N0}",
                    _bodyStyle);
                GUILayout.Label(
                    $"Holdings:  BEAN: {rivalFinance.sharesBean}  |  ASBS: {rivalFinance.sharesAsbs}  |  " +
                    $"HONK: {rivalFinance.sharesHonk}  |  MEAT: {rivalFinance.sharesMeat}  |  BOOM: {rivalFinance.sharesBoom}",
                    _metaStyle);
            }
            else
            {
                GUILayout.Label("Rival ledger unavailable.", _metaStyle);
            }

            GUILayout.Space(4f);
            GUILayout.Label("Last 5 Rival Trades:", _metaStyle);

            int tradesShown = 0;
            if (market.TradeLog != null)
            {
                for (int i = market.TradeLog.Count - 1; i >= 0 && tradesShown < 5; i--)
                {
                    TradeRecord rec = market.TradeLog[i];
                    if (rec.firmId != rivalFirm)
                    {
                        continue;
                    }

                    tradesShown++;
                    string verb = rec.Verb;
                    string tag = rec.isScandalLeaked ? " [COOKED]" : (rec.isMegaBet ? " [MEGA]" : string.Empty);
                    string trader = string.IsNullOrWhiteSpace(rec.playerName) ? "Employee" : rec.playerName;
                    GUILayout.Label(
                        $"• D{rec.dayNumber} {verb} {(rec.option == OptionKind.None ? rec.shares + " " : string.Empty)}{rec.ticker} (${rec.dollarAmount:N0}) — {trader}{tag}",
                        _bodyStyle);
                }
            }

            if (tradesShown == 0)
            {
                GUILayout.Label("No trades executed by rival firm yet.", _metaStyle);
            }

            GUILayout.EndVertical();
        }

        private void DrawStatusPill(string label, string value, Color valueColor)
        {
            GUILayout.Label($"{label}: ", _metaStyle, GUILayout.ExpandWidth(false));
            Color prev = _badgeStyle.normal.textColor;
            _badgeStyle.normal.textColor = valueColor;
            GUILayout.Label(value, _badgeStyle, GUILayout.ExpandWidth(false));
            _badgeStyle.normal.textColor = prev;
        }

        private void DrawBadge(string text, Color textColor)
        {
            Color prev = _badgeStyle.normal.textColor;
            _badgeStyle.normal.textColor = textColor;
            GUILayout.Label($"[{text}]", _badgeStyle, GUILayout.ExpandWidth(false));
            _badgeStyle.normal.textColor = prev;
        }

        private int CountFlaggedEmails(FirmId firm)
        {
            MarketManager market = MarketManager.Instance;
            if (market == null || market.Emails == null)
            {
                return 0;
            }

            int count = 0;
            for (int i = 0; i < market.Emails.Count; i++)
            {
                MarketEmail email = market.Emails[i];
                if ((email.targetFirm == firm || email.targetFirm == FirmId.None) && email.isFlaggedForIT && !email.isVerifiedByIT)
                {
                    count++;
                }
            }
            return count;
        }

        private void EnsureStyles()
        {
            if (_stylesInitialized)
            {
                return;
            }

            // Monitor bezel & CRT palette

            // Desktop wallpapers
            _wallpaperFirmATex = MakeSolidTexture(HexColor(0xD6, 0xD9, 0xD2));   // light warm grey desktop
            _wallpaperFirmBTex = MakeSolidTexture(HexColor(0xCB, 0xD1, 0xD9));   // light cool grey desktop

            // Windows 95 chrome & content surfaces
            _winBodyTex = MakeSolidTexture(HexColor(0xD4, 0xD0, 0xC8));          // #D4D0C8 silver-gray
            _winContentBgTex = MakeSolidTexture(HexColor(0xF8, 0xF7, 0xF2));     // #F8F7F2 off-white content pane
            _cardBgTex = MakeSolidTexture(HexColor(0xFF, 0xFF, 0xFF));
            _bevelWhiteTex = MakeSolidTexture(Color.white);                      // #FFFFFF
            _bevelDarkTex = MakeSolidTexture(HexColor(0x40, 0x40, 0x40));        // #404040
            _bevelMidTex = MakeSolidTexture(HexColor(0x80, 0x80, 0x80));         // #808080
            _titleBarNavyTex = MakeSolidTexture(HexColor(0x00, 0x00, 0x80));     // #000080 Win95 navy
            _titleBarPurpleTex = MakeSolidTexture(HexColor(0x6A, 0x1B, 0x9A));   // #6A1B9A corporate purple
            _taskbarBgTex = MakeSolidTexture(HexColor(0xC0, 0xC0, 0xC0));        // #C0C0C0 Win95 taskbar
            _taskbarBtnTex = MakeSolidTexture(HexColor(0xD4, 0xD0, 0xC8));
            _taskbarActiveTex = MakeSolidTexture(HexColor(0xE4, 0xE2, 0xDC));

            // Desktop icon squares
            _iconNetSecTex = MakeSolidTexture(HexColor(0x00, 0x52, 0x7A));
            _iconRivalHackTex = MakeSolidTexture(HexColor(0x6A, 0x1B, 0x9A));
            _iconStandUpTex = MakeSolidTexture(HexColor(0x9E, 0x26, 0x26));
            _iconSelectedBgTex = MakeSolidTexture(new Color(0.0f, 0.0f, 0.50f, 0.42f));
            _badgeRedTex = MakeSolidTexture(HexColor(0xCC, 0x1F, 0x1F));

            // Buttons, alerts & progress
            _actionBtnTex = MakeSolidTexture(HexColor(0x11, 0x5C, 0x54));
            _dangerBtnTex = MakeSolidTexture(HexColor(0xB0, 0x1C, 0x1C));
            _alertBgTex = MakeSolidTexture(HexColor(0x9E, 0x14, 0x14));
            _progressBgTex = MakeSolidTexture(HexColor(0xD8, 0xD5, 0xCE));
            _progressFillTex = MakeSolidTexture(HexColor(0x00, 0x00, 0x80));
            _feedbackOkTex = MakeSolidTexture(HexColor(0xD4, 0xEF, 0xDF));
            _feedbackErrTex = MakeSolidTexture(HexColor(0xF9, 0xD6, 0xD5));

            Color darkInk = HexColor(0x11, 0x11, 0x11);
            Color mutedInk = HexColor(0x4A, 0x4A, 0x4A);

            _bezelBrandStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            UiTheme.ApplyMonoFont(_bezelBrandStyle);

            _winTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.MiddleLeft
            };
            _winTitleStyle.normal.textColor = Color.white;
            UiTheme.ApplyDisplayFont(_winTitleStyle);

            _closeBtnStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(0, 0, 0, 0)
            };
            _closeBtnStyle.normal.background = null;
            _closeBtnStyle.hover.background = null;
            _closeBtnStyle.active.background = null;
            _closeBtnStyle.normal.textColor = darkInk;
            _closeBtnStyle.hover.textColor = HexColor(0xB0, 0x10, 0x10);
            _closeBtnStyle.active.textColor = darkInk;

            _desktopIconGlyphStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _desktopIconGlyphStyle.normal.textColor = Color.white;
            UiTheme.ApplyMonoFont(_desktopIconGlyphStyle);

            _desktopIconLabelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.UpperCenter
            };
            _desktopIconLabelStyle.normal.textColor = HexColor(0x22, 0x26, 0x2C);
            UiTheme.ApplyBodyFont(_desktopIconLabelStyle);

            _desktopBadgeStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _desktopBadgeStyle.normal.textColor = Color.white;
            UiTheme.ApplyMonoFont(_desktopBadgeStyle);

            _taskbarStartStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(0, 0, 0, 0)
            };
            _taskbarStartStyle.normal.background = null;
            _taskbarStartStyle.hover.background = null;
            _taskbarStartStyle.active.background = null;
            _taskbarStartStyle.normal.textColor = darkInk;
            _taskbarStartStyle.hover.textColor = HexColor(0x00, 0x00, 0x80);
            _taskbarStartStyle.active.textColor = darkInk;

            _taskbarTabStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(8, 6, 0, 0)
            };
            _taskbarTabStyle.normal.textColor = darkInk;
            UiTheme.ApplyBodyFont(_taskbarTabStyle);

            _taskbarHintStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.MiddleCenter
            };
            _taskbarHintStyle.normal.textColor = HexColor(0x28, 0x28, 0x28);
            UiTheme.ApplyBodyFont(_taskbarHintStyle);

            _taskbarClockStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _taskbarClockStyle.normal.textColor = darkInk;
            UiTheme.ApplyMonoFont(_taskbarClockStyle);

            _subHeaderStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight
            };
            _subHeaderStyle.normal.textColor = HexColor(0x00, 0x00, 0x80);
            UiTheme.ApplyMonoFont(_subHeaderStyle);

            _sectionStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 16,
                fontStyle = FontStyle.Normal
            };
            _sectionStyle.normal.textColor = darkInk;
            UiTheme.ApplyDisplayFont(_sectionStyle);

            _alertSectionStyle = new GUIStyle(_sectionStyle);
            _alertSectionStyle.normal.textColor = Color.white;

            _paneStyle = new GUIStyle { padding = new RectOffset(8, 8, 8, 8) };
            _paneStyle.normal.background = _winContentBgTex;
            _cardStyle = new GUIStyle(GUI.skin.box)
            {
                padding = new RectOffset(10, 10, 8, 8)
            };
            _cardStyle.normal.background = _cardBgTex;

            _bodyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                wordWrap = true
            };
            _bodyStyle.normal.textColor = darkInk;
            UiTheme.ApplyBodyFont(_bodyStyle);

            _metaStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11
            };
            _metaStyle.normal.textColor = mutedInk;
            UiTheme.ApplyMonoFont(_metaStyle);

            _badgeStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold
            };
            UiTheme.ApplyMonoFont(_badgeStyle);

            _actionBtnStyle = CreateButtonStyle(_actionBtnTex, 12, FontStyle.Bold);
            _dangerBtnStyle = CreateButtonStyle(_dangerBtnTex, 12, FontStyle.Bold);

            _alertBannerStyle = new GUIStyle(GUI.skin.box)
            {
                padding = new RectOffset(10, 10, 8, 8)
            };
            _alertBannerStyle.normal.background = _alertBgTex;

            _feedbackOkStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(8, 8, 4, 4)
            };
            _feedbackOkStyle.normal.background = _feedbackOkTex;
            _feedbackOkStyle.normal.textColor = HexColor(0x0B, 0x52, 0x26);
            UiTheme.ApplyBodyFont(_feedbackOkStyle);

            _feedbackErrStyle = new GUIStyle(_feedbackOkStyle);
            _feedbackErrStyle.normal.background = _feedbackErrTex;
            _feedbackErrStyle.normal.textColor = HexColor(0x8C, 0x13, 0x13);

            _hexPromptStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _hexPromptStyle.normal.textColor = HexColor(0x6A, 0x1B, 0x9A);
            UiTheme.ApplyMonoFont(_hexPromptStyle);

            _stylesInitialized = true;
        }

        private static void DrawBevel(Rect rect, Texture2D topLeftTex, Texture2D bottomRightTex, float thickness)
        {
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, thickness), topLeftTex);
            GUI.DrawTexture(new Rect(rect.x, rect.y, thickness, rect.height), topLeftTex);
            GUI.DrawTexture(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), bottomRightTex);
            GUI.DrawTexture(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), bottomRightTex);
        }

        private static GUIStyle CreateButtonStyle(Texture2D background, int fontSize, FontStyle fontStyle)
        {
            var style = new GUIStyle(GUI.skin.button)
            {
                fontSize = fontSize,
                fontStyle = fontStyle,
                alignment = TextAnchor.MiddleCenter
            };
            style.normal.background = background;
            style.hover.background = background;
            style.active.background = background;
            style.normal.textColor = Color.white;
            style.hover.textColor = Color.white;
            style.active.textColor = new Color(0.9f, 0.9f, 0.9f, 1f);
            UiTheme.ApplyBodyFont(style);
            return style;
        }

        private static Color HexColor(byte r, byte g, byte b, byte a = 255)
        {
            return new Color32(r, g, b, a);
        }

        private static Texture2D MakeSolidTexture(Color color)
        {
            Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            tex.SetPixel(0, 0, color);
            tex.Apply();
            return tex;
        }

        private static void DestroyTexture(ref Texture2D tex)
        {
            if (tex != null)
            {
                Destroy(tex);
                tex = null;
            }
        }
    }
}
