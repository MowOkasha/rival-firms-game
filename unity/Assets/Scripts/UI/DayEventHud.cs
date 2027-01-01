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
            if (local == null || match == null || match.currentPhase != MatchPhase.Workday || today == DayEvent.None || RoleIntro.IsShowing || (MatchHud.Instance != null && MatchHud.Instance.IsBoardroomPanelOpen)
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
            if (DayEventManager.InBattle && (age > 3.5f || !DayEventManager.FeetAreFrozen))
            {
                DrawBattle(local);
                return;
            }

            if (age < CardSeconds)
            {
                DrawCard(title, line, age);
            }
            else if (!local.IsSeatedLocally)
            {
                float w = MenuGui.TextWidth(title, 20) + 30f;
                Rect pill = new Rect((MenuGui.Width - w) * 0.5f, 112f, w, 34f);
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

        private static void DrawBattle(NetworkedPlayerController local)
        {
            float mid = MenuGui.Width * 0.5f;
            int a = DayEventManager.StandingIn(FirmId.FirmA);
            int b = DayEventManager.StandingIn(FirmId.FirmB);
            Team(new Rect(mid - 420f, 216f, 330f, 92f), FirmId.FirmA, a, local.firmId == FirmId.FirmA);
            Team(new Rect(mid + 90f, 216f, 330f, 92f), FirmId.FirmB, b, local.firmId == FirmId.FirmB);
            MenuGui.Fill(new Rect(mid - 78f, 216f, 156f, 92f), MenuGui.Hex(0x101216, 0.9f), 10f);
            float left = DayEventManager.BattleStepLeft;
            string clock = $"ROUND {DayEventManager.BattleRound}";
            MenuGui.Text(new Rect(mid - 78f, 222f, 156f, 26f), clock, 22, MenuGui.Cream, MenuGui.Face.Display, TextAnchor.MiddleCenter);
            clock = DayEventManager.BattleIsOn ? $"{Mathf.FloorToInt(left / 60f)}:{Mathf.FloorToInt(left % 60f):00}" : "VS";
            MenuGui.Text(new Rect(mid - 78f, 234f, 156f, 78f), clock, 54, MenuGui.Gold, MenuGui.Face.Display, TextAnchor.MiddleCenter);

            if (DayEventManager.FeetAreFrozen)
            {
                int count = Mathf.CeilToInt(left);
                string big = count > 3 ? "GET READY" : count.ToString();
                float punch = 1f + 0.25f * Mathf.Repeat(left, 1f);
                Shout(big, Mathf.RoundToInt((count > 3 ? 130f : 220f) * punch), MenuGui.Cream);
            }
            else if (DayEventManager.BattleIsOn && left > 58.6f)
            {
                Shout("BONK!", 260, MenuGui.Gold);
            }
            else if (DayEventManager.RoundIsOver)
            {
                FirmId won = DayEventManager.BattleWinner;
                Shout(won == FirmId.None ? "NOBODY WINS" : won == local.firmId ? "ROUND WON!" : "ROUND LOST", 180, won == local.firmId ? MenuGui.Gold : MenuGui.Cream);
            }
            else if (DayEventManager.BattleIsOver)
            {
                FirmId winner = DayEventManager.BattleWinner;
                Shout(winner == FirmId.None ? "A DRAW" : winner == local.firmId ? "YOUR FIRM WINS!" : "YOU LOST", 190, winner == local.firmId ? MenuGui.Gold : MenuGui.Cream);
                string line = winner == FirmId.None ? "Nobody gets the money." : $"{FirmNames.Get(winner)} gets ${DayEventManager.BattlePrize:N0}. To the meeting!";
                MenuGui.Text(new Rect(3f, MenuGui.Height * 0.56f + 3f, MenuGui.Width, 50f), line, 34, Color.black, anchor: TextAnchor.MiddleCenter);
                MenuGui.Text(new Rect(0f, MenuGui.Height * 0.56f, MenuGui.Width, 50f), line, 34, Color.white, anchor: TextAnchor.MiddleCenter);
            }
        }

        private static void Shout(string text, int size, Color color)
        {
            Rect r = new Rect(0f, MenuGui.Height * 0.33f, MenuGui.Width, 240f);
            MenuGui.Text(new Rect(r.x + 7f, r.y + 7f, r.width, r.height), text, size, new Color(0f, 0f, 0f, 0.75f), MenuGui.Face.Display, TextAnchor.MiddleCenter);
            MenuGui.Text(r, text, size, color, MenuGui.Face.Display, TextAnchor.MiddleCenter);
        }

        private static void Team(Rect r, FirmId firm, int standing, bool mine)
        {
            MenuGui.Fill(r, firm == FirmId.FirmA ? MenuGui.Hex(0x1E4AA0, 0.95f) : MenuGui.Hex(0xA02326, 0.95f), 10f);
            if (mine)
            {
                MenuGui.Outline(r, MenuGui.Gold, 4f, 10f);
            }

            bool left = firm == FirmId.FirmA;
            for (int i = 0; i < DayEventManager.RoundsToWin; i++)
            {
                // One light per round won.
                Rect dot = new Rect(left ? r.x + 18f + i * 30f : r.xMax - 40f - i * 30f, r.yMax + 8f, 22f, 22f);
                MenuGui.Fill(dot, i < DayEventManager.WinsOf(firm) ? MenuGui.Gold : MenuGui.Hex(0x101216, 0.75f), 11f);
            }

            MenuGui.Text(new Rect(r.x + 18f, r.y, r.width - 36f, r.height), FirmNames.GetUpper(firm), 32, Color.white, MenuGui.Face.Display, left ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight);
            MenuGui.Text(new Rect(r.x + 18f, r.y, r.width - 36f, r.height), standing.ToString(), 76, MenuGui.Cream, MenuGui.Face.Display, left ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft);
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
