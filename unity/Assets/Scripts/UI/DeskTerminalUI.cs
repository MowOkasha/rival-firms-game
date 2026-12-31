using System;
using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RivalFirms
{
    /// <summary>
    /// Interactive corporate OS desktop overlay (IMGUI) opened when a player uses
    /// an Analyst Desk PC or the Boss Main Terminal.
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

        private Vector2 _marketScrollPos;
        private Vector2 _inboxScrollPos;

        private NetworkedPlayerController _subscribedPlayer;
        private string _feedbackMessage = string.Empty;
        private bool _feedbackSuccess = true;
        private float _feedbackExpiresAt;

        // Cached IMGUI styles and textures (created lazily on first OnGUI, destroyed in OnDestroy).
        private bool _stylesInitialized;
        private Texture2D _bezelTex;
        private Texture2D _hintBgTex;
        private Texture2D _windowBgTex;
        private Texture2D _headerBgTex;
        private Texture2D _cardBgTex;
        private Texture2D _tabActiveTex;
        private Texture2D _tabInactiveTex;
        private Texture2D _buyBtnTex;
        private Texture2D _sellBtnTex;
        private Texture2D _megaBuyBtnTex;
        private Texture2D _megaSellBtnTex;
        private Texture2D _feedbackOkTex;
        private Texture2D _feedbackErrTex;

        private GUIStyle _windowStyle;
        private GUIStyle _headerBarStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _subHeaderStyle;
        private GUIStyle _financeValueStyle;
        private GUIStyle _cardStyle;
        private GUIStyle _tickerStyle;
        private GUIStyle _companyStyle;
        private GUIStyle _priceStyle;
        private GUIStyle _deltaStyle;
        private GUIStyle _sharesStyle;
        private GUIStyle _tabActiveStyle;
        private GUIStyle _tabInactiveStyle;
        private GUIStyle _buyButtonStyle;
        private GUIStyle _sellButtonStyle;
        private GUIStyle _megaBuyButtonStyle;
        private GUIStyle _megaSellButtonStyle;
        private GUIStyle _feedbackOkStyle;
        private GUIStyle _feedbackErrStyle;
        private GUIStyle _emailSubjectStyle;
        private GUIStyle _emailMetaStyle;
        private GUIStyle _emailBodyStyle;
        private GUIStyle _badgeStyle;
        private GUIStyle _hintBarStyle;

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

            if (Instance == this)
            {
                Instance = null;
            }

            DestroyTexture(ref _bezelTex);
            DestroyTexture(ref _hintBgTex);
            DestroyTexture(ref _windowBgTex);
            DestroyTexture(ref _headerBgTex);
            DestroyTexture(ref _cardBgTex);
            DestroyTexture(ref _tabActiveTex);
            DestroyTexture(ref _tabInactiveTex);
            DestroyTexture(ref _buyBtnTex);
            DestroyTexture(ref _sellBtnTex);
            DestroyTexture(ref _megaBuyBtnTex);
            DestroyTexture(ref _megaSellBtnTex);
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

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                Close(relockCursor: true);
            }
        }

        /// <summary>
        /// Opens the terminal window on the local client and unlocks the mouse cursor.
        /// </summary>
        public void Open(bool isBossTerminal, FirmId firm)
        {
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
            EnsureStyles();

            // Compact monitor-framed overlay centered slightly lower-center so the 3D office remains visible.
            float width = Mathf.Min(620f, Screen.width - 36f);
            float height = Mathf.Min(440f, Screen.height - 70f);
            float x = (Screen.width - width) * 0.5f;
            float y = Mathf.Clamp((Screen.height - height) * 0.56f, 20f, Screen.height - height - 36f);
            Rect windowRect = new Rect(x, y, width, height);

            // Thin monitor bezel around the compact screen.
            const float bezel = 4f;
            Rect bezelRect = new Rect(windowRect.x - bezel, windowRect.y - bezel, windowRect.width + bezel * 2f, windowRect.height + bezel * 2f);
            GUI.DrawTexture(bezelRect, _bezelTex);

            GUI.Box(windowRect, GUIContent.none, _windowStyle);

            GUILayout.BeginArea(new Rect(windowRect.x + 10f, windowRect.y + 8f, windowRect.width - 20f, windowRect.height - 16f));
            DrawHeader();
            GUILayout.Space(6f);
            DrawTabBar();
            GUILayout.Space(6f);

            // Live trade / inbox feedback banner.
            bool hasFeedback = !string.IsNullOrEmpty(_feedbackMessage) && Time.unscaledTime < _feedbackExpiresAt;
            if (hasFeedback)
            {
                GUILayout.Label(_feedbackMessage, _feedbackSuccess ? _feedbackOkStyle : _feedbackErrStyle, GUILayout.Height(24f));
                GUILayout.Space(4f);
            }

            if (_activeTab == TerminalTab.MarketTrading)
            {
                DrawMarketTradingTab();
            }
            else
            {
                DrawFirmInboxTab();
            }

            GUILayout.EndArea();

            // Seated controls hint strip right beneath the monitor bezel.
            Rect hintRect = new Rect(bezelRect.x, bezelRect.yMax + 4f, bezelRect.width, 24f);
            GUI.Label(hintRect, "Hold [Right-Click] to look around the office  |  [ESC] Stand Up", _hintBarStyle);
        }

        private void DrawHeader()
        {
            MarketManager market = MarketManager.Instance;
            FirmFinanceState finance = market != null ? market.GetFirmFinance(_activeFirm) : default;

            string firmLabel = _activeFirm == FirmId.None ? "CORPORATE" : FirmNames.GetUpper(_activeFirm);
            string modeLabel = _isBossTerminal ? "BOSS MAIN TERMINAL" : "ANALYST DESK PC";

            GUILayout.BeginVertical(_headerBarStyle);

            GUILayout.BeginHorizontal();
            GUILayout.Label($"{firmLabel} — {modeLabel}", _titleStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Stand Up [ESC]", GUILayout.Width(112f), GUILayout.Height(24f)))
            {
                _pendingClose = true;
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(2f);

            GUILayout.BeginHorizontal();
            GUILayout.Label($"CASH: ${finance.liquidCash:N0}", _financeValueStyle, GUILayout.Width(175f));
            GUILayout.Label($"STOCKS: ${finance.stockValuation:N0}", _financeValueStyle, GUILayout.Width(185f));
            GUILayout.Label($"NET: ${finance.netWorth:N0}", _financeValueStyle);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();
        }

        private void DrawTabBar()
        {
            int unreadOrTotalEmails = CountFirmEmails();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(
                    "Market Trading",
                    _activeTab == TerminalTab.MarketTrading ? _tabActiveStyle : _tabInactiveStyle,
                    GUILayout.Height(28f),
                    GUILayout.Width(145f)))
            {
                _pendingTab = TerminalTab.MarketTrading;
            }

            GUILayout.Space(6f);

            if (GUILayout.Button(
                    $"Firm Inbox ({unreadOrTotalEmails})",
                    _activeTab == TerminalTab.FirmInbox ? _tabActiveStyle : _tabInactiveStyle,
                    GUILayout.Height(28f),
                    GUILayout.Width(145f)))
            {
                _pendingTab = TerminalTab.FirmInbox;
            }

            GUILayout.FlexibleSpace();

            if (_isBossTerminal)
            {
                GUILayout.Label("BOSS AUTHORITY: $25K MEGA-BETS ENABLED", _subHeaderStyle);
            }
            else
            {
                GUILayout.Label("ANALYST LIMIT: UP TO $5K PER ORDER", _subHeaderStyle);
            }
            GUILayout.EndHorizontal();
        }

        private void DrawMarketTradingTab()
        {
            MarketManager market = MarketManager.Instance;
            if (market == null || market.Stocks == null || market.Stocks.Count == 0)
            {
                GUILayout.Label("Market feed offline. Start the Fiscal Quarter to begin trading.", _subHeaderStyle);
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
                GUILayout.BeginVertical(GUILayout.Width(122f));
                GUILayout.Label(stock.ticker ?? "----", _tickerStyle);
                GUILayout.Label(stock.companyName ?? string.Empty, _companyStyle);
                GUILayout.EndVertical();

                // Center: Price + % Change + Held Shares
                GUILayout.BeginVertical(GUILayout.Width(112f));
                GUILayout.Label($"${stock.currentPrice:0.00}", _priceStyle);

                Color prevDeltaColor = _deltaStyle.normal.textColor;
                string arrow = deltaPct > 0.05f ? "▲" : (deltaPct < -0.05f ? "▼" : "─");
                string sign = deltaPct >= 0f ? "+" : string.Empty;
                _deltaStyle.normal.textColor = deltaPct > 0.05f
                    ? new Color(0.32f, 0.90f, 0.48f, 1f)
                    : (deltaPct < -0.05f ? new Color(1f, 0.38f, 0.38f, 1f) : new Color(0.75f, 0.78f, 0.82f, 1f));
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
                GUILayout.Label("Inbox service unavailable.", _subHeaderStyle);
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
                    DrawBadge("INSIDER TIP", new Color(0.95f, 0.76f, 0.22f, 1f));
                }

                if (email.isVerifiedByIT)
                {
                    if (email.verifiedResultIsForged)
                    {
                        DrawBadge("IT SCAN: FORGED", new Color(1f, 0.35f, 0.35f, 1f));
                    }
                    else
                    {
                        DrawBadge("IT SCAN: LEGIT", new Color(0.32f, 0.90f, 0.48f, 1f));
                    }
                }
                else if (email.isFlaggedForIT)
                {
                    DrawBadge("FLAGGED FOR IT", new Color(0.45f, 0.75f, 1f, 1f));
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
                if (GUILayout.Button(flagLabel, GUILayout.Width(130f), GUILayout.Height(26f)))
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
                GUILayout.Label("No messages in your firm inbox yet.", _subHeaderStyle);
            }

            GUILayout.EndScrollView();
        }

        private void DrawBadge(string text, Color textColor)
        {
            Color prevColor = _badgeStyle.normal.textColor;
            _badgeStyle.normal.textColor = textColor;
            GUILayout.Label($"[{text}]", _badgeStyle);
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

            _bezelTex = MakeSolidTexture(new Color(0.18f, 0.22f, 0.28f, 0.96f));
            _hintBgTex = MakeSolidTexture(new Color(0.05f, 0.07f, 0.10f, 0.86f));
            _windowBgTex = MakeSolidTexture(new Color(0.09f, 0.11f, 0.15f, 0.94f));
            _headerBgTex = MakeSolidTexture(new Color(0.13f, 0.17f, 0.23f, 1f));
            _cardBgTex = MakeSolidTexture(new Color(0.14f, 0.17f, 0.22f, 1f));
            _tabActiveTex = MakeSolidTexture(new Color(0.20f, 0.45f, 0.75f, 1f));
            _tabInactiveTex = MakeSolidTexture(new Color(0.17f, 0.20f, 0.26f, 1f));
            _buyBtnTex = MakeSolidTexture(new Color(0.14f, 0.46f, 0.27f, 1f));
            _sellBtnTex = MakeSolidTexture(new Color(0.58f, 0.18f, 0.18f, 1f));
            _megaBuyBtnTex = MakeSolidTexture(new Color(0.12f, 0.60f, 0.32f, 1f));
            _megaSellBtnTex = MakeSolidTexture(new Color(0.75f, 0.16f, 0.16f, 1f));
            _feedbackOkTex = MakeSolidTexture(new Color(0.12f, 0.35f, 0.22f, 0.95f));
            _feedbackErrTex = MakeSolidTexture(new Color(0.45f, 0.14f, 0.14f, 0.95f));

            _windowStyle = new GUIStyle(GUI.skin.box);
            _windowStyle.normal.background = _windowBgTex;

            _headerBarStyle = new GUIStyle(GUI.skin.box)
            {
                padding = new RectOffset(12, 12, 10, 10)
            };
            _headerBarStyle.normal.background = _headerBgTex;

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 17,
                fontStyle = FontStyle.Normal
            };
            _titleStyle.normal.textColor = Color.white;
            UiTheme.ApplyDisplayFont(_titleStyle);

            _subHeaderStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight
            };
            _subHeaderStyle.normal.textColor = new Color(0.78f, 0.84f, 0.92f, 1f);

            _financeValueStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold
            };
            _financeValueStyle.normal.textColor = new Color(0.85f, 0.93f, 1f, 1f);
            UiTheme.ApplyMonoFont(_financeValueStyle);

            _cardStyle = new GUIStyle(GUI.skin.box)
            {
                padding = new RectOffset(12, 12, 10, 10)
            };
            _cardStyle.normal.background = _cardBgTex;

            _tickerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 17,
                fontStyle = FontStyle.Normal
            };
            _tickerStyle.normal.textColor = Color.white;
            UiTheme.ApplyDisplayFont(_tickerStyle);

            _companyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11
            };
            _companyStyle.normal.textColor = new Color(0.72f, 0.77f, 0.84f, 1f);

            _priceStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 16,
                fontStyle = FontStyle.Bold
            };
            _priceStyle.normal.textColor = Color.white;
            UiTheme.ApplyMonoFont(_priceStyle);

            _deltaStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold
            };
            UiTheme.ApplyMonoFont(_deltaStyle);

            _sharesStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12
            };
            _sharesStyle.normal.textColor = new Color(0.76f, 0.82f, 0.90f, 1f);
            UiTheme.ApplyMonoFont(_sharesStyle);

            _tabActiveStyle = CreateColoredButtonStyle(_tabActiveTex, 13, FontStyle.Bold);
            _tabInactiveStyle = CreateColoredButtonStyle(_tabInactiveTex, 13, FontStyle.Normal);
            _buyButtonStyle = CreateColoredButtonStyle(_buyBtnTex, 12, FontStyle.Bold);
            _sellButtonStyle = CreateColoredButtonStyle(_sellBtnTex, 12, FontStyle.Bold);
            _megaBuyButtonStyle = CreateColoredButtonStyle(_megaBuyBtnTex, 13, FontStyle.Bold);
            _megaSellButtonStyle = CreateColoredButtonStyle(_megaSellBtnTex, 13, FontStyle.Bold);

            _feedbackOkStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(10, 10, 4, 4)
            };
            _feedbackOkStyle.normal.background = _feedbackOkTex;
            _feedbackOkStyle.normal.textColor = new Color(0.78f, 1f, 0.84f, 1f);

            _feedbackErrStyle = new GUIStyle(_feedbackOkStyle);
            _feedbackErrStyle.normal.background = _feedbackErrTex;
            _feedbackErrStyle.normal.textColor = new Color(1f, 0.82f, 0.82f, 1f);

            _emailSubjectStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold
            };
            _emailSubjectStyle.normal.textColor = Color.white;

            _emailMetaStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11
            };
            _emailMetaStyle.normal.textColor = new Color(0.70f, 0.76f, 0.84f, 1f);

            _emailBodyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                wordWrap = true
            };
            _emailBodyStyle.normal.textColor = new Color(0.92f, 0.94f, 0.97f, 1f);

            _badgeStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold
            };

            _hintBarStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _hintBarStyle.normal.background = _hintBgTex;
            _hintBarStyle.normal.textColor = new Color(0.84f, 0.90f, 0.98f, 1f);

            _stylesInitialized = true;
        }

        private static GUIStyle CreateColoredButtonStyle(Texture2D background, int fontSize, FontStyle fontStyle)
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
            return style;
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
