using UnityEngine;

namespace RivalFirms
{
    /// <summary>Announces the day's event in the morning, then keeps a small reminder on screen.</summary>
    public class DayEventHud : MonoBehaviour
    {
        private const float CardSeconds = 6.5f;
        private DayEvent _shown;
        private int _day;
        private float _since;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            GameObject host = new GameObject("DayEventHud");
            DontDestroyOnLoad(host);
            host.AddComponent<DayEventHud>();
        }

        private void OnGUI()
        {
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            MatchLoopManager match = MatchLoopManager.Instance;
            DayEvent today = DayEventManager.Today;
            if (local == null || match == null || match.currentPhase != MatchPhase.Workday || today == DayEvent.None
                || (Event.current.type != EventType.Repaint && Event.current.type != EventType.Layout))
            {
                return;
            }

            if (today != _shown || match.currentDay != _day)
            {
                (_shown, _day, _since) = (today, match.currentDay, Time.unscaledTime);
            }

            MenuGui.Begin();
            (string title, string line) = DayEventManager.Describe(today);
            float age = Time.unscaledTime - _since;
            if (age < CardSeconds)
            {
                DrawCard(title, line, age);
            }
            else if (!local.IsSeatedLocally)
            {
                float w = MenuGui.TextWidth(title, 20) + 30f;
                Rect pill = new Rect((MenuGui.Width - w) * 0.5f, 92f, w, 30f);
                MenuGui.Fill(pill, MenuGui.Hex(0xF3C53A), 6f);
                MenuGui.Text(pill, title, 20, MenuGui.Ink, anchor: TextAnchor.MiddleCenter);
            }

            float left = DayEventManager.AlarmLeft;
            if (left > 0f)
            {
                float size = 1f + 0.06f * Mathf.Sin(Time.unscaledTime * 16f);
                Rect alarm = new Rect(MenuGui.Width * 0.5f - 330f * size, MenuGui.Height * 0.26f, 660f * size, 120f * size);
                MenuGui.Fill(alarm, Color.HSVToRGB(Mathf.Repeat(Time.unscaledTime * 0.5f, 1f), 0.75f, 0.85f), 14f);
                MenuGui.Text(alarm, $"DANCE! {Mathf.CeilToInt(left)}   (hold T)", 64, Color.white, MenuGui.Face.Display, TextAnchor.MiddleCenter);
            }
        }

        private static void DrawCard(string title, string line, float age)
        {
            float pop = Mathf.SmoothStep(0f, 1f, Mathf.Min(age / 0.35f, (CardSeconds - age) / 0.35f));
            const float w = 980f;
            const float h = 232f;
            Rect card = new Rect((MenuGui.Width - w) * 0.5f, Mathf.Lerp(-h - 20f, MenuGui.Height * 0.20f, pop), w, h);
            MenuGui.Fill(new Rect(card.x + 8f, card.y + 10f, w, h), new Color(0f, 0f, 0f, 0.45f), 12f);
            MenuGui.Fill(card, MenuGui.Hex(0xF3C53A), 12f);
            MenuGui.Fill(new Rect(card.x + 8f, card.y + 8f, w - 16f, h - 16f), MenuGui.Paper, 8f);
            MenuGui.Text(new Rect(card.x, card.y + 16f, w, 36f), "TODAY IN THE OFFICE", 24, MenuGui.Wine, anchor: TextAnchor.MiddleCenter);
            MenuGui.Text(new Rect(card.x, card.y + 52f, w, 104f), title, 88, MenuGui.Ink, MenuGui.Face.Display, TextAnchor.MiddleCenter);
            MenuGui.Text(new Rect(card.x + 30f, card.y + 160f, w - 60f, 44f), line, 25, MenuGui.Ink, anchor: TextAnchor.MiddleCenter);
        }
    }
}
