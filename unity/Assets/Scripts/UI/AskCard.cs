using UnityEngine;
using UnityEngine.InputSystem;

namespace RivalFirms
{
    /// <summary>Somebody is standing in front of the Boss with a question. Y or U, without stopping what you're doing.</summary>
    public class AskCard : MonoBehaviour
    {
        private static AskCard _instance;
        private string _who = string.Empty;
        private FirmId _firm;
        private bool _deal;
        private float _until;

        public static bool IsOpen => _instance != null && Time.unscaledTime < _instance._until;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _instance = null;

        public static void Show(string who, FirmId firm, bool deal)
        {
            if (_instance == null)
            {
                _instance = new GameObject("AskCard").AddComponent<AskCard>();
            }

            (_instance._who, _instance._firm, _instance._deal) = (who, firm, deal);
            _instance._until = Time.unscaledTime + DemotionPoachingManager.AskSeconds - 0.5f;
        }

        private void Update()
        {
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            if (!IsOpen)
            {
                return;
            }

            if (local == null || local.role != FirmRole.Boss)
            {
                _until = 0f;
                return;
            }

            Keyboard keys = Keyboard.current;
            if (keys == null || TalkBox.IsTyping || (BurnerPhoneUI.Instance != null && BurnerPhoneUI.Instance.IsOpen))
            {
                return;
            }

            if (keys.yKey.wasPressedThisFrame || keys.uKey.wasPressedThisFrame)
            {
                local.CmdAnswerAsk(keys.yKey.wasPressedThisFrame);
                _until = 0f;
            }
        }

        private void OnGUI()
        {
            GUI.depth = -400;
            if (!IsOpen || Event.current.type != EventType.Repaint)
            {
                return;
            }

            MenuGui.Begin();
            const float w = 620f;
            const float h = 236f;
            Rect card = new Rect(MenuGui.Width - w - 28f, MenuGui.Height * 0.5f - h * 0.5f, w, h);
            MenuGui.Sheet(card, _deal ? "A SECRET OFFER" : "JOB INTERVIEW", _deal ? MenuGui.Hex(0x3A1A4A) : MenuGui.Navy);
            string text = _deal ? $"{_who} left you for {FirmNames.Get(_firm)}. They offer to spy on them for you." : $"{_who}, an Intern at {FirmNames.Get(_firm)}, wants to work for you as an Analyst.";
            MenuGui.Text(new Rect(card.x + 28f, card.y + 88f, w - 56f, 70f), text, 24, MenuGui.Ink, wrap: true);
            Key(new Rect(card.x + 28f, card.yMax - 66f, 270f, 46f), "Y", _deal ? "Deal" : "Hire them", MenuGui.Green);
            Key(new Rect(card.x + 322f, card.yMax - 66f, 270f, 46f), "U", "No", MenuGui.Wine);
            float left = Mathf.Clamp01((_until - Time.unscaledTime) / DemotionPoachingManager.AskSeconds);
            MenuGui.Fill(new Rect(card.x, card.yMax - 7f, w * left, 7f), MenuGui.Gold, 3f);
        }

        private static void Key(Rect r, string key, string what, Color color)
        {
            MenuGui.Fill(r, color, 8f);
            MenuGui.Fill(new Rect(r.x + 6f, r.y + 6f, 42f, r.height - 12f), Color.white, 6f);
            MenuGui.Text(new Rect(r.x + 6f, r.y + 6f, 42f, r.height - 12f), key, 24, MenuGui.Ink, anchor: TextAnchor.MiddleCenter);
            MenuGui.Text(new Rect(r.x + 62f, r.y, r.width - 66f, r.height), what, 25, Color.white, anchor: TextAnchor.MiddleLeft);
        }
    }
}
