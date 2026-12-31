using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RivalFirms
{
    /// <summary>
    /// QA Character & Role Switcher HUD for the Testing Sandbox scene.
    /// Active only when TestingSandboxManager.Instance != null and NetworkClient.isConnected.
    /// Press [F2] to toggle open/collapsed (automatically unlocks/re-locks cursor).
    /// </summary>
    public class TestingSandboxHud : MonoBehaviour
    {
        public static TestingSandboxHud Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private const float SidebarX = 12f;
        private const float SidebarY = 120f;
        private const float SidebarWidth = 280f;

        private bool _isOpen;
        private Vector2 _scrollPos;

        private bool _stylesInitialized;
        private Texture2D _panelBgTex;
        private Texture2D _headerBgTex;
        private Texture2D _cardBgTex;
        private Texture2D _btnNormalTex;
        private Texture2D _btnActiveTex;
        private Texture2D _btnFirmATex;
        private Texture2D _btnFirmBTex;
        private Texture2D _btnAccentTex;
        private Texture2D _btnWarnTex;

        private GUIStyle _panelStyle;
        private GUIStyle _headerStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _sectionStyle;
        private GUIStyle _infoLabelStyle;
        private GUIStyle _infoValueStyle;
        private GUIStyle _cardStyle;
        private GUIStyle _btnNormalStyle;
        private GUIStyle _btnActiveStyle;
        private GUIStyle _btnFirmAStyle;
        private GUIStyle _btnFirmBStyle;
        private GUIStyle _btnAccentStyle;
        private GUIStyle _btnWarnStyle;
        private GUIStyle _collapsedBtnStyle;

        public bool IsOpen => _isOpen;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[TestingSandboxHud] Multiple instances detected; keeping latest.", this);
            }

            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            DestroyTexture(ref _panelBgTex);
            DestroyTexture(ref _headerBgTex);
            DestroyTexture(ref _cardBgTex);
            DestroyTexture(ref _btnNormalTex);
            DestroyTexture(ref _btnActiveTex);
            DestroyTexture(ref _btnFirmATex);
            DestroyTexture(ref _btnFirmBTex);
            DestroyTexture(ref _btnAccentTex);
            DestroyTexture(ref _btnWarnTex);
        }

        private void Update()
        {
            if (!IsSandboxActive())
            {
                if (_isOpen)
                {
                    SetOpen(false, relockCursor: false);
                }
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            if (keyboard.f2Key.wasPressedThisFrame)
            {
                SetOpen(!_isOpen, relockCursor: true);
            }
            else if (_isOpen && keyboard.escapeKey.wasPressedThisFrame)
            {
                SetOpen(false, relockCursor: true);
            }
        }

        public void SetOpen(bool open, bool relockCursor = true)
        {
            if (_isOpen == open)
            {
                return;
            }

            _isOpen = open;

            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            if (local == null)
            {
                return;
            }

            if (_isOpen)
            {
                local.SetCursorLocked(false);
            }
            else if (relockCursor && !IsAnyOtherModalOpen())
            {
                local.SetCursorLocked(true);
            }
        }

        private void OnGUI()
        {
            if (!IsSandboxActive())
            {
                return;
            }

            EnsureStyles();

            if (!_isOpen)
            {
                Rect toggleRect = new Rect(SidebarX, SidebarY, 240f, 30f);
                if (GUI.Button(toggleRect, "[F2] QA Character & Role Switcher", _collapsedBtnStyle))
                {
                    SetOpen(true, relockCursor: false);
                }
                return;
            }

            TestingSandboxManager sandbox = TestingSandboxManager.Instance;
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;

            float maxHeight = Mathf.Min(Screen.height - SidebarY - 16f, 640f);
            Rect panelRect = new Rect(SidebarX, SidebarY, SidebarWidth, maxHeight);
            GUI.Box(panelRect, GUIContent.none, _panelStyle);

            GUILayout.BeginArea(new Rect(panelRect.x + 8f, panelRect.y + 8f, panelRect.width - 16f, panelRect.height - 16f));

            // Header
            GUILayout.BeginHorizontal(_headerStyle);
            GUILayout.Label("QA SANDBOX [F2]", _titleStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("X", _btnNormalStyle, GUILayout.Width(26f), GUILayout.Height(22f)))
            {
                SetOpen(false, relockCursor: true);
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);

            _scrollPos = GUILayout.BeginScrollView(_scrollPos, false, false);

            // Live Player Status Card
            DrawPlayerStatusCard(local);

            GUILayout.Space(8f);

            // Firm Switch
            GUILayout.Label("FIRM SWITCH", _sectionStyle);
            GUILayout.BeginHorizontal();
            bool isFirmA = local != null && local.firmId == FirmId.FirmA;
            bool isFirmB = local != null && local.firmId == FirmId.FirmB;

            if (GUILayout.Button(isFirmA ? "* JK Morgan" : "JK Morgan", isFirmA ? _btnFirmAStyle : _btnNormalStyle, GUILayout.Height(26f)))
            {
                sandbox.CmdSwitchFirm(FirmId.FirmA);
            }
            if (GUILayout.Button(isFirmB ? "* Coldman Snacks" : "Coldman Snacks", isFirmB ? _btnFirmBStyle : _btnNormalStyle, GUILayout.Height(26f)))
            {
                sandbox.CmdSwitchFirm(FirmId.FirmB);
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(8f);

            // Role Switch
            GUILayout.Label("ROLE SWITCH", _sectionStyle);
            GUILayout.BeginHorizontal();
            DrawRoleButton(sandbox, local, FirmRole.Boss, "Boss");
            DrawRoleButton(sandbox, local, FirmRole.Analyst, "Analyst");
            GUILayout.EndHorizontal();
            GUILayout.Space(3f);
            GUILayout.BeginHorizontal();
            DrawRoleButton(sandbox, local, FirmRole.ITHacker, "IT / Hacker");
            DrawRoleButton(sandbox, local, FirmRole.Intern, "Intern");
            GUILayout.EndHorizontal();

            GUILayout.Space(8f);

            // Secret Role
            GUILayout.Label("SECRET ROLE", _sectionStyle);
            SecretRoleManager secret = SecretRoleManager.Instance;
            bool isDoubleDouble = secret != null && secret.LocalIsDoubleDoubleAgent;
            bool isDoubleAgent = secret != null && secret.LocalIsDoubleAgent && !isDoubleDouble;
            bool isLoyal = !isDoubleAgent && !isDoubleDouble;

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Loyal", isLoyal ? _btnActiveStyle : _btnNormalStyle, GUILayout.Height(25f)))
            {
                sandbox.CmdSetSecretAllegiance(0);
            }
            if (GUILayout.Button("Double Agent", isDoubleAgent ? _btnAccentStyle : _btnNormalStyle, GUILayout.Height(25f)))
            {
                sandbox.CmdSetSecretAllegiance(1);
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(3f);
            if (GUILayout.Button("Double-Double", isDoubleDouble ? _btnAccentStyle : _btnNormalStyle, GUILayout.Height(25f)))
            {
                sandbox.CmdSetSecretAllegiance(2);
            }

            GUILayout.Space(8f);

            // Match Controls
            GUILayout.Label("MATCH CONTROLS", _sectionStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Start Workday", _btnFirmAStyle, GUILayout.Height(26f)))
            {
                sandbox.CmdStartWorkday();
            }
            if (GUILayout.Button("Boardroom", _btnAccentStyle, GUILayout.Height(26f)))
            {
                sandbox.CmdJumpToBoardroom();
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(8f);

            // Test Helpers
            GUILayout.Label("TEST HELPERS", _sectionStyle);
            if (GUILayout.Button("Reset 3 Dummies", _btnNormalStyle, GUILayout.Height(26f)))
            {
                sandbox.CmdResetDummies();
            }
            GUILayout.Space(3f);
            if (GUILayout.Button("Trigger Rescue on Bonked Dummy", _btnWarnStyle, GUILayout.Height(26f)))
            {
                sandbox.CmdSimulateColleagueRescueOnBonkedDummy();
            }
            GUILayout.Space(3f);
            if (GUILayout.Button("Test Poach Offer UI", _btnAccentStyle, GUILayout.Height(26f)))
            {
                SetOpen(false, relockCursor: false);
                sandbox.CmdTriggerSelfPoachOffer();
            }
            GUILayout.Space(3f);
            if (GUILayout.Button("Inject Flagged Fake Email", _btnNormalStyle, GUILayout.Height(26f)))
            {
                sandbox.CmdInjectTestForgedEmail();
            }
            GUILayout.Space(3f);
            if (GUILayout.Button("Refill All 12 Items", _btnNormalStyle, GUILayout.Height(26f)))
            {
                sandbox.CmdRefillItemRack();
            }

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void DrawPlayerStatusCard(NetworkedPlayerController local)
        {
            GUILayout.BeginVertical(_cardStyle);

            string firmText = local != null ? FormatFirm(local.firmId) : "None";
            string roleText = local != null ? FormatRole(local.role) : "None";
            string secretText = FormatSecretAllegiance();
            string effectiveFirmText = local != null ? FormatFirm(local.EffectiveFirm) : "None";
            string effectiveNameText = local != null ? local.EffectiveDisplayName : "-";

            DrawStatusRow("Firm:", firmText);
            DrawStatusRow("Role:", roleText);
            DrawStatusRow("Secret:", secretText);
            DrawStatusRow("Effective:", $"{effectiveFirmText} / {effectiveNameText}");

            GUILayout.EndVertical();
        }

        private void DrawStatusRow(string label, string value)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, _infoLabelStyle, GUILayout.Width(68f));
            GUILayout.Label(value, _infoValueStyle);
            GUILayout.EndHorizontal();
        }

        private void DrawRoleButton(TestingSandboxManager sandbox, NetworkedPlayerController local, FirmRole role, string label)
        {
            bool active = local != null && local.role == role;
            if (GUILayout.Button(label, active ? _btnActiveStyle : _btnNormalStyle, GUILayout.Height(25f)))
            {
                sandbox.CmdSwitchRole(role);
            }
        }

        private static bool IsSandboxActive()
        {
            return TestingSandboxManager.Instance != null && NetworkClient.isConnected;
        }

        private static bool IsAnyOtherModalOpen()
        {
            return NetworkedPlayerController.IsAnyUiModalOpen
                || (MatchHud.Instance != null && MatchHud.Instance.IsBoardroomPanelOpen)
                || (DeskTerminalUI.Instance != null && DeskTerminalUI.Instance.IsOpen)
                || (ITHackerUI.Instance != null && ITHackerUI.Instance.IsOpen)
                || (PoachOfferUI.Instance != null && PoachOfferUI.Instance.IsOpen)
                || (BurnerPhoneUI.Instance != null && BurnerPhoneUI.Instance.IsOpen)
                || (MatchLoopManager.Instance != null && MatchLoopManager.Instance.currentPhase == MatchPhase.MatchOver);
        }

        private static string FormatFirm(FirmId firm)
        {
            return firm switch
            {
                FirmId.FirmA => "JK Morgan",
                FirmId.FirmB => "Coldman Snacks",
                _ => "None"
            };
        }

        private static string FormatRole(FirmRole role)
        {
            return role switch
            {
                FirmRole.Boss => "Boss",
                FirmRole.Analyst => "Analyst",
                FirmRole.ITHacker => "IT / Hacker",
                FirmRole.Intern => "Intern",
                _ => "Unassigned"
            };
        }

        private static string FormatSecretAllegiance()
        {
            SecretRoleManager secret = SecretRoleManager.Instance;
            if (secret == null)
            {
                return "Loyal";
            }

            if (secret.LocalIsDoubleDoubleAgent)
            {
                return $"Double-Double ({FormatFirm(secret.LocalTrueAllegianceFirm)})";
            }

            if (secret.LocalIsDoubleAgent)
            {
                return $"Double Agent ({FormatFirm(secret.LocalTrueAllegianceFirm)})";
            }

            return "Loyal";
        }

        private void EnsureStyles()
        {
            if (_stylesInitialized)
            {
                return;
            }

            _panelBgTex = MakeSolidTexture(new Color(0.07f, 0.08f, 0.11f, 0.94f));
            _headerBgTex = MakeSolidTexture(new Color(0.12f, 0.15f, 0.21f, 1f));
            _cardBgTex = MakeSolidTexture(new Color(0.11f, 0.13f, 0.18f, 1f));
            _btnNormalTex = MakeSolidTexture(new Color(0.18f, 0.21f, 0.27f, 1f));
            _btnActiveTex = MakeSolidTexture(new Color(0.17f, 0.52f, 0.36f, 1f));
            _btnFirmATex = MakeSolidTexture(new Color(0.17f, 0.42f, 0.69f, 1f));
            _btnFirmBTex = MakeSolidTexture(new Color(0.75f, 0.20f, 0.20f, 1f));
            _btnAccentTex = MakeSolidTexture(new Color(0.49f, 0.25f, 0.64f, 1f));
            _btnWarnTex = MakeSolidTexture(new Color(0.72f, 0.44f, 0.12f, 1f));

            _panelStyle = new GUIStyle(GUI.skin.box);
            _panelStyle.normal.background = _panelBgTex;

            _headerStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(8, 6, 5, 5) };
            _headerStyle.normal.background = _headerBgTex;

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            _titleStyle.normal.textColor = new Color(0.98f, 0.86f, 0.36f, 1f);

            _sectionStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                fontStyle = FontStyle.Bold
            };
            _sectionStyle.normal.textColor = new Color(0.64f, 0.72f, 0.84f, 1f);

            _cardStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(8, 8, 6, 6) };
            _cardStyle.normal.background = _cardBgTex;

            _infoLabelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold
            };
            _infoLabelStyle.normal.textColor = new Color(0.72f, 0.78f, 0.86f, 1f);

            _infoValueStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                wordWrap = true
            };
            _infoValueStyle.normal.textColor = Color.white;

            _btnNormalStyle = CreateButtonStyle(_btnNormalTex, 11, FontStyle.Normal);
            _btnActiveStyle = CreateButtonStyle(_btnActiveTex, 11, FontStyle.Bold);
            _btnFirmAStyle = CreateButtonStyle(_btnFirmATex, 11, FontStyle.Bold);
            _btnFirmBStyle = CreateButtonStyle(_btnFirmBTex, 11, FontStyle.Bold);
            _btnAccentStyle = CreateButtonStyle(_btnAccentTex, 11, FontStyle.Bold);
            _btnWarnStyle = CreateButtonStyle(_btnWarnTex, 11, FontStyle.Bold);
            _collapsedBtnStyle = CreateButtonStyle(_headerBgTex, 11, FontStyle.Bold);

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
            style.hover.textColor = new Color(0.95f, 0.97f, 1f, 1f);
            style.active.textColor = new Color(0.85f, 0.88f, 0.92f, 1f);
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
