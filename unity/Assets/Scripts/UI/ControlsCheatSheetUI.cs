using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RivalFirms
{
    /// <summary>
    /// Tab / F1 quick-reference controls cheat sheet and role objective overlay.
    /// Shows the local player's current role & objective, a private Double Agent / Double-Double Agent
    /// section when applicable, and the complete controls reference.
    /// </summary>
    public class ControlsCheatSheetUI : MonoBehaviour
    {
        public static ControlsCheatSheetUI Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        public bool IsOpen { get; private set; }

        public void Open()
        {
            IsOpen = true;
        }

        private bool _stylesInitialized;
        private Texture2D _backdropTex;
        private Texture2D _panelBgTex;
        private Texture2D _cardBgTex;
        private Texture2D _secretCardBgTex;
        private Texture2D _closeBtnTex;

        private GUIStyle _panelStyle;
        private GUIStyle _cardStyle;
        private GUIStyle _secretCardStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _subtitleStyle;
        private GUIStyle _sectionHeaderStyle;
        private GUIStyle _secretHeaderStyle;
        private GUIStyle _roleTitleStyle;
        private GUIStyle _bodyStyle;
        private GUIStyle _keyBadgeStyle;
        private GUIStyle _closeBtnStyle;
        private GUIStyle _footerStyle;

        private static readonly (string key, string desc)[] ControlsList =
        {
            ("WASD", "Move"),
            ("Shift", "Sprint"),
            ("C / Ctrl", "Crouch"),
            ("E", "Use things and people. Hold it to fix power, fires and computers"),
            ("Q", "Swap Hand / Hidden Pocket"),
            ("G", "Drop Held Item"),
            ("Right Click", "Throw Held Item (heavy = knockout, coffee = splat)"),
            ("R", "Use Held Item (Drink / Smoke / Disguise / Photo)"),
            ("F / LMB", "Boss Slap / Bonk Mallet / Spy Camera Snap"),
            ("B", "Burner Phone (Double Agent / Boss)"),
            ("Hold Middle Mouse", "Point at Something"),
            ("Hold T", "Hand Signs Wheel (Point, NYSE Buy/Sell/Hold, Comedy Gestures)"),
            ("Space / X", "Next / Previous Slide (Boss at the Podium)"),
            ("Enter", "Talk (typed, people nearby see it)"),
            ("O", "Call for a New Boss (in the Meeting)"),
            ("V", "Drag Somebody Who Is Knocked Out"),
            ("P", "Show a Photo on the TV (in the Meeting)"),
            ("M", "Mute / Unmute 3D Voice"),
            ("Esc", "Unlock / Lock Cursor"),
            ("Tab / F1", "Toggle Controls & Role Guide")
        };

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[ControlsCheatSheetUI] Multiple ControlsCheatSheetUI instances detected; keeping latest.", this);
            }

            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            DestroyTexture(ref _backdropTex);
            DestroyTexture(ref _panelBgTex);
            DestroyTexture(ref _cardBgTex);
            DestroyTexture(ref _secretCardBgTex);
            DestroyTexture(ref _closeBtnTex);
        }

        private void Update()
        {
            bool isConnected = NetworkClient.isConnected || NetworkServer.active;
            if (!isConnected)
            {
                IsOpen = false;
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || TalkBox.IsTyping)
            {
                return;
            }

            if (keyboard.tabKey.wasPressedThisFrame || keyboard.f1Key.wasPressedThisFrame)
            {
                IsOpen = !IsOpen;
            }
        }

        private void OnGUI()
        {
            if (!IsOpen)
            {
                return;
            }

            bool isConnected = NetworkClient.isConnected || NetworkServer.active;
            if (!isConnected)
            {
                IsOpen = false;
                return;
            }

            UiTheme.ApplyDefaultSkinFont();
            EnsureStyles();

            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), _backdropTex);

            SecretRoleManager secret = SecretRoleManager.Instance;
            bool hasSecretRole = secret != null && (secret.LocalIsDoubleAgent || secret.LocalIsDoubleDoubleAgent);

            float width = Mathf.Clamp(Screen.width * 0.62f, 560f, 740f);
            float height = hasSecretRole ? 624f : 524f;
            height = Mathf.Min(height, Screen.height - 40f);

            Rect panelRect = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
            GUI.Box(panelRect, GUIContent.none, _panelStyle);

            GUILayout.BeginArea(new Rect(panelRect.x + 20f, panelRect.y + 16f, panelRect.width - 40f, panelRect.height - 32f));

            // Header
            GUILayout.BeginHorizontal();
            GUILayout.Label("STOCK & AWE — ROLE & CONTROLS GUIDE", _titleStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Close [Tab]", _closeBtnStyle, GUILayout.Width(96f), GUILayout.Height(26f)))
            {
                IsOpen = false;
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(8f);

            // Current Role & Objective Card
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            FirmRole role = local != null ? local.role : FirmRole.Unassigned;
            FirmId firm = local != null ? local.firmId : FirmId.None;

            GUILayout.Label("YOUR CURRENT ROLE & OBJECTIVE", _sectionHeaderStyle);
            GUILayout.BeginVertical(_cardStyle);

            string firmLabel = firm == FirmId.None ? "Unassigned" : FirmNames.Get(firm);
            GUILayout.Label($"{FormatRoleName(role)}  ·  {firmLabel}", _roleTitleStyle);
            GUILayout.Space(2f);
            GUILayout.Label(GetRoleObjective(role), _bodyStyle);
            GUILayout.EndVertical();

            // Private Secret Role Section (Red / Gold)
            if (hasSecretRole)
            {
                GUILayout.Space(8f);
                GUILayout.BeginVertical(_secretCardStyle);

                string trueFirmLabel = secret.LocalTrueAllegianceFirm == FirmId.None
                    ? "YOUR TRUE FIRM"
                    : FirmNames.GetUpper(secret.LocalTrueAllegianceFirm);

                if (secret.LocalIsDoubleDoubleAgent)
                {
                    GUILayout.Label($"SECRET ALLEGIANCE: DOUBLE-DOUBLE AGENT ({trueFirmLabel})", _secretHeaderStyle);
                    GUILayout.Label(
                        $"You accepted a rival poach offer as deep cover! You are STILL secretly loyal to {trueFirmLabel}. " +
                        "Sabotage your new employer from the inside and coordinate with your true Boss via [B] Burner Phone.",
                        _bodyStyle);
                }
                else
                {
                    GUILayout.Label($"SECRET ALLEGIANCE: DOUBLE AGENT (LOYAL TO {trueFirmLabel})", _secretHeaderStyle);
                    GUILayout.Label(
                        $"You secretly work for {trueFirmLabel}! Drain your current firm with bad trades, leak intel, " +
                        "or sabotage operations — and coordinate with your handler via [B] Burner Phone (watch for vibration audio tells!).",
                        _bodyStyle);
                }

                GUILayout.EndVertical();
            }

            GUILayout.Space(10f);

            // Complete Controls Reference
            GUILayout.Label("CONTROLS REFERENCE", _sectionHeaderStyle);
            GUILayout.BeginVertical(_cardStyle);

            for (int i = 0; i < ControlsList.Length; i++)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(ControlsList[i].key, _keyBadgeStyle, GUILayout.Width(110f));
                GUILayout.Space(8f);
                GUILayout.Label(ControlsList[i].desc, _bodyStyle);
                GUILayout.EndHorizontal();
                GUILayout.Space(2f);
            }

            GUILayout.EndVertical();

            GUILayout.FlexibleSpace();
            GUILayout.Label("Press [Tab] or [F1] anytime to toggle this guide.", _footerStyle);

            GUILayout.EndArea();
        }

        private static string FormatRoleName(FirmRole role)
        {
            return role switch
            {
                FirmRole.Boss => "Firm Boss",
                FirmRole.Analyst => "Financial Analyst",
                FirmRole.ITHacker => "IT / Hacker",
                FirmRole.Intern => "Demoted Intern",
                _ => "Employee"
            };
        }

        private static string GetRoleObjective(FirmRole role)
        {
            return role switch
            {
                FirmRole.Boss =>
                    "Be worth more than the rivals after Day 4, or buy them out below $20k. Only you can place calls and puts (Bets.exe), slap staff [F], " +
                    "buy from the tool closet and hand tools to your Saboteur [E]. Listen to your Analysts: their tips win your bets.",
                FirmRole.ITHacker =>
                    "Defend the network when the alarm goes, and hack the rivals to see their money. Restart computers with a virus, " +
                    "scan flagged emails and links, and fix the power faster than anyone.",
                FirmRole.Analyst =>
                    "Trade the candles: buy the dip, sell the top, keep 10% of your profit. Read the emails. Tips are secret, news is public, " +
                    "and links can be viruses, so check the address. Tell the Boss what you know.",
                FirmRole.Intern =>
                    "You can't trade. Earn your job back by putting out a fire, fixing the power, checking an intruder's ID [E] or rescuing a colleague, " +
                    "or wait for the rival Boss to offer you one.",
                _ =>
                    $"Join {FirmNames.Get(FirmId.FirmA)} or {FirmNames.Get(FirmId.FirmB)} in the Lobby and help your firm outperform the competition across the 4-day Fiscal Quarter."
            };
        }

        private void EnsureStyles()
        {
            if (_stylesInitialized)
            {
                return;
            }

            _backdropTex = MakeSolidTexture(new Color(0.02f, 0.03f, 0.05f, 0.72f));
            _panelBgTex = MakeSolidTexture(new Color(0.08f, 0.10f, 0.14f, 0.96f));
            _cardBgTex = MakeSolidTexture(new Color(0.13f, 0.16f, 0.22f, 1f));
            _secretCardBgTex = MakeSolidTexture(new Color(0.32f, 0.09f, 0.10f, 0.98f));
            _closeBtnTex = MakeSolidTexture(new Color(0.24f, 0.30f, 0.40f, 1f));

            _panelStyle = new GUIStyle(GUI.skin.box);
            _panelStyle.normal.background = _panelBgTex;

            _cardStyle = new GUIStyle(GUI.skin.box)
            {
                padding = new RectOffset(12, 12, 8, 8)
            };
            _cardStyle.normal.background = _cardBgTex;

            _secretCardStyle = new GUIStyle(GUI.skin.box)
            {
                padding = new RectOffset(12, 12, 8, 8)
            };
            _secretCardStyle.normal.background = _secretCardBgTex;

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 22,
                fontStyle = FontStyle.Normal
            };
            _titleStyle.normal.textColor = Color.white;
            UiTheme.ApplyDisplayFont(_titleStyle);

            _subtitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12
            };
            _subtitleStyle.normal.textColor = new Color(0.76f, 0.82f, 0.90f, 1f);

            _sectionHeaderStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Normal
            };
            _sectionHeaderStyle.normal.textColor = new Color(0.64f, 0.80f, 0.98f, 1f);
            UiTheme.ApplyDisplayFont(_sectionHeaderStyle);

            _secretHeaderStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Normal
            };
            _secretHeaderStyle.normal.textColor = new Color(1f, 0.84f, 0.32f, 1f);
            UiTheme.ApplyDisplayFont(_secretHeaderStyle);

            _roleTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold
            };
            _roleTitleStyle.normal.textColor = new Color(0.98f, 0.92f, 0.56f, 1f);

            _bodyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                wordWrap = true
            };
            _bodyStyle.normal.textColor = new Color(0.92f, 0.94f, 0.97f, 1f);

            _keyBadgeStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold
            };
            _keyBadgeStyle.normal.textColor = new Color(0.98f, 0.86f, 0.38f, 1f);
            UiTheme.ApplyMonoFont(_keyBadgeStyle);

            _closeBtnStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _closeBtnStyle.normal.background = _closeBtnTex;
            _closeBtnStyle.hover.background = _closeBtnTex;
            _closeBtnStyle.active.background = _closeBtnTex;
            _closeBtnStyle.normal.textColor = Color.white;
            _closeBtnStyle.hover.textColor = Color.white;
            _closeBtnStyle.active.textColor = new Color(0.85f, 0.85f, 0.85f, 1f);

            _footerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Italic,
                alignment = TextAnchor.MiddleCenter
            };
            _footerStyle.normal.textColor = new Color(0.70f, 0.76f, 0.84f, 1f);

            _stylesInitialized = true;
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
