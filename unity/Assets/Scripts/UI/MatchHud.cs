using System;
using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Top-center Match Loop HUD bar, Hostile Takeover alert button,
    /// Boardroom day-summary overlay, and Match Over scoreboard overlay.
    /// </summary>
    public class MatchHud : MonoBehaviour
    {
        public static MatchHud Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private const float HostileTakeoverThreshold = 20000f;
        private const int MaxBoardroomTopTrades = 5;

        public bool IsBoardroomPanelOpen { get; private set; }

        private readonly List<TradeRecord> _dayTradesBuffer = new List<TradeRecord>(32);
        private readonly List<NetworkedPlayerController> _sameFirmStaffBuffer = new List<NetworkedPlayerController>(12);
        private readonly List<NetworkedPlayerController> _rivalInternsBuffer = new List<NetworkedPlayerController>(12);
        private MatchPhase _lastObservedPhase = MatchPhase.Lobby;
        private Vector2 _boardroomScrollPos;
        private Vector2 _revealScrollPos;

        private bool _stylesInitialized;
        private Texture2D _barBgTex;
        private Texture2D _overlayBackdropTex;
        private Texture2D _panelBgTex;
        private Texture2D _cardBgTex;
        private Texture2D _hostBtnTex;
        private Texture2D _dangerBtnTex;
        private Texture2D _poachBtnTex;
        private Texture2D _scandalBannerTex;
        private Texture2D _burnerBadgeTex;
        private Texture2D _takeoverBrightTex;
        private Texture2D _takeoverDarkTex;
        private Texture2D _standupBannerTex;
        private Texture2D _saboteurBtnTex;
        private Texture2D _controlsHintTex;
        private Texture2D _revealCardBgTex;

        private GUIStyle _barStyle;
        private GUIStyle _phaseStyle;
        private GUIStyle _timerStyle;
        private GUIStyle _firmAStyle;
        private GUIStyle _firmBStyle;
        private GUIStyle _roleStyle;
        private GUIStyle _hostBtnStyle;
        private GUIStyle _dangerBtnStyle;
        private GUIStyle _poachBtnStyle;
        private GUIStyle _saboteurBtnStyle;
        private GUIStyle _scandalBannerStyle;
        private GUIStyle _standupBannerStyle;
        private GUIStyle _burnerBadgeStyle;
        private GUIStyle _takeoverBrightStyle;
        private GUIStyle _takeoverDarkStyle;
        private GUIStyle _panelStyle;
        private GUIStyle _cardStyle;
        private GUIStyle _overlayTitleStyle;
        private GUIStyle _overlaySubtitleStyle;
        private GUIStyle _sectionHeaderStyle;
        private GUIStyle _bodyStyle;
        private GUIStyle _noteStyle;
        private GUIStyle _controlsHintStyle;
        private GUIStyle _revealCardStyle;
        private GUIStyle _revealHeaderStyle;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[MatchHud] Multiple MatchHud instances detected; keeping latest.", this);
            }

            Instance = this;
        }

        public void SetBoardroomPanelOpen(bool open)
        {
            if (IsBoardroomPanelOpen == open)
            {
                return;
            }

            IsBoardroomPanelOpen = open;
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            if (local == null)
            {
                return;
            }

            if (open)
            {
                local.SetCursorLocked(false);
            }
            else
            {
                bool otherModalOpen = NetworkedPlayerController.IsAnyUiModalOpen
                    || (DeskTerminalUI.Instance != null && DeskTerminalUI.Instance.IsOpen)
                    || (ITHackerUI.Instance != null && ITHackerUI.Instance.IsOpen)
                    || (PoachOfferUI.Instance != null && PoachOfferUI.Instance.IsOpen)
                    || (BurnerPhoneUI.Instance != null && BurnerPhoneUI.Instance.IsOpen)
                    || (MatchLoopManager.Instance != null && MatchLoopManager.Instance.currentPhase == MatchPhase.MatchOver);

                if (!otherModalOpen)
                {
                    local.SetCursorLocked(true);
                }
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            DestroyTexture(ref _barBgTex);
            DestroyTexture(ref _overlayBackdropTex);
            DestroyTexture(ref _panelBgTex);
            DestroyTexture(ref _cardBgTex);
            DestroyTexture(ref _hostBtnTex);
            DestroyTexture(ref _dangerBtnTex);
            DestroyTexture(ref _poachBtnTex);
            DestroyTexture(ref _scandalBannerTex);
            DestroyTexture(ref _burnerBadgeTex);
            DestroyTexture(ref _takeoverBrightTex);
            DestroyTexture(ref _takeoverDarkTex);
            DestroyTexture(ref _standupBannerTex);
            DestroyTexture(ref _saboteurBtnTex);
            DestroyTexture(ref _controlsHintTex);
            DestroyTexture(ref _revealCardBgTex);
        }

        private void Update()
        {
            MatchLoopManager match = MatchLoopManager.Instance;
            if (match == null)
            {
                return;
            }

            // Unlock cursor automatically when MatchOver starts; auto-close Boardroom panel when leaving Boardroom.
            if (match.currentPhase != _lastObservedPhase)
            {
                MatchPhase previousPhase = _lastObservedPhase;
                _lastObservedPhase = match.currentPhase;

                if (previousPhase == MatchPhase.Boardroom && match.currentPhase != MatchPhase.Boardroom && IsBoardroomPanelOpen)
                {
                    SetBoardroomPanelOpen(false);
                }

                if (match.currentPhase == MatchPhase.MatchOver)
                {
                    if (IsBoardroomPanelOpen)
                    {
                        IsBoardroomPanelOpen = false;
                    }

                    NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
                    if (local != null)
                    {
                        local.SetCursorLocked(false);
                    }
                }
            }
        }

        private void OnGUI()
        {
            bool isConnected = NetworkClient.isConnected || NetworkServer.active;
            if (!isConnected)
            {
                return;
            }

            MatchLoopManager match = MatchLoopManager.Instance;
            if (match == null)
            {
                return;
            }

            UiTheme.ApplyDefaultSkinFont();
            EnsureStyles();

            // The monitor fills the view while seated, and its taskbar already shows the day and timer.
            NetworkedPlayerController seated = NetworkedPlayerController.LocalPlayer;
            if (seated == null || !seated.IsSeatedLocally || seated.IsLookingAroundWhileSeated)
            {
                DrawTopHudBar(match);
            }

            DrawScandalHeadlineBanner();
            DrawBurnerPhoneBadge();
            DrawControlsHint();
            DrawWaitingHint(match);

            bool terminalOpen = (DeskTerminalUI.Instance != null && DeskTerminalUI.Instance.IsOpen)
                || (ITHackerUI.Instance != null && ITHackerUI.Instance.IsOpen)
                || (PoachOfferUI.Instance != null && PoachOfferUI.Instance.IsOpen)
                || (BurnerPhoneUI.Instance != null && BurnerPhoneUI.Instance.IsOpen);
            if (match.currentPhase == MatchPhase.Boardroom && !terminalOpen)
            {
                DrawBoardroomStandUpBanner();
                if (IsBoardroomPanelOpen)
                {
                    DrawBoardroomOverlay(match);
                }
            }
            else if (match.currentPhase == MatchPhase.MatchOver)
            {
                DrawMatchOverOverlay(match);
            }
        }

        private void DrawTopHudBar(MatchLoopManager match)
        {
            MarketManager market = MarketManager.Instance;
            FirmFinanceState firmA = market != null ? market.GetFirmFinance(FirmId.FirmA) : default;
            FirmFinanceState firmB = market != null ? market.GetFirmFinance(FirmId.FirmB) : default;
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;

            // Leaves room for the phone badge in the corner of small windows.
            float barWidth = Mathf.Min(860f, Screen.width - 640f);
            float barHeight = 74f;
            bool canTakeover = CanExecuteHostileTakeover(match, market, local, firmA, firmB);
            if (canTakeover)
            {
                barHeight += 38f;
            }

            Rect barRect = new Rect((Screen.width - barWidth) * 0.5f, 10f, barWidth, barHeight);

            // Net worth tug-of-war: the marker slides towards the firm that is losing.
            float total = Mathf.Max(1f, Mathf.Max(0f, firmA.netWorth) + Mathf.Max(0f, firmB.netWorth));
            float share = Mathf.Clamp(Mathf.Max(0f, firmA.netWorth) / total, 0.03f, 0.97f);
            Rect line = new Rect(barRect.x, barRect.y + 27f, barRect.width, 8f);
            // Dark strip, so the text stays readable under bright ceiling lights.
            DrawSolid(new Rect(line.x - 14f, barRect.y - 4f, line.width + 28f, 68f), new Color(0.06f, 0.06f, 0.07f, 0.84f));
            DrawSolid(new Rect(line.x - 1f, line.y - 1f, line.width + 2f, line.height + 2f), new Color(0f, 0f, 0f, 0.55f));
            DrawSolid(new Rect(line.x, line.y, line.width * share, line.height), new Color(0.13f, 0.25f, 0.78f, 1f));
            DrawSolid(new Rect(line.x + line.width * share, line.y, line.width * (1f - share), line.height), new Color(0.78f, 0.12f, 0.12f, 1f));
            DrawSolid(new Rect(line.x + line.width * share - 2f, line.y - 5f, 4f, line.height + 14f), Color.white);

            ShadowLabel(new Rect(line.x, barRect.y, 330f, 26f), $"{FirmNames.Get(FirmId.FirmA)}  ${firmA.netWorth:N0}", _firmAStyle, TextAnchor.LowerLeft);
            ShadowLabel(new Rect(line.xMax - 330f, barRect.y, 330f, 26f), $"${firmB.netWorth:N0}  {FirmNames.Get(FirmId.FirmB)}", _firmBStyle, TextAnchor.LowerRight);
            string clock = match.currentPhase == MatchPhase.Workday || match.currentPhase == MatchPhase.Boardroom ? $"   {FormatTimer(match.phaseTimeRemaining)}" : string.Empty;
            ShadowLabel(new Rect(line.center.x - 150f, barRect.y, 300f, 26f), $"Day {Mathf.Max(1, match.currentDay)} of {Mathf.Max(1, match.totalDays)}{clock}", _phaseStyle, TextAnchor.LowerCenter);

            string payLabel = local != null && local.careerEarnings > 0 ? $"   Pay ${local.careerEarnings:N0}" : string.Empty;
            string roleLabel = local != null ? FormatRoleLabel(local.role) : "Spectator";
            ShadowLabel(new Rect(line.x, line.yMax + 6f, line.width, 22f), $"{FormatPhaseLabel(match.currentPhase)}   {roleLabel}{payLabel}", _roleStyle, TextAnchor.UpperCenter);

            GUILayout.BeginArea(new Rect(barRect.x + 12f, barRect.y + 62f, barRect.width - 24f, barRect.height - 60f));
            // Firm switching, starting the match and host tools are in the Esc menu (ConnectionHud).
            if (canTakeover && local != null)
            {
                GUILayout.Space(6f);
                bool flashOn = Mathf.Repeat(Time.unscaledTime * 3.5f, 1f) > 0.5f;
                GUIStyle takeoverStyle = flashOn ? _takeoverBrightStyle : _takeoverDarkStyle;
                if (GUILayout.Button("EXECUTE HOSTILE TAKEOVER!", takeoverStyle, GUILayout.Height(30f)))
                {
                    local.CmdAttemptHostileTakeover();
                }
            }

            GUILayout.EndArea();
        }

        private void DrawWaitingHint(MatchLoopManager match)
        {
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            if (match.currentPhase != MatchPhase.Lobby || local == null || !local.IsCursorLocked)
            {
                return;
            }

            string text = NetworkServer.active ? "Press Esc to invite friends and start the match" : "Waiting for the host to start. Press Esc for the menu";
            float width = _roleStyle.CalcSize(new GUIContent(text)).x + 36f;
            DrawSolid(new Rect((Screen.width - width) * 0.5f, 82f, width, 30f), new Color(0.06f, 0.06f, 0.07f, 0.84f));
            ShadowLabel(new Rect(0f, 82f, Screen.width, 30f), text, _roleStyle, TextAnchor.MiddleCenter);
        }

        private static void DrawSolid(Rect rect, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        private static void ShadowLabel(Rect rect, string text, GUIStyle style, TextAnchor anchor)
        {
            TextAnchor previousAnchor = style.alignment;
            Color color = style.normal.textColor;
            style.alignment = anchor;
            style.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
            GUI.Label(new Rect(rect.x + 1.5f, rect.y + 1.5f, rect.width, rect.height), text, style);
            style.normal.textColor = color;
            GUI.Label(rect, text, style);
            style.alignment = previousAnchor;
        }

        private void DrawScandalHeadlineBanner()
        {
            MarketManager market = MarketManager.Instance;
            if (market == null || market.ScandalBannerUntil <= Time.time || string.IsNullOrEmpty(market.LastScandalHeadline))
            {
                return;
            }

            float width = Mathf.Clamp(Screen.width * 0.72f, 560f, 880f);
            Rect bannerRect = new Rect((Screen.width - width) * 0.5f, 102f, width, 38f);
            GUI.Box(bannerRect, market.LastScandalHeadline, _scandalBannerStyle);
        }

        private void DrawBurnerPhoneBadge()
        {
            if (SecretRoleManager.Instance == null || !SecretRoleManager.Instance.LocalHasBurnerAccess)
            {
                return;
            }

            string badgeText = SecretRoleManager.Instance.LocalIsDoubleDoubleAgent
                ? "[B] Burner Phone (Double-Double Agent)"
                : (SecretRoleManager.Instance.LocalIsDoubleAgent ? "[B] Burner Phone (Double Agent)" : "[B] Burner Phone");

            const float width = 270f;
            const float height = 28f;
            Rect badgeRect = new Rect(Screen.width - width - 14f, 12f, width, height);
            GUI.Box(badgeRect, badgeText, _burnerBadgeStyle);
        }

        private void DrawControlsHint()
        {
            const float width = 136f;
            const float height = 26f;
            Rect hintRect = new Rect(Screen.width - width - 14f, Screen.height - height - 14f, width, height);
            GUI.Box(hintRect, "[Tab] Controls", _controlsHintStyle);
        }

        private void DrawBoardroomStandUpBanner()
        {
            float width = Mathf.Clamp(Screen.width * 0.78f, 640f, 940f);
            float height = 38f;
            float y = 100f;
            Rect bannerRect = new Rect((Screen.width - width) * 0.5f, y, width, height);

            GUI.Box(bannerRect, GUIContent.none, _standupBannerStyle);
            GUILayout.BeginArea(new Rect(bannerRect.x + 12f, bannerRect.y + 6f, bannerRect.width - 24f, bannerRect.height - 12f));
            GUILayout.BeginHorizontal();
            GUILayout.Label(
                "BOARDROOM STAND-UP — Talk with your team in the Conference Room! Press [E] on the Boardroom Screen (or click Open Panel) for Shop, HR & Saboteur Assignment",
                _bodyStyle);
            GUILayout.Space(8f);
            string toggleLabel = IsBoardroomPanelOpen ? "Close Panel" : "Open Panel";
            if (GUILayout.Button(toggleLabel, _hostBtnStyle, GUILayout.Width(104f), GUILayout.Height(24f)))
            {
                SetBoardroomPanelOpen(!IsBoardroomPanelOpen);
            }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void DrawBoardroomOverlay(MatchLoopManager match)
        {
            MarketManager market = MarketManager.Instance;
            FirmFinanceState firmA = market != null ? market.GetFirmFinance(FirmId.FirmA) : default;
            FirmFinanceState firmB = market != null ? market.GetFirmFinance(FirmId.FirmB) : default;

            float width = Mathf.Clamp(Screen.width * 0.70f, 620f, 840f);
            float height = Mathf.Clamp(Screen.height - 160f, 440f, 640f);
            Rect panelRect = new Rect((Screen.width - width) * 0.5f, 146f, width, height);

            GUI.Box(panelRect, GUIContent.none, _panelStyle);
            GUILayout.BeginArea(new Rect(panelRect.x + 18f, panelRect.y + 14f, panelRect.width - 36f, panelRect.height - 28f));

            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            GUILayout.Label($"BOARDROOM — DAY {match.currentDay} CLOSING SUMMARY", _overlayTitleStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Close", _dangerBtnStyle, GUILayout.Width(72f), GUILayout.Height(26f)))
            {
                SetBoardroomPanelOpen(false);
            }
            GUILayout.EndHorizontal();
            GUILayout.Label($"Next workday begins in {FormatTimer(match.phaseTimeRemaining)}", _overlaySubtitleStyle);
            GUILayout.Space(8f);

            _boardroomScrollPos = GUILayout.BeginScrollView(_boardroomScrollPos);

            // Rival Firms P/L cards side-by-side
            GUILayout.BeginHorizontal();
            DrawFirmDaySummaryCard(FirmNames.GetUpper(FirmId.FirmA), firmA, FirmNames.GetUiTextColor(FirmId.FirmA));
            GUILayout.Space(12f);
            DrawFirmDaySummaryCard(FirmNames.GetUpper(FirmId.FirmB), firmB, FirmNames.GetUiTextColor(FirmId.FirmB));
            GUILayout.EndHorizontal();

            GUILayout.Space(10f);

            // Top Trades of the Day
            GUILayout.Label($"TOP TRADES OF DAY {match.currentDay}", _sectionHeaderStyle);
            GUILayout.BeginVertical(_cardStyle);
            PopulateTopTradesForDay(market, match.currentDay);
            if (_dayTradesBuffer.Count == 0)
            {
                GUILayout.Label("No trades were executed today.", _bodyStyle);
            }
            else
            {
                int count = Mathf.Min(MaxBoardroomTopTrades, _dayTradesBuffer.Count);
                for (int i = 0; i < count; i++)
                {
                    TradeRecord t = _dayTradesBuffer[i];
                    string firmTag = t.firmId == FirmId.None ? "Firm" : FirmNames.Get(t.firmId);
                    string action = t.isBuy ? "BUY" : "SELL";
                    string mega = t.isMegaBet ? " [MEGA]" : string.Empty;
                    GUILayout.Label(
                        $"{i + 1}. [{firmTag}] {t.playerName} — {action} {t.ticker} ${t.dollarAmount:N0}{mega}",
                        _bodyStyle);
                }
            }
            GUILayout.EndVertical();

            GUILayout.Space(10f);
            DrawBoardroomShopSection();

            GUILayout.Space(10f);
            DrawBoardroomEvidencePhotosSection();

            GUILayout.Space(10f);
            DrawBoardroomHrAndPoachingSection();

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void DrawBoardroomHrAndPoachingSection()
        {
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            if (local == null || local.role != FirmRole.Boss || (local.firmId != FirmId.FirmA && local.firmId != FirmId.FirmB))
            {
                return;
            }

            PopulateHrAndPoachingLists(local);

            GUILayout.Label("HR & POACHING (BOSS CONTROLS)", _sectionHeaderStyle);
            GUILayout.BeginVertical(_cardStyle);

            GUILayout.Label("Your Firm Staff (Demoting a loyal employee incurs a $3,000 severance penalty):", _noteStyle);
            GUILayout.Space(4f);

            GUILayout.BeginHorizontal();
            GUILayout.Label($"{local.displayName}  (Boss — You)", _bodyStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Give Spy Cam", _hostBtnStyle, GUILayout.Width(112f), GUILayout.Height(24f)))
            {
                local.CmdGiveSpyCamera(local.netId);
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(4f);

            if (_sameFirmStaffBuffer.Count == 0)
            {
                GUILayout.Label("No other employees currently in your firm.", _bodyStyle);
            }
            else
            {
                for (int i = 0; i < _sameFirmStaffBuffer.Count; i++)
                {
                    NetworkedPlayerController staff = _sameFirmStaffBuffer[i];
                    if (staff == null)
                    {
                        continue;
                    }

                    GUILayout.BeginHorizontal();
                    GUILayout.Label($"{staff.displayName}  ({FormatRoleLabel(staff.role)})", _bodyStyle);
                    GUILayout.FlexibleSpace();

                    if (GUILayout.Button("Give Spy Cam", _hostBtnStyle, GUILayout.Width(112f), GUILayout.Height(24f)))
                    {
                        local.CmdGiveSpyCamera(staff.netId);
                    }

                    GUILayout.Space(6f);

                    if (staff.role == FirmRole.Intern)
                    {
                        if (GUILayout.Button("Reinstate", _hostBtnStyle, GUILayout.Width(100f), GUILayout.Height(24f)))
                        {
                            local.CmdReinstatePlayer(staff.netId);
                        }
                    }
                    else
                    {
                        FirmSystemsManager systems = FirmSystemsManager.Instance;
                        bool isAssignedSaboteur = systems != null && systems.GetAssignedSaboteurNetId(local.firmId) == staff.netId;
                        bool kitUnlocked = systems != null && systems.IsSaboteurAssigned(local.firmId);
                        string saboteurLabel = isAssignedSaboteur
                            ? "Saboteur [ACTIVE]"
                            : (kitUnlocked ? "Assign Saboteur" : "Assign Saboteur ($5k)");

                        bool prevEnabled = GUI.enabled;
                        GUI.enabled = !isAssignedSaboteur;
                        if (GUILayout.Button(saboteurLabel, _saboteurBtnStyle, GUILayout.Width(156f), GUILayout.Height(24f)))
                        {
                            local.CmdAssignSaboteur(staff.netId);
                        }
                        GUI.enabled = prevEnabled;

                        GUILayout.Space(6f);

                        if (GUILayout.Button("Demote", _dangerBtnStyle, GUILayout.Width(100f), GUILayout.Height(24f)))
                        {
                            local.CmdDemotePlayer(staff.netId);
                        }
                    }

                    GUILayout.EndHorizontal();
                    GUILayout.Space(3f);
                }
            }

            GUILayout.Space(8f);
            GUILayout.Label("Opposing Firm Interns (Poaching Pool):", _noteStyle);
            GUILayout.Space(4f);

            if (_rivalInternsBuffer.Count == 0)
            {
                GUILayout.Label("No opposing firm Interns available to poach right now.", _bodyStyle);
            }
            else
            {
                for (int i = 0; i < _rivalInternsBuffer.Count; i++)
                {
                    NetworkedPlayerController intern = _rivalInternsBuffer[i];
                    if (intern == null)
                    {
                        continue;
                    }

                    GUILayout.BeginHorizontal();
                    string rivalTag = FirmNames.Get(intern.firmId);
                    GUILayout.Label($"[{rivalTag}] {intern.displayName}  (Intern)", _bodyStyle);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("Poach", _poachBtnStyle, GUILayout.Width(100f), GUILayout.Height(24f)))
                    {
                        local.CmdSendPoachOffer(intern.netId);
                    }
                    GUILayout.EndHorizontal();
                    GUILayout.Space(3f);
                }
            }

            GUILayout.EndVertical();
        }

        private void PopulateHrAndPoachingLists(NetworkedPlayerController localBoss)
        {
            _sameFirmStaffBuffer.Clear();
            _rivalInternsBuffer.Clear();

            NetworkedPlayerController[] allPlayers = FindObjectsByType<NetworkedPlayerController>();
            for (int i = 0; i < allPlayers.Length; i++)
            {
                NetworkedPlayerController candidate = allPlayers[i];
                if (candidate == null || candidate == localBoss)
                {
                    continue;
                }

                if (candidate.firmId == localBoss.firmId)
                {
                    if (candidate.role != FirmRole.Boss)
                    {
                        _sameFirmStaffBuffer.Add(candidate);
                    }
                }
                else if ((candidate.firmId == FirmId.FirmA || candidate.firmId == FirmId.FirmB)
                    && candidate.role == FirmRole.Intern)
                {
                    _rivalInternsBuffer.Add(candidate);
                }
            }
        }

        private void DrawBoardroomEvidencePhotosSection()
        {
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            EvidencePhotoManager evidence = EvidencePhotoManager.Instance;
            if (local == null || evidence == null || (local.firmId != FirmId.FirmA && local.firmId != FirmId.FirmB))
            {
                return;
            }

            bool isBoss = local.role == FirmRole.Boss;
            int firmPhotoCount = 0;
            int unsubmittedCount = 0;

            for (int i = 0; i < evidence.Photos.Count; i++)
            {
                EvidencePhoto p = evidence.Photos[i];
                if (p.ownerFirm != local.firmId)
                {
                    continue;
                }

                firmPhotoCount++;
                if (!p.isSubmittedToBoss)
                {
                    unsubmittedCount++;
                }
            }

            GUILayout.Label("EVIDENCE PHOTOS (SPY CAMERA STAND-UP)", _sectionHeaderStyle);
            GUILayout.BeginVertical(_cardStyle);

            if (!isBoss && unsubmittedCount > 0)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label($"You have {unsubmittedCount} unsubmitted evidence photo(s) ready for your Boss.", _bodyStyle);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Hand Photos to Boss", _hostBtnStyle, GUILayout.Width(168f), GUILayout.Height(26f)))
                {
                    if (local.TryGetComponent(out EvidenceCameraController camController))
                    {
                        camController.CmdSubmitEvidencePhotos();
                    }
                }
                GUILayout.EndHorizontal();
                GUILayout.Space(6f);
            }

            if (firmPhotoCount == 0)
            {
                GUILayout.Label("No Spy Camera photos captured by your firm yet. The Boss can issue a Spy Cam below!", _noteStyle);
            }
            else
            {
                for (int i = evidence.Photos.Count - 1; i >= 0; i--)
                {
                    EvidencePhoto photo = evidence.Photos[i];
                    if (photo.ownerFirm != local.firmId)
                    {
                        continue;
                    }

                    GUILayout.BeginHorizontal(_cardStyle);

                    Texture2D thumb = evidence.GetLocalThumbnail(photo.photoId);
                    if (thumb != null)
                    {
                        GUILayout.Label(thumb, GUILayout.Width(80f), GUILayout.Height(50f));
                        GUILayout.Space(8f);
                    }

                    GUILayout.BeginVertical();
                    string verdictTag = photo.isGuiltyEvidence ? "[GUILTY EVIDENCE]" : "[NO CRIME VISIBLE]";
                    string statusTag = photo.isPresentedInBoardroom
                        ? "PRESENTED"
                        : (photo.isSubmittedToBoss ? "SUBMITTED TO BOSS" : "UNSUBMITTED");
                    GUILayout.Label($"Day {photo.dayTaken} · Suspect: {photo.suspectName}  {verdictTag}  ({statusTag})", _bodyStyle);
                    GUILayout.Label($"Captured by {photo.photographerName} — {photo.offenseSummary}", _noteStyle);
                    GUILayout.EndVertical();

                    GUILayout.FlexibleSpace();

                    if (isBoss && photo.isSubmittedToBoss && !photo.isPresentedInBoardroom)
                    {
                        string btnLabel = photo.isGuiltyEvidence
                            ? "RAISE IN STAND-UP (FINE RIVAL $7.5k)"
                            : "Raise in Stand-Up";
                        GUIStyle btnStyle = photo.isGuiltyEvidence ? _dangerBtnStyle : _hostBtnStyle;
                        if (GUILayout.Button(btnLabel, btnStyle, GUILayout.Width(240f), GUILayout.Height(30f)))
                        {
                            local.CmdPresentEvidencePhoto(photo.photoId);
                        }
                    }

                    GUILayout.EndHorizontal();
                    GUILayout.Space(4f);
                }
            }

            GUILayout.EndVertical();
        }

        private void DrawBoardroomShopSection()
        {
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            FirmSystemsManager systems = FirmSystemsManager.Instance;
            FirmId myFirm = local != null ? local.firmId : FirmId.None;
            bool isBoss = local != null && local.role == FirmRole.Boss && (myFirm == FirmId.FirmA || myFirm == FirmId.FirmB);

            GUILayout.Label("BOARDROOM SHOP UPGRADES", _sectionHeaderStyle);
            GUILayout.BeginVertical(_cardStyle);

            bool hasSaboteur = systems != null && systems.IsSaboteurAssigned(myFirm);
            bool hasFirewall = systems != null && systems.HasFirewall(myFirm);
            bool hasBackdoor = systems != null && systems.HasBackdoorAlarm(myFirm);
            bool hasEspresso = systems != null && systems.HasEspresso(myFirm);

            GUILayout.BeginHorizontal();
            DrawShopUpgradeButton(local, isBoss, "saboteur_kit", "Saboteur Kit", "$5k", hasSaboteur);
            GUILayout.Space(6f);
            DrawShopUpgradeButton(local, isBoss, "firewall", "Firewall Upgrade", "$4k", hasFirewall);
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);

            GUILayout.BeginHorizontal();
            DrawShopUpgradeButton(local, isBoss, "backdoor_alarm", "Backdoor Alarm", "$3k", hasBackdoor);
            GUILayout.Space(6f);
            DrawShopUpgradeButton(local, isBoss, "espresso", "Premium Espresso", "$2k", hasEspresso);
            GUILayout.EndHorizontal();

            if (!isBoss)
            {
                GUILayout.Space(4f);
                GUILayout.Label("Only the Firm Boss can purchase Boardroom Shop upgrades.", _noteStyle);
            }

            GUILayout.EndVertical();
        }

        private void DrawShopUpgradeButton(
            NetworkedPlayerController local,
            bool isBoss,
            string upgradeId,
            string title,
            string priceTag,
            bool owned)
        {
            string label = owned ? $"{title} [OWNED]" : $"{title} ({priceTag})";
            bool prevEnabled = GUI.enabled;
            GUI.enabled = isBoss && !owned;
            if (GUILayout.Button(label, _hostBtnStyle, GUILayout.Height(30f)))
            {
                local.CmdPurchaseUpgrade(upgradeId);
            }
            GUI.enabled = prevEnabled;
        }

        private void DrawFirmDaySummaryCard(string title, FirmFinanceState finance, Color accentColor)
        {
            float dayDelta = finance.netWorth - finance.dayStartNetWorth;
            string deltaSign = dayDelta >= 0f ? "+" : "-";
            Color deltaColor = dayDelta >= 0f
                ? new Color(0.32f, 0.90f, 0.48f, 1f)
                : new Color(1f, 0.38f, 0.38f, 1f);

            GUILayout.BeginVertical(_cardStyle);

            Color prevHeader = _sectionHeaderStyle.normal.textColor;
            _sectionHeaderStyle.normal.textColor = accentColor;
            GUILayout.Label(title, _sectionHeaderStyle);
            _sectionHeaderStyle.normal.textColor = prevHeader;

            GUILayout.Label($"Net Worth: ${finance.netWorth:N0}", _bodyStyle);
            GUILayout.Label($"Liquid Cash: ${finance.liquidCash:N0}", _bodyStyle);

            Color prevBody = _bodyStyle.normal.textColor;
            _bodyStyle.normal.textColor = deltaColor;
            GUILayout.Label($"Day P/L: {deltaSign}${Mathf.Abs(dayDelta):N0}", _bodyStyle);
            _bodyStyle.normal.textColor = prevBody;

            GUILayout.EndVertical();
        }

        private void DrawMatchOverOverlay(MatchLoopManager match)
        {
            MarketManager market = MarketManager.Instance;
            FirmFinanceState firmA = market != null ? market.GetFirmFinance(FirmId.FirmA) : default;
            FirmFinanceState firmB = market != null ? market.GetFirmFinance(FirmId.FirmB) : default;

            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), _overlayBackdropTex);

            float width = Mathf.Clamp(Screen.width * 0.66f, 600f, 780f);
            float height = Mathf.Clamp(Screen.height - 96f, 480f, 560f);
            Rect panelRect = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);

            GUI.Box(panelRect, GUIContent.none, _panelStyle);
            GUILayout.BeginArea(new Rect(panelRect.x + 20f, panelRect.y + 18f, panelRect.width - 40f, panelRect.height - 36f));

            string winnerHeadline = match.winningFirm == FirmId.None
                ? "FISCAL QUARTER ENDED IN A TIE!"
                : $"{FirmNames.GetUpper(match.winningFirm)} WINS THE FISCAL QUARTER!";

            GUILayout.Label(winnerHeadline, _overlayTitleStyle);
            GUILayout.Label($"Victory Condition: {FormatWinReason(match.winReason)}", _overlaySubtitleStyle);
            GUILayout.Space(12f);

            GUILayout.BeginHorizontal();
            DrawFinalBreakdownCard(FirmNames.GetUpper(FirmId.FirmA), firmA, FirmNames.GetUiTextColor(FirmId.FirmA));
            GUILayout.Space(12f);
            DrawFinalBreakdownCard(FirmNames.GetUpper(FirmId.FirmB), firmB, FirmNames.GetUiTextColor(FirmId.FirmB));
            GUILayout.EndHorizontal();

            GUILayout.Space(12f);

            // Highlighted Post-Match Secret Role Reveal box
            GUILayout.BeginVertical(_revealCardStyle);
            GUILayout.Label("END-OF-QUARTER REVEAL — WHO WAS THE MOLE?", _revealHeaderStyle);
            GUILayout.Space(6f);

            _revealScrollPos = GUILayout.BeginScrollView(_revealScrollPos, GUILayout.Height(112f));
            SecretRoleManager secretRoles = SecretRoleManager.Instance;
            if (secretRoles != null && secretRoles.PostMatchRevealLines.Count > 0)
            {
                for (int i = 0; i < secretRoles.PostMatchRevealLines.Count; i++)
                {
                    GUILayout.Label($"• {secretRoles.PostMatchRevealLines[i]}", _bodyStyle);
                    GUILayout.Space(2f);
                }
            }
            else
            {
                GUILayout.Label("No secret role reveal lines recorded for this quarter.", _noteStyle);
            }
            GUILayout.EndScrollView();
            GUILayout.EndVertical();

            GUILayout.FlexibleSpace();

            if (NetworkServer.active)
            {
                if (GUILayout.Button("Play Again", _hostBtnStyle, GUILayout.Height(36f)))
                {
                    match.ServerStartMatch();
                }
            }
            else
            {
                GUILayout.Label("Waiting for the Host to start a new Fiscal Quarter...", _noteStyle);
            }

            GUILayout.EndArea();
        }

        private void DrawFinalBreakdownCard(string title, FirmFinanceState finance, Color accentColor)
        {
            GUILayout.BeginVertical(_cardStyle);

            Color prevHeader = _sectionHeaderStyle.normal.textColor;
            _sectionHeaderStyle.normal.textColor = accentColor;
            GUILayout.Label(title, _sectionHeaderStyle);
            _sectionHeaderStyle.normal.textColor = prevHeader;

            GUILayout.Label($"Base Equity:      ${finance.baseEquity:N0}", _bodyStyle);
            GUILayout.Label($"Liquid Cash:      ${finance.liquidCash:N0}", _bodyStyle);
            GUILayout.Label($"Stock Valuation:  ${finance.stockValuation:N0}", _bodyStyle);
            GUILayout.Space(4f);
            GUILayout.Label($"FINAL NET WORTH:  ${finance.netWorth:N0}", _sectionHeaderStyle);

            GUILayout.EndVertical();
        }

        private void PopulateTopTradesForDay(MarketManager market, int dayNumber)
        {
            _dayTradesBuffer.Clear();
            if (market == null || market.TradeLog == null)
            {
                return;
            }

            for (int i = 0; i < market.TradeLog.Count; i++)
            {
                TradeRecord record = market.TradeLog[i];
                if (record.dayNumber == dayNumber)
                {
                    _dayTradesBuffer.Add(record);
                }
            }

            _dayTradesBuffer.Sort((a, b) => b.dollarAmount.CompareTo(a.dollarAmount));
        }

        private static bool CanExecuteHostileTakeover(
            MatchLoopManager match,
            MarketManager market,
            NetworkedPlayerController local,
            FirmFinanceState firmA,
            FirmFinanceState firmB)
        {
            if (match == null || market == null || local == null)
            {
                return false;
            }

            if (match.currentPhase != MatchPhase.Workday && match.currentPhase != MatchPhase.Boardroom)
            {
                return false;
            }

            if (local.firmId == FirmId.FirmA)
            {
                return firmB.netWorth < HostileTakeoverThreshold && firmA.liquidCash >= firmB.netWorth;
            }

            if (local.firmId == FirmId.FirmB)
            {
                return firmA.netWorth < HostileTakeoverThreshold && firmB.liquidCash >= firmA.netWorth;
            }

            return false;
        }

        private static string FormatPhaseLabel(MatchPhase phase)
        {
            return phase switch
            {
                MatchPhase.Lobby => "LOBBY",
                MatchPhase.Workday => "WORKDAY",
                MatchPhase.Boardroom => "BOARDROOM",
                MatchPhase.MatchOver => "MATCH OVER",
                _ => phase.ToString().ToUpperInvariant()
            };
        }

        private static string FormatRoleLabel(FirmRole role)
        {
            return role switch
            {
                FirmRole.Boss => "Boss",
                FirmRole.ITHacker => "IT/Hacker",
                FirmRole.Analyst => "Analyst",
                FirmRole.Intern => "Intern",
                _ => "Unassigned"
            };
        }

        private static string FormatWinReason(WinReason reason)
        {
            return reason switch
            {
                WinReason.ClosingBell => "Closing Bell (Highest Net Worth)",
                WinReason.HostileTakeover => "Hostile Takeover",
                WinReason.Bankruptcy => "Rival Bankruptcy",
                _ => "Fiscal Quarter Complete"
            };
        }

        private static string FormatTimer(float seconds)
        {
            int clamped = Mathf.Max(0, Mathf.CeilToInt(seconds));
            int mins = clamped / 60;
            int secs = clamped % 60;
            return $"{mins:00}:{secs:00}";
        }

        private void EnsureStyles()
        {
            if (_stylesInitialized)
            {
                return;
            }

            _barBgTex = MakeSolidTexture(new Color(0.08f, 0.10f, 0.14f, 0.90f));
            _overlayBackdropTex = MakeSolidTexture(new Color(0.02f, 0.03f, 0.05f, 0.72f));
            _panelBgTex = MakeSolidTexture(new Color(0.09f, 0.11f, 0.15f, 0.96f));
            _cardBgTex = MakeSolidTexture(new Color(0.14f, 0.17f, 0.22f, 1f));
            _hostBtnTex = MakeSolidTexture(new Color(0.20f, 0.45f, 0.75f, 1f));
            _dangerBtnTex = MakeSolidTexture(new Color(0.70f, 0.18f, 0.18f, 1f));
            _poachBtnTex = MakeSolidTexture(new Color(0.52f, 0.24f, 0.68f, 1f));
            _scandalBannerTex = MakeSolidTexture(new Color(0.74f, 0.10f, 0.10f, 0.96f));
            _burnerBadgeTex = MakeSolidTexture(new Color(0.14f, 0.12f, 0.22f, 0.90f));
            _takeoverBrightTex = MakeSolidTexture(new Color(0.88f, 0.18f, 0.12f, 1f));
            _takeoverDarkTex = MakeSolidTexture(new Color(0.55f, 0.10f, 0.08f, 1f));
            _standupBannerTex = MakeSolidTexture(new Color(0.11f, 0.16f, 0.24f, 0.94f));
            _saboteurBtnTex = MakeSolidTexture(new Color(0.76f, 0.44f, 0.10f, 1f));
            _controlsHintTex = MakeSolidTexture(new Color(0.08f, 0.10f, 0.14f, 0.86f));
            _revealCardBgTex = MakeSolidTexture(new Color(0.22f, 0.15f, 0.08f, 0.96f));

            _barStyle = new GUIStyle(GUI.skin.box);
            _barStyle.normal.background = _barBgTex;

            _phaseStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                fontStyle = FontStyle.Normal
            };
            _phaseStyle.normal.textColor = Color.white;
            UiTheme.ApplyDisplayFont(_phaseStyle);

            _timerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold
            };
            _timerStyle.normal.textColor = new Color(0.98f, 0.86f, 0.36f, 1f);
            UiTheme.ApplyMonoFont(_timerStyle);

            _firmAStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold
            };
            _firmAStyle.normal.textColor = FirmNames.GetUiTextColor(FirmId.FirmA);
            UiTheme.ApplyMonoFont(_firmAStyle);

            _firmBStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold
            };
            _firmBStyle.normal.textColor = FirmNames.GetUiTextColor(FirmId.FirmB);
            UiTheme.ApplyMonoFont(_firmBStyle);

            _roleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight
            };
            _roleStyle.normal.textColor = new Color(0.88f, 0.92f, 0.96f, 1f);

            _hostBtnStyle = CreateButtonStyle(_hostBtnTex, 12, FontStyle.Bold);
            _dangerBtnStyle = CreateButtonStyle(_dangerBtnTex, 12, FontStyle.Bold);
            _poachBtnStyle = CreateButtonStyle(_poachBtnTex, 12, FontStyle.Bold);
            _saboteurBtnStyle = CreateButtonStyle(_saboteurBtnTex, 12, FontStyle.Bold);

            _standupBannerStyle = new GUIStyle(GUI.skin.box);
            _standupBannerStyle.normal.background = _standupBannerTex;

            _scandalBannerStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 18,
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.MiddleCenter
            };
            _scandalBannerStyle.normal.background = _scandalBannerTex;
            _scandalBannerStyle.normal.textColor = new Color(1f, 0.94f, 0.52f, 1f);
            UiTheme.ApplyDisplayFont(_scandalBannerStyle);

            _burnerBadgeStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _burnerBadgeStyle.normal.background = _burnerBadgeTex;
            _burnerBadgeStyle.normal.textColor = new Color(0.84f, 0.72f, 1f, 1f);

            _takeoverBrightStyle = CreateButtonStyle(_takeoverBrightTex, 14, FontStyle.Bold);
            _takeoverDarkStyle = CreateButtonStyle(_takeoverDarkTex, 14, FontStyle.Bold);

            _panelStyle = new GUIStyle(GUI.skin.box);
            _panelStyle.normal.background = _panelBgTex;

            _cardStyle = new GUIStyle(GUI.skin.box)
            {
                padding = new RectOffset(12, 12, 10, 10)
            };
            _cardStyle.normal.background = _cardBgTex;

            _overlayTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 24,
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.MiddleCenter
            };
            _overlayTitleStyle.normal.textColor = Color.white;
            UiTheme.ApplyDisplayFont(_overlayTitleStyle);

            _overlaySubtitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                alignment = TextAnchor.MiddleCenter
            };
            _overlaySubtitleStyle.normal.textColor = new Color(0.78f, 0.84f, 0.92f, 1f);

            _sectionHeaderStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Normal
            };
            _sectionHeaderStyle.normal.textColor = new Color(0.90f, 0.93f, 0.98f, 1f);
            UiTheme.ApplyDisplayFont(_sectionHeaderStyle);

            _bodyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                wordWrap = true
            };
            _bodyStyle.normal.textColor = new Color(0.92f, 0.94f, 0.97f, 1f);

            _noteStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Italic,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };
            _noteStyle.normal.textColor = new Color(0.72f, 0.78f, 0.86f, 1f);

            _controlsHintStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _controlsHintStyle.normal.background = _controlsHintTex;
            _controlsHintStyle.normal.textColor = new Color(0.86f, 0.90f, 0.96f, 1f);

            _revealCardStyle = new GUIStyle(GUI.skin.box)
            {
                padding = new RectOffset(14, 14, 10, 10)
            };
            _revealCardStyle.normal.background = _revealCardBgTex;

            _revealHeaderStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 17,
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.MiddleCenter
            };
            _revealHeaderStyle.normal.textColor = new Color(1f, 0.84f, 0.32f, 1f);
            UiTheme.ApplyDisplayFont(_revealHeaderStyle);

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
