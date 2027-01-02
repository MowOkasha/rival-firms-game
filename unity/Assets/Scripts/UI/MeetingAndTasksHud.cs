using UnityEngine;
using UnityEngine.InputSystem;

namespace RivalFirms
{
    /// <summary>
    /// The day's task list on the left during work, and the voting card and Boss's slide control during the meeting.
    /// </summary>
    public class MeetingAndTasksHud : MonoBehaviour
    {
        private float _tick;
        private int _lastDone;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            GameObject host = new GameObject("MeetingAndTasksHud");
            DontDestroyOnLoad(host);
            host.AddComponent<MeetingAndTasksHud>();
        }

        private static bool CanUseKeys(NetworkedPlayerController local) => local != null && local.IsCursorLocked && Keyboard.current != null && !TalkBox.IsTyping;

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
            if (keys.pKey.wasPressedThisFrame && !meeting.LocalPhotoUp && slide < MeetingSlide.Vote)
            {
                local.CmdPresentEvidencePhoto(0);
            }

            if (keys.oKey.wasPressedThisFrame && local.role != FirmRole.Boss)
            {
                meeting.CmdCallForNewBoss();
            }

            if (MeetingManager.CanStart(local))
            {
                if (keys.spaceKey.wasPressedThisFrame)
                {
                    meeting.CmdStartMeeting();
                }
            }
            else if (MeetingManager.IsVote(slide))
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
            else if (MeetingManager.IsAtPodium(local) && slide != MeetingSlide.None && slide < MeetingSlide.MoleVote)
            {
                // Not the arrow keys: those also walk.
                if (keys.spaceKey.wasPressedThisFrame)
                {
                    meeting.CmdTurnSlide(true);
                }
                else if (keys.xKey.wasPressedThisFrame)
                {
                    meeting.CmdTurnSlide(false);
                }
            }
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
            DrawHoldBar(local.HoldProgress);
            if (match.currentPhase == MatchPhase.Workday && !DayEventManager.InBattle)
            {
                DrawDragHint(local);
            }

            if (match.currentPhase == MatchPhase.Workday && local.TryGetComponent(out PlayerTasks tasks) && tasks.Count > 0)
            {
                DrawTasks(tasks);
            }
            else if (match.currentPhase == MatchPhase.Boardroom)
            {
                DrawMeeting(local);
            }
        }

        private static void DrawHoldBar(float progress)
        {
            if (progress <= 0f)
            {
                return;
            }

            Rect bar = new Rect(MenuGui.Width * 0.5f - 130f, MenuGui.Height * 0.5f + 96f, 260f, 16f);
            MenuGui.Fill(new Rect(bar.x - 4f, bar.y - 4f, bar.width + 8f, bar.height + 8f), MenuGui.Hex(0x101216, 0.85f), 6f);
            MenuGui.Fill(new Rect(bar.x, bar.y, bar.width * progress, bar.height), MenuGui.Hex(0xF3D37A), 4f);
        }

        // ------------------------------------------------------------------
        // Tasks
        // ------------------------------------------------------------------

        private void DrawTasks(PlayerTasks tasks)
        {
            const float width = 348f;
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
                bool secret = PlayerTasks.IsMission(task);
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
            DrawCoup(meeting, local);
            DrawPhotoHint(meeting, local, slide);
            MeetingState state = meeting.StateOf(local.firmId);
            bool boss = local.role == FirmRole.Boss;
            bool sitting = MeetingSeat.Of(local) != null;
            if (state == MeetingState.Gathering)
            {
                DrawGathering(meeting, local, boss, sitting);
            }
            else if (meeting.IsFinished(local.firmId))
            {
                Hint(state == MeetingState.Missed ? "The Boss never started the meeting. No votes today." : "Waiting for the other firm's meeting to end");
            }
            else if (MeetingManager.IsVote(slide))
            {
                DrawVoteCard(meeting, slide == MeetingSlide.MoleVote);
            }
            else if (MeetingManager.IsAtPodium(local) && slide != MeetingSlide.None && slide < MeetingSlide.MoleVote)
            {
                Hint(slide == MeetingSlide.Title ? "Space: next slide" : slide == MeetingSlide.Fails ? "Space: start the votes     X: go back" : "Space: next slide     X: go back", high: true);
            }
            else if (boss && slide != MeetingSlide.None && slide < MeetingSlide.MoleVote)
            {
                Hint("Stand at the podium to run the meeting");
            }
            else if (!boss && !sitting)
            {
                Hint("The meeting has started. Pick a chair and press E.");
            }
        }

        private static void DrawGathering(MeetingManager meeting, NetworkedPlayerController local, bool boss, bool sitting)
        {
            int left = Mathf.CeilToInt(meeting.SecondsLeftToGather(local.firmId));
            string clock = $"     {left / 60}:{left % 60:00}";
            if (MeetingManager.CanStart(local))
            {
                MeetingManager.CountSeated(local.firmId, out int seated, out int staff);
                Hint($"Space: start the meeting  ({seated} of {staff} sitting){clock}", high: true);
            }
            else if (boss)
            {
                Hint("Meeting time! Go to the podium in your meeting room." + clock);
            }
            else if (sitting)
            {
                Hint("Waiting for the Boss to start.     T: hand signs     Walk: stand up" + clock);
            }
            else
            {
                Hint("Meeting time! Go to your meeting room, pick a chair and press E." + clock);
            }
        }

        private static void DrawPhotoHint(MeetingManager meeting, NetworkedPlayerController local, MeetingSlide slide)
        {
            int photos = EvidencePhotoManager.Instance != null ? EvidencePhotoManager.Instance.CountShowable(local) : 0;
            if (photos == 0 || slide >= MeetingSlide.Vote || slide == MeetingSlide.None || meeting.LocalPhotoUp)
            {
                return;
            }

            string text = photos == 1 ? "P: show your photo on the TV" : $"P: show a photo on the TV ({photos})";
            float w = MenuGui.TextWidth(text, 19) + 30f;
            Rect r = new Rect(MenuGui.Width - w - 24f, MenuGui.Height * 0.5f - 46f, w, 36f);
            MenuGui.Fill(r, MenuGui.Hex(0xF3C53A), 6f);
            MenuGui.Text(r, text, 19, MenuGui.Ink, anchor: TextAnchor.MiddleCenter);
        }

        private static string _dragHint = string.Empty;
        private static float _nextDragLook;

        /// <summary>What you can do with somebody on the floor.</summary>
        private static void DrawDragHint(NetworkedPlayerController local)
        {
            if (Time.time >= _nextDragLook)
            {
                _nextDragLook = Time.time + 0.2f;
                BonkIdentityController hands = local.GetComponent<BonkIdentityController>();
                NetworkedPlayerController body = hands.DraggingNetId == 0u ? hands.BodyInReach() : null;
                _dragHint = hands.DraggingNetId != 0u ? "V: let go     E on a supply cupboard: hide them" : body != null ? $"V: drag {body.EffectiveDisplayName}" : string.Empty;
            }

            if (_dragHint.Length > 0)
            {
                Hint(_dragHint);
            }
        }

        private static void DrawCoup(MeetingManager meeting, NetworkedPlayerController local)
        {
            int votes = meeting.CoupVotes(local.firmId);
            int needed = meeting.CoupNeeded(local.firmId);
            if (needed <= 0 || (local.role == FirmRole.Boss && votes == 0))
            {
                return;
            }

            string text = local.role == FirmRole.Boss ? $"Staff want a new Boss: {votes} of {needed}" : $"O: call for a new Boss ({votes} of {needed})";
            float w = MenuGui.TextWidth(text, 19) + 30f;
            Rect r = new Rect(MenuGui.Width - w - 24f, MenuGui.Height * 0.5f, w, 36f);
            MenuGui.Fill(r, votes > 0 ? MenuGui.Wine : MenuGui.Hex(0x101216, 0.75f), 6f);
            MenuGui.Text(r, text, 19, Color.white, anchor: TextAnchor.MiddleCenter);
        }

        private static void Hint(string text, bool high = false)
        {
            float w = MenuGui.TextWidth(text, 22) + 44f;
            Rect r = new Rect((MenuGui.Width - w) * 0.5f, high ? MenuGui.Height * 0.22f : MenuGui.Height - 250f, w, 44f);
            MenuGui.Fill(r, MenuGui.Hex(0x101216, 0.82f), 6f);
            MenuGui.Text(r, text, 22, Color.white, anchor: TextAnchor.MiddleCenter);
        }

        private static void DrawVoteCard(MeetingManager meeting, bool mole)
        {
            MeetingReport report = meeting.LocalReport;
            float width = mole ? 640f : 430f;
            float row = mole ? 66f : 46f;
            float height = 74f + (report.candidateIds.Length + 1) * (row + 4f) + 12f;
            float x = 26f;
            float y = (MenuGui.Height - height) * 0.5f;
            MenuGui.Fill(new Rect(x + 5f, y + 7f, width, height), new Color(0f, 0f, 0f, 0.4f), 6f);
            MenuGui.Fill(new Rect(x, y, width, height), MenuGui.Paper, 6f);
            MenuGui.Fill(new Rect(x, y, width, 56f), report.firm == FirmId.FirmB ? MenuGui.Wine : MenuGui.Navy, 6f);
            MenuGui.Text(new Rect(x + 18f, y, width, 56f), mole ? "WHO IS THE DOUBLE AGENT?" : "TOMORROW'S SABOTEUR?", 31, MenuGui.Cream, MenuGui.Face.Display, TextAnchor.MiddleLeft);
            y += 66f;
            for (int i = 0; i <= report.candidateIds.Length; i++)
            {
                bool nobody = i == report.candidateIds.Length;
                bool mine = meeting.LocalHasVoted && meeting.LocalVote == (nobody ? 0u : report.candidateIds[i]);
                Rect r = new Rect(x + 14f, y, width - 28f, row);
                MenuGui.Fill(r, mine ? MenuGui.Hex(0xF3D37A) : MenuGui.PaperShade, 4f);
                MenuGui.Fill(new Rect(r.x + 6f, r.y + 6f, 34f, 34f), MenuGui.Ink, 4f);
                MenuGui.Text(new Rect(r.x + 6f, r.y + 6f, 34f, 34f), nobody ? "0" : (i + 1).ToString(), 21, Color.white, anchor: TextAnchor.MiddleCenter);
                string clue = mole && !nobody ? report.candidateClues[i] : string.Empty;
                bool clean = mole && !nobody && clue.Length == 0;
                MenuGui.Text(new Rect(r.x + 54f, r.y, r.width - 120f, mole && !nobody ? 34f : row), nobody ? "Nobody" : report.candidateNames[i], 22, clean ? MenuGui.InkSoft : MenuGui.Ink, anchor: TextAnchor.MiddleLeft);
                if (mole && !nobody)
                {
                    MenuGui.Text(new Rect(r.x + 54f, r.y + 30f, r.width - 64f, 34f), clean ? "No evidence. Can't be fired today." : clue, 16, clean ? MenuGui.InkSoft : MenuGui.Wine, anchor: TextAnchor.UpperLeft, wrap: true);
                }
                if (mine)
                {
                    MenuGui.Text(new Rect(r.x, r.y, r.width - 12f, mole ? 34f : row), "Your vote", 16, MenuGui.InkSoft, anchor: TextAnchor.MiddleRight);
                }

                y += row + 4f;
            }
        }
    }
}
