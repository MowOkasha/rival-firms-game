using System;
using System.Collections.Generic;
using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RivalFirms
{
    /// <summary>
    /// The bar at the top: both firms' worth, the day and the clock, plus headlines, alarms and the takeover button.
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

        private MatchPhase _lastObservedPhase = MatchPhase.Lobby;

        private bool _stylesInitialized;
        private Texture2D _scandalBannerTex;
        private Texture2D _burnerBadgeTex;
        private Texture2D _takeoverBrightTex;
        private Texture2D _takeoverDarkTex;
        private Texture2D _controlsHintTex;

        private GUIStyle _phaseStyle;
        private GUIStyle _firmAStyle;
        private GUIStyle _firmBStyle;
        private GUIStyle _roleStyle;
        private GUIStyle _scandalBannerStyle;
        private GUIStyle _burnerBadgeStyle;
        private GUIStyle _takeoverBrightStyle;
        private GUIStyle _takeoverDarkStyle;
        private GUIStyle _controlsHintStyle;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[MatchHud] Multiple MatchHud instances detected; keeping latest.", this);
            }

            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            DestroyTexture(ref _scandalBannerTex);
            DestroyTexture(ref _burnerBadgeTex);
            DestroyTexture(ref _takeoverBrightTex);
            DestroyTexture(ref _takeoverDarkTex);
            DestroyTexture(ref _controlsHintTex);
        }

        private void Update()
        {
            MatchLoopManager match = MatchLoopManager.Instance;
            if (match == null)
            {
                return;
            }

            // Unlock cursor automatically when MatchOver starts.
            if (match.currentPhase != _lastObservedPhase)
            {
                _lastObservedPhase = match.currentPhase;

                if (match.currentPhase == MatchPhase.MatchOver)
                {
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

            // VictoryHud takes over once the match is done.
            MatchLoopManager match = MatchLoopManager.Instance;
            if (match == null || match.currentPhase == MatchPhase.MatchOver)
            {
                return;
            }

            UiTheme.ApplyDefaultSkinFont();
            UiTheme.BeginZoom();
            EnsureStyles();

            // The monitor fills the view while seated, and its taskbar already shows the day and timer.
            NetworkedPlayerController seated = NetworkedPlayerController.LocalPlayer;
            if (seated == null || !seated.IsSeatedLocally || seated.IsLookingAroundWhileSeated)
            {
                DrawTopHudBar(match);
            }

            DrawScandalHeadlineBanner();
            DrawHackAlarm();
            if (BurnerPhoneUI.Instance == null || !BurnerPhoneUI.Instance.IsOpen)
            {
                DrawBurnerPhoneBadge();
                if (!MiniMap.IsShowing)
                {
                    DrawControlsHint();
                }
            }

            DrawWaitingHint(match);
        }

        private void DrawTopHudBar(MatchLoopManager match)
        {
            MarketManager market = MarketManager.Instance;
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            float worthA = 0f;
            float worthB = 0f;
            bool knowA = market != null && market.TryGetWorth(FirmId.FirmA, out worthA);
            bool knowB = market != null && market.TryGetWorth(FirmId.FirmB, out worthB);
            bool live = market != null && market.RivalLive;

            // Leaves room for the phone badge in the corner of small windows.
            float barWidth = Mathf.Min(860f, UiTheme.W - 640f);
            float barHeight = 74f;
            bool canTakeover = knowA && knowB && CanExecuteHostileTakeover(match, market, local, worthA, worthB);
            if (canTakeover)
            {
                barHeight += 38f;
            }

            Rect barRect = new Rect((UiTheme.W - barWidth) * 0.5f, 10f, barWidth, barHeight);

            // Net worth tug-of-war. Without a spy, the rivals' half is just a question mark.
            float total = Mathf.Max(1f, Mathf.Max(0f, worthA) + Mathf.Max(0f, worthB));
            float share = knowA && knowB ? Mathf.Clamp(Mathf.Max(0f, worthA) / total, 0.03f, 0.97f) : 0.5f;
            Rect line = new Rect(barRect.x, barRect.y + 27f, barRect.width, 8f);
            // Dark strip, so the text stays readable under bright ceiling lights.
            DrawSolid(new Rect(line.x - 14f, barRect.y - 4f, line.width + 28f, 68f), new Color(0.06f, 0.06f, 0.07f, 0.84f));
            DrawSolid(new Rect(line.x - 1f, line.y - 1f, line.width + 2f, line.height + 2f), new Color(0f, 0f, 0f, 0.55f));
            DrawSolid(new Rect(line.x, line.y, line.width * share, line.height), knowA ? new Color(0.13f, 0.25f, 0.78f, 1f) : new Color(0.30f, 0.30f, 0.32f, 1f));
            DrawSolid(new Rect(line.x + line.width * share, line.y, line.width * (1f - share), line.height), knowB ? new Color(0.78f, 0.12f, 0.12f, 1f) : new Color(0.30f, 0.30f, 0.32f, 1f));
            DrawSolid(new Rect(line.x + line.width * share - 2f, line.y - 5f, 4f, line.height + 14f), Color.white);

            ShadowLabel(new Rect(line.x, barRect.y, 330f, 26f), $"{FirmNames.Get(FirmId.FirmA)}  {(knowA ? MarketManager.Money(worthA) : "???")}", _firmAStyle, TextAnchor.LowerLeft);
            ShadowLabel(new Rect(line.xMax - 330f, barRect.y, 330f, 26f), $"{(knowB ? MarketManager.Money(worthB) : "???")}  {FirmNames.Get(FirmId.FirmB)}", _firmBStyle, TextAnchor.LowerRight);
            string clock = match.currentPhase == MatchPhase.Workday || match.currentPhase == MatchPhase.Boardroom ? $"   {FormatTimer(match.phaseTimeRemaining)}" : string.Empty;
            ShadowLabel(new Rect(line.center.x - 150f, barRect.y, 300f, 26f), $"Day {Mathf.Max(1, match.currentDay)} of {Mathf.Max(1, match.totalDays)}{clock}", _phaseStyle, TextAnchor.LowerCenter);

            if (local != null && knowA && knowB && !live && (local.firmId == FirmId.FirmA || local.firmId == FirmId.FirmB))
            {
                bool rivalsRight = local.firmId == FirmId.FirmA;
                string age = $"seen {FormatTimer(market.SecondsSinceRivalSeen)} ago";
                ShadowLabel(new Rect(rivalsRight ? line.xMax - 330f : line.x, line.yMax + 6f, 330f, 22f), age, _roleStyle, rivalsRight ? TextAnchor.UpperRight : TextAnchor.UpperLeft);
            }

            string payLabel = local != null && local.careerEarnings > 0 ? $"   Your pay ${local.careerEarnings:N0}" : string.Empty;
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
            DrawSolid(new Rect((UiTheme.W - width) * 0.5f, 82f, width, 30f), new Color(0.06f, 0.06f, 0.07f, 0.84f));
            ShadowLabel(new Rect(0f, 82f, UiTheme.W, 30f), text, _roleStyle, TextAnchor.MiddleCenter);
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

            float width = Mathf.Clamp(UiTheme.W * 0.72f, 560f, 880f);
            Rect bannerRect = new Rect((UiTheme.W - width) * 0.5f, 106f, width, 38f);
            GUI.Box(bannerRect, market.LastScandalHeadline, _scandalBannerStyle);
        }

        /// <summary>The whole firm hears about a hack the moment it starts.</summary>
        private void DrawHackAlarm()
        {
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            if (local == null || FirmSystemsManager.Instance == null || !FirmSystemsManager.Instance.HasIntrusionAlert(local.firmId))
            {
                return;
            }

            bool mine = HackSessionController.CanHelpIT(local);
            string text = mine ? "WE'RE BEING HACKED! Get to the server room and DEFEND!" : "WE'RE BEING HACKED! Find IT!";
            Rect rect = new Rect(UiTheme.W * 0.5f - 320f, 146f, 640f, 40f);
            DrawSolid(rect, Mathf.Repeat(Time.unscaledTime, 1f) < 0.5f ? new Color(0.72f, 0.08f, 0.10f, 0.95f) : new Color(0.42f, 0.04f, 0.06f, 0.95f));
            ShadowLabel(rect, text, _phaseStyle, TextAnchor.MiddleCenter);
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
            Rect badgeRect = new Rect(UiTheme.W - width - 14f, 12f, width, height);
            GUI.Box(badgeRect, badgeText, _burnerBadgeStyle);
        }

        private void DrawControlsHint()
        {
            const float width = 136f;
            const float height = 26f;
            Rect hintRect = new Rect(UiTheme.W - width - 14f, UiTheme.H - height - 14f, width, height);
            GUI.Box(hintRect, "[Tab] Controls", _controlsHintStyle);
        }

        private static bool CanExecuteHostileTakeover(
            MatchLoopManager match,
            MarketManager market,
            NetworkedPlayerController local,
            float worthA,
            float worthB)
        {
            if (match == null || market == null || local == null || local.role != FirmRole.Boss
                || (match.currentPhase != MatchPhase.Workday && match.currentPhase != MatchPhase.Boardroom))
            {
                return false;
            }

            float rival = local.firmId == FirmId.FirmA ? worthB : worthA;
            return rival < HostileTakeoverThreshold && market.GetFirmFinance(local.firmId).liquidCash >= rival;
        }

        private static string FormatPhaseLabel(MatchPhase phase)
        {
            return phase switch
            {
                MatchPhase.Lobby => "LOBBY",
                MatchPhase.Workday => "WORKDAY",
                MatchPhase.Boardroom => "MEETING",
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

            _scandalBannerTex = MakeSolidTexture(new Color(0.74f, 0.10f, 0.10f, 0.96f));
            _burnerBadgeTex = MakeSolidTexture(new Color(0.14f, 0.12f, 0.22f, 0.90f));
            _takeoverBrightTex = MakeSolidTexture(new Color(0.88f, 0.18f, 0.12f, 1f));
            _takeoverDarkTex = MakeSolidTexture(new Color(0.55f, 0.10f, 0.08f, 1f));
            _controlsHintTex = MakeSolidTexture(new Color(0.08f, 0.10f, 0.14f, 0.86f));

            _phaseStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                fontStyle = FontStyle.Normal
            };
            _phaseStyle.normal.textColor = Color.white;
            UiTheme.ApplyDisplayFont(_phaseStyle);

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

            _controlsHintStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _controlsHintStyle.normal.background = _controlsHintTex;
            _controlsHintStyle.normal.textColor = new Color(0.86f, 0.90f, 0.96f, 1f);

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
