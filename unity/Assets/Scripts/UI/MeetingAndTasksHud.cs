using UnityEngine;
using UnityEngine.InputSystem;

namespace RivalFirms
{
    /// <summary>
    /// The day's task list on the left during work, and the voting card and Boss's slide control during the meeting.
    /// </summary>
    public class MeetingAndTasksHud : MonoBehaviour
    {
        private const float PodiumReach = 1.9f;

        private float _tick;
        private int _lastDone;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            GameObject host = new GameObject("MeetingAndTasksHud");
            DontDestroyOnLoad(host);
            host.AddComponent<MeetingAndTasksHud>();
        }

        private static bool CanUseKeys(NetworkedPlayerController local) => local != null && local.IsCursorLocked && Keyboard.current != null;

        private void Update()
        {
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            MeetingManager meeting = MeetingManager.Instance;
            if (!CanUseKeys(local) || meeting == null || !meeting.HasLocalReport)
            {
                return;
            }

            MeetingSlide slide = meeting.SlideOf(local.firmId);
            Keyboard keys = Keyboard.current;
            if (slide == MeetingSlide.Vote)
            {
                if (keys.digit0Key.wasPressedThisFrame)
                {
                    meeting.CmdVote(0u);
                }

                uint[] candidates = meeting.LocalReport.candidateIds;
                for (int i = 0; i < candidates.Length && i < 6; i++)
                {
                    if (keys[Key.Digit1 + i].wasPressedThisFrame)
                    {
                        meeting.CmdVote(candidates[i]);
                    }
                }
            }
            else if (AtPodium(local) && slide != MeetingSlide.None && slide < MeetingSlide.Vote && keys.rightArrowKey.wasPressedThisFrame)
            {
                meeting.CmdNextSlide();
            }
        }

        private static bool AtPodium(NetworkedPlayerController local)
        {
            if (local.role != FirmRole.Boss || MatchLoopManager.Instance == null)
            {
                return false;
            }

            Transform podium = MatchLoopManager.Instance.PodiumSpotOf(local.firmId);
            return podium != null && (podium.position - local.transform.position).sqrMagnitude < PodiumReach * PodiumReach;
        }

        private void OnGUI()
        {
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            MatchLoopManager match = MatchLoopManager.Instance;
            if (local == null || match == null || !local.IsCursorLocked || (Event.current.type != EventType.Repaint && Event.current.type != EventType.Layout))
            {
                return;
            }

            MenuGui.Begin();
            if (match.currentPhase == MatchPhase.Workday && local.TryGetComponent(out PlayerTasks tasks) && tasks.Count > 0)
            {
                DrawTasks(tasks);
            }
            else if (match.currentPhase == MatchPhase.Boardroom)
            {
                DrawMeeting(local);
            }
        }

        // ------------------------------------------------------------------
        // Tasks
        // ------------------------------------------------------------------

        private void DrawTasks(PlayerTasks tasks)
        {
            const float width = 292f;
            const float row = 44f;
            float x = 26f;
            float y = MenuGui.Height * 0.30f;
            int done = 0;
            MenuGui.Fill(new Rect(x - 3f, y - 3f, width + 6f, 40f + tasks.Count * (row + 4f) + 9f), MenuGui.Hex(0x3A3C40, 0.85f));
            MenuGui.Fill(new Rect(x, y, width, 36f), MenuGui.Hex(0x0A128C));
            MenuGui.Text(new Rect(x + 12f, y, width, 36f), "Tasks", 23, Color.white, anchor: TextAnchor.MiddleLeft);
            y += 40f;
            bool hinted = false;
            for (int i = 0; i < tasks.Count; i++)
            {
                TaskId task = tasks.TaskAt(i);
                bool complete = tasks.IsDone(i);
                bool secret = task == TaskId.TextRivalBoss;
                done += complete ? 1 : 0;
                Rect r = new Rect(x, y, width, row);
                // Raised grey button look, like everything else on these computers.
                MenuGui.Fill(r, MenuGui.Hex(0xF4F2EA));
                MenuGui.Fill(new Rect(r.x + 3f, r.y + 3f, r.width - 3f, r.height - 3f), MenuGui.Hex(0x86847C));
                MenuGui.Fill(new Rect(r.x + 3f, r.y + 3f, r.width - 6f, r.height - 6f), secret ? MenuGui.Hex(0xE3B9B4) : MenuGui.Hex(0xCBC8BE));
                Color ink = complete ? MenuGui.Hex(0x5E5C54) : secret ? MenuGui.Hex(0x7A1C22) : MenuGui.Hex(0x1C1D20);
                MenuGui.Text(new Rect(r.x + 14f, r.y, r.width - 60f, r.height), PlayerTasks.TitleOf(task), 19, ink, anchor: TextAnchor.MiddleLeft);
                Rect box = new Rect(r.xMax - 40f, r.y + 8f, 28f, 28f);
                MenuGui.Fill(box, MenuGui.Hex(0x86847C));
                MenuGui.Fill(new Rect(box.x + 2f, box.y + 2f, box.width - 2f, box.height - 2f), Color.white);
                if (complete)
                {
                    float pop = i == _lastDone - 1 ? 1f + 0.5f * Mathf.Clamp01(1f - (Time.unscaledTime - _tick) * 3f) : 1f;
                    DrawTick(box, pop);
                }
                else if (!hinted)
                {
                    // Only the next one explains itself, so the list stays small.
                    hinted = true;
                    float w = MenuGui.TextWidth(PlayerTasks.HintFor(task), 17) + 26f;
                    MenuGui.Fill(new Rect(r.xMax + 8f, r.y + 7f, w, 30f), MenuGui.Hex(0x101216, 0.80f), 4f);
                    MenuGui.Text(new Rect(r.xMax + 21f, r.y + 7f, w, 30f), PlayerTasks.HintFor(task), 17, Color.white, anchor: TextAnchor.MiddleLeft);
                }

                y += row + 4f;
            }

            if (done != _lastDone && Event.current.type == EventType.Repaint)
            {
                if (done > _lastDone)
                {
                    MenuGui.Click();
                }

                _lastDone = done;
                _tick = Time.unscaledTime;
            }
        }

        private static void DrawTick(Rect box, float scale)
        {
            // Two chunky strokes made of small squares, for that old computer feel.
            Color green = MenuGui.Hex(0x1F9B3C);
            Vector2[] points = { new Vector2(0.12f, 0.50f), new Vector2(0.24f, 0.62f), new Vector2(0.36f, 0.74f), new Vector2(0.48f, 0.60f), new Vector2(0.60f, 0.46f), new Vector2(0.72f, 0.32f), new Vector2(0.84f, 0.18f) };
            foreach (Vector2 p in points)
            {
                float size = box.width * 0.24f * scale;
                MenuGui.Fill(new Rect(box.x + p.x * box.width - size * 0.3f, box.y + p.y * box.height - size * 0.4f, size, size * 1.25f), green);
            }
        }

        // ------------------------------------------------------------------
        // Meeting
        // ------------------------------------------------------------------

        private static void DrawMeeting(NetworkedPlayerController local)
        {
            MeetingManager meeting = MeetingManager.Instance;
            if (meeting == null || !meeting.HasLocalReport)
            {
                return;
            }

            MeetingSlide slide = meeting.SlideOf(local.firmId);
            if (slide == MeetingSlide.Vote)
            {
                DrawVoteCard(meeting);
            }
            else if (AtPodium(local) && slide != MeetingSlide.None && slide < MeetingSlide.Vote)
            {
                Hint("Right arrow: next slide");
            }
            else if (local.role == FirmRole.Boss && slide == MeetingSlide.Title)
            {
                Hint("Stand at the podium to run the meeting");
            }
        }

        private static void Hint(string text)
        {
            float w = MenuGui.TextWidth(text, 22) + 44f;
            Rect r = new Rect((MenuGui.Width - w) * 0.5f, MenuGui.Height - 250f, w, 44f);
            MenuGui.Fill(r, MenuGui.Hex(0x101216, 0.82f), 6f);
            MenuGui.Text(r, text, 22, Color.white, anchor: TextAnchor.MiddleCenter);
        }

        private static void DrawVoteCard(MeetingManager meeting)
        {
            MeetingReport report = meeting.LocalReport;
            const float width = 430f;
            const float row = 46f;
            float height = 74f + (report.candidateIds.Length + 1) * (row + 4f) + 12f;
            float x = 26f;
            float y = (MenuGui.Height - height) * 0.5f;
            MenuGui.Fill(new Rect(x + 5f, y + 7f, width, height), new Color(0f, 0f, 0f, 0.4f), 6f);
            MenuGui.Fill(new Rect(x, y, width, height), MenuGui.Paper, 6f);
            MenuGui.Fill(new Rect(x, y, width, 56f), report.firm == FirmId.FirmB ? MenuGui.Wine : MenuGui.Navy, 6f);
            MenuGui.Text(new Rect(x + 18f, y, width, 56f), "VOTE: WHO'S THE SABOTEUR?", 31, MenuGui.Cream, MenuGui.Face.Display, TextAnchor.MiddleLeft);
            y += 66f;
            for (int i = 0; i <= report.candidateIds.Length; i++)
            {
                bool nobody = i == report.candidateIds.Length;
                bool mine = meeting.LocalHasVoted && meeting.LocalVote == (nobody ? 0u : report.candidateIds[i]);
                Rect r = new Rect(x + 14f, y, width - 28f, row);
                MenuGui.Fill(r, mine ? MenuGui.Hex(0xF3D37A) : MenuGui.PaperShade, 4f);
                MenuGui.Fill(new Rect(r.x + 6f, r.y + 6f, 34f, 34f), MenuGui.Ink, 4f);
                MenuGui.Text(new Rect(r.x + 6f, r.y + 6f, 34f, 34f), nobody ? "0" : (i + 1).ToString(), 21, Color.white, anchor: TextAnchor.MiddleCenter);
                MenuGui.Text(new Rect(r.x + 54f, r.y, r.width - 120f, row), nobody ? "Nobody" : report.candidateNames[i], 22, MenuGui.Ink, anchor: TextAnchor.MiddleLeft);
                if (mine)
                {
                    MenuGui.Text(new Rect(r.x, r.y, r.width - 12f, row), "Your vote", 16, MenuGui.InkSoft, anchor: TextAnchor.MiddleRight);
                }

                y += row + 4f;
            }
        }
    }
}
