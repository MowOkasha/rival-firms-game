using System.Collections.Generic;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Draws the end-of-day slide deck. JK Morgan's looks like a 1995 presentation somebody's nephew made, Coldman
    /// Snacks' like a start-up pitch. Only draws: everything it shows comes from <see cref="MeetingManager"/>.
    /// </summary>
    public static class MeetingSlides
    {
        private static readonly string[] Openers =
        {
            "Please hold your applause until the layoffs",
            "Attendance is mandatory. Enthusiasm is monitored.",
            "This meeting could have been an email. The email was hacked.",
            "Synergy: we still don't know what it means"
        };

        private static readonly string[] Wins =
        {
            "The line went up. We are geniuses.",
            "Great work. Nobody ask how.",
            "Yachts for everyone! (Yachts not included)"
        };

        private static readonly string[] Losses =
        {
            "We prefer the term \"reverse profit\"",
            "Technically, the money is still somewhere",
            "The coffee budget has been cancelled"
        };

        private static readonly Color Ink = Rgb(0x1B1D22);
        private static readonly Color White = Rgb(0xFFFFFF);
        private static readonly Color Yellow = Rgb(0xFFE14A);
        private static readonly Color Good = Rgb(0x2FA95A);
        private static readonly Color Bad = Rgb(0xD23A3A);
        private static readonly Color Lime = Rgb(0xB7D433);

        private static readonly Dictionary<(Font, int, TextAnchor, bool), GUIStyle> Styles = new Dictionary<(Font, int, TextAnchor, bool), GUIStyle>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Styles.Clear();
        }

        private static Color Rgb(int rgb, float alpha = 1f)
        {
            return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, alpha);
        }

        public static void Draw(Rect r, FirmId firm)
        {
            MeetingManager meeting = MeetingManager.Instance;
            MeetingSlide slide = meeting != null ? meeting.SlideOf(firm) : MeetingSlide.None;
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            bool ours = local != null && local.firmId == firm && meeting != null && meeting.HasLocalReport && meeting.LocalReport.firm == firm;
            bool jk = firm != FirmId.FirmB;
            float t = meeting != null ? meeting.SecondsIntoSlide(firm) : 0f;

            Background(r, jk, slide);
            if (slide == MeetingSlide.None)
            {
                Idle(r, firm, jk);
                return;
            }

            if (!ours)
            {
                Heading(r, jk, "NOTHING TO SEE HERE", 1f);
                Text(new Rect(r.x, r.y + 300f, r.width, 120f), $"This meeting is for {FirmNames.Get(firm)} staff.\nPlease return to your own failing company.", 34, jk ? White : Ink, TextAnchor.UpperCenter);
                return;
            }

            MeetingReport report = meeting.LocalReport;
            if (meeting.LocalPhotoUp)
            {
                Photo(r, meeting, jk);
                return;
            }

            switch (slide)
            {
                case MeetingSlide.Title:
                    Title(r, report, jk, t);
                    break;
                case MeetingSlide.Money:
                    Money(r, report, jk, t);
                    break;
                case MeetingSlide.Trades:
                    Trades(r, report, jk, t);
                    break;
                case MeetingSlide.Star:
                    Star(r, report, jk, t);
                    break;
                case MeetingSlide.Fails:
                    Fails(r, report, jk, t);
                    break;
                case MeetingSlide.MoleVote:
                    Vote(r, report, meeting, jk, mole: true);
                    break;
                case MeetingSlide.Vote:
                    Vote(r, report, meeting, jk, mole: false);
                    break;
                case MeetingSlide.Result:
                    Result(r, report, meeting, jk, t);
                    break;
            }

            Footer(r, report, jk, slide);
        }

        // ------------------------------------------------------------------
        // Slides
        // ------------------------------------------------------------------

        private static void Title(Rect r, MeetingReport report, bool jk, float t)
        {
            float drop = Bounce(t / 0.7f);
            string firm = FirmNames.GetUpper(report.firm);
            Rect name = new Rect(r.x, r.y + 130f - (1f - drop) * 320f, r.width, 150f);
            if (jk)
            {
                WordArt(name, firm, 150);
            }
            else
            {
                Text(name, firm, 142, Ink, TextAnchor.MiddleCenter, UiTheme.DisplayFont);
                Fill(new Rect(r.center.x - 250f * drop, name.yMax + 2f, 500f * drop, 10f), Lime);
            }

            Color ink = jk ? White : Ink;
            Text(new Rect(r.x, r.y + 312f, r.width, 60f), "DAILY SYNERGY MEETING", 50, ink, TextAnchor.MiddleCenter, UiTheme.DisplayFont);
            Text(new Rect(r.x, r.y + 382f, r.width, 60f), $"Day {report.day} of {report.totalDays}", 44, jk ? Yellow : Ink, TextAnchor.MiddleCenter);
            if (t > 1.2f)
            {
                Text(new Rect(r.x, r.y + 474f, r.width, 50f), Pick(Openers, report.day + (int)report.firm), 28, new Color(ink.r, ink.g, ink.b, 0.85f), TextAnchor.MiddleCenter);
            }

            if (jk)
            {
                Starburst(new Vector2(r.x + 160f, r.y + 540f), 74f, t * 40f, Rgb(0xFF5A3C));
                Text(new Rect(r.x + 60f, r.y + 500f, 200f, 80f), "WOW!", 44, White, TextAnchor.MiddleCenter, UiTheme.DisplayFont);
            }
        }

        private static void Money(Rect r, MeetingReport report, bool jk, float t)
        {
            float change = report.endWorth - report.startWorth;
            bool won = change >= 0f;
            Heading(r, jk, won ? "WE MADE MONEY" : "WE LOST MONEY", t);
            float count = Mathf.Clamp01((t - 0.4f) / 1.3f);
            Text(new Rect(r.x + 60f, r.y + 160f, 640f, 150f), $"{(won ? "+" : "-")}${Mathf.Abs(change) * count:N0}", 124, won ? (jk ? Rgb(0x7CFF9B) : Good) : (jk ? Rgb(0xFF8A7A) : Bad), TextAnchor.MiddleLeft, UiTheme.DisplayFont);
            Color ink = jk ? White : Ink;
            Text(new Rect(r.x + 64f, r.y + 318f, 620f, 50f), $"Company value: ${report.endWorth:N0}", 30, ink);
            string them = FirmNames.Get(report.firm == FirmId.FirmA ? FirmId.FirmB : FirmId.FirmA);
            Text(new Rect(r.x + 64f, r.y + 362f, 620f, 50f), $"{them}: no idea. Send a spy or hack them.", 30, ink);
            if (t > 2f)
            {
                Text(new Rect(r.x + 64f, r.y + 456f, 640f, 90f), Pick(won ? Wins : Losses, report.day), 30, jk ? Yellow : Rgb(0x6B6E75), wrap: true);
            }

            // Two bars: this morning and tonight.
            Rect chart = new Rect(r.xMax - 500f, r.y + 160f, 420f, 380f);
            Fill(chart, jk ? Rgb(0x0B1B52, 0.75f) : Rgb(0xEDEFF2));
            float top = Mathf.Max(1f, Mathf.Max(report.startWorth, report.endWorth)) * 1.12f;
            float floor = Mathf.Min(report.startWorth, report.endWorth) * 0.72f;
            float Height(float worth) => Mathf.Clamp01((worth - floor) / Mathf.Max(1f, top - floor)) * (chart.height - 70f);
            float before = Height(report.startWorth) * EaseOut(t / 0.6f);
            float after = Height(report.endWorth) * EaseOut((t - 0.6f) / 0.8f);
            float ground = chart.yMax - 50f;
            Bar(new Rect(chart.x + 60f, ground - before, 120f, before), jk ? Rgb(0x8FA6E8) : Rgb(0x9AA0AA), jk);
            Bar(new Rect(chart.x + 240f, ground - after, 120f, after), won ? Good : Bad, jk);
            Text(new Rect(chart.x + 40f, ground + 4f, 160f, 40f), "Morning", 24, ink, TextAnchor.UpperCenter);
            Text(new Rect(chart.x + 220f, ground + 4f, 160f, 40f), "Tonight", 24, ink, TextAnchor.UpperCenter);
        }

        private static void Trades(Rect r, MeetingReport report, bool jk, float t)
        {
            Heading(r, jk, "TRADES OF THE DAY", t);
            Card(
                new Rect(r.x + 60f, r.y + 160f, 550f, 380f), jk, Good, "BIG BRAIN", t - 0.3f,
                report.bestGain > 0.5f ? report.bestTrader : "Nobody",
                report.bestGain > 0.5f ? $"+${report.bestGain:N0}" : "$0",
                report.bestGain > 0.5f ? $"on {report.bestTicker}. Promote or investigate." : "Not one good trade. Impressive.");
            Card(
                new Rect(r.xMax - 610f, r.y + 160f, 550f, 380f), jk, Bad, "NO BRAIN", t - 1.1f,
                report.worstLoss > 0.5f ? report.worstTrader : "Nobody",
                report.worstLoss > 0.5f ? $"-${report.worstLoss:N0}" : "$0",
                report.worstLoss > 0.5f ? $"on {report.worstTicker}. We're not angry, just poor." : "No losses. Did anyone work today?");
        }

        private static void Star(Rect r, MeetingReport report, bool jk, float t)
        {
            Heading(r, jk, "EMPLOYEE OF THE DAY", t);
            Rect frame = new Rect(r.x + 120f, r.y + 156f, 390f, 390f);
            if (jk)
            {
                Starburst(frame.center, 290f, t * 22f, Rgb(0xFFC83A, 0.55f));
            }

            bool someone = !string.IsNullOrEmpty(report.starName);
            Fill(Grow(frame, 14f), jk ? Rgb(0xC9A24A) : Ink);
            Fill(frame, Rgb(0xD9D4C6));
            if (someone)
            {
                Texture photo = PortraitBooth.PhotoOf(report.starName, report.firm, report.starRole);
                if (photo != null)
                {
                    GUI.DrawTexture(frame, photo, ScaleMode.StretchToFill, false);
                }
            }
            else
            {
                Text(frame, "?", 260, Rgb(0xA9A493), TextAnchor.MiddleCenter, UiTheme.DisplayFont);
            }

            Color ink = jk ? White : Ink;
            float x = r.x + 590f;
            Text(new Rect(x, r.y + 190f, 640f, 110f), someone ? report.starName : "NOBODY", 92, jk ? Yellow : Ink, TextAnchor.MiddleLeft, UiTheme.DisplayFont);
            Text(new Rect(x, r.y + 306f, 600f, 50f), someone ? $"${report.starVolume:N0} in reported trades" : "Nobody traded. Nobody wins.", 32, ink);
            Text(new Rect(x, r.y + 352f, 600f, 50f), someone ? $"Bonus: ${MarketManager.EmployeeOfTheDayBonus:N0} and this photo" : "The frame stays empty as a warning.", 32, ink);
            if (someone && t > 1.6f)
            {
                Text(new Rect(x, r.y + 440f, 600f, 90f), "\"Reported\" is doing a lot of work in that sentence.", 27, new Color(ink.r, ink.g, ink.b, 0.75f), wrap: true);
            }
        }

        private static void Fails(Rect r, MeetingReport report, bool jk, float t)
        {
            Heading(r, jk, "THINGS WE FAILED TO STOP", t);
            Color ink = jk ? White : Ink;
            int count = report.fails != null ? report.fails.Length : 0;
            if (count == 0)
            {
                Text(new Rect(r.x + 60f, r.y + 230f, r.width - 120f, 90f), "Nothing went wrong today.", 60, ink, TextAnchor.MiddleCenter, UiTheme.DisplayFont);
                Text(new Rect(r.x + 60f, r.y + 326f, r.width - 120f, 60f), "Which is exactly what a mole would want us to think.", 31, jk ? Yellow : Bad, TextAnchor.MiddleCenter);
                return;
            }

            for (int i = 0; i < count; i++)
            {
                float show = EaseOut((t - 0.4f - i * 0.75f) / 0.35f);
                if (show <= 0f)
                {
                    break;
                }

                float y = r.y + 158f + i * 82f;
                float x = r.x + 70f - (1f - show) * 260f;
                Fill(new Rect(x, y + 6f, 50f, 50f), Bad);
                Text(new Rect(x, y + 2f, 50f, 54f), "X", 44, White, TextAnchor.MiddleCenter, UiTheme.DisplayFont);
                Text(new Rect(x + 74f, y, r.width - 220f, 64f), report.fails[i], 32, new Color(ink.r, ink.g, ink.b, show), TextAnchor.MiddleLeft, wrap: true);
            }
        }

        private static void Vote(Rect r, MeetingReport report, MeetingManager meeting, bool jk, bool mole)
        {
            Heading(r, jk, mole ? "WHO IS THE DOUBLE AGENT?" : "WHO DO WE SEND ACROSS THE HALL?", 1f);
            Color ink = jk ? White : Ink;
            string rule = mole ? "No evidence, no firing. Firing an honest person costs $3,000. The Boss counts twice." : "Vote for tomorrow's Saboteur. The Boss buys their tools. The Boss counts twice.";
            Text(new Rect(r.x + 64f, r.y + 134f, r.width - 330f, 40f), rule, 25, ink);
            for (int i = 0; i <= report.candidateIds.Length; i++)
            {
                bool nobody = i == report.candidateIds.Length;
                Rect row = new Rect(r.x + 64f, r.y + 186f + i * 58f, 760f, 50f);
                Fill(row, jk ? Rgb(0x0B1B52, 0.7f) : Rgb(0xEDEFF2));
                Fill(new Rect(row.x, row.y, 50f, 50f), nobody ? Rgb(0x7A7F88) : jk ? Rgb(0xFF5A3C) : Ink);
                Text(new Rect(row.x, row.y - 1f, 50f, 50f), nobody ? "0" : (i + 1).ToString(), 36, White, TextAnchor.MiddleCenter, UiTheme.DisplayFont);
                string clue = mole && !nobody ? report.candidateClues[i] : string.Empty;
                Text(new Rect(row.x + 70f, row.y, 660f, mole && !nobody ? 30f : 50f), nobody ? (mole ? "Nobody. We trust each other. Ha." : "Nobody. Crime is wrong.") : report.candidateNames[i], 28, ink, TextAnchor.MiddleLeft);
                if (mole && !nobody)
                {
                    Text(new Rect(row.x + 70f, row.y + 27f, 680f, 24f), clue.Length == 0 ? "No evidence. Can't be fired today." : clue, 16, clue.Length == 0 ? new Color(ink.r, ink.g, ink.b, 0.6f) : jk ? Yellow : Bad, TextAnchor.MiddleLeft);
                }
            }

            float left = meeting.SecondsLeftOnSlide(report.firm);
            Rect clock = new Rect(r.xMax - 330f, r.y + 210f, 250f, 250f);
            Starburst(clock.center, 140f, Time.time * 25f, left < 5f ? Bad : jk ? Rgb(0xFFC83A) : Lime);
            Text(clock, Mathf.CeilToInt(left).ToString(), 130, jk || left < 5f ? White : Ink, TextAnchor.MiddleCenter, UiTheme.DisplayFont);
            Text(new Rect(clock.x - 60f, clock.yMax + 26f, clock.width + 120f, 44f), $"{meeting.LocalVotesIn} of {meeting.LocalVoters} voted", 28, ink, TextAnchor.UpperCenter);
        }

        /// <summary>Somebody at the table held up a photo.</summary>
        private static void Photo(Rect r, MeetingManager meeting, bool jk)
        {
            EvidencePhoto photo = meeting.LocalPhoto;
            float t = meeting.LocalPhotoAge;
            Color ink = jk ? White : Ink;
            Heading(r, jk, $"{meeting.LocalShownBy} HAS A PHOTO", t);
            float pop = Bounce(t / 0.5f);
            Rect paper = new Rect(r.x + 64f, r.y + 146f + (1f - pop) * 500f, 704f, 490f);
            Fill(new Rect(paper.x + 10f, paper.y + 12f, paper.width, paper.height), Rgb(0x000000, 0.35f));
            Fill(paper, Rgb(0xF7F5EE));
            Rect picture = new Rect(paper.x + 16f, paper.y + 16f, paper.width - 32f, 420f);
            Fill(picture, Rgb(0x2A2B30));
            Texture shown = meeting.LocalPicture;
            if (shown == null)
            {
                // Bots don't have a real camera picture, so show who it is.
                shown = PortraitBooth.PhotoOf(photo.suspectName, photo.suspectActualFirm, FirmRole.Analyst);
            }

            if (shown != null)
            {
                GUI.DrawTexture(picture, shown, ScaleMode.ScaleToFit, false);
            }

            Text(new Rect(paper.x, paper.yMax - 52f, paper.width, 48f), $"Day {photo.dayTaken}", 30, Ink, TextAnchor.MiddleCenter);
            if (t < 0.9f)
            {
                return;
            }

            float x = paper.xMax + 50f;
            float w = r.xMax - x - 50f;
            bool rival = photo.suspectActualFirm != meeting.LocalReport.firm;
            Text(new Rect(x, r.y + 170f, w, 90f), photo.suspectName, 78, jk ? Yellow : Ink, TextAnchor.MiddleLeft, UiTheme.DisplayFont);
            Text(new Rect(x, r.y + 268f, w, 120f), photo.offenseSummary, 30, ink, wrap: true);
            if (t > 1.8f)
            {
                string verdict = !photo.isGuiltyEvidence ? "NO CRIME" : rival ? $"THEY PAY ${EvidencePhotoManager.EvidenceFineAmount:N0}" : "ONE OF US!";
                Text(new Rect(x, r.y + 400f, w, 90f), verdict, 64, !photo.isGuiltyEvidence ? ink : rival ? (jk ? Rgb(0x7CFF9B) : Good) : (jk ? Rgb(0xFF8A7A) : Bad), TextAnchor.MiddleLeft, UiTheme.DisplayFont);
                Text(new Rect(x, r.y + 492f, w, 90f), !photo.isGuiltyEvidence ? "Nice framing, though." : rival ? "From the Department of Gotcha." : "This counts as evidence in the vote.", 26, ink, wrap: true);
            }
        }

        private const float MoleResultSeconds = 6f;

        private static void Result(Rect r, MeetingReport report, MeetingManager meeting, bool jk, float t)
        {
            Color ink = jk ? White : Ink;
            bool mole = t < MoleResultSeconds;
            float shown = mole ? t : t - MoleResultSeconds;
            Heading(r, jk, mole ? "THE DOUBLE AGENT IS..." : "THE SABOTEUR IS...", shown);
            VoteOutcome outcome = mole ? meeting.LocalMoleOutcome : meeting.LocalOutcome;
            if (shown < 1.3f || outcome == VoteOutcome.Pending)
            {
                Text(new Rect(r.x, r.y + 280f, r.width, 120f), "Counting" + new string('.', 1 + (int)(t * 4f) % 3), 80, ink, TextAnchor.MiddleCenter, UiTheme.DisplayFont);
                return;
            }

            if (outcome == VoteOutcome.Nobody)
            {
                Text(new Rect(r.x, r.y + 220f, r.width, 120f), mole ? "NOBODY. APPARENTLY." : "WE CHOOSE HONESTY", 100, jk ? Yellow : Ink, TextAnchor.MiddleCenter, UiTheme.DisplayFont);
                Text(new Rect(r.x + 120f, r.y + 352f, r.width - 240f, 90f), mole ? "No evidence, or no clear winner. Everybody keeps their job. Including the mole." : "Nobody goes across the hall tomorrow. How boring.", 32, ink, TextAnchor.UpperCenter, wrap: true);
                return;
            }

            string who = mole ? meeting.LocalMoleName : meeting.LocalWinnerName;
            Rect frame = new Rect(r.x + 120f, r.y + 156f, 390f, 390f);
            Fill(Grow(frame, 12f), Bad);
            Fill(frame, Rgb(0x2A2B30));
            Texture photo = PortraitBooth.PhotoOf(who, report.firm, mole ? meeting.LocalMoleRole : meeting.LocalWinnerRole);
            if (photo != null)
            {
                GUI.DrawTexture(frame, photo, ScaleMode.StretchToFill, false);
            }

            float x = r.x + 590f;
            Text(new Rect(x, r.y + 180f, 640f, 110f), who, 92, jk ? Yellow : Ink, TextAnchor.MiddleLeft, UiTheme.DisplayFont);
            if (!mole)
            {
                Text(new Rect(x, r.y + 296f, 600f, 50f), "goes across the hall tomorrow.", 36, ink);
                Text(new Rect(x, r.y + 360f, 600f, 100f), "Meet the Boss at the tool closet. If you get caught, we've never met you.", 28, ink, wrap: true);
                return;
            }

            Text(new Rect(x, r.y + 296f, 600f, 50f), "is now an Intern.", 36, ink);
            if (shown > 2.8f)
            {
                Text(new Rect(x, r.y + 360f, 640f, 80f), meeting.LocalMoleWasLoyal ? "...AND WAS INNOCENT" : "...AND WAS THE MOLE!", 62, meeting.LocalMoleWasLoyal ? (jk ? Rgb(0xFF8A7A) : Bad) : (jk ? Rgb(0x7CFF9B) : Good), TextAnchor.MiddleLeft, UiTheme.DisplayFont);
                Text(new Rect(x, r.y + 446f, 600f, 80f), meeting.LocalMoleWasLoyal ? "Severance: $3,000. The real one is smiling at you right now." : "Great work. Hide the good stapler.", 28, ink, wrap: true);
            }
        }

        private static void Idle(Rect r, FirmId firm, bool jk)
        {
            string name = FirmNames.GetUpper(firm);
            if (jk)
            {
                WordArt(new Rect(r.x, r.y + 190f, r.width, 160f), name, 150);
            }
            else
            {
                Text(new Rect(r.x, r.y + 190f, r.width, 160f), name, 142, Ink, TextAnchor.MiddleCenter, UiTheme.DisplayFont);
                Fill(new Rect(r.center.x - 250f, r.y + 356f, 500f, 10f), Lime);
            }

            MatchLoopManager match = MatchLoopManager.Instance;
            MeetingState state = MeetingManager.Instance != null ? MeetingManager.Instance.StateOf(firm) : MeetingState.None;
            string next = state == MeetingState.Gathering ? "Pick a chair. The Boss starts the meeting."
                : state == MeetingState.Missed ? "MEETING CANCELLED. The Boss got lost."
                : match != null && match.currentPhase == MatchPhase.Workday ? "Next meeting: closing time. Bring excuses." : "Welcome to the meeting room";
            Text(new Rect(r.x, r.y + 400f, r.width, 60f), next, 34, jk ? White : Ink, TextAnchor.MiddleCenter);
        }

        // ------------------------------------------------------------------
        // Pieces
        // ------------------------------------------------------------------

        private static void Background(Rect r, bool jk, MeetingSlide slide)
        {
            if (!jk)
            {
                Fill(r, Rgb(0xF7F8FA));
                Fill(new Rect(r.x, r.y, 22f, r.height), slide == MeetingSlide.Fails ? Bad : Lime);
                return;
            }

            // The classic blue fade.
            const int bands = 24;
            for (int i = 0; i < bands; i++)
            {
                Fill(new Rect(r.x, r.y + r.height * i / bands, r.width, r.height / bands + 1f), Color.Lerp(Rgb(0x0A1A55), Rgb(0x3F6AE0), i / (float)(bands - 1)));
            }
        }

        private static void Heading(Rect r, bool jk, string text, float t)
        {
            float slide = (1f - EaseOut(t / 0.45f)) * -900f;
            Rect line = new Rect(r.x + 60f + slide, r.y + 40f, r.width - 120f, 84f);
            if (jk)
            {
                Text(new Rect(line.x + 5f, line.y + 5f, line.width, line.height), text, 74, Rgb(0x000000, 0.55f), TextAnchor.MiddleLeft, UiTheme.DisplayFont);
                Text(line, text, 74, Yellow, TextAnchor.MiddleLeft, UiTheme.DisplayFont);
                Fill(new Rect(r.x + 60f, line.yMax + 2f, r.width - 120f, 4f), Rgb(0xFFFFFF, 0.55f));
            }
            else
            {
                Text(line, text, 74, Ink, TextAnchor.MiddleLeft, UiTheme.DisplayFont);
            }
        }

        private static void Footer(Rect r, MeetingReport report, bool jk, MeetingSlide slide)
        {
            Color ink = jk ? Rgb(0xFFFFFF, 0.75f) : Rgb(0x1B1D22, 0.55f);
            Text(new Rect(r.x + 60f, r.yMax - 62f, 700f, 40f), $"{FirmNames.Get(report.firm)} confidential. Do not show the people across the hall.", 21, ink);
            Text(new Rect(r.xMax - 260f, r.yMax - 62f, 200f, 40f), $"{(int)slide + 1} / 8", 21, ink, TextAnchor.UpperRight);
        }

        private static void Card(Rect r, bool jk, Color accent, string label, float t, string who, string amount, string note)
        {
            float show = EaseOut(t / 0.4f);
            if (show <= 0f)
            {
                return;
            }

            r.y += (1f - show) * 70f;
            Fill(new Rect(r.x + 8f, r.y + 10f, r.width, r.height), Rgb(0x000000, 0.25f));
            Fill(r, jk ? Rgb(0xF4EFDF) : Rgb(0xFFFFFF));
            Fill(new Rect(r.x, r.y, r.width, 70f), accent);
            Text(new Rect(r.x, r.y, r.width, 70f), label, 52, White, TextAnchor.MiddleCenter, UiTheme.DisplayFont);
            Text(new Rect(r.x + 20f, r.y + 92f, r.width - 40f, 70f), who, 54, Ink, TextAnchor.MiddleCenter, UiTheme.DisplayFont);
            Text(new Rect(r.x + 20f, r.y + 164f, r.width - 40f, 110f), amount, 96, accent, TextAnchor.MiddleCenter, UiTheme.DisplayFont);
            Text(new Rect(r.x + 30f, r.y + 284f, r.width - 60f, 80f), note, 26, Rgb(0x4B4D54), TextAnchor.UpperCenter, wrap: true);
        }

        private static void Bar(Rect r, Color color, bool shiny)
        {
            Fill(r, color);
            if (shiny)
            {
                // Pretend 3D, as was the fashion.
                Fill(new Rect(r.x, r.y, 14f, r.height), new Color(1f, 1f, 1f, 0.35f));
                Fill(new Rect(r.xMax - 14f, r.y, 14f, r.height), new Color(0f, 0f, 0f, 0.30f));
            }
        }

        private static void WordArt(Rect r, string text, int size)
        {
            for (int i = 7; i > 0; i--)
            {
                Text(new Rect(r.x + i, r.y + i, r.width, r.height), text, size, Rgb(0x7A1C10), TextAnchor.MiddleCenter, UiTheme.DisplayFont);
            }

            Text(r, text, size, Yellow, TextAnchor.MiddleCenter, UiTheme.DisplayFont);
        }

        private static void Starburst(Vector2 centre, float radius, float angle, Color color)
        {
            Matrix4x4 before = GUI.matrix;
            for (int i = 0; i < 6; i++)
            {
                GUI.matrix = before * Matrix4x4.TRS(centre, Quaternion.Euler(0f, 0f, angle + i * 15f), Vector3.one);
                Fill(new Rect(-radius * 0.71f, -radius * 0.71f, radius * 1.42f, radius * 1.42f), color);
            }

            GUI.matrix = before;
        }

        private static void Fill(Rect r, Color color)
        {
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, 0f, 0f);
        }

        private static void Text(Rect r, string text, int size, Color color, TextAnchor anchor = TextAnchor.UpperLeft, Font font = null, bool wrap = false)
        {
            font = font != null ? font : UiTheme.BodyFont;
            (Font, int, TextAnchor, bool) key = (font, size, anchor, wrap);
            if (!Styles.TryGetValue(key, out GUIStyle style))
            {
                style = new GUIStyle { font = font, fontSize = size, alignment = anchor, wordWrap = wrap, clipping = TextClipping.Overflow };
                Styles[key] = style;
            }

            style.normal.textColor = color;
            GUI.Label(r, text, style);
        }

        private static Rect Grow(Rect r, float by) => new Rect(r.x - by, r.y - by, r.width + by * 2f, r.height + by * 2f);

        private static string Pick(string[] lines, int seed) => lines[Mathf.Abs(seed) % lines.Length];

        private static float EaseOut(float t)
        {
            t = Mathf.Clamp01(t);
            return 1f - (1f - t) * (1f - t) * (1f - t);
        }

        private static float Bounce(float t)
        {
            t = Mathf.Clamp01(t);
            return t < 0.6f ? t * t / 0.36f : 1f - Mathf.Sin((t - 0.6f) / 0.4f * Mathf.PI) * 0.12f * (1f - t) / 0.4f;
        }
    }
}
