using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RivalFirms
{
    /// <summary>
    /// Modal IMGUI dialog shown to a demoted Intern when the opposing Firm Boss sends a Poach Offer.
    /// Allows choosing between Defect for Real, Deep Cover (Double-Double Agent), or Decline.
    /// </summary>
    public class PoachOfferUI : MonoBehaviour
    {
        public static PoachOfferUI Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        public bool IsOpen { get; private set; }

        private FirmId _offeringFirm = FirmId.None;
        private string _bossName = "Rival Boss";
        private int _pendingChoice = -1;

        private bool _stylesInitialized;
        private Texture2D _backdropTex;
        private Texture2D _windowBgTex;
        private Texture2D _headerBgTex;
        private Texture2D _cardBgTex;
        private Texture2D _defectBtnTex;
        private Texture2D _covertBtnTex;
        private Texture2D _declineBtnTex;

        private GUIStyle _windowStyle;
        private GUIStyle _headerStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _subtitleStyle;
        private GUIStyle _cardStyle;
        private GUIStyle _bodyStyle;
        private GUIStyle _defectBtnStyle;
        private GUIStyle _covertBtnStyle;
        private GUIStyle _declineBtnStyle;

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
            if (Instance == this)
            {
                Instance = null;
            }

            DestroyTexture(ref _backdropTex);
            DestroyTexture(ref _windowBgTex);
            DestroyTexture(ref _headerBgTex);
            DestroyTexture(ref _cardBgTex);
            DestroyTexture(ref _defectBtnTex);
            DestroyTexture(ref _covertBtnTex);
            DestroyTexture(ref _declineBtnTex);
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

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                SubmitChoice(0);
            }
        }

        public void ShowOffer(FirmId offeringFirm, string bossName)
        {
            _offeringFirm = offeringFirm;
            _bossName = string.IsNullOrWhiteSpace(bossName) ? "Rival Boss" : bossName;
            _pendingChoice = -1;
            IsOpen = true;
            NetworkedPlayerController.IsAnyUiModalOpen = true;

            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            if (local != null)
            {
                local.SetCursorLocked(false);
            }
        }

        public void Close(bool relockCursor = true)
        {
            IsOpen = false;
            _pendingChoice = -1;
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

        private void SubmitChoice(int choice)
        {
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            if (local != null)
            {
                local.CmdRespondToPoachOffer(choice);
            }

            Close(relockCursor: true);
        }

        private void OnGUI()
        {
            if (!IsOpen)
            {
                return;
            }

            if (Event.current.type == EventType.Layout && _pendingChoice >= 0)
            {
                int choiceToSend = _pendingChoice;
                _pendingChoice = -1;
                SubmitChoice(choiceToSend);
                return;
            }

            UiTheme.ApplyDefaultSkinFont();
            EnsureStyles();

            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), _backdropTex);

            const float width = 540f;
            const float height = 400f;
            Rect windowRect = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);

            GUI.Box(windowRect, GUIContent.none, _windowStyle);

            string firmLabel = _offeringFirm == FirmId.None ? "RIVAL FIRM" : FirmNames.GetUpper(_offeringFirm);

            GUILayout.BeginArea(new Rect(windowRect.x + 16f, windowRect.y + 14f, windowRect.width - 32f, windowRect.height - 28f));

            GUILayout.BeginVertical(_headerStyle);
            GUILayout.Label($"POACH OFFER FROM {firmLabel}", _titleStyle);
            GUILayout.Label($"{_bossName} wants to hire you away as an Analyst!", _subtitleStyle);
            GUILayout.EndVertical();

            GUILayout.Space(12f);

            // Option 1: Defect for Real
            GUILayout.BeginVertical(_cardStyle);
            GUILayout.Label("Switch teams permanently to the rival firm and start fresh as an Analyst.", _bodyStyle);
            GUILayout.Space(6f);
            if (GUILayout.Button("Defect for Real", _defectBtnStyle, GUILayout.Height(34f)))
            {
                _pendingChoice = 1;
            }
            GUILayout.EndVertical();

            GUILayout.Space(8f);

            // Option 2: Deep Cover (Double-Double Agent)
            GUILayout.BeginVertical(_cardStyle);
            GUILayout.Label("Join the rival firm visibly, stay secretly loyal to your old firm + receive a Burner Phone!", _bodyStyle);
            GUILayout.Space(6f);
            if (GUILayout.Button("Deep Cover (Double-Double Agent)", _covertBtnStyle, GUILayout.Height(34f)))
            {
                _pendingChoice = 2;
            }
            GUILayout.EndVertical();

            GUILayout.Space(8f);

            // Option 3: Decline
            GUILayout.BeginVertical(_cardStyle);
            GUILayout.Label("Stay an Intern at your current firm and earn reinstatement through office heroics.", _bodyStyle);
            GUILayout.Space(6f);
            if (GUILayout.Button("Decline", _declineBtnStyle, GUILayout.Height(30f)))
            {
                _pendingChoice = 0;
            }
            GUILayout.EndVertical();

            GUILayout.EndArea();
        }

        private void EnsureStyles()
        {
            if (_stylesInitialized)
            {
                return;
            }

            _backdropTex = MakeSolidTexture(new Color(0.01f, 0.02f, 0.04f, 0.78f));
            _windowBgTex = MakeSolidTexture(new Color(0.08f, 0.10f, 0.14f, 0.98f));
            _headerBgTex = MakeSolidTexture(new Color(0.14f, 0.19f, 0.27f, 1f));
            _cardBgTex = MakeSolidTexture(new Color(0.13f, 0.16f, 0.21f, 1f));
            _defectBtnTex = MakeSolidTexture(new Color(0.18f, 0.50f, 0.78f, 1f));
            _covertBtnTex = MakeSolidTexture(new Color(0.56f, 0.22f, 0.68f, 1f));
            _declineBtnTex = MakeSolidTexture(new Color(0.32f, 0.35f, 0.40f, 1f));

            _windowStyle = new GUIStyle(GUI.skin.box);
            _windowStyle.normal.background = _windowBgTex;

            _headerStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(12, 12, 10, 10) };
            _headerStyle.normal.background = _headerBgTex;

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 22,
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.MiddleCenter
            };
            _titleStyle.normal.textColor = new Color(0.98f, 0.88f, 0.36f, 1f);
            UiTheme.ApplyDisplayFont(_titleStyle);

            _subtitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                alignment = TextAnchor.MiddleCenter
            };
            _subtitleStyle.normal.textColor = new Color(0.84f, 0.89f, 0.95f, 1f);

            _cardStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(10, 10, 8, 8) };
            _cardStyle.normal.background = _cardBgTex;

            _bodyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                wordWrap = true
            };
            _bodyStyle.normal.textColor = new Color(0.90f, 0.93f, 0.96f, 1f);

            _defectBtnStyle = CreateButtonStyle(_defectBtnTex, 13, FontStyle.Bold);
            _covertBtnStyle = CreateButtonStyle(_covertBtnTex, 13, FontStyle.Bold);
            _declineBtnStyle = CreateButtonStyle(_declineBtnTex, 12, FontStyle.Bold);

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
