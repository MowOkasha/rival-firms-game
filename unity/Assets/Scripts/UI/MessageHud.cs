using UnityEngine;

namespace RivalFirms
{
    /// <summary>What just happened to you, in one line. Computers have their own line for this, so it stays quiet there.</summary>
    public class MessageHud : MonoBehaviour
    {
        private NetworkedPlayerController _listening;
        private string _text = string.Empty;
        private bool _good;
        private float _since = -99f;
        private float _seconds;

        /// <summary>The line on screen right now, or empty.</summary>
        public string Showing => Time.unscaledTime - _since < _seconds ? _text : string.Empty;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            GameObject host = new GameObject("MessageHud");
            DontDestroyOnLoad(host);
            host.AddComponent<MessageHud>();
        }

        private void Update()
        {
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            if (local == _listening)
            {
                return;
            }

            if (_listening != null)
            {
                _listening.OnTradeFeedback -= Hear;
            }

            _listening = local;
            if (local != null)
            {
                local.OnTradeFeedback += Hear;
            }
        }

        private void Hear(bool good, string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            (_text, _good, _since) = (text, good, Time.unscaledTime);
            _seconds = Mathf.Clamp(2.2f + text.Length * 0.045f, 3f, 7f);
        }

        private void OnGUI()
        {
            string text = Showing;
            if (text.Length == 0 || Event.current.type != EventType.Repaint || VictoryStage.IsShowing || RoleIntro.IsShowing || NetworkedPlayerController.FilmCamera != null
                || (DeskTerminalUI.Instance != null && DeskTerminalUI.Instance.IsOpen) || (ITHackerUI.Instance != null && ITHackerUI.Instance.IsOpen))
            {
                return;
            }

            MenuGui.Begin();
            float age = Time.unscaledTime - _since;
            float pop = Mathf.SmoothStep(0f, 1f, Mathf.Min(age / 0.18f, (_seconds - age) / 0.25f));
            float w = Mathf.Min(1000f, MenuGui.TextWidth(text, 25) + 64f);
            float h = MenuGui.TextHeight(text, 25, w - 56f) + 22f;
            Rect r = new Rect((MenuGui.Width - w) * 0.5f, MenuGui.Height - 268f - h + (1f - pop) * 18f, w, h);
            MenuGui.Fill(r, MenuGui.Hex(0x0E1219, 0.90f * pop), 10f);
            MenuGui.Fill(new Rect(r.x, r.y, 8f, r.height), _good ? MenuGui.Hex(0x3CB46A, pop) : MenuGui.Hex(0xE2452B, pop), 4f);
            MenuGui.Text(new Rect(r.x + 32f, r.y, r.width - 56f, r.height), text, 25, new Color(1f, 1f, 1f, pop), anchor: TextAnchor.MiddleLeft, wrap: true);
        }
    }
}
