using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RivalFirms
{
    /// <summary>
    /// Interactive IT / Hacker Server Room Terminal UI (IMGUI).
    /// Tab 1: Network Defense & Header Scan (Power, Firewall, Backdoor Alarm, Intrusion Trace & Kick, Flagged Email Verification).
    /// Tab 2: Rival Network Hack (Timed breach progress bar + 2-button hex calibration minigame -> Live Rival Inbox spy view).
    /// </summary>
    public class ITHackerUI : MonoBehaviour
    {
        private enum TerminalTab
        {
            NetworkDefense = 0,
            RivalHack = 1
        }

        private enum HackPhase
        {
            Idle = 0,
            Breaching = 1,
            Connected = 2
        }

        private const float BaseHackDurationSeconds = 6f;
        private const float FirewallHackDurationSeconds = 11f;
        private const float BaseConnectedSafeSeconds = 15f;
        private const float FirewallConnectedSafeSeconds = 8f;
        private const float CalibrationBoost = 0.25f;
        private const float CalibrationMissPenalty = 0.10f;

        private static readonly string[] HexCodes =
        {
            "0x7F", "0xA4", "0x3C", "0xE9", "0x5B", "0x92", "0xD1", "0x4E", "0xC8", "0x1A"
        };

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

        private Vector2 _defenseScrollPos;
        private Vector2 _rivalInboxScrollPos;

        // Offense minigame state
        private HackPhase _hackPhase = HackPhase.Idle;
        private float _hackProgress;
        private float _connectedTimeRemaining;
        private bool _connectedAlertSent;
        private string _targetHexCode = "0x7F";
        private string _leftButtonHex = "0x7F";
        private string _rightButtonHex = "0xA4";
        private bool _correctIsLeft = true;

        private NetworkedPlayerController _subscribedPlayer;
        private string _feedbackMessage = string.Empty;
        private bool _feedbackSuccess = true;
        private float _feedbackExpiresAt;

        // Cached IMGUI styles & textures
        private bool _stylesInitialized;
        private Texture2D _bezelTex;
        private Texture2D _hintBgTex;
        private Texture2D _windowBgTex;
        private Texture2D _headerBgTex;
        private Texture2D _cardBgTex;
        private Texture2D _tabActiveTex;
        private Texture2D _tabInactiveTex;
        private Texture2D _actionBtnTex;
        private Texture2D _dangerBtnTex;
        private Texture2D _alertBgTex;
        private Texture2D _progressBgTex;
        private Texture2D _progressFillTex;
        private Texture2D _feedbackOkTex;
        private Texture2D _feedbackErrTex;

        private GUIStyle _windowStyle;
        private GUIStyle _headerBarStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _subHeaderStyle;
        private GUIStyle _sectionStyle;
        private GUIStyle _cardStyle;
        private GUIStyle _bodyStyle;
        private GUIStyle _metaStyle;
        private GUIStyle _badgeStyle;
        private GUIStyle _tabActiveStyle;
        private GUIStyle _tabInactiveStyle;
        private GUIStyle _actionBtnStyle;
        private GUIStyle _dangerBtnStyle;
        private GUIStyle _alertBannerStyle;
        private GUIStyle _feedbackOkStyle;
        private GUIStyle _feedbackErrStyle;
        private GUIStyle _hexPromptStyle;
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
            UpdateHackSimulation(Time.deltaTime);

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                Close(relockCursor: true);
            }
        }

        public void Open(FirmId firm)
        {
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
            ResetHackSession();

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

        /// <summary>
        /// Called via TargetRpc when rival IT clicks "Trace &amp; Kick Hacker".
        /// Immediately terminates any active breach and closes the terminal.
        /// </summary>
        public void ForceKickFromHack()
        {
            ResetHackSession();
            ShowFeedback(false, "CONNECTION TERMINATED — Rival IT traced and kicked you!");
            Close(relockCursor: true);
        }

        private void UpdateHackSimulation(float dt)
        {
            FirmId rivalFirm = GetRivalFirm();
            bool rivalFirewall = FirmSystemsManager.Instance != null && FirmSystemsManager.Instance.HasFirewall(rivalFirm);

            if (_hackPhase == HackPhase.Breaching)
            {
                float duration = rivalFirewall ? FirewallHackDurationSeconds : BaseHackDurationSeconds;
                _hackProgress = Mathf.Clamp01(_hackProgress + dt / duration);

                if (_hackProgress >= 1f)
                {
                    _hackPhase = HackPhase.Connected;
                    _connectedTimeRemaining = rivalFirewall ? FirewallConnectedSafeSeconds : BaseConnectedSafeSeconds;
                    _connectedAlertSent = false;
                    ShowFeedback(true, $"BREACH SUCCESSFUL! Viewing {rivalFirm} live inbox.");
                }
            }
            else if (_hackPhase == HackPhase.Connected)
            {
                if (_connectedTimeRemaining > 0f)
                {
                    _connectedTimeRemaining = Mathf.Max(0f, _connectedTimeRemaining - dt);
                    if (_connectedTimeRemaining <= 0f && !_connectedAlertSent)
                    {
                        _connectedAlertSent = true;
                        NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
                        if (local != null)
                        {
                            local.CmdReportHackIntrusion(rivalFirm);
                        }
                        ShowFeedback(false, "STAYED CONNECTED TOO LONG — Intrusion Alert triggered on rival IT!");
                    }
                }
            }
        }

        private void StartHackBreach()
        {
            _hackPhase = HackPhase.Breaching;
            _hackProgress = 0f;
            _connectedAlertSent = false;
            RollCalibrationPrompt();
        }

        private void ResetHackSession()
        {
            _hackPhase = HackPhase.Idle;
            _hackProgress = 0f;
            _connectedTimeRemaining = 0f;
            _connectedAlertSent = false;
        }

        private void RollCalibrationPrompt()
        {
            int targetIdx = Random.Range(0, HexCodes.Length);
            int decoyIdx = (targetIdx + Random.Range(1, HexCodes.Length)) % HexCodes.Length;

            _targetHexCode = HexCodes[targetIdx];
            _correctIsLeft = Random.value >= 0.5f;
            _leftButtonHex = _correctIsLeft ? _targetHexCode : HexCodes[decoyIdx];
            _rightButtonHex = _correctIsLeft ? HexCodes[decoyIdx] : _targetHexCode;
        }

        private void HandleCalibrationClick(bool clickedLeft)
        {
            if (_hackPhase != HackPhase.Breaching)
            {
                return;
            }

            if (clickedLeft == _correctIsLeft)
            {
                _hackProgress = Mathf.Clamp01(_hackProgress + CalibrationBoost);
                ShowFeedback(true, $"Packet aligned ({_targetHexCode})! +25% breach progress.");
                if (_hackProgress >= 1f)
                {
                    FirmId rivalFirm = GetRivalFirm();
                    bool rivalFirewall = FirmSystemsManager.Instance != null && FirmSystemsManager.Instance.HasFirewall(rivalFirm);
                    _hackPhase = HackPhase.Connected;
                    _connectedTimeRemaining = rivalFirewall ? FirewallConnectedSafeSeconds : BaseConnectedSafeSeconds;
                    _connectedAlertSent = false;
                    ShowFeedback(true, $"BREACH SUCCESSFUL! Viewing {rivalFirm} live inbox.");
                    return;
                }
            }
            else
            {
                _hackProgress = Mathf.Max(0f, _hackProgress - CalibrationMissPenalty);
                NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
                if (local != null)
                {
                    local.CmdReportHackIntrusion(GetRivalFirm());
                }
                ShowFeedback(false, "CALIBRATION MISMATCH! Intrusion Alert triggered on rival IT!");
            }

            RollCalibrationPrompt();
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

            const float bezel = 4f;
            Rect bezelRect = new Rect(windowRect.x - bezel, windowRect.y - bezel, windowRect.width + bezel * 2f, windowRect.height + bezel * 2f);
            GUI.DrawTexture(bezelRect, _bezelTex);

            GUI.Box(windowRect, GUIContent.none, _windowStyle);

            GUILayout.BeginArea(new Rect(windowRect.x + 10f, windowRect.y + 8f, windowRect.width - 20f, windowRect.height - 16f));
            DrawHeader();
            GUILayout.Space(6f);
            DrawTabBar();
            GUILayout.Space(6f);

            if (!string.IsNullOrEmpty(_feedbackMessage) && Time.unscaledTime < _feedbackExpiresAt)
            {
                GUILayout.Label(_feedbackMessage, _feedbackSuccess ? _feedbackOkStyle : _feedbackErrStyle, GUILayout.Height(24f));
                GUILayout.Space(4f);
            }

            if (_activeTab == TerminalTab.NetworkDefense)
            {
                DrawNetworkDefenseTab();
            }
            else
            {
                DrawRivalHackTab();
            }

            GUILayout.EndArea();

            Rect hintRect = new Rect(bezelRect.x, bezelRect.yMax + 4f, bezelRect.width, 24f);
            GUI.Label(hintRect, "Hold [Right-Click] to look around the office  |  [ESC] Stand Up", _hintBarStyle);
        }

        private void DrawHeader()
        {
            string firmLabel = _activeFirm == FirmId.None ? "CORPORATE" : FirmNames.GetUpper(_activeFirm);

            GUILayout.BeginVertical(_headerBarStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label($"{firmLabel} — IT / HACKER TERMINAL", _titleStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Stand Up [ESC]", GUILayout.Width(112f), GUILayout.Height(24f)))
            {
                _pendingClose = true;
            }
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
        }

        private void DrawTabBar()
        {
            int flaggedCount = CountFlaggedEmails(_activeFirm);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(
                    $"Network Defense ({flaggedCount})",
                    _activeTab == TerminalTab.NetworkDefense ? _tabActiveStyle : _tabInactiveStyle,
                    GUILayout.Height(28f),
                    GUILayout.Width(185f)))
            {
                _pendingTab = TerminalTab.NetworkDefense;
            }

            GUILayout.Space(6f);

            if (GUILayout.Button(
                    "Rival Network Hack",
                    _activeTab == TerminalTab.RivalHack ? _tabActiveStyle : _tabInactiveStyle,
                    GUILayout.Height(28f),
                    GUILayout.Width(175f)))
            {
                _pendingTab = TerminalTab.RivalHack;
            }

            GUILayout.FlexibleSpace();
            GUILayout.Label("NETSEC OS v4.2", _subHeaderStyle);
            GUILayout.EndHorizontal();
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
            DrawStatusPill("POWER", powerCut ? "CUT!" : "ONLINE", powerCut ? new Color(1f, 0.35f, 0.35f) : new Color(0.32f, 0.90f, 0.48f));
            GUILayout.Space(18f);
            DrawStatusPill("FIREWALL", hasFirewall ? "ACTIVE" : "NONE", hasFirewall ? new Color(0.32f, 0.90f, 0.48f) : new Color(0.70f, 0.76f, 0.84f));
            GUILayout.Space(18f);
            DrawStatusPill("BACKDOOR ALARM", hasBackdoorAlarm ? "ARMED" : "NONE", hasBackdoorAlarm ? new Color(0.32f, 0.90f, 0.48f) : new Color(0.70f, 0.76f, 0.84f));
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);

            // Active Intrusion Alert Banner
            if (intrusionAlert)
            {
                GUILayout.BeginHorizontal(_alertBannerStyle);
                GUILayout.Label("INTRUSION ALERT: RIVAL HACKER DETECTED IN YOUR NETWORK!", _sectionStyle);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("TRACE & KICK HACKER", _dangerBtnStyle, GUILayout.Width(190f), GUILayout.Height(30f)))
                {
                    if (local != null)
                    {
                        local.CmdTraceAndKickHacker();
                    }
                }
                GUILayout.EndHorizontal();
                GUILayout.Space(6f);
            }

            // Active Backdoor Alarm Banner
            if (backdoorAlert)
            {
                GUILayout.BeginHorizontal(_alertBannerStyle);
                GUILayout.Label("SECURITY ALERT: MAINTENANCE BACKDOOR WAS JUST OPENED!", _sectionStyle);
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
                GUILayout.Space(6f);
            }

            GUILayout.Label("FLAGGED EMAILS — DEEP HEADER SCAN", _sectionStyle);
            GUILayout.Space(4f);

            MarketManager market = MarketManager.Instance;
            _defenseScrollPos = GUILayout.BeginScrollView(_defenseScrollPos);

            int shown = 0;
            if (market != null && market.Emails != null)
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
                            DrawBadge("VERIFIED FORGED", new Color(1f, 0.35f, 0.35f, 1f));
                        }
                        else
                        {
                            DrawBadge("VERIFIED LEGIT", new Color(0.32f, 0.90f, 0.48f, 1f));
                        }
                    }
                    else
                    {
                        DrawBadge("PENDING SCAN", new Color(0.95f, 0.78f, 0.25f, 1f));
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
                GUILayout.Label("No emails have been flagged for IT Header Scan yet. Analysts can flag suspicious tips from their Desk PC.", _metaStyle);
            }

            GUILayout.EndScrollView();
        }

        private void DrawRivalHackTab()
        {
            FirmId rivalFirm = GetRivalFirm();
            bool rivalFirewall = FirmSystemsManager.Instance != null && FirmSystemsManager.Instance.HasFirewall(rivalFirm);

            GUILayout.BeginVertical(_cardStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label($"TARGET: {rivalFirm} CORPORATE NETWORK", _sectionStyle);
            GUILayout.FlexibleSpace();
            DrawBadge(
                rivalFirewall ? "RIVAL FIREWALL DETECTED (SLOWER BREACH)" : "STANDARD SECURITY",
                rivalFirewall ? new Color(1f, 0.55f, 0.25f, 1f) : new Color(0.45f, 0.80f, 1f, 1f));
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();

            GUILayout.Space(8f);

            if (_hackPhase == HackPhase.Idle)
            {
                GUILayout.BeginVertical(_cardStyle);
                GUILayout.Label("Tap into the rival firm's mail server to read their live insider tips and Daily Digest.", _bodyStyle);
                GUILayout.Label("During the breach, click the matching hex packet code for +25% speed. Clicking wrong triggers an immediate Intrusion Alert!", _metaStyle);
                GUILayout.Space(12f);

                if (GUILayout.Button("INITIATE RIVAL NETWORK BREACH", _actionBtnStyle, GUILayout.Height(38f)))
                {
                    StartHackBreach();
                }
                GUILayout.EndVertical();
                return;
            }

            if (_hackPhase == HackPhase.Breaching)
            {
                GUILayout.BeginVertical(_cardStyle);
                GUILayout.Label($"BREACHING {rivalFirm} FIREWALL... {Mathf.RoundToInt(_hackProgress * 100f)}%", _sectionStyle);
                GUILayout.Space(6f);

                Rect barRect = GUILayoutUtility.GetRect(10f, 24f, GUILayout.ExpandWidth(true));
                GUI.DrawTexture(barRect, _progressBgTex);
                Rect fillRect = new Rect(barRect.x, barRect.y, barRect.width * Mathf.Clamp01(_hackProgress), barRect.height);
                GUI.DrawTexture(fillRect, _progressFillTex);

                GUILayout.Space(14f);
                GUILayout.Label($"PACKET CALIBRATION — CLICK MATCHING HEX CODE:  [ {_targetHexCode} ]", _hexPromptStyle);
                GUILayout.Space(8f);

                GUILayout.BeginHorizontal();
                if (GUILayout.Button(_leftButtonHex, _actionBtnStyle, GUILayout.Height(44f)))
                {
                    HandleCalibrationClick(clickedLeft: true);
                }
                GUILayout.Space(14f);
                if (GUILayout.Button(_rightButtonHex, _actionBtnStyle, GUILayout.Height(44f)))
                {
                    HandleCalibrationClick(clickedLeft: false);
                }
                GUILayout.EndHorizontal();

                GUILayout.Space(12f);
                if (GUILayout.Button("ABORT BREACH", _dangerBtnStyle, GUILayout.Width(150f), GUILayout.Height(28f)))
                {
                    ResetHackSession();
                }
                GUILayout.EndVertical();
                return;
            }

            // Connected: Show Rival Firm's Live Inbox + Auto-Alert Countdown + Audit Books for Scandal
            GUILayout.BeginHorizontal(_cardStyle);
            if (_connectedAlertSent)
            {
                DrawBadge("INTRUSION ALERT ACTIVE — RIVAL IT CAN TRACE & KICK YOU!", new Color(1f, 0.35f, 0.35f, 1f));
            }
            else
            {
                DrawBadge($"STEALTH WINDOW: {_connectedTimeRemaining:0.0}s BEFORE AUTO-ALERT", new Color(0.95f, 0.78f, 0.25f, 1f));
            }
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("AUDIT BOOKS", _dangerBtnStyle, GUILayout.Width(130f), GUILayout.Height(26f)))
            {
                NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
                if (local != null)
                {
                    local.CmdAuditRivalBooks(rivalFirm);
                }
            }
            GUILayout.Space(6f);
            if (GUILayout.Button("DISCONNECT", _dangerBtnStyle, GUILayout.Width(105f), GUILayout.Height(26f)))
            {
                ResetHackSession();
                ShowFeedback(true, "Disconnected from rival network.");
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);

            MarketManager market = MarketManager.Instance;

            // Compact RIVAL PORTFOLIO & RECENT TRADES spy panel
            DrawRivalPortfolioPanel(market, rivalFirm);

            GUILayout.Space(6f);
            GUILayout.Label($"{rivalFirm} LIVE INBOX (INTERCEPTED)", _sectionStyle);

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
                    if (email.isForged)
                    {
                        DrawBadge("FORGED", new Color(1f, 0.45f, 0.25f, 1f));
                    }
                    else if (email.isInsiderTip)
                    {
                        DrawBadge("INSIDER TIP", new Color(0.95f, 0.78f, 0.25f, 1f));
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
                GUILayout.Label($"No messages found in {rivalFirm}'s inbox yet.", _metaStyle);
            }

            GUILayout.EndScrollView();
        }

        private void DrawRivalPortfolioPanel(MarketManager market, FirmId rivalFirm)
        {
            GUILayout.BeginVertical(_cardStyle);
            GUILayout.Label($"RIVAL PORTFOLIO & RECENT TRADES ({rivalFirm})", _sectionStyle);

            if (market == null)
            {
                GUILayout.Label("Market feed unavailable.", _metaStyle);
                GUILayout.EndVertical();
                return;
            }

            bool foundFinance = false;
            FirmFinanceState rivalFinance = default;
            if (market.FirmFinances != null)
            {
                for (int i = 0; i < market.FirmFinances.Count; i++)
                {
                    if (market.FirmFinances[i].firmId == rivalFirm)
                    {
                        rivalFinance = market.FirmFinances[i];
                        foundFinance = true;
                        break;
                    }
                }
            }

            if (foundFinance)
            {
                GUILayout.Label(
                    $"Liquid Cash: ${rivalFinance.liquidCash:N0}   |   Net Worth: ${rivalFinance.netWorth:N0}",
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
                    string verb = rec.isBuy ? "BUY" : "SELL";
                    string tag = rec.isForged ? " [COOKED]" : (rec.isMegaBet ? " [MEGA]" : string.Empty);
                    string trader = string.IsNullOrWhiteSpace(rec.playerName) ? "Employee" : rec.playerName;
                    GUILayout.Label(
                        $"• D{rec.dayNumber} {verb} {rec.shares} {rec.ticker} (${rec.dollarAmount:N0}) — {trader}{tag}",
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

            _bezelTex = MakeSolidTexture(new Color(0.14f, 0.24f, 0.26f, 0.96f));
            _hintBgTex = MakeSolidTexture(new Color(0.04f, 0.08f, 0.09f, 0.86f));
            _windowBgTex = MakeSolidTexture(new Color(0.07f, 0.10f, 0.12f, 0.94f));
            _headerBgTex = MakeSolidTexture(new Color(0.10f, 0.17f, 0.20f, 1f));
            _cardBgTex = MakeSolidTexture(new Color(0.12f, 0.16f, 0.19f, 1f));
            _tabActiveTex = MakeSolidTexture(new Color(0.14f, 0.48f, 0.52f, 1f));
            _tabInactiveTex = MakeSolidTexture(new Color(0.15f, 0.19f, 0.22f, 1f));
            _actionBtnTex = MakeSolidTexture(new Color(0.16f, 0.50f, 0.46f, 1f));
            _dangerBtnTex = MakeSolidTexture(new Color(0.68f, 0.16f, 0.16f, 1f));
            _alertBgTex = MakeSolidTexture(new Color(0.42f, 0.10f, 0.10f, 0.95f));
            _progressBgTex = MakeSolidTexture(new Color(0.08f, 0.11f, 0.13f, 1f));
            _progressFillTex = MakeSolidTexture(new Color(0.20f, 0.80f, 0.55f, 1f));
            _feedbackOkTex = MakeSolidTexture(new Color(0.12f, 0.35f, 0.24f, 0.95f));
            _feedbackErrTex = MakeSolidTexture(new Color(0.48f, 0.14f, 0.14f, 0.95f));

            _windowStyle = new GUIStyle(GUI.skin.box);
            _windowStyle.normal.background = _windowBgTex;

            _headerBarStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(12, 12, 10, 10) };
            _headerBarStyle.normal.background = _headerBgTex;

            _titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 17, fontStyle = FontStyle.Normal };
            _titleStyle.normal.textColor = new Color(0.75f, 0.98f, 0.92f, 1f);
            UiTheme.ApplyDisplayFont(_titleStyle);

            _subHeaderStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight };
            _subHeaderStyle.normal.textColor = new Color(0.62f, 0.82f, 0.80f, 1f);
            UiTheme.ApplyMonoFont(_subHeaderStyle);

            _sectionStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Normal };
            _sectionStyle.normal.textColor = Color.white;
            UiTheme.ApplyDisplayFont(_sectionStyle);

            _cardStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(12, 12, 10, 10) };
            _cardStyle.normal.background = _cardBgTex;

            _bodyStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = true };
            _bodyStyle.normal.textColor = new Color(0.90f, 0.94f, 0.96f, 1f);

            _metaStyle = new GUIStyle(GUI.skin.label) { fontSize = 11 };
            _metaStyle.normal.textColor = new Color(0.68f, 0.78f, 0.82f, 1f);
            UiTheme.ApplyMonoFont(_metaStyle);

            _badgeStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold };

            _tabActiveStyle = CreateButtonStyle(_tabActiveTex, 13, FontStyle.Bold);
            _tabInactiveStyle = CreateButtonStyle(_tabInactiveTex, 13, FontStyle.Normal);
            _actionBtnStyle = CreateButtonStyle(_actionBtnTex, 13, FontStyle.Bold);
            _dangerBtnStyle = CreateButtonStyle(_dangerBtnTex, 13, FontStyle.Bold);

            _alertBannerStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(12, 12, 8, 8) };
            _alertBannerStyle.normal.background = _alertBgTex;

            _feedbackOkStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(10, 10, 4, 4)
            };
            _feedbackOkStyle.normal.background = _feedbackOkTex;
            _feedbackOkStyle.normal.textColor = new Color(0.80f, 1f, 0.86f, 1f);

            _feedbackErrStyle = new GUIStyle(_feedbackOkStyle);
            _feedbackErrStyle.normal.background = _feedbackErrTex;
            _feedbackErrStyle.normal.textColor = new Color(1f, 0.82f, 0.82f, 1f);

            _hexPromptStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _hexPromptStyle.normal.textColor = new Color(0.98f, 0.88f, 0.38f, 1f);
            UiTheme.ApplyMonoFont(_hexPromptStyle);

            _hintBarStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _hintBarStyle.normal.background = _hintBgTex;
            _hintBarStyle.normal.textColor = new Color(0.75f, 0.95f, 0.92f, 1f);

            _stylesInitialized = true;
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
