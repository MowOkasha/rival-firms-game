using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>Stage 3: noticing, accusing, lying, voting and office politics.</summary>
    public partial class BotBrain
    {
        private float _nextAccusation;
        private uint _scapegoat;
        private float _nextReflex;
        private float _nextHandSign;
        private bool _told;

        private void AddSocial()
        {
            Add("Warn people", ActionKind.Social,
                () => DuringWork && Now > _nextAccusation && !IsMole && Senses.TryGetPrimeSuspect(45f, out _, out _) && AnyoneToTell() ? 47f : 0f,
                WarnPeople, 42f);

            Add("Blame somebody", ActionKind.Social,
                () => DuringWork && IsMole && Now > _nextAccusation && AnyoneToTell() ? (Hot ? 65f : 38f) : 0f,
                WarnPeople, 55f);

            Add("Text the rival Boss", ActionKind.Social,
                () => DuringWork && IsMole && !Hot && !Senses.Visible.Any(s => s.Who.firmId == Mine && !s.Down) ? 60f : 0f,
                TextRivalBoss, 55f);

            Add("Text the mole", ActionKind.Social,
                () => DuringWork && Job == FirmRole.Boss && !Senses.Visible.Any(s => s.Who.firmId == Mine && !s.Down) ? 34f : 0f,
                TextTheMole, 80f);

            Add("Act normal", ActionKind.Flee,
                () => DuringWork && IsMole && Hot && MyDesk() != null && !Body.IsSitting ? 90f : 0f,
                ActNormal, 12f, () => MyDesk()?.transform.position);
        }

        private void ResetSocial()
        {
            _scapegoat = 0u;
            _nextAccusation = Now + Random.Range(15f, 35f);
        }

        // ------------------------------------------------------------------
        // Things it does without thinking
        // ------------------------------------------------------------------

        private void React()
        {
            if (Now < _nextReflex)
            {
                return;
            }

            _nextReflex = Now + 0.3f;
            if (_phase != MatchPhase.Workday && _phase != MatchPhase.Boardroom)
            {
                return;
            }

            if (Job == FirmRole.Intern && DemotionPoachingManager.Instance != null && DemotionPoachingManager.Instance.ServerPendingOfferFor(Me) != FirmId.None)
            {
                AnswerOffer();
            }

            if (Job == FirmRole.Boss && Market != null && Market.ServerFirmSeesRival(Mine) && Market.CanAttemptHostileTakeover(Mine))
            {
                Say("I'm buying your whole company!");
                Match.ServerTryHostileTakeover(Mine, out _);
                return;
            }

            if (_phase != MatchPhase.Workday)
            {
                return;
            }

            if (_enteredAt < 0f && InRivalOffice)
            {
                _enteredAt = Now;
            }
            else if (!InRivalOffice)
            {
                _enteredAt = -1f;
            }

            if (Hand == ItemType.BurnerPhone && Doing != "Text the rival Boss")
            {
                EmptyHand();
            }

            JoinTheDance();
            NoticeTrouble();
            NoticeIntruders();
            NoticePointing();
        }

        private bool _heardAlarm;

        private void JoinTheDance()
        {
            bool ringing = DayEventManager.AlarmLeft > 0f;
            if (ringing && !_heardAlarm && Random.value < 0.85f)
            {
                StartCoroutine(Later(Random.Range(0.8f, 4.5f), () =>
                {
                    Body.StandUp();
                    _hands.ServerPerformEmote(HandEmoteType.Dance);
                }));
            }

            _heardAlarm = ringing;
        }

        private void NoticeTrouble()
        {
            bool dark = !PowerOn;
            if (dark && !_darkNoticed)
            {
                Senses.TroubleAt(StationOf<BreakerPanelInteractable>(Mine).transform.position);
                if (Random.value < 0.4f)
                {
                    Say(BotLines.Pick(BotLines.Dark));
                }
            }

            _darkNoticed = dark;
            Component fire = BurningThing();
            if (fire != null && !_fireNoticed)
            {
                Senses.TroubleAt(fire.transform.position);
                if (Random.value < 0.4f)
                {
                    Say(BotLines.Pick(BotLines.Fire));
                }
            }

            _fireNoticed = fire != null;
        }

        private void NoticeIntruders()
        {
            // Being stared at in the wrong office means the game is up, unless the suit holds.
            if (InRivalOffice && Senses.Visible.Any(s => s.Who.firmId == Theirs && !s.Down && (s.Position - Body.Position).sqrMagnitude < 90f
                && Vector3.Dot(s.Who.transform.forward, (Body.Position - s.Position).normalized) > 0.35f) && !DressedAsRival)
            {
                _heatUntil = Mathf.Max(_heatUntil, Now + 8f);
            }

            if (Now < _nextAlarm || IsMole)
            {
                return;
            }

            Sighting intruder = IntruderInView();
            if (intruder == null)
            {
                return;
            }

            _nextAlarm = Now + 14f;
            Say(intruder.Impostor ? string.Format(BotLines.Pick(BotLines.Impostor), intruder.Name) : BotLines.Pick(BotLines.Intruder));
            if (Body.IsSitting || _doing == null || _doing.Kind != ActionKind.Fight)
            {
                _hands.ServerPointAt(intruder.Who.HeadTransform.position);
            }

            foreach (BotBrain mate in BotManager.Instance.Brains)
            {
                if (mate != this && mate.Mine == Mine && (mate.Body.Position - Body.Position).sqrMagnitude < 170f)
                {
                    mate.Senses.HearAbout(intruder);
                }
            }
        }

        /// <summary>People can't talk to bots, but they can point a finger.</summary>
        private void NoticePointing()
        {
            if (Now < _nextHandSign)
            {
                return;
            }

            foreach (Sighting seen in Senses.Visible)
            {
                if (seen.Who.isBot || seen.Who.firmId != Mine || !seen.Who.TryGetComponent(out HandEmoteController hands) || hands.activeEmote != HandEmoteType.Point)
                {
                    continue;
                }

                NetworkedPlayerController accused = BotManager.Everyone
                    .Where(p => p != null && p != seen.Who && !p.isAway)
                    .OrderBy(p => (p.transform.position + Vector3.up * 1.2f - hands.PointTarget).sqrMagnitude)
                    .FirstOrDefault();
                if (accused == null || (accused.transform.position + Vector3.up * 1.2f - hands.PointTarget).sqrMagnitude > 1.5f)
                {
                    continue;
                }

                _nextHandSign = Now + 6f;
                HearAccusation(seen.Who, accused, 18f);
                return;
            }
        }

        private void AnswerOffer()
        {
            // Loyal types stay, hotheads leave angry, sneaky ones pretend.
            float mood = Random.value;
            int answer = Persona switch
            {
                Persona.Steady => mood < 0.7f ? 0 : 1,
                Persona.Sneaky => mood < 0.2f ? 0 : 1,
                Persona.Hothead => mood < 0.15f ? 0 : 1,
                _ => mood < 0.45f ? 0 : 1
            };
            DemotionPoachingManager.Instance.ServerRespondToPoachOffer(Me, answer);
            StartCoroutine(Later(1f, () => Say(answer == 0 ? "I'm loyal. For now." : "New firm, new me.")));
        }

        private float _nextAsk;

        /// <summary>On the way to the other Boss with a question, and allowed to be there.</summary>
        private bool Visiting => _doing != null && (_doing.Name == "Ask the rivals for a job" || _doing.Name == "Offer to spy");

        /// <summary>Through the other firm's reception, if they'd let this bot in, and up to their Boss.</summary>
        private IEnumerator VisitRivalBoss(int question)
        {
            _nextAsk = Now + 70f;
            SecretaryInteractable desk = ReceptionOf(Theirs);
            NetworkedPlayerController boss = BossOf(Theirs);
            if (desk == null || boss == null)
            {
                yield break;
            }

            if (!_bag.HasValidVisitorPassFor(Theirs))
            {
                yield return Body.GoTo(BotNav.StandPoint(desk), 0.5f);
                yield return Body.Face(desk.transform.position);
                if (!Me.ServerChoose(desk.netIdentity, SecretaryInteractable.VisitBoss))
                {
                    yield break;
                }

                yield return 0.8f;
            }

            FirmId before = Mine;
            yield return Body.GoTo(() => boss != null ? boss.transform.position : (Vector3?)null, 1.7f, giveUp: 45f);
            if (!Body.Arrived || boss == null)
            {
                yield break;
            }

            yield return Body.Face(boss.transform.position);
            if (!Me.ServerChoose(boss.netIdentity, question))
            {
                yield break;
            }

            Say(question == BonkIdentityController.AskJob ? "Are you hiring? I can sweep AND trade." : "Can we talk? Quietly?");
            while (DemotionPoachingManager.Instance.ServerIsWaiting(Me))
            {
                yield return 0.3f;
            }

            _ok = question == BonkIdentityController.AskJob ? Mine != before : IsMole;
        }

        private static IEnumerator Later(float seconds, System.Action then)
        {
            yield return new WaitForSeconds(seconds);
            then();
        }

        // ------------------------------------------------------------------
        // Accusing
        // ------------------------------------------------------------------

        /// <summary>Somebody blamed somebody. Believed less if the speaker is a suspect too.</summary>
        public void HearAccusation(NetworkedPlayerController speaker, NetworkedPlayerController accused, float weight)
        {
            if (accused == Me)
            {
                if (speaker.firmId == Mine)
                {
                    _heatUntil = Mathf.Max(_heatUntil, Now + 20f);
                    Senses.Suspect(speaker.netId, 8f, Deed.WasAccused, 45f);
                    if (Random.value < 0.75f)
                    {
                        StartCoroutine(Later(0.8f + _skill.Reaction, () => Say(BotLines.Pick(BotLines.Denial))));
                    }
                }

                return;
            }

            if (speaker.firmId == Mine && accused.firmId == Mine)
            {
                float trust = Mathf.Clamp01(1f - Senses.SuspicionOf(speaker.netId) / 80f);
                Senses.Suspect(accused.netId, weight * trust, Deed.WasAccused, 82f);
            }
        }

        private void Accuse(NetworkedPlayerController who, Deed reason)
        {
            Say(BotLines.Accusation(reason, who.displayName, Mine));
            _hands.ServerPointAt(who.transform.position + Vector3.up * 1.3f);
            _nextAccusation = Now + 22f;
            foreach (BotBrain listener in BotManager.Instance.Brains)
            {
                if (listener != this && (listener.Body.Position - Body.Position).sqrMagnitude < 170f)
                {
                    listener.HearAccusation(Me, who, 13f);
                }
            }
        }

        /// <summary>Honest bots name who they suspect. A mole picks a victim, and makes up the reason.</summary>
        private bool TryPickCulprit(float atLeast, out NetworkedPlayerController who, out Deed reason)
        {
            reason = Deed.None;
            if (!IsMole)
            {
                bool found = Senses.TryGetPrimeSuspect(atLeast, out who, out _);
                reason = found ? Senses.ReasonFor(who.netId) : Deed.None;
                return found;
            }

            // Moles on the same side of the lie tell the same story, and stick to it.
            who = BotManager.Everyone.FirstOrDefault(p => p != null && p.netId == _scapegoat && p.firmId == Mine && p.role != FirmRole.Boss);
            if (who == null)
            {
                who = BotManager.Everyone.Where(p => p != null && p != Me && p.firmId == Mine && !p.isAway && p.role != FirmRole.Boss)
                    .OrderByDescending(p => Senses.SuspicionOf(p.netId) + (p.isBot ? 0f : 15f) + Random.value * 20f).FirstOrDefault();
                _scapegoat = who != null ? who.netId : 0u;
            }

            reason = !PowerOn ? Deed.CutPower : Random.value < 0.5f ? Deed.NearTrouble : Random.value < 0.5f ? Deed.UsedPhone : Deed.CookedBooks;
            return who != null;
        }

        private IEnumerator WarnPeople()
        {
            if (!TryPickCulprit(45f, out NetworkedPlayerController who, out Deed reason))
            {
                yield break;
            }

            NetworkedPlayerController ear = BotManager.Everyone.Where(p => p != null && p != Me && p != who && p.firmId == Mine && !p.isAway)
                .OrderByDescending(p => p.role == FirmRole.Boss).ThenBy(p => (p.transform.position - Body.Position).sqrMagnitude).FirstOrDefault();
            if (ear == null)
            {
                yield break;
            }

            yield return Body.GoTo(() => ear != null ? ear.transform.position : (Vector3?)null, 2.2f, giveUp: 10f);
            if (ear == null || who == null)
            {
                yield break;
            }

            yield return Body.Face(ear.transform.position);
            Accuse(who, reason);
            _ok = true;
            yield return 1.5f;
        }

        private IEnumerator TextRivalBoss()
        {
            SecretRoleManager secrets = SecretRoleManager.Instance;
            bool showing = Pocket == ItemType.BurnerPhone && Hand == ItemType.None;
            if (showing)
            {
                _bag.ServerSwapHandAndPocket();
            }

            yield return 1.2f;
            string line = BotLines.Pick(BotLines.Phone);
            secrets.ServerSendBurnerMessage(Me, line);
            PlayerTasks.Done(Me, TaskId.TextRivalBoss);
            yield return 0.8f;
            if (showing && Hand == ItemType.BurnerPhone)
            {
                _bag.ServerSwapHandAndPocket();
            }

            _ok = true;
        }

        /// <summary>A Boss has a number to text, but never learns whose it is.</summary>
        private IEnumerator TextTheMole()
        {
            yield return 1f;
            SecretRoleManager.Instance.ServerSendBurnerMessage(Me, BotLines.Pick(BotLines.BossPhone));
            _ok = true;
        }

        private IEnumerator ActNormal()
        {
            _seated = false;
            if (PowerOn)
            {
                yield return SitAtMyDesk();
            }

            _ok = _seated;
            yield return Random.Range(3f, 6f);
        }

        // ------------------------------------------------------------------
        // The daily meeting
        // ------------------------------------------------------------------

        private static float _nextStageLine;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _nextStageLine = 0f;
        }

        /// <summary>On the results stage: show off or sulk until the next match.</summary>
        private IEnumerator AfterTheMatch()
        {
            yield return Random.Range(0.5f, 2.2f);
            while (_phase == MatchPhase.MatchOver)
            {
                HandEmoteType[] moves = Me.matchResult switch
                {
                    MatchResult.Won => new[] { HandEmoteType.Cheer, HandEmoteType.Cheer, HandEmoteType.Dance, HandEmoteType.Dance, HandEmoteType.Clap, HandEmoteType.NyseMoon, HandEmoteType.ThumbsUp },
                    MatchResult.Lost => new[] { HandEmoteType.Cry, HandEmoteType.Cry, HandEmoteType.Facepalm, HandEmoteType.Facepalm, HandEmoteType.ThumbsDown, HandEmoteType.Clap, HandEmoteType.MiddleFinger },
                    _ => new[] { HandEmoteType.Clap, HandEmoteType.Facepalm, HandEmoteType.ThumbsUp }
                };
                _hands.ServerPerformEmote(moves[Random.Range(0, moves.Length)]);
                if (Random.value < 0.4f && Now > _nextStageLine)
                {
                    // One at a time, so the speech bubbles never pile up.
                    _nextStageLine = Now + 4.5f;
                    Say(BotLines.Pick(Me.matchResult == MatchResult.Won ? BotLines.Won : BotLines.Lost));
                }

                yield return Random.Range(3.4f, 7f);
            }
        }

        private IEnumerator Meeting()
        {
            MeetingManager meeting = MeetingManager.Instance;
            if (meeting == null)
            {
                yield break;
            }

            _told = false;
            _wantsNewBoss = false;
            _nextFidget = Now + Random.Range(4f, 12f);
            MeetingSlide last = MeetingSlide.None;
            bool voted = false;
            float voteAt = 0f;
            yield return Random.Range(0.3f, 2.5f);
            while (_phase == MatchPhase.Boardroom)
            {
                if (!InPlace)
                {
                    yield return TakePlace(meeting);
                }

                if (meeting.StateOf(Mine) == MeetingState.Gathering)
                {
                    yield return WhileWaiting(meeting);
                    continue;
                }

                MeetingSlide slide = meeting.SlideOf(Mine);
                if (slide != last)
                {
                    last = slide;
                    yield return Random.Range(0.6f, 2.6f);
                    if (MeetingManager.IsVote(slide))
                    {
                        voted = false;
                        voteAt = Now + Random.Range(1.5f, 7.5f);
                    }

                    OnSlide(slide, meeting);
                }

                if (MeetingManager.IsVote(slide) && !voted && Now > voteAt)
                {
                    voted = true;
                    Vote(meeting, slide == MeetingSlide.MoleVote);
                }

                yield return 0.25f;
            }
        }

        private bool InPlace => Job == FirmRole.Boss ? MeetingManager.IsAtPodium(Me) || Match.PodiumSpotOf(Mine) == null
            : MeetingSeat.Of(Me) != null || !MeetingSeat.All.Any(s => s.ownerFirm == Mine);

        /// <summary>The Boss to the podium, everybody else to a chair they like.</summary>
        private IEnumerator TakePlace(MeetingManager meeting)
        {
            if (Job == FirmRole.Boss)
            {
                Transform podium = Match.PodiumSpotOf(Mine);
                yield return Body.GoTo(podium.position, 0.35f, true);
                if (Body.Arrived)
                {
                    yield return Body.Face(podium.position + podium.forward * 3f);
                }
            }
            else
            {
                MeetingSeat seat = MeetingSeat.All.Where(s => s.ownerFirm == Mine && s.IsFree).OrderBy(_ => Random.value).FirstOrDefault();
                if (seat != null)
                {
                    yield return Body.GoTo(() => seat.IsFree ? seat.transform.position : (Vector3?)null, 1.05f, true);
                    if (Body.Arrived && seat.IsFree)
                    {
                        seat.ServerInteract(Me);
                        Body.LookAt(null);
                    }
                }
            }

            if (!InPlace)
            {
                yield return Random.Range(0.4f, 1f);
            }
        }

        private float _nextFidget;
        private float _bossWaitsUntil;

        /// <summary>A bot Boss gives people a fair chance to sit down. The others get bored.</summary>
        private IEnumerator WhileWaiting(MeetingManager meeting)
        {
            if (Job == FirmRole.Boss && MeetingManager.CanStart(Me))
            {
                if (_bossWaitsUntil < Now - 60f)
                {
                    _bossWaitsUntil = Now + 40f;
                }

                MeetingManager.CountSeated(Mine, out int seated, out int staff);
                if (seated >= staff || Now > _bossWaitsUntil || meeting.SecondsLeftToGather(Mine) < 8f)
                {
                    yield return 1.2f;
                    meeting.ServerStartMeeting(Me);
                    yield break;
                }
            }
            else if (Job != FirmRole.Boss && InPlace && Now > _nextFidget)
            {
                _nextFidget = Now + Random.Range(7f, 16f);
                NetworkedPlayerController boss = BossOf(Mine);
                bool missing = boss == null || !MeetingManager.IsAtPodium(boss);
                if (missing && meeting.CoupVotes(Mine) > 0 && !_wantsNewBoss)
                {
                    // Only joins in. Somebody else has to call for it first.
                    _wantsNewBoss = true;
                    meeting.ServerCallForNewBoss(Me);
                }
                else if (missing && meeting.SecondsLeftToGather(Mine) < 65f && Random.value < 0.5f)
                {
                    Say(BotLines.Pick("Where's the Boss?", "Do we just sit here?", "I could be losing money right now."));
                }
                else
                {
                    HandEmoteType[] signs = { HandEmoteType.ThumbsUp, HandEmoteType.Clap, HandEmoteType.Facepalm, HandEmoteType.ThumbsDown };
                    _hands.ServerPerformEmote(signs[Random.Range(0, signs.Length)]);
                }
            }

            yield return 0.3f;
        }

        private bool _wantsNewBoss;

        private void OnSlide(MeetingSlide slide, MeetingManager meeting)
        {
            meeting.ServerTryGetReport(Mine, out MeetingReport report);
            switch (slide)
            {
                case MeetingSlide.Title when Job == FirmRole.Boss:
                    Say(BotLines.Pick("Sit down. This won't take long.", "Good evening, team. And the spy.", "Welcome to the synergy hour."));
                    BuyThings();
                    break;
                case MeetingSlide.Money when Job != FirmRole.Boss && report.endWorth < report.startWorth * 0.85f && BossOf(Mine) is NetworkedPlayerController boss && boss.isBot && Random.value < 0.5f:
                    meeting.ServerCallForNewBoss(Me);
                    Say(BotLines.Pick("New Boss! New Boss!", "I could do that job asleep.", "Who voted for this clown?"));
                    break;
                case MeetingSlide.Money when Random.value < 0.5f:
                    Say(BotLines.Pick(report.endWorth >= report.startWorth ? BotLines.Rich : BotLines.Poor));
                    break;
                case MeetingSlide.Star when Random.value < 0.6f:
                    _hands.ServerPerformEmote(Random.value < 0.75f ? HandEmoteType.ThumbsUp : HandEmoteType.ThumbsDown);
                    if (report.starName == Me.displayName)
                    {
                        Say(BotLines.Star[0]);
                    }
                    else if (Random.value < 0.4f)
                    {
                        Say(BotLines.Pick(BotLines.Star[1], BotLines.Star[2]));
                    }

                    break;
                case MeetingSlide.Fails:
                case MeetingSlide.MoleVote:
                    if (slide == MeetingSlide.Fails && !IsMole)
                    {
                        ShowPhotos();
                    }

                    if (!_told && TryPickCulprit(30f, out NetworkedPlayerController who, out Deed reason) && Random.value < 0.8f)
                    {
                        _told = true;
                        Accuse(who, reason);
                    }

                    break;
                case MeetingSlide.Result:
                    if (IsSaboteur)
                    {
                        Say(BotLines.Pick(BotLines.Hired));
                    }

                    break;
            }
        }

        private void Vote(MeetingManager meeting, bool mole)
        {
            if (!meeting.ServerTryGetReport(Mine, out MeetingReport report) || report.candidateIds == null)
            {
                return;
            }

            uint choice = 0u;
            if (mole)
            {
                choice = TryPickCulprit(34f, out NetworkedPlayerController culprit, out _) && report.candidateIds.Contains(culprit.netId) && CaseFile.Against(culprit.netId).Length > 0 ? culprit.netId : 0u;
            }
            else if (IsMole)
            {
                // A mole wants the tools more than anybody.
                choice = report.candidateIds.Contains(Me.netId) ? Me.netId : report.candidateIds.OrderByDescending(id => Senses.SuspicionOf(id)).FirstOrDefault();
            }
            else if (report.candidateIds.Length > 0)
            {
                // Somebody it trusts, with a soft spot for itself.
                choice = report.candidateIds
                    .OrderBy(id => Senses.SuspicionOf(id) + Random.value * 30f - (id == Me.netId ? (Persona == Persona.Coward ? -40f : Persona == Persona.Sneaky ? 20f : -8f) : 0f))
                    .First();
                if (Senses.SuspicionOf(choice) > 50f)
                {
                    choice = 0u;
                }
            }

            meeting.ServerCastVote(Me, choice);
            BotManager.Log($"* {Me.displayName} ({Mine}) voted {BotManager.Everyone.FirstOrDefault(p => p != null && p.netId == choice)?.displayName ?? "nobody"}");
        }

        // ------------------------------------------------------------------
        // Being the Boss
        // ------------------------------------------------------------------

        private void BuyThings()
        {
            if (Systems == null)
            {
                return;
            }

            // Keep enough to trade with.
            foreach (string item in new[] { "firewall", "backdoor_alarm", "espresso" }.OrderBy(_ => Random.value))
            {
                if (Cash > 14000f && Systems.ServerPurchaseUpgrade(Me, item, out _))
                {
                    break;
                }
            }
        }

        private void ShowPhotos()
        {
            EvidencePhotoManager photos = EvidencePhotoManager.Instance;
            if (photos == null)
            {
                return;
            }

            // Nobody photographs themselves into trouble.
            foreach (EvidencePhoto photo in photos.Photos.Where(p => p.isGuiltyEvidence && p.suspectNetId != Me.netId && EvidencePhotoManager.MayShow(p, Me)).ToList())
            {
                if (photos.ServerPresentPhoto(Me, photo.photoId, out _))
                {
                    Say(photo.suspectActualFirm == Mine ? $"Care to explain this, {photo.suspectName}?" : $"Look who we caught! {photo.suspectName}!");
                    BotManager.Log($"* {Me.displayName} ({Mine}) showed a photo of {photo.suspectName}");
                    return;
                }
            }
        }
    }
}
