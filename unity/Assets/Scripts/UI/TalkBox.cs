using UnityEngine;
using UnityEngine.InputSystem;

namespace RivalFirms
{
    /// <summary>Press Enter, type, press Enter. People nearby see it over your head.</summary>
    public class TalkBox : MonoBehaviour
    {
        private const string FieldName = "TalkBoxField";
        private string _text = string.Empty;
        private string _last = string.Empty;
        private float _lastUntil;
        private bool _focus;
        private GUIStyle _field;

        /// <summary>Single-key shortcuts must ignore the keyboard while this is true.</summary>
        public static bool IsTyping { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            IsTyping = false;
            GameObject host = new GameObject("TalkBox");
            DontDestroyOnLoad(host);
            host.AddComponent<TalkBox>();
        }

        private void Update()
        {
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            if (local == null)
            {
                Stop();
                return;
            }

            if (!IsTyping && Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame && local.IsCursorLocked && !NetworkedPlayerController.IsAnyUiModalOpen)
            {
                IsTyping = true;
                NetworkedPlayerController.IsAnyUiModalOpen = true;
                _text = string.Empty;
                _focus = true;
            }
        }

        private void Stop()
        {
            if (IsTyping)
            {
                IsTyping = false;
                NetworkedPlayerController.IsAnyUiModalOpen = false;
                GUI.FocusControl(null);
            }
        }

        private void OnGUI()
        {
            if (!IsTyping)
            {
                if (Time.unscaledTime < _lastUntil && Event.current.type == EventType.Repaint)
                {
                    MenuGui.Begin();
                    float w = MenuGui.TextWidth(_last, 20) + 32f;
                    Rect said = new Rect((MenuGui.Width - w) * 0.5f, MenuGui.Height - 206f, w, 36f);
                    MenuGui.Fill(said, MenuGui.Hex(0x101216, 0.75f), 6f);
                    MenuGui.Text(said, _last, 20, Color.white, anchor: TextAnchor.MiddleCenter);
                }

                return;
            }

            Event now = Event.current;
            if (now.type == EventType.KeyDown && (now.keyCode == KeyCode.Return || now.keyCode == KeyCode.KeypadEnter || now.keyCode == KeyCode.Escape) && !_focus)
            {
                string line = _text.Trim();
                if (now.keyCode != KeyCode.Escape && line.Length > 0)
                {
                    NetworkedPlayerController.LocalPlayer.CmdSay(line);
                    (_last, _lastUntil) = ("You: " + line, Time.unscaledTime + 3f);
                }

                now.Use();
                Stop();
                return;
            }

            MenuGui.Begin();
            Rect box = new Rect(MenuGui.Width * 0.5f - 380f, MenuGui.Height - 214f, 760f, 50f);
            MenuGui.Fill(new Rect(box.x - 4f, box.y - 4f, box.width + 8f, box.height + 8f), MenuGui.Hex(0xF3C53A), 8f);
            MenuGui.Fill(box, MenuGui.Paper, 6f);
            _field ??= new GUIStyle { fontSize = 24, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(16, 16, 0, 0), font = UiTheme.BodyFont, clipping = TextClipping.Clip };
            _field.normal.textColor = _field.focused.textColor = MenuGui.Ink;
            GUI.SetNextControlName(FieldName);
            _text = GUI.TextField(box, _text, PlayerSpeech.MaxLength, _field);
            MenuGui.Text(new Rect(box.x, box.y - 34f, box.width, 28f), "Say it out loud. Enter to send, Esc to keep quiet. Rivals can read it too.", 17, Color.white, anchor: TextAnchor.MiddleCenter);
            if (_focus && now.type == EventType.Repaint)
            {
                GUI.FocusControl(FieldName);
                _focus = false;
            }
        }
    }
}
