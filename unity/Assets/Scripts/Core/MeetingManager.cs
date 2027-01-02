using System;
using System.Collections.Generic;
using System.Linq;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    public enum MeetingSlide
    {
        None = -1,
        Title = 0,
        Money = 1,
        Trades = 2,
        Star = 3,
        Fails = 4,

        /// <summary>Who is the Double Agent? The winner is made an Intern.</summary>
        MoleVote = 5,

        /// <summary>Who is tomorrow's Saboteur?</summary>
        Vote = 6,
        Result = 7
    }

    public enum MeetingState
    {
        None = 0,

        /// <summary>People are walking in. Only the Boss can start it.</summary>
        Gathering = 1,
        Running = 2,

        /// <summary>The Boss never started it. No votes today.</summary>
        Missed = 3
    }

    public enum VoteOutcome
    {
        Pending = 0,
        Chosen = 1,
        Nobody = 2
    }

    /// <summary>One firm's day in numbers and embarrassments. Sent only to that firm.</summary>
    [Serializable]
    public struct MeetingReport
    {
        public FirmId firm;
        public int day;
        public int totalDays;
        public float startWorth;
        public float endWorth;
        public string bestTrader;
        public string bestTicker;
        public float bestGain;
        public string worstTrader;
        public string worstTicker;
        public float worstLoss;
        public string starName;
        public FirmRole starRole;
        public float starVolume;
        public string[] fails;
        public uint[] candidateIds;
        public string[] candidateNames;
        public FirmRole[] candidateRoles;

        /// <summary>What happened today that points at each of them. Empty means they can't be voted out.</summary>
        public string[] candidateClues;
    }

    /// <summary>
    /// The end-of-day meeting: builds each firm's slide deck, moves through the slides and runs the vote on who
    /// gets the Saboteur Kit. Reports, votes and results are private to the firm. Only the slide number is public.
    /// </summary>
    public class MeetingManager : NetworkBehaviour
    {
        public const int MaxFails = 5;

        /// <summary>Seconds per slide when nobody is presenting.</summary>
        private static readonly float[] SlideSeconds = { 6f, 9f, 9f, 9f, 10f, 20f, 18f, 14f };

        /// <summary>How long a Boss at the podium can talk before the vote starts by itself.</summary>
        private const float MaxPresentingSeconds = 75f;
        private const float PodiumReach = 1.9f;

        /// <summary>How long a firm waits for its Boss.</summary>
        public const float GatherSeconds = 90f;

        /// <summary>A new Boss always gets at least this long to reach the podium.</summary>
        private const float NewBossSeconds = 40f;

        public static MeetingManager Instance { get; private set; }

        /// <summary>The longest the whole thing can take, so a day always starts again.</summary>
        public static float MaxSeconds => GatherSeconds + NewBossSeconds + MaxPresentingSeconds + SlideSeconds[(int)MeetingSlide.MoleVote] + SlideSeconds[(int)MeetingSlide.Vote] + SlideSeconds[(int)MeetingSlide.Result];

        [SyncVar] private int _slideA = -1;
        [SyncVar] private int _slideB = -1;
        [SyncVar] private MeetingState _stateA;
        [SyncVar] private MeetingState _stateB;
        [SyncVar] private double _gatherEndsA;
        [SyncVar] private double _gatherEndsB;
        [SyncVar] private double _endsA;
        [SyncVar] private double _endsB;
        [SyncVar] private double _startedA;
        [SyncVar] private double _startedB;

        // Host only.
        private readonly Dictionary<FirmId, double> _meetingStarted = new Dictionary<FirmId, double>();
        private readonly Dictionary<FirmId, MeetingReport> _reports = new Dictionary<FirmId, MeetingReport>();
        private readonly Dictionary<FirmId, List<string>> _fails = new Dictionary<FirmId, List<string>>
        {
            [FirmId.FirmA] = new List<string>(),
            [FirmId.FirmB] = new List<string>()
        };
        private readonly Dictionary<uint, uint> _votes = new Dictionary<uint, uint>();
        private readonly Dictionary<FirmId, (VoteOutcome outcome, string name, FirmRole role)> _results =
            new Dictionary<FirmId, (VoteOutcome, string, FirmRole)>();

        private readonly Dictionary<FirmId, (VoteOutcome outcome, string name, FirmRole role, bool loyal)> _moleResults =
            new Dictionary<FirmId, (VoteOutcome, string, FirmRole, bool)>();

        // This player's own firm only.
        public VoteOutcome LocalMoleOutcome { get; private set; }
        public string LocalMoleName { get; private set; } = string.Empty;
        public FirmRole LocalMoleRole { get; private set; }
        public bool LocalMoleWasLoyal { get; private set; }
        public MeetingReport LocalReport { get; private set; }
        public bool HasLocalReport { get; private set; }
        public int LocalVotesIn { get; private set; }
        public int LocalVoters { get; private set; }
        public bool LocalHasVoted { get; private set; }
        public uint LocalVote { get; private set; }
        public VoteOutcome LocalOutcome { get; private set; }
        public string LocalWinnerName { get; private set; } = string.Empty;
        public FirmRole LocalWinnerRole { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public MeetingSlide SlideOf(FirmId firm) => (MeetingSlide)(firm == FirmId.FirmB ? _slideB : _slideA);

        public MeetingState StateOf(FirmId firm) => firm == FirmId.FirmB ? _stateB : _stateA;

        public float SecondsLeftToGather(FirmId firm) => Mathf.Max(0f, (float)((firm == FirmId.FirmB ? _gatherEndsB : _gatherEndsA) - NetworkTime.time));

        private void SetState(FirmId firm, MeetingState state)
        {
            if (firm == FirmId.FirmB)
            {
                _stateB = state;
            }
            else
            {
                _stateA = state;
            }
        }

        private void SetGatherEnd(FirmId firm, double when)
        {
            if (firm == FirmId.FirmB)
            {
                _gatherEndsB = when;
            }
            else
            {
                _gatherEndsA = when;
            }
        }

        /// <summary>Is this the Boss, in the place where a meeting can be started?</summary>
        public static bool CanStart(NetworkedPlayerController player)
        {
            return player != null && player.role == FirmRole.Boss && Instance != null && Instance.StateOf(player.firmId) == MeetingState.Gathering
                && (IsAtPodium(player) || (MatchLoopManager.Instance != null && MatchLoopManager.Instance.PodiumSpotOf(player.firmId) == null));
        }

        public float SecondsLeftOnSlide(FirmId firm) => Mathf.Max(0f, (float)((firm == FirmId.FirmB ? _endsB : _endsA) - NetworkTime.time));

        public float SecondsIntoSlide(FirmId firm)
        {
            return SlideOf(firm) == MeetingSlide.None ? 0f : Mathf.Max(0f, (float)(NetworkTime.time - (firm == FirmId.FirmB ? _startedB : _startedA)));
        }

        /// <summary>Is this person the Boss, standing at their own podium?</summary>
        public static bool IsAtPodium(NetworkedPlayerController player)
        {
            if (player == null || player.role != FirmRole.Boss || MatchLoopManager.Instance == null)
            {
                return false;
            }

            Transform podium = MatchLoopManager.Instance.PodiumSpotOf(player.firmId);
            return podium != null && (podium.position - player.transform.position).sqrMagnitude < PodiumReach * PodiumReach;
        }

        // ------------------------------------------------------------------
        // Host
        // ------------------------------------------------------------------

        /// <summary>Remembers something this firm failed to stop today, for the wall of shame.</summary>
        public static void RecordFail(FirmId firm, string line)
        {
            if (Instance == null || !NetworkServer.active || !Instance._fails.TryGetValue(firm, out List<string> list))
            {
                return;
            }

            if (list.Count < MaxFails && !list.Contains(line))
            {
                list.Add(line);
            }
        }

        [Server]
        public void ServerResetForNewMatch()
        {
            ServerEndMeeting();
            _fails[FirmId.FirmA].Clear();
            _fails[FirmId.FirmB].Clear();
        }

        /// <summary>The day is over: closes the books and calls everybody in. The slides wait for the Boss.</summary>
        [Server]
        public void ServerCallMeeting(int day, int totalDays)
        {
            _votes.Clear();
            _results.Clear();
            _moleResults.Clear();
            _slideA = _slideB = -1;
            foreach (FirmId firm in new[] { FirmId.FirmA, FirmId.FirmB })
            {
                _reports[firm] = BuildReport(firm, day, totalDays);
                SetGatherEnd(firm, NetworkTime.time + GatherSeconds);
                SetState(firm, MeetingState.Gathering);
            }

            _photoEnds.Clear();
            _photosShown.Clear();
            _coup.Clear();
            ServerCountCoup(FirmId.FirmA);
            ServerCountCoup(FirmId.FirmB);

            foreach (NetworkedPlayerController player in Players())
            {
                ServerResend(player);
            }

            _fails[FirmId.FirmA].Clear();
            _fails[FirmId.FirmB].Clear();
        }

        [Command(requiresAuthority = false)]
        public void CmdStartMeeting(NetworkConnectionToClient sender = null)
        {
            ServerStartMeeting(PlayerOf(sender));
        }

        /// <summary>Only the Boss, and only from the podium.</summary>
        [Server]
        public bool ServerStartMeeting(NetworkedPlayerController boss)
        {
            if (!CanStart(boss) || !_reports.TryGetValue(boss.firmId, out MeetingReport report))
            {
                return false;
            }

            FirmId firm = boss.firmId;
            FillCandidates(ref report);
            _reports[firm] = report;
            _meetingStarted[firm] = NetworkTime.time;
            SetState(firm, MeetingState.Running);
            ServerShowSlide(firm, (int)MeetingSlide.Title);
            foreach (NetworkedPlayerController player in Players().Where(p => p.firmId == firm))
            {
                ServerResend(player);
            }

            return true;
        }

        [Server]
        private void ServerMissMeeting(FirmId firm)
        {
            SetState(firm, MeetingState.Missed);
            RecordFail(firm, "Yesterday's meeting. The Boss never started it.");
            foreach (NetworkedPlayerController player in Players().Where(p => p.firmId == firm && p.connectionToClient != null))
            {
                player.TargetTradeFeedback(player.connectionToClient, false, "The Boss never started the meeting. No votes and no Saboteur tomorrow.");
            }
        }

        /// <summary>How many of the staff have sat down, out of how many.</summary>
        public static void CountSeated(FirmId firm, out int seated, out int staff)
        {
            seated = staff = 0;
            foreach (NetworkIdentity identity in (NetworkServer.active ? NetworkServer.spawned : NetworkClient.spawned).Values)
            {
                if (identity != null && identity.TryGetComponent(out NetworkedPlayerController player) && player.firmId == firm && !player.isAway && player.role != FirmRole.Boss)
                {
                    staff++;
                    seated += MeetingSeat.Of(player) != null ? 1 : 0;
                }
            }
        }

        [Server]
        public void ServerEndMeeting()
        {
            _stateA = _stateB = MeetingState.None;
            _slideA = _slideB = -1;
            _reports.Clear();
            _votes.Clear();
        }

        /// <summary>Everything a player needs to follow the meeting, also after rejoining.</summary>
        [Server]
        public void ServerResend(NetworkedPlayerController player)
        {
            if (player.connectionToClient == null || !_reports.TryGetValue(player.firmId, out MeetingReport report))
            {
                return;
            }

            TargetReport(player.connectionToClient, report);
            TargetVotes(player.connectionToClient, VotesIn(player.firmId), Voters(player.firmId), _votes.ContainsKey(player.netId), _votes.TryGetValue(player.netId, out uint mine) ? mine : 0u);
            if (_moleResults.TryGetValue(player.firmId, out (VoteOutcome outcome, string name, FirmRole role, bool loyal) fired))
            {
                TargetMoleResult(player.connectionToClient, fired.outcome, fired.name, fired.role, fired.loyal);
            }

            if (_results.TryGetValue(player.firmId, out (VoteOutcome outcome, string name, FirmRole role) result))
            {
                TargetResult(player.connectionToClient, result.outcome, result.name, result.role);
            }
        }

        private void Update()
        {
            if (!isServer || MatchLoopManager.Instance == null)
            {
                return;
            }

            if (MatchLoopManager.Instance.currentPhase != MatchPhase.Boardroom)
            {
                if (_stateA != MeetingState.None || _stateB != MeetingState.None)
                {
                    ServerEndMeeting();
                }

                return;
            }

            ServerAdvanceIfDue(FirmId.FirmA);
            ServerAdvanceIfDue(FirmId.FirmB);
            if (IsFinished(FirmId.FirmA) && IsFinished(FirmId.FirmB))
            {
                MatchLoopManager.Instance.ServerAdvancePhaseNow();
            }
        }

        public bool IsFinished(FirmId firm) => StateOf(firm) == MeetingState.Missed || (SlideOf(firm) == MeetingSlide.Result && SecondsLeftOnSlide(firm) <= 0f);

        public const float PhotoSeconds = 7f;
        public const int PhotosPerMeeting = 6;

        // Host only.
        private readonly Dictionary<FirmId, double> _photoEnds = new Dictionary<FirmId, double>();
        private readonly Dictionary<FirmId, int> _photosShown = new Dictionary<FirmId, int>();

        // This player's own meeting: the photo on the TV right now.
        private float _photoUntil;
        private float _photoSince;

        public bool LocalPhotoUp => Time.time < _photoUntil;
        public float LocalPhotoAge => Time.time - _photoSince;
        public EvidencePhoto LocalPhoto { get; private set; }
        public Texture2D LocalPicture { get; private set; }
        public string LocalShownBy { get; private set; } = string.Empty;

        /// <summary>Puts a photo on this firm's TV. The slides and votes wait for it.</summary>
        [Server]
        public bool ServerShowPhoto(NetworkedPlayerController by, EvidencePhoto photo, byte[] jpg)
        {
            FirmId firm = by.firmId;
            MeetingSlide slide = SlideOf(firm);
            _photosShown.TryGetValue(firm, out int shown);
            if (slide == MeetingSlide.None || slide >= MeetingSlide.Vote || shown >= PhotosPerMeeting || (_photoEnds.TryGetValue(firm, out double busy) && NetworkTime.time < busy))
            {
                return false;
            }

            _photosShown[firm] = shown + 1;
            _photoEnds[firm] = NetworkTime.time + PhotoSeconds;
            _meetingStarted[firm] += PhotoSeconds;
            MatchLoopManager.Instance.phaseTimeRemaining += PhotoSeconds;
            if (firm == FirmId.FirmB)
            {
                _endsB += PhotoSeconds;
            }
            else
            {
                _endsA += PhotoSeconds;
            }

            NetworkedPlayerController suspect = Players().FirstOrDefault(p => p.firmId == firm && p.netId == photo.suspectNetId);
            if (photo.isGuiltyEvidence && photo.suspectActualFirm == firm && suspect != null)
            {
                CaseFile.Note(suspect, $"PHOTO: {photo.offenseSummary.TrimEnd('!', '.')}", 9);
                if (_reports.TryGetValue(firm, out MeetingReport report))
                {
                    FillCandidates(ref report);
                    _reports[firm] = report;
                }
            }

            foreach (NetworkedPlayerController player in Players().Where(p => p.firmId == firm && p.connectionToClient != null))
            {
                ServerResend(player);
                TargetPhoto(player.connectionToClient, photo, by.displayName, player.isBot ? null : jpg);
            }

            by.GetComponent<HandEmoteController>().ServerPerformEmote(HandEmoteType.ThumbsDown);
            return true;
        }

        [TargetRpc]
        private void TargetPhoto(NetworkConnectionToClient target, EvidencePhoto photo, string by, byte[] jpg)
        {
            if (LocalPicture != null)
            {
                Destroy(LocalPicture);
                LocalPicture = null;
            }

            if (jpg != null && jpg.Length > 0 && jpg.Length <= EvidencePhotoManager.MaxPictureBytes)
            {
                LocalPicture = new Texture2D(2, 2, TextureFormat.RGB24, false);
                LocalPicture.LoadImage(jpg);
            }

            LocalPhoto = photo;
            LocalShownBy = by;
            _photoSince = Time.time;
            _photoUntil = Time.time + PhotoSeconds;
        }

        [Server]
        private void ServerAdvanceIfDue(FirmId firm)
        {
            if (StateOf(firm) == MeetingState.Gathering)
            {
                if (SecondsLeftToGather(firm) <= 0f)
                {
                    ServerMissMeeting(firm);
                }

                return;
            }

            if (_photoEnds.TryGetValue(firm, out double photoEnds) && NetworkTime.time < photoEnds)
            {
                return;
            }

            MeetingSlide slide = SlideOf(firm);
            if (slide == MeetingSlide.None || slide == MeetingSlide.Result)
            {
                return;
            }

            // A real Boss at the podium decides when to move on.
            if (slide < MeetingSlide.MoleVote
                && NetworkTime.time - _meetingStarted[firm] < MaxPresentingSeconds
                && Players().Any(p => p.firmId == firm && !p.isBot && !p.isAway && IsAtPodium(p)))
            {
                return;
            }

            if (slide < MeetingSlide.MoleVote && NetworkTime.time - _meetingStarted[firm] >= MaxPresentingSeconds)
            {
                if (HasEvidence(firm))
                {
                    ServerShowSlide(firm, (int)MeetingSlide.MoleVote);
                }
                else
                {
                    ServerSkipMoleVote(firm);
                }

                return;
            }

            bool everyoneVoted = IsVote(slide) && Voters(firm) > 0 && VotesIn(firm) >= Voters(firm) && SecondsIntoSlide(firm) > 3f;
            if (SecondsLeftOnSlide(firm) <= 0f || everyoneVoted)
            {
                ServerNext(firm);
            }
        }

        [Server]
        private void ServerNext(FirmId firm)
        {
            if (SlideOf(firm) == MeetingSlide.MoleVote)
            {
                ServerCountMoleVotes(firm);
            }
            else if (SlideOf(firm) == MeetingSlide.Vote)
            {
                ServerCountVotes(firm);
            }

            int next = (int)SlideOf(firm) + 1;
            if (next == (int)MeetingSlide.MoleVote && !HasEvidence(firm))
            {
                ServerSkipMoleVote(firm);
                return;
            }

            ServerShowSlide(firm, next);
        }

        [Server]
        private void ServerShowSlide(FirmId firm, int slide)
        {
            double ends = NetworkTime.time + SlideSeconds[slide];
            if (firm == FirmId.FirmB)
            {
                _endsB = ends;
                _startedB = NetworkTime.time;
                _slideB = slide;
            }
            else
            {
                _endsA = ends;
                _startedA = NetworkTime.time;
                _slideA = slide;
            }
        }

        /// <summary>The Boss can move through the slides both ways, but not cut the vote short or reopen it.</summary>
        [Command(requiresAuthority = false)]
        public void CmdTurnSlide(bool forward, NetworkConnectionToClient sender = null)
        {
            ServerTurnSlide(PlayerOf(sender), forward);
        }

        [Server]
        public void ServerTurnSlide(NetworkedPlayerController player, bool forward)
        {
            if (!IsAtPodium(player))
            {
                return;
            }

            MeetingSlide slide = SlideOf(player.firmId);
            if (slide == MeetingSlide.None || slide >= MeetingSlide.MoleVote || SecondsIntoSlide(player.firmId) < 0.3f
                || (_photoEnds.TryGetValue(player.firmId, out double photoEnds) && NetworkTime.time < photoEnds))
            {
                return;
            }

            if (forward)
            {
                ServerNext(player.firmId);
            }
            else if (slide > MeetingSlide.Title)
            {
                ServerShowSlide(player.firmId, (int)slide - 1);
            }
        }

        public static bool IsVote(MeetingSlide slide) => slide == MeetingSlide.MoleVote || slide == MeetingSlide.Vote;

        /// <summary>Zero means "nobody".</summary>
        [Command(requiresAuthority = false)]
        public void CmdVote(uint candidate, NetworkConnectionToClient sender = null)
        {
            NetworkedPlayerController player = PlayerOf(sender);
            if (player == null)
            {
                return;
            }

            ServerCastVote(player, candidate);
        }

        [Server]
        public bool ServerTryGetReport(FirmId firm, out MeetingReport report) => _reports.TryGetValue(firm, out report);

        [Server]
        public bool ServerHasVoted(NetworkedPlayerController player) => _votes.ContainsKey(player.netId);

        [Server]
        public void ServerCastVote(NetworkedPlayerController player, uint candidate)
        {
            if (!IsVote(SlideOf(player.firmId))
                || !_reports.TryGetValue(player.firmId, out MeetingReport report)
                || (candidate != 0u && !report.candidateIds.Contains(candidate))
                || (candidate != 0u && SlideOf(player.firmId) == MeetingSlide.MoleVote && report.candidateClues[Array.IndexOf(report.candidateIds, candidate)].Length == 0))
            {
                return;
            }

            _votes[player.netId] = candidate;
            foreach (NetworkedPlayerController colleague in Players())
            {
                if (colleague.firmId == player.firmId && colleague.connectionToClient != null)
                {
                    TargetVotes(
                        colleague.connectionToClient,
                        VotesIn(player.firmId),
                        Voters(player.firmId),
                        _votes.ContainsKey(colleague.netId),
                        _votes.TryGetValue(colleague.netId, out uint mine) ? mine : 0u);
                }
            }
        }

        /// <summary>The person with the most votes. The Boss counts double and settles ties. 0 is nobody.</summary>
        [Server]
        private uint ServerTally(FirmId firm, out int votes, out bool tie)
        {
            Dictionary<uint, int> tally = new Dictionary<uint, int>();
            uint? bossChoice = null;
            foreach (NetworkedPlayerController player in Players())
            {
                if (player.firmId != firm || !_votes.TryGetValue(player.netId, out uint choice))
                {
                    continue;
                }

                bool boss = player.role == FirmRole.Boss;
                tally.TryGetValue(choice, out int soFar);
                tally[choice] = soFar + (boss ? 2 : 1);
                if (boss)
                {
                    bossChoice = choice;
                }
            }

            foreach (NetworkedPlayerController player in Players().Where(p => p.firmId == firm))
            {
                _votes.Remove(player.netId);
            }

            votes = tally.Count > 0 ? tally.Values.Max() : 0;
            int most = votes;
            List<uint> tied = tally.Where(t => t.Value == most).Select(t => t.Key).ToList();
            tie = tied.Count > 1;
            return tied.Count == 0 ? 0u : bossChoice.HasValue && tied.Contains(bossChoice.Value) ? bossChoice.Value : tied[UnityEngine.Random.Range(0, tied.Count)];
        }

        private static NetworkedPlayerController Find(uint netId)
        {
            return netId != 0u && NetworkServer.spawned.TryGetValue(netId, out NetworkIdentity identity) && identity != null ? identity.GetComponent<NetworkedPlayerController>() : null;
        }

        private bool HasEvidence(FirmId firm) => _reports.TryGetValue(firm, out MeetingReport report) && report.candidateClues.Any(c => c.Length > 0);

        /// <summary>No evidence, no vote.</summary>
        [Server]
        private void ServerSkipMoleVote(FirmId firm)
        {
            _moleResults[firm] = (VoteOutcome.Nobody, string.Empty, FirmRole.Unassigned, false);
            foreach (NetworkedPlayerController player in Players().Where(p => p.firmId == firm))
            {
                ServerResend(player);
            }

            ServerShowSlide(firm, (int)MeetingSlide.Vote);
        }

        // ------------------------------------------------------------------
        // Getting rid of the Boss
        // ------------------------------------------------------------------

        private readonly HashSet<uint> _coup = new HashSet<uint>();
        [SyncVar] private int _coupA;
        [SyncVar] private int _coupB;
        [SyncVar] private int _coupNeedA;
        [SyncVar] private int _coupNeedB;

        public int CoupVotes(FirmId firm) => firm == FirmId.FirmB ? _coupB : _coupA;

        /// <summary>More than half of everybody who isn't the Boss, and never fewer than two. 0 when the firm is too small.</summary>
        public int CoupNeeded(FirmId firm) => firm == FirmId.FirmB ? _coupNeedB : _coupNeedA;

        [Server]
        private void ServerCountCoup(FirmId firm)
        {
            List<NetworkedPlayerController> staff = Players().Where(p => p.firmId == firm && !p.isAway && p.role != FirmRole.Boss).ToList();
            int needed = staff.Count < 2 ? 0 : Mathf.Max(2, staff.Count / 2 + 1);
            int votes = staff.Count(p => _coup.Contains(p.netId));
            if (firm == FirmId.FirmB)
            {
                (_coupB, _coupNeedB) = (votes, needed);
            }
            else
            {
                (_coupA, _coupNeedA) = (votes, needed);
            }

            if (needed > 0 && votes >= needed)
            {
                ServerOverthrow(firm, staff);
            }
        }

        [Command(requiresAuthority = false)]
        public void CmdCallForNewBoss(NetworkConnectionToClient sender = null)
        {
            NetworkedPlayerController player = PlayerOf(sender);
            if (player != null)
            {
                ServerCallForNewBoss(player);
            }
        }

        [Server]
        public void ServerCallForNewBoss(NetworkedPlayerController player)
        {
            if (player.role == FirmRole.Boss || MatchLoopManager.Instance == null || MatchLoopManager.Instance.currentPhase != MatchPhase.Boardroom)
            {
                return;
            }

            if (!_coup.Remove(player.netId))
            {
                _coup.Add(player.netId);
            }

            ServerCountCoup(player.firmId);
        }

        /// <summary>Whoever earned the most takes the chair, people before bots. The old Boss gets their job.</summary>
        [Server]
        private void ServerOverthrow(FirmId firm, List<NetworkedPlayerController> staff)
        {
            NetworkedPlayerController old = Players().FirstOrDefault(p => p.firmId == firm && p.role == FirmRole.Boss);
            NetworkedPlayerController heir = staff.OrderBy(p => p.isBot).ThenBy(p => p.role == FirmRole.Intern).ThenByDescending(p => p.careerEarnings).First();
            FirmRole job = heir.role == FirmRole.Intern ? FirmRole.Analyst : heir.role;
            heir.role = FirmRole.Boss;
            if (old != null)
            {
                old.role = job;
            }

            foreach (NetworkedPlayerController player in staff)
            {
                _coup.Remove(player.netId);
            }

            if (StateOf(firm) == MeetingState.Gathering && SecondsLeftToGather(firm) < NewBossSeconds)
            {
                SetGatherEnd(firm, NetworkTime.time + NewBossSeconds);
            }

            if (_reports.TryGetValue(firm, out MeetingReport report))
            {
                FillCandidates(ref report);
                _reports[firm] = report;
                foreach (NetworkedPlayerController player in Players().Where(p => p.firmId == firm))
                {
                    ServerResend(player);
                }
            }

            MarketManager.Instance?.ServerAnnounceHeadline($"{FirmNames.GetUpper(firm)} OVERTHREW THE BOSS! ALL HAIL {(heir.displayName ?? "SOMEBODY").ToUpperInvariant()}!");
            MarketManager.Instance?.ServerRecordDrama($"{heir.displayName} is the new Boss of {FirmNames.Get(firm)}. {(old != null ? old.displayName : "The old one")} carries boxes now.");
            ServerCountCoup(firm);
        }

        /// <summary>Firing somebody takes at least two votes and no tie. The meeting then learns whether they were right.</summary>
        [Server]
        private void ServerCountMoleVotes(FirmId firm)
        {
            uint winner = ServerTally(firm, out int votes, out bool tie);
            NetworkedPlayerController accused = votes >= 2 && !tie ? Find(winner) : null;
            bool fire = accused != null && accused.role != FirmRole.Boss && accused.role != FirmRole.Intern && DemotionPoachingManager.Instance != null;
            FirmRole job = fire ? accused.role : FirmRole.Unassigned;
            bool loyal = fire && DemotionPoachingManager.Instance.ServerDemote(accused, out _);
            if (loyal)
            {
                foreach (NetworkedPlayerController colleague in Players().Where(p => p.firmId == firm && p != accused))
                {
                    PlayerTasks.Done(colleague, TaskId.MoleFrame);
                }
            }

            (VoteOutcome outcome, string name, FirmRole role, bool loyal) result = (fire ? VoteOutcome.Chosen : VoteOutcome.Nobody, fire ? accused.displayName : string.Empty, job, loyal);
            _moleResults[firm] = result;
            if (fire && _reports.TryGetValue(firm, out MeetingReport report))
            {
                FillCandidates(ref report);
                _reports[firm] = report;
            }

            foreach (NetworkedPlayerController player in Players().Where(p => p.firmId == firm))
            {
                ServerResend(player);
            }
        }

        [Server]
        private void ServerCountVotes(FirmId firm)
        {
            NetworkedPlayerController chosen = Find(ServerTally(firm, out _, out _));
            if (chosen != null)
            {
                FirmSystemsManager.Instance?.ServerAssignSaboteurByVote(firm, chosen);
            }

            (VoteOutcome outcome, string name, FirmRole role) result = chosen != null ? (VoteOutcome.Chosen, chosen.displayName, chosen.role) : (VoteOutcome.Nobody, string.Empty, FirmRole.Unassigned);
            _results[firm] = result;
            foreach (NetworkedPlayerController player in Players())
            {
                if (player.firmId == firm && player.connectionToClient != null)
                {
                    TargetResult(player.connectionToClient, result.outcome, result.name, result.role);
                }
            }
        }

        [Server]
        private MeetingReport BuildReport(FirmId firm, int day, int totalDays)
        {
            MarketManager market = MarketManager.Instance;
            FirmFinanceState mine = market.GetFirmFinance(firm);
            MeetingReport report = new MeetingReport
            {
                firm = firm,
                day = day,
                totalDays = totalDays,
                startWorth = mine.dayStartNetWorth,
                endWorth = mine.netWorth,
                bestTrader = string.Empty,
                bestTicker = string.Empty,
                worstTrader = string.Empty,
                worstTicker = string.Empty,
                starName = string.Empty
            };

            // What each trade turned out to be worth by the closing bell.
            foreach (TradeRecord trade in market.TradeLog)
            {
                if (trade.firmId != firm || trade.dayNumber != day || trade.isScandalLeaked || (trade.option != OptionKind.None && !trade.optionClosed))
                {
                    continue;
                }

                float worthNow = trade.shares * market.PriceOf(trade.ticker);
                float gain = trade.option != OptionKind.None ? trade.optionProfit : trade.isBuy ? worthNow - trade.dollarAmount : trade.dollarAmount - worthNow;
                if (gain > report.bestGain)
                {
                    (report.bestGain, report.bestTrader, report.bestTicker) = (gain, trade.playerName, trade.ticker);
                }

                if (-gain > report.worstLoss)
                {
                    (report.worstLoss, report.worstTrader, report.worstTicker) = (-gain, trade.playerName, trade.ticker);
                }
            }

            if (market.ServerTryGetStar(firm, out string starName, out FirmRole starRole, out float starVolume))
            {
                (report.starName, report.starRole, report.starVolume) = (starName, starRole, starVolume);
            }

            string believed = market.ServerFindUnspottedFake(firm, day);
            if (!string.IsNullOrEmpty(believed))
            {
                RecordFail(firm, $"A fake email about {believed} sat in our inbox. Nobody checked it.");
            }

            report.fails = _fails[firm].ToArray();
            FillCandidates(ref report);
            return report;
        }

        private static void FillCandidates(ref MeetingReport report)
        {
            FirmId firm = report.firm;
            List<NetworkedPlayerController> candidates = Players()
                .Where(p => p.firmId == firm && !p.isAway && p.role != FirmRole.Boss && p.role != FirmRole.Intern)
                .OrderBy(p => p.netId)
                .Take(6)
                .ToList();
            report.candidateIds = candidates.Select(p => p.netId).ToArray();
            report.candidateNames = candidates.Select(p => p.displayName).ToArray();
            report.candidateRoles = candidates.Select(p => p.role).ToArray();
            report.candidateClues = candidates.Select(p => CaseFile.Against(p.netId)).ToArray();
        }

        private int Voters(FirmId firm) => Players().Count(p => p.firmId == firm && !p.isAway && p.connectionToClient != null);

        private int VotesIn(FirmId firm) => Players().Count(p => p.firmId == firm && _votes.ContainsKey(p.netId));

        private static IEnumerable<NetworkedPlayerController> Players()
        {
            foreach (NetworkIdentity identity in NetworkServer.spawned.Values)
            {
                if (identity != null && identity.TryGetComponent(out NetworkedPlayerController player))
                {
                    yield return player;
                }
            }
        }

        private static NetworkedPlayerController PlayerOf(NetworkConnectionToClient sender)
        {
            return sender != null && sender.identity != null ? sender.identity.GetComponent<NetworkedPlayerController>() : null;
        }

        // ------------------------------------------------------------------
        // Private messages to one firm's members
        // ------------------------------------------------------------------

        [TargetRpc]
        private void TargetReport(NetworkConnectionToClient target, MeetingReport report)
        {
            LocalReport = report;
            HasLocalReport = true;
            LocalHasVoted = false;
            LocalVote = 0u;
            LocalVotesIn = 0;
            LocalOutcome = VoteOutcome.Pending;
            LocalWinnerName = string.Empty;
            LocalMoleOutcome = VoteOutcome.Pending;
            LocalMoleName = string.Empty;
        }

        [TargetRpc]
        private void TargetMoleResult(NetworkConnectionToClient target, VoteOutcome outcome, string accused, FirmRole role, bool loyal)
        {
            LocalMoleOutcome = outcome;
            LocalMoleName = accused;
            LocalMoleRole = role;
            LocalMoleWasLoyal = loyal;
        }

        [TargetRpc]
        private void TargetVotes(NetworkConnectionToClient target, int votesIn, int voters, bool voted, uint choice)
        {
            LocalVotesIn = votesIn;
            LocalVoters = voters;
            LocalHasVoted = voted;
            LocalVote = choice;
        }

        [TargetRpc]
        private void TargetResult(NetworkConnectionToClient target, VoteOutcome outcome, string winnerName, FirmRole winnerRole)
        {
            LocalOutcome = outcome;
            LocalWinnerName = winnerName;
            LocalWinnerRole = winnerRole;
        }
    }
}
