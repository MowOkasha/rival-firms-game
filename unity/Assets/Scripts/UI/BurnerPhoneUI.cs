using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RivalFirms
{
    /// <summary>
    /// Compact dark smartphone-style IMGUI overlay for encrypted Burner Phone comms.
    /// Toggled locally with [B] when the player is a Double Agent, Double-Double Agent, or Boss.
    /// </summary>
    public class BurnerPhoneUI : MonoBehaviour
    {
        private const string CustomInputControlName = "BurnerPhoneCustomInput";

        private static readonly string[] PresetPings =
        {
            "Backdoor unlocked!",
            "Boss is buying!",
            "Send Saboteur now",
            "Cover blown!"
        };

        public static BurnerPhoneUI Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        public bool IsOpen { get; private set; }

        private string _draftMessage = string.Empty;
        private Vector2 _messagesScrollPos;
        private bool _pendingClose;
        private bool _inputFieldFocused;
        private int _lastMessageCount;
        private SecretRoleManager _subscribedManager;

        // Cached IMGUI styles & textures
        private bool _stylesInitialized;
        private Texture2D _bezelTex;
        private Texture2D _screenBgTex;
        private Texture2D _headerBgTex;
        private Texture2D _badgeBgTex;
        private Texture2D _vibrateOnTex;
        private Texture2D _silentOnTex;
        private Texture2D _msgIncomingTex;
        private Texture2D _msgOutgoingTex;
        private Texture2D _presetBtnTex;
        private Texture2D _sendBtnTex;
        private Texture2D _closeBtnTex;
        private Texture2D _inputBgTex;

        private GUIStyle _bezelStyle;
        private GUIStyle _screenStyle;
        private GUIStyle _headerStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _allegianceStyle;
        private GUIStyle _vibrateBtnStyle;
        private GUIStyle _silentBtnStyle;
        private GUIStyle _msgIncomingStyle;
        private GUIStyle _msgOutgoingStyle;
        private GUIStyle _msgMetaStyle;
        private GUIStyle _msgBodyStyle;
        private GUIStyle _hintStyle;
        private GUIStyle _sectionStyle;
        private GUIStyle _presetBtnStyle;
        private GUIStyle _sendBtnStyle;
        private GUIStyle _closeBtnStyle;
        private GUIStyle _inputStyle;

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
            UnsubscribeManager();

            if (Instance == this)
            {
                Instance = null;
            }

            DestroyTexture(ref _bezelTex);
            DestroyTexture(ref _screenBgTex);
            DestroyTexture(ref _headerBgTex);
            DestroyTexture(ref _badgeBgTex);
            DestroyTexture(ref _vibrateOnTex);
            DestroyTexture(ref _silentOnTex);
            DestroyTexture(ref _msgIncomingTex);
            DestroyTexture(ref _msgOutgoingTex);
            DestroyTexture(ref _presetBtnTex);
            DestroyTexture(ref _sendBtnTex);
            DestroyTexture(ref _closeBtnTex);
            DestroyTexture(ref _inputBgTex);
        }

        private void Update()
        {
            bool connected = NetworkClient.isConnected || NetworkServer.active;
            if (!connected)
            {
                if (IsOpen)
                {
                    Close(relockCursor: false);
                }
                return;
            }

            EnsureManagerSubscription();

            SecretRoleManager roleManager = SecretRoleManager.Instance;
            bool hasAccess = roleManager != null && roleManager.LocalHasBurnerAccess;

            if (IsOpen && !hasAccess)
            {
                Close(relockCursor: true);
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || TalkBox.IsTyping)
            {
                return;
            }

            if (IsOpen)
            {
                if (keyboard.escapeKey.wasPressedThisFrame)
                {
                    Close(relockCursor: true);
                    return;
                }

                if (!_inputFieldFocused && keyboard.bKey.wasPressedThisFrame)
                {
                    Close(relockCursor: true);
                    return;
                }
            }
            else if (hasAccess && keyboard.bKey.wasPressedThisFrame)
            {
                if (!IsOtherModalOpen())
                {
                    Open();
                }
            }
        }

        public void Open()
        {
            SecretRoleManager roleManager = SecretRoleManager.Instance;
            if (roleManager == null || !roleManager.LocalHasBurnerAccess)
            {
                return;
            }

            IsOpen = true;
            _pendingClose = false;
            _inputFieldFocused = false;
            NetworkedPlayerController.IsAnyUiModalOpen = true;
            _messagesScrollPos.y = float.MaxValue;
            _lastMessageCount = roleManager.LocalMessages.Count;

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
            _inputFieldFocused = false;
            NetworkedPlayerController.IsAnyUiModalOpen = false;

            if (relockCursor)
            {
                NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
                if (local != null)
                {
                    local.SetCursorLocked(true);
                }
            }
        }

        private static bool IsOtherModalOpen()
        {
            if (NetworkedPlayerController.IsAnyUiModalOpen)
            {
                return true;
            }

            if (DeskTerminalUI.Instance != null && DeskTerminalUI.Instance.IsOpen)
            {
                return true;
            }

            if (ITHackerUI.Instance != null && ITHackerUI.Instance.IsOpen)
            {
                return true;
            }

            return false;
        }

        private void EnsureManagerSubscription()
        {
            SecretRoleManager current = SecretRoleManager.Instance;
            if (current == _subscribedManager)
            {
                return;
            }

            UnsubscribeManager();
            if (current != null)
            {
                _subscribedManager = current;
                _subscribedManager.OnBurnerStateChanged += HandleBurnerStateChanged;
            }
        }

        private void UnsubscribeManager()
        {
            if (_subscribedManager != null)
            {
                _subscribedManager.OnBurnerStateChanged -= HandleBurnerStateChanged;
                _subscribedManager = null;
            }
        }

        private void HandleBurnerStateChanged()
        {
            if (_subscribedManager == null)
            {
                return;
            }

            if (_subscribedManager.LocalMessages.Count != _lastMessageCount)
            {
                _lastMessageCount = _subscribedManager.LocalMessages.Count;
                _messagesScrollPos.y = float.MaxValue;
            }
        }

        private void OnGUI()
        {
            GUI.depth = -500;
            if (!IsOpen)
            {
                return;
            }

            if (Event.current.type == EventType.Layout && _pendingClose)
            {
                Close(relockCursor: true);
                return;
            }

            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
            {
                _pendingClose = true;
                Event.current.Use();
            }

            SecretRoleManager roleManager = SecretRoleManager.Instance;
            if (roleManager == null || !roleManager.LocalHasBurnerAccess)
            {
                return;
            }

            UiTheme.ApplyDefaultSkinFont();
            UiTheme.BeginZoom();
            EnsureStyles();

            float phoneWidth = 400f;
            float phoneHeight = Mathf.Min(UiTheme.H - 30f, 700f);
            float phoneX = UiTheme.W - phoneWidth - 20f;
            float phoneY = (UiTheme.H - phoneHeight) * 0.5f;

            Rect bezelRect = new Rect(phoneX, phoneY, phoneWidth, phoneHeight);
            GUI.Box(bezelRect, GUIContent.none, _bezelStyle);

            Rect screenRect = new Rect(bezelRect.x + 8f, bezelRect.y + 8f, bezelRect.width - 16f, bezelRect.height - 16f);
            GUI.Box(screenRect, GUIContent.none, _screenStyle);

            GUILayout.BeginArea(new Rect(screenRect.x + 10f, screenRect.y + 10f, screenRect.width - 20f, screenRect.height - 20f));

            DrawHeader(roleManager);
            GUILayout.Space(6f);
            DrawSilentToggle(roleManager);
            GUILayout.Space(6f);
            DrawMessageFeed(roleManager);
            GUILayout.Space(6f);
            DrawPresetPings(roleManager);
            GUILayout.Space(6f);
            DrawCustomInput(roleManager);
            GUILayout.Space(6f);

            if (GUILayout.Button("Close [B / ESC]", _closeBtnStyle, GUILayout.Height(28f)))
            {
                _pendingClose = true;
            }

            GUILayout.EndArea();

            _inputFieldFocused = GUI.GetNameOfFocusedControl() == CustomInputControlName;
        }

        private void DrawHeader(SecretRoleManager roleManager)
        {
            GUILayout.BeginVertical(_headerStyle);
            GUILayout.Label("ENCRYPTED BURNER", _titleStyle);
            GUILayout.Space(2f);
            GUILayout.Label(BuildAllegianceBadgeText(roleManager), _allegianceStyle);
            GUILayout.EndVertical();
        }

        private void DrawSilentToggle(SecretRoleManager roleManager)
        {
            bool isSilent = roleManager.LocalBurnerSilent;
            string label = isSilent ? "SILENT MODE" : "VIBRATE ON (Audible!)";
            GUIStyle style = isSilent ? _silentBtnStyle : _vibrateBtnStyle;

            if (GUILayout.Button(label, style, GUILayout.Height(28f)))
            {
                roleManager.CmdToggleBurnerSilent();
            }
        }

        private void DrawMessageFeed(SecretRoleManager roleManager)
        {
            GUILayout.Label("ENCRYPTED CHANNEL", _sectionStyle);
            _messagesScrollPos = GUILayout.BeginScrollView(_messagesScrollPos, GUILayout.ExpandHeight(true));

            if (roleManager.LocalMessages.Count == 0)
            {
                string targetHint = (roleManager.LocalIsDoubleAgent || roleManager.LocalIsDoubleDoubleAgent)
                    ? "No transmissions yet. Pings route privately to your true Boss."
                    : "No transmissions yet. Pings route privately to your undercover asset(s).";
                GUILayout.Label(targetHint, _hintStyle);
            }
            else
            {
                for (int i = 0; i < roleManager.LocalMessages.Count; i++)
                {
                    BurnerMessageEntry entry = roleManager.LocalMessages[i];
                    GUIStyle bubbleStyle = entry.isFromSelf ? _msgOutgoingStyle : _msgIncomingStyle;

                    GUILayout.BeginVertical(bubbleStyle);
                    string header = entry.isFromSelf
                        ? $"YOU ({entry.senderLabel})  •  {entry.timeLabel}"
                        : $"{entry.senderLabel}  •  {entry.timeLabel}";
                    GUILayout.Label(header, _msgMetaStyle);
                    GUILayout.Label(entry.text, _msgBodyStyle);
                    GUILayout.EndVertical();
                    GUILayout.Space(4f);
                }
            }

            GUILayout.EndScrollView();
        }

        private void DrawPresetPings(SecretRoleManager roleManager)
        {
            GUILayout.Label("QUICK PINGS", _sectionStyle);

            for (int row = 0; row < PresetPings.Length; row += 2)
            {
                GUILayout.BeginHorizontal();
                DrawPresetButton(roleManager, PresetPings[row]);
                GUILayout.Space(4f);
                if (row + 1 < PresetPings.Length)
                {
                    DrawPresetButton(roleManager, PresetPings[row + 1]);
                }
                GUILayout.EndHorizontal();
                GUILayout.Space(3f);
            }
        }

        private void DrawPresetButton(SecretRoleManager roleManager, string presetText)
        {
            if (GUILayout.Button(presetText, _presetBtnStyle, GUILayout.Height(26f)))
            {
                roleManager.CmdSendBurnerMessage(presetText);
            }
        }

        private void DrawCustomInput(SecretRoleManager roleManager)
        {
            bool submitViaEnter = Event.current.type == EventType.KeyDown
                && (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter)
                && GUI.GetNameOfFocusedControl() == CustomInputControlName;

            GUILayout.BeginHorizontal();
            GUI.SetNextControlName(CustomInputControlName);
            _draftMessage = GUILayout.TextField(
                _draftMessage ?? string.Empty,
                SecretRoleManager.MaxBurnerMessageLength,
                _inputStyle,
                GUILayout.Height(28f),
                GUILayout.ExpandWidth(true));

            GUILayout.Space(4f);
            bool clickedSend = GUILayout.Button("Send", _sendBtnStyle, GUILayout.Width(62f), GUILayout.Height(28f));
            GUILayout.EndHorizontal();

            if (submitViaEnter)
            {
                Event.current.Use();
            }

            if ((clickedSend || submitViaEnter) && !string.IsNullOrWhiteSpace(_draftMessage))
            {
                roleManager.CmdSendBurnerMessage(_draftMessage.Trim());
                _draftMessage = string.Empty;
            }
        }

        private static string BuildAllegianceBadgeText(SecretRoleManager roleManager)
        {
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            string coverFirm = FormatFirm(local != null ? local.firmId : FirmId.None);
            string trueFirm = FormatFirm(roleManager.LocalTrueAllegianceFirm);

            if (roleManager.LocalIsDoubleDoubleAgent)
            {
                return $"DOUBLE-DOUBLE AGENT  |  COVER: {coverFirm} -> LOYAL: {trueFirm}";
            }

            if (roleManager.LocalIsDoubleAgent)
            {
                return $"COVER: {coverFirm} | LOYAL TO: {trueFirm}";
            }

            return $"BOSS HANDLER  |  {coverFirm}";
        }

        private static string FormatFirm(FirmId firm)
        {
            return firm == FirmId.None ? "UNASSIGNED" : FirmNames.GetUpper(firm);
        }

        private void EnsureStyles()
        {
            if (_stylesInitialized)
            {
                return;
            }

            _bezelTex = MakeSolidTexture(new Color(0.04f, 0.05f, 0.06f, 0.96f));
            _screenBgTex = MakeSolidTexture(new Color(0.08f, 0.10f, 0.12f, 0.98f));
            _headerBgTex = MakeSolidTexture(new Color(0.11f, 0.15f, 0.17f, 1f));
            _badgeBgTex = MakeSolidTexture(new Color(0.14f, 0.20f, 0.22f, 1f));
            _vibrateOnTex = MakeSolidTexture(new Color(0.68f, 0.34f, 0.10f, 1f));
            _silentOnTex = MakeSolidTexture(new Color(0.16f, 0.42f, 0.30f, 1f));
            _msgIncomingTex = MakeSolidTexture(new Color(0.14f, 0.18f, 0.22f, 1f));
            _msgOutgoingTex = MakeSolidTexture(new Color(0.11f, 0.27f, 0.24f, 1f));
            _presetBtnTex = MakeSolidTexture(new Color(0.16f, 0.22f, 0.27f, 1f));
            _sendBtnTex = MakeSolidTexture(new Color(0.14f, 0.50f, 0.42f, 1f));
            _closeBtnTex = MakeSolidTexture(new Color(0.28f, 0.16f, 0.18f, 1f));
            _inputBgTex = MakeSolidTexture(new Color(0.05f, 0.07f, 0.09f, 1f));

            _bezelStyle = new GUIStyle(GUI.skin.box);
            _bezelStyle.normal.background = _bezelTex;

            _screenStyle = new GUIStyle(GUI.skin.box);
            _screenStyle.normal.background = _screenBgTex;

            _headerStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(8, 8, 6, 6) };
            _headerStyle.normal.background = _headerBgTex;

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 23,
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.MiddleCenter
            };
            _titleStyle.normal.textColor = new Color(0.45f, 0.96f, 0.72f, 1f);
            UiTheme.ApplyDisplayFont(_titleStyle);

            _allegianceStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true,
                padding = new RectOffset(6, 6, 4, 4)
            };
            _allegianceStyle.normal.background = _badgeBgTex;
            _allegianceStyle.normal.textColor = new Color(0.98f, 0.84f, 0.42f, 1f);
            UiTheme.ApplyMonoFont(_allegianceStyle);

            _vibrateBtnStyle = CreateButtonStyle(_vibrateOnTex, 13, FontStyle.Bold);
            _silentBtnStyle = CreateButtonStyle(_silentOnTex, 13, FontStyle.Bold);

            _msgIncomingStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(8, 8, 5, 5) };
            _msgIncomingStyle.normal.background = _msgIncomingTex;

            _msgOutgoingStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(8, 8, 5, 5) };
            _msgOutgoingStyle.normal.background = _msgOutgoingTex;

            _msgMetaStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold };
            _msgMetaStyle.normal.textColor = new Color(0.68f, 0.82f, 0.86f, 1f);
            UiTheme.ApplyMonoFont(_msgMetaStyle);

            _msgBodyStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = true };
            _msgBodyStyle.normal.textColor = Color.white;

            _hintStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                wordWrap = true,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(8, 8, 16, 16)
            };
            _hintStyle.normal.textColor = new Color(0.62f, 0.70f, 0.74f, 1f);

            _sectionStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Normal };
            _sectionStyle.normal.textColor = new Color(0.58f, 0.78f, 0.74f, 1f);
            UiTheme.ApplyDisplayFont(_sectionStyle);

            _presetBtnStyle = CreateButtonStyle(_presetBtnTex, 13, FontStyle.Normal);
            _sendBtnStyle = CreateButtonStyle(_sendBtnTex, 14, FontStyle.Bold);
            _closeBtnStyle = CreateButtonStyle(_closeBtnTex, 13, FontStyle.Bold);

            _inputStyle = new GUIStyle(GUI.skin.textField)
            {
                fontSize = 12,
                padding = new RectOffset(6, 6, 4, 4)
            };
            _inputStyle.normal.background = _inputBgTex;
            _inputStyle.focused.background = _inputBgTex;
            _inputStyle.normal.textColor = Color.white;
            _inputStyle.focused.textColor = Color.white;

            _stylesInitialized = true;
        }

        private static GUIStyle CreateButtonStyle(Texture2D background, int fontSize, FontStyle fontStyle)
        {
            GUIStyle style = new GUIStyle(GUI.skin.button)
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
            style.active.textColor = Color.white;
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
