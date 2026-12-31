using System;
using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RivalFirms
{
    /// <summary>
    /// Interactive Retro Windows 95 / Corporate OS desktop (IMGUI) drawn onto the glass of the 3D monitor
    /// when a player uses an Analyst Desk PC or the Boss Main Terminal.
    /// Provides live Market Trading (with Boss Mega-Bets) and the Firm Email Inbox.
    /// </summary>
    public class DeskTerminalUI : MonoBehaviour
    {
        private enum TerminalTab
        {
            MarketTrading = 0,
            FirmInbox = 1
        }

        public static DeskTerminalUI Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        public bool IsOpen { get; private set; }

        private bool _isBossTerminal;
        private FirmId _activeFirm = FirmId.None;
        private TerminalTab _activeTab = TerminalTab.MarketTrading;
        private TerminalTab _pendingTab = TerminalTab.MarketTrading;
        private bool _pendingClose;
        private MonitorScreen _monitor;
        private RenderTexture _liveTexture;

        private Vector2 _marketScrollPos;
        private Vector2 _inboxScrollPos;

        private NetworkedPlayerController _subscribedPlayer;
        private string _feedbackMessage = string.Empty;
        private bool _feedbackSuccess = true;
        private float _feedbackExpiresAt;

        // Cached IMGUI textures (created lazily on first OnGUI, destroyed in OnDestroy).
        private bool _stylesInitialized;
        private bool _drawingIdle;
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
        private Texture2D _iconMarketTex;
        private Texture2D _iconEmailTex;
        private Texture2D _iconStandUpTex;
        private Texture2D _iconSelectedBgTex;
        private Texture2D _badgeRedTex;
        private Texture2D _buyBtnTex;
        private Texture2D _sellBtnTex;
        private Texture2D _megaBuyBtnTex;
        private Texture2D _megaSellBtnTex;
        private Texture2D _win95BtnTex;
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
        private GUIStyle _financeValueStyle;
        private GUIStyle _cardStyle;
        private GUIStyle _paneStyle;
        private GUIStyle _tickerStyle;
        private GUIStyle _companyStyle;
        private GUIStyle _priceStyle;
        private GUIStyle _deltaStyle;
        private GUIStyle _sharesStyle;
        private GUIStyle _buyButtonStyle;
        private GUIStyle _sellButtonStyle;
        private GUIStyle _megaBuyButtonStyle;
        private GUIStyle _megaSellButtonStyle;
        private GUIStyle _win95ButtonStyle;
        private GUIStyle _feedbackOkStyle;
        private GUIStyle _feedbackErrStyle;
        private GUIStyle _emailSubjectStyle;
        private GUIStyle _emailMetaStyle;
        private GUIStyle _emailBodyStyle;
        private GUIStyle _badgeStyle;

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
            DestroyTexture(ref _iconMarketTex);
            DestroyTexture(ref _iconEmailTex);
            DestroyTexture(ref _iconStandUpTex);
            DestroyTexture(ref _iconSelectedBgTex);
            DestroyTexture(ref _badgeRedTex);
            DestroyTexture(ref _buyBtnTex);
            DestroyTexture(ref _sellBtnTex);
            DestroyTexture(ref _megaBuyBtnTex);
            DestroyTexture(ref _megaSellBtnTex);
            DestroyTexture(ref _win95BtnTex);
            DestroyTexture(ref _feedbackOkTex);
            DestroyTexture(ref _feedbackErrTex);
        }

        private void Update()
        {
            if (!IsOpen)
            {
                return;
            }

            // Auto-close if disconnected from the match.
            if (!NetworkClient.isConnected && !NetworkServer.active)
            {
                Close(relockCursor: false);
                return;
            }

            EnsurePlayerFeedbackSubscription();

            // A cut breaker kills the PC even while someone is using it.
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

        /// <summary>
        /// Opens the terminal window on the local client and unlocks the mouse cursor.
        /// </summary>
        public void Open(bool isBossTerminal, FirmId firm, MonitorScreen monitor = null)
        {
            AttachMonitor(monitor);
            _isBossTerminal = isBossTerminal;
            _activeFirm = firm;
            _activeTab = TerminalTab.MarketTrading;
            _pendingTab = TerminalTab.MarketTrading;
            _pendingClose = false;
            IsOpen = true;

            EnsurePlayerFeedbackSubscription();

            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            if (local != null)
            {
                local.SetCursorLocked(false);
            }
        }

        /// <summary>
        /// Closes the terminal window, stands up from Seated Computer Mode if seated,
        /// and optionally re-locks the mouse cursor for FPS control.
        /// </summary>
        public void Close(bool relockCursor = true)
        {
            IsOpen = false;
            _pendingClose = false;
            DetachMonitor();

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
                _subscribedPlayer.OnTradeFeedback += HandleTradeFeedback;
            }
        }

        private void UnsubscribePlayerFeedback()
        {
            if (_subscribedPlayer != null)
            {
                _subscribedPlayer.OnTradeFeedback -= HandleTradeFeedback;
                _subscribedPlayer = null;
            }
        }

        private void HandleTradeFeedback(bool success, string message)
        {
            _feedbackSuccess = success;
            _feedbackMessage = message ?? string.Empty;
            _feedbackExpiresAt = Time.unscaledTime + 5.0f;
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
                bool openedInbox = _activeTab != _pendingTab && _pendingTab == TerminalTab.FirmInbox;
                _activeTab = _pendingTab;
                if (openedInbox && NetworkedPlayerController.LocalPlayer != null
                    && NetworkedPlayerController.LocalPlayer.TryGetComponent(out PlayerTasks tasks))
                {
                    tasks.CmdReadEmail();
                }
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

        /// <summary>Draws the unattended market desktop seen by people walking past. Never shows mail or messages.</summary>
        public void DrawIdle(Rect screenRect, bool bossTerminal, FirmId firm)
        {
            (bool boss, FirmId activeFirm, TerminalTab tab, TerminalTab pendingTab, bool pendingClose, Vector2 scroll, string message) =
                (_isBossTerminal, _activeFirm, _activeTab, _pendingTab, _pendingClose, _marketScrollPos, _feedbackMessage);

            _isBossTerminal = bossTerminal;
            _activeFirm = firm;
            _activeTab = TerminalTab.MarketTrading;
            _marketScrollPos = Vector2.zero;
            _feedbackMessage = string.Empty;

            _drawingIdle = true;
            DrawDesktop(screenRect);
            _drawingIdle = false;

            (_isBossTerminal, _activeFirm, _activeTab, _pendingTab, _pendingClose, _marketScrollPos, _feedbackMessage) =
                (boss, activeFirm, tab, pendingTab, pendingClose, scroll, message);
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

            int emailCount = CountFirmEmails();

            // 5. Left Desktop Icons Column (86px wide)
            DrawDesktopIcons(desktopAreaRect, emailCount);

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
                DrawApplicationWindow(appWindowRect, emailCount);
            }

            // 7. Classic Bottom Taskbar
            DrawTaskbar(taskbarRect, emailCount);
        }

        private void DrawDesktopIcons(Rect desktopAreaRect, int emailCount)
        {
            float colX = desktopAreaRect.x + 6f;
            float colY = desktopAreaRect.y + 12f;
            const float slotW = 78f;
            const float slotH = 74f;
            const float slotGap = 10f;

            if (DrawDesktopIcon(
                    new Rect(colX, colY, slotW, slotH),
                    "$",
                    "Market.exe",
                    _iconMarketTex,
                    !_drawingIdle && _activeTab == TerminalTab.MarketTrading,
                    0))
            {
                _pendingTab = TerminalTab.MarketTrading;
            }

            if (DrawDesktopIcon(
                    new Rect(colX, colY + (slotH + slotGap), slotW, slotH),
                    "@",
                    "Email.exe",
                    _iconEmailTex,
                    _activeTab == TerminalTab.FirmInbox,
                    emailCount))
            {
                _pendingTab = TerminalTab.FirmInbox;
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

        private void DrawApplicationWindow(Rect winRect, int emailCount)
        {
            // Light silver-gray window body (#D4D0C8) with classic 3D Win95 bevel borders
            GUI.DrawTexture(winRect, _winBodyTex);
            DrawBevel(winRect, _bevelWhiteTex, _bevelDarkTex, 2f);
            DrawBevel(
                new Rect(winRect.x + 2f, winRect.y + 2f, winRect.width - 4f, winRect.height - 4f),
                _winBodyTex,
                _bevelMidTex,
                1f);

            // Bold classic title bar (#000080 navy for Market, #6A1B9A purple for Email)
            const float titleH = 28f;
            Rect titleRect = new Rect(winRect.x + 4f, winRect.y + 4f, winRect.width - 8f, titleH);
            bool isMarket = _activeTab == TerminalTab.MarketTrading;
            GUI.DrawTexture(titleRect, isMarket ? _titleBarNavyTex : _titleBarPurpleTex);

            string firmLabel = _activeFirm == FirmId.None ? "CORPORATE" : FirmNames.GetUpper(_activeFirm);
            string modeLabel = _isBossTerminal ? "BOSS MAIN TERMINAL" : "ANALYST DESK PC";
            string appTitle = isMarket
                ? $"Market.exe — {firmLabel} ({modeLabel})"
                : $"Email.exe — {firmLabel} FIRM INBOX ({emailCount})";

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

            DrawWindowSummaryStrip();
            GUILayout.Space(5f);

            // Live trade / inbox feedback banner
            bool hasFeedback = !string.IsNullOrEmpty(_feedbackMessage) && Time.unscaledTime < _feedbackExpiresAt;
            if (hasFeedback)
            {
                GUILayout.Label(_feedbackMessage, _feedbackSuccess ? _feedbackOkStyle : _feedbackErrStyle, GUILayout.Height(24f));
                GUILayout.Space(5f);
            }

            // Sunken light/white content pane (#F8F7F2)
            GUILayout.BeginVertical(_paneStyle, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            if (_activeTab == TerminalTab.MarketTrading)
            {
                DrawMarketTradingTab();
            }
            else
            {
                DrawFirmInboxTab();
            }
            GUILayout.EndVertical();
            if (Event.current.type == EventType.Repaint)
            {
                DrawBevel(GUILayoutUtility.GetLastRect(), _bevelMidTex, _bevelWhiteTex, 2f);
            }

            GUILayout.EndArea();
        }

        private void DrawWindowSummaryStrip()
        {
            MarketManager market = MarketManager.Instance;
            FirmFinanceState finance = market != null ? market.GetFirmFinance(_activeFirm) : default;

            GUILayout.BeginHorizontal();
            GUILayout.Label($"CASH: ${finance.liquidCash:N0}", _financeValueStyle, GUILayout.Width(165f));
            GUILayout.Label($"STOCKS: ${finance.stockValuation:N0}", _financeValueStyle, GUILayout.Width(175f));
            GUILayout.Label($"NET: ${finance.netWorth:N0}", _financeValueStyle);
            GUILayout.FlexibleSpace();
            GUILayout.Label(
                _isBossTerminal ? "BOSS: $25K MEGA-BETS" : "ANALYST: $5K LIMIT",
                _subHeaderStyle);
            GUILayout.EndHorizontal();
        }

        private void DrawTaskbar(Rect taskbarRect, int emailCount)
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
            string activePillText = _activeTab == TerminalTab.MarketTrading
                ? "Market.exe"
                : $"Email.exe ({emailCount})";
            Rect tabPillRect = new Rect(startRect.xMax + 8f, taskbarRect.y + 4f, 136f, taskbarRect.height - 8f);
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
                return $"D{day} {FormatElapsedTime(match.phaseTimeRemaining)}";
            }

            return DateTime.Now.ToString("HH:mm");
        }

        private void DrawMarketTradingTab()
        {
            MarketManager market = MarketManager.Instance;
            if (market == null || market.Stocks == null || market.Stocks.Count == 0)
            {
                GUILayout.Label("Market feed offline. Start the Fiscal Quarter to begin trading.", _emailMetaStyle);
                return;
            }

            FirmFinanceState finance = market.GetFirmFinance(_activeFirm);
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;

            _marketScrollPos = GUILayout.BeginScrollView(_marketScrollPos);

            for (int i = 0; i < market.Stocks.Count; i++)
            {
                StockState stock = market.Stocks[i];
                float referencePrice = stock.basePrice > 0.001f
                    ? stock.basePrice
                    : (stock.previousPrice > 0.001f ? stock.previousPrice : stock.currentPrice);
                float deltaPct = referencePrice > 0.001f
                    ? ((stock.currentPrice - referencePrice) / referencePrice) * 100f
                    : 0f;

                var heldShares = finance.GetShares(i);

                GUILayout.BeginVertical(_cardStyle);
                GUILayout.BeginHorizontal();

                // Left: Ticker + Company Name
                GUILayout.BeginVertical(GUILayout.Width(124f));
                GUILayout.Label(stock.ticker ?? "----", _tickerStyle);
                GUILayout.Label(stock.companyName ?? string.Empty, _companyStyle);
                GUILayout.EndVertical();

                // Center: Price + % Change + Held Shares
                GUILayout.BeginVertical(GUILayout.Width(116f));
                GUILayout.Label($"${stock.currentPrice:0.00}", _priceStyle);

                Color prevDeltaColor = _deltaStyle.normal.textColor;
                string arrow = deltaPct > 0.05f ? "▲" : (deltaPct < -0.05f ? "▼" : "─");
                string sign = deltaPct >= 0f ? "+" : string.Empty;
                _deltaStyle.normal.textColor = deltaPct > 0.05f
                    ? new Color(0.04f, 0.48f, 0.20f, 1f)
                    : (deltaPct < -0.05f ? new Color(0.72f, 0.11f, 0.11f, 1f) : new Color(0.35f, 0.38f, 0.42f, 1f));
                GUILayout.Label($"{arrow} {sign}{deltaPct:0.0}%", _deltaStyle);
                _deltaStyle.normal.textColor = prevDeltaColor;

                GUILayout.Label($"Owned: {heldShares:0.##} sh", _sharesStyle);
                GUILayout.EndVertical();

                GUILayout.FlexibleSpace();

                // Right: Order Buttons
                GUILayout.BeginVertical();
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Buy $1k", _buyButtonStyle, GUILayout.Width(68f), GUILayout.Height(26f)))
                {
                    RequestTrade(local, i, true, 1000f, false);
                }
                if (GUILayout.Button("Buy $5k", _buyButtonStyle, GUILayout.Width(68f), GUILayout.Height(26f)))
                {
                    RequestTrade(local, i, true, 5000f, false);
                }
                GUILayout.Space(4f);
                if (GUILayout.Button("Sell $1k", _sellButtonStyle, GUILayout.Width(68f), GUILayout.Height(26f)))
                {
                    RequestTrade(local, i, false, 1000f, false);
                }
                if (GUILayout.Button("Sell $5k", _sellButtonStyle, GUILayout.Width(68f), GUILayout.Height(26f)))
                {
                    RequestTrade(local, i, false, 5000f, false);
                }
                GUILayout.EndHorizontal();

                if (_isBossTerminal)
                {
                    GUILayout.Space(4f);
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("MEGA-BUY $25k", _megaBuyButtonStyle, GUILayout.Width(138f), GUILayout.Height(28f)))
                    {
                        RequestTrade(local, i, true, 25000f, true);
                    }
                    GUILayout.Space(4f);
                    if (GUILayout.Button("MEGA-SELL $25k", _megaSellButtonStyle, GUILayout.Width(138f), GUILayout.Height(28f)))
                    {
                        RequestTrade(local, i, false, 25000f, true);
                    }
                    GUILayout.EndHorizontal();
                }

                GUILayout.EndVertical();
                GUILayout.EndHorizontal();
                GUILayout.EndVertical();
                GUILayout.Space(6f);
            }

            GUILayout.EndScrollView();
        }

        private void DrawFirmInboxTab()
        {
            MarketManager market = MarketManager.Instance;
            if (market == null || market.Emails == null)
            {
                GUILayout.Label("Inbox service unavailable.", _emailMetaStyle);
                return;
            }

            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            _inboxScrollPos = GUILayout.BeginScrollView(_inboxScrollPos);

            int displayed = 0;
            for (int i = market.Emails.Count - 1; i >= 0; i--)
            {
                MarketEmail email = market.Emails[i];
                if (email.targetFirm != _activeFirm && email.targetFirm != FirmId.None)
                {
                    continue;
                }

                displayed++;
                GUILayout.BeginVertical(_cardStyle);

                GUILayout.BeginHorizontal();
                GUILayout.Label(email.subject ?? "(No Subject)", _emailSubjectStyle);
                GUILayout.FlexibleSpace();

                if (email.isInsiderTip)
                {
                    DrawBadge("INSIDER TIP", new Color(0.62f, 0.36f, 0.00f, 1f));
                }

                if (email.isVerifiedByIT)
                {
                    if (email.verifiedResultIsForged)
                    {
                        DrawBadge("IT SCAN: FORGED", new Color(0.75f, 0.10f, 0.10f, 1f));
                    }
                    else
                    {
                        DrawBadge("IT SCAN: LEGIT", new Color(0.05f, 0.48f, 0.20f, 1f));
                    }
                }
                else if (email.isFlaggedForIT)
                {
                    DrawBadge("FLAGGED FOR IT", new Color(0.08f, 0.34f, 0.66f, 1f));
                }

                GUILayout.EndHorizontal();

                string sender = string.IsNullOrWhiteSpace(email.sender) ? "Unknown Sender" : email.sender;
                GUILayout.Label($"From: {sender}   |   Day {email.daySent} · {FormatElapsedTime(email.timeSent)}", _emailMetaStyle);
                GUILayout.Space(4f);
                GUILayout.Label(email.body ?? string.Empty, _emailBodyStyle);
                GUILayout.Space(6f);

                GUILayout.BeginHorizontal();
                if (!string.IsNullOrWhiteSpace(email.relatedTicker))
                {
                    GUILayout.Label($"Ticker: {email.relatedTicker}", _emailMetaStyle);
                }
                GUILayout.FlexibleSpace();

                bool canFlag = !email.isFlaggedForIT && !email.isVerifiedByIT && local != null;
                bool prevEnabled = GUI.enabled;
                GUI.enabled = canFlag;
                string flagLabel = email.isVerifiedByIT
                    ? "Verified by IT"
                    : (email.isFlaggedForIT ? "Flagged for IT" : "Flag for IT");
                if (GUILayout.Button(flagLabel, _win95ButtonStyle, GUILayout.Width(130f), GUILayout.Height(26f)))
                {
                    local.CmdFlagEmail(email.emailId);
                }
                GUI.enabled = prevEnabled;

                GUILayout.EndHorizontal();
                GUILayout.EndVertical();
                GUILayout.Space(6f);
            }

            if (displayed == 0)
            {
                GUILayout.Label("No messages in your firm inbox yet.", _emailMetaStyle);
            }

            GUILayout.EndScrollView();
        }

        private void DrawBadge(string text, Color textColor)
        {
            Color prevColor = _badgeStyle.normal.textColor;
            _badgeStyle.normal.textColor = textColor;
            GUILayout.Label($"[{text}]", _badgeStyle, GUILayout.ExpandWidth(false));
            _badgeStyle.normal.textColor = prevColor;
        }

        private int CountFirmEmails()
        {
            MarketManager market = MarketManager.Instance;
            if (market == null || market.Emails == null)
            {
                return 0;
            }

            int count = 0;
            for (int i = 0; i < market.Emails.Count; i++)
            {
                FirmId target = market.Emails[i].targetFirm;
                if (target == _activeFirm || target == FirmId.None)
                {
                    count++;
                }
            }
            return count;
        }

        private static string FormatElapsedTime(float seconds)
        {
            int clamped = Mathf.Max(0, Mathf.FloorToInt(seconds));
            int mins = clamped / 60;
            int secs = clamped % 60;
            return $"{mins:00}:{secs:00}";
        }

        private void RequestTrade(NetworkedPlayerController local, int stockIndex, bool isBuy, float amount, bool isMegaBet)
        {
            if (local == null)
            {
                HandleTradeFeedback(false, "Not connected to server.");
                return;
            }

            local.CmdRequestTrade(stockIndex, isBuy, amount, isMegaBet);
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
            _iconMarketTex = MakeSolidTexture(HexColor(0x1B, 0x6B, 0x3A));
            _iconEmailTex = MakeSolidTexture(HexColor(0x6A, 0x1B, 0x9A));
            _iconStandUpTex = MakeSolidTexture(HexColor(0x9E, 0x26, 0x26));
            _iconSelectedBgTex = MakeSolidTexture(new Color(0.0f, 0.0f, 0.50f, 0.42f));
            _badgeRedTex = MakeSolidTexture(HexColor(0xCC, 0x1F, 0x1F));

            // Action buttons & feedback
            _buyBtnTex = MakeSolidTexture(HexColor(0x16, 0x6A, 0x35));
            _sellBtnTex = MakeSolidTexture(HexColor(0xA6, 0x22, 0x22));
            _megaBuyBtnTex = MakeSolidTexture(HexColor(0x0E, 0x80, 0x3C));
            _megaSellBtnTex = MakeSolidTexture(HexColor(0xC6, 0x18, 0x18));
            _win95BtnTex = MakeSolidTexture(HexColor(0xC8, 0xC4, 0xBC));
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
                fontSize = 16,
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

            _financeValueStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold
            };
            _financeValueStyle.normal.textColor = darkInk;
            UiTheme.ApplyMonoFont(_financeValueStyle);

            _paneStyle = new GUIStyle { padding = new RectOffset(8, 8, 8, 8) };
            _paneStyle.normal.background = _winContentBgTex;
            _cardStyle = new GUIStyle(GUI.skin.box)
            {
                padding = new RectOffset(10, 10, 8, 8)
            };
            _cardStyle.normal.background = _cardBgTex;

            _tickerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                fontStyle = FontStyle.Normal
            };
            _tickerStyle.normal.textColor = darkInk;
            UiTheme.ApplyDisplayFont(_tickerStyle);

            _companyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11
            };
            _companyStyle.normal.textColor = mutedInk;
            UiTheme.ApplyBodyFont(_companyStyle);

            _priceStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold
            };
            _priceStyle.normal.textColor = darkInk;
            UiTheme.ApplyMonoFont(_priceStyle);

            _deltaStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold
            };
            UiTheme.ApplyMonoFont(_deltaStyle);

            _sharesStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11
            };
            _sharesStyle.normal.textColor = mutedInk;
            UiTheme.ApplyMonoFont(_sharesStyle);

            _buyButtonStyle = CreateColoredButtonStyle(_buyBtnTex, Color.white, 12, FontStyle.Bold);
            _sellButtonStyle = CreateColoredButtonStyle(_sellBtnTex, Color.white, 12, FontStyle.Bold);
            _megaBuyButtonStyle = CreateColoredButtonStyle(_megaBuyBtnTex, Color.white, 12, FontStyle.Bold);
            _megaSellButtonStyle = CreateColoredButtonStyle(_megaSellBtnTex, Color.white, 12, FontStyle.Bold);
            _win95ButtonStyle = CreateColoredButtonStyle(_win95BtnTex, darkInk, 12, FontStyle.Bold);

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

            _emailSubjectStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold
            };
            _emailSubjectStyle.normal.textColor = darkInk;
            UiTheme.ApplyBodyFont(_emailSubjectStyle);

            _emailMetaStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11
            };
            _emailMetaStyle.normal.textColor = mutedInk;
            UiTheme.ApplyMonoFont(_emailMetaStyle);

            _emailBodyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                wordWrap = true
            };
            _emailBodyStyle.normal.textColor = darkInk;
            UiTheme.ApplyBodyFont(_emailBodyStyle);

            _badgeStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold
            };
            UiTheme.ApplyMonoFont(_badgeStyle);

            _stylesInitialized = true;
        }

        private static void DrawBevel(Rect rect, Texture2D topLeftTex, Texture2D bottomRightTex, float thickness)
        {
            // Top & Left
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, thickness), topLeftTex);
            GUI.DrawTexture(new Rect(rect.x, rect.y, thickness, rect.height), topLeftTex);
            // Bottom & Right
            GUI.DrawTexture(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), bottomRightTex);
            GUI.DrawTexture(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), bottomRightTex);
        }

        private static GUIStyle CreateColoredButtonStyle(Texture2D background, Color textColor, int fontSize, FontStyle fontStyle)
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
            style.normal.textColor = textColor;
            style.hover.textColor = textColor;
            style.active.textColor = textColor;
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
