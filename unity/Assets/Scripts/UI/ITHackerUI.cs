using System;
using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RivalFirms
{
    /// <summary>
    /// Interactive IT / Hacker Server Room Terminal UI (IMGUI) rendered as a
    /// Retro Windows 95 / Corporate OS Desktop inside a 4:3 Monitor Bezel.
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

        // Cached IMGUI textures (created lazily on first OnGUI, destroyed in OnDestroy)
        private bool _stylesInitialized;
        private Texture2D _bezelFirmATex;
        private Texture2D _bezelFirmBTex;
        private Texture2D _bezelHighlightLightTex;
        private Texture2D _bezelShadowLightTex;
        private Texture2D _bezelHighlightDarkTex;
        private Texture2D _bezelShadowDarkTex;
        private Texture2D _crtRecessTex;
        private Texture2D _ledGreenTex;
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

            if (Instance == this)
            {
                Instance = null;
            }

            DestroyTexture(ref _bezelFirmATex);
            DestroyTexture(ref _bezelFirmBTex);
            DestroyTexture(ref _bezelHighlightLightTex);
            DestroyTexture(ref _bezelShadowLightTex);
            DestroyTexture(ref _bezelHighlightDarkTex);
            DestroyTexture(ref _bezelShadowDarkTex);
            DestroyTexture(ref _crtRecessTex);
            DestroyTexture(ref _ledGreenTex);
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
            int targetIdx = UnityEngine.Random.Range(0, HexCodes.Length);
            int decoyIdx = (targetIdx + UnityEngine.Random.Range(1, HexCodes.Length)) % HexCodes.Length;

            _targetHexCode = HexCodes[targetIdx];
            _correctIsLeft = UnityEngine.Random.value >= 0.5f;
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

            // Hide monitor OS while holding Right-Click to peek around the 3D office.
            if (NetworkedPlayerController.LocalPlayer != null && NetworkedPlayerController.LocalPlayer.IsLookingAroundWhileSeated)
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

            // Centered 4:3 CRT / Monitor Bezel geometry.
            float monitorH = Mathf.Clamp(Screen.height * 0.84f, 520f, 860f);
            float monitorW = Mathf.Min(Screen.width - 120f, monitorH * 1.24f);
            float monitorX = (Screen.width - monitorW) * 0.5f;
            float monitorY = (Screen.height - monitorH) * 0.5f;

            Rect outerBezelRect = new Rect(monitorX, monitorY, monitorW, monitorH);
            const float outerBezelThickness = 22f;
            const float crtRecessThickness = 8f;

            Rect recessRect = new Rect(
                outerBezelRect.x + outerBezelThickness,
                outerBezelRect.y + outerBezelThickness,
                outerBezelRect.width - outerBezelThickness * 2f,
                outerBezelRect.height - outerBezelThickness * 2f);

            Rect screenRect = new Rect(
                recessRect.x + crtRecessThickness,
                recessRect.y + crtRecessThickness,
                recessRect.width - crtRecessThickness * 2f,
                recessRect.height - crtRecessThickness * 2f);

            bool isColdman = _activeFirm == FirmId.FirmB;

            // 1. Chunky Outer Monitor Bezel + 3D plastic rim + LED indicator
            GUI.DrawTexture(outerBezelRect, isColdman ? _bezelFirmBTex : _bezelFirmATex);
            DrawBevel(
                outerBezelRect,
                isColdman ? _bezelHighlightDarkTex : _bezelHighlightLightTex,
                isColdman ? _bezelShadowDarkTex : _bezelShadowLightTex,
                3f);

            string monitorBrand = isColdman ? "COLDMAN NETSEC-CRT 95" : "JK MORGAN SERVER-CRT 95";
            Rect brandRect = new Rect(outerBezelRect.x + 24f, outerBezelRect.yMax - 20f, outerBezelRect.width - 68f, 18f);
            Color prevBrandColor = _bezelBrandStyle.normal.textColor;
            _bezelBrandStyle.normal.textColor = isColdman
                ? new Color(0.62f, 0.68f, 0.78f, 1f)
                : new Color(0.32f, 0.30f, 0.26f, 1f);
            GUI.Label(brandRect, monitorBrand, _bezelBrandStyle);
            _bezelBrandStyle.normal.textColor = prevBrandColor;

            Rect ledRect = new Rect(outerBezelRect.xMax - 36f, outerBezelRect.yMax - 14f, 10f, 6f);
            GUI.DrawTexture(ledRect, _ledGreenTex);

            // 2. Inner dark CRT glass recess
            GUI.DrawTexture(recessRect, _crtRecessTex);

            // 3. Retro Desktop Wallpaper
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
            DrawApplicationWindow(appWindowRect, flaggedCount);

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
                isDefense ? "MODULE: DEFENSE & HEADER SCAN" : $"MODULE: RIVAL INTRUSION ({GetRivalFirm()})",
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
            Rect paneReserve = GUILayoutUtility.GetRect(10f, 10f, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            GUI.DrawTexture(paneReserve, _winContentBgTex);
            DrawBevel(paneReserve, _bevelMidTex, _bevelWhiteTex, 2f);

            Rect contentAreaRect = new Rect(paneReserve.x + 6f, paneReserve.y + 6f, paneReserve.width - 12f, paneReserve.height - 12f);
            GUILayout.BeginArea(contentAreaRect);
            if (_activeTab == TerminalTab.NetworkDefense)
            {
                DrawNetworkDefenseTab();
            }
            else
            {
                DrawRivalHackTab();
            }
            GUILayout.EndArea();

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

            // Active Intrusion Alert Banner
            if (intrusionAlert)
            {
                GUILayout.BeginHorizontal(_alertBannerStyle);
                GUILayout.Label("INTRUSION ALERT: RIVAL HACKER DETECTED IN YOUR NETWORK!", _alertSectionStyle);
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
                rivalFirewall ? HexColor(0xB3, 0x47, 0x00) : HexColor(0x10, 0x4E, 0x8B));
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
                DrawBevel(barRect, _bevelMidTex, _bevelWhiteTex, 1.5f);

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
                DrawBadge("INTRUSION ALERT ACTIVE — RIVAL IT CAN TRACE & KICK YOU!", HexColor(0xB8, 0x16, 0x16));
            }
            else
            {
                DrawBadge($"STEALTH WINDOW: {_connectedTimeRemaining:0.0}s BEFORE AUTO-ALERT", HexColor(0x9E, 0x5B, 0x00));
            }
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("AUDIT BOOKS FOR SCANDAL", _dangerBtnStyle, GUILayout.Width(190f), GUILayout.Height(26f)))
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
                        DrawBadge("FORGED", HexColor(0xB8, 0x16, 0x16));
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

            // Monitor bezel & CRT palette
            _bezelFirmATex = MakeSolidTexture(HexColor(0xB5, 0xAC, 0x98));       // #B5AC98 warm retro beige
            _bezelFirmBTex = MakeSolidTexture(HexColor(0x23, 0x27, 0x30));       // #232730 sleek dark slate
            _bezelHighlightLightTex = MakeSolidTexture(HexColor(0xD4, 0xCC, 0xBA));
            _bezelShadowLightTex = MakeSolidTexture(HexColor(0x74, 0x6D, 0x5E));
            _bezelHighlightDarkTex = MakeSolidTexture(HexColor(0x3B, 0x41, 0x4F));
            _bezelShadowDarkTex = MakeSolidTexture(HexColor(0x0E, 0x10, 0x15));
            _crtRecessTex = MakeSolidTexture(HexColor(0x12, 0x14, 0x18));        // #121418 dark CRT recess
            _ledGreenTex = MakeSolidTexture(HexColor(0x2E, 0xD5, 0x56));

            // Desktop wallpapers
            _wallpaperFirmATex = MakeSolidTexture(HexColor(0x7C, 0x98, 0x9B));   // #7C989B Win95 gray-teal
            _wallpaperFirmBTex = MakeSolidTexture(HexColor(0x1C, 0x25, 0x32));   // #1C2532 Coldman dark slate-blue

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
            _desktopIconLabelStyle.normal.textColor = Color.white;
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
