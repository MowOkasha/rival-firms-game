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
        Vote = 5,
        Result = 6
    }

    public enum VoteOutcome
    {
        Pending = 0,
        Chosen = 1,
        Nobody = 2,
        TooExpensive = 3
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
        public float rivalChange;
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
    }

    /// <summary>
    /// The end-of-day meeting: builds each firm's slide deck, moves through the slides and runs the vote on who
    /// gets the Saboteur Kit. Reports, votes and results are private to the firm. Only the slide number is public.
    /// </summary>
    public class MeetingManager : NetworkBehaviour
    {
        public const int MaxFails = 5;

        /// <summary>Seconds per slide. The last one stays up until the next day starts.</summary>
        private static readonly float[] SlideSeconds = { 5f, 7f, 7f, 7f, 8f, 14f, 12f };

        public static MeetingManager Instance { get; private set; }

        /// <summary>Length of a whole meeting.</summary>
        public static float TotalSeconds => SlideSeconds.Sum();

        [SyncVar] private int _slideA = -1;
        [SyncVar] private int _slideB = -1;
        [SyncVar] private double _endsA;
        [SyncVar] private double _endsB;

        // Host only.
        private readonly Dictionary<FirmId, MeetingReport> _reports = new Dictionary<FirmId, MeetingReport>();
        private readonly Dictionary<FirmId, List<string>> _fails = new Dictionary<FirmId, List<string>>
        {
            [FirmId.FirmA] = new List<string>(),
            [FirmId.FirmB] = new List<string>()
        };
        private readonly Dictionary<uint, uint> _votes = new Dictionary<uint, uint>();
        private readonly Dictionary<FirmId, (VoteOutcome outcome, string name, FirmRole role)> _results =
            new Dictionary<FirmId, (VoteOutcome, string, FirmRole)>();

        // This player's own firm only.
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

        public float SecondsLeftOnSlide(FirmId firm) => Mathf.Max(0f, (float)((firm == FirmId.FirmB ? _endsB : _endsA) - NetworkTime.time));

        public float SecondsIntoSlide(FirmId firm)
        {
            int slide = (int)SlideOf(firm);
            return slide < 0 ? 0f : Mathf.Max(0f, SlideSeconds[slide] - SecondsLeftOnSlide(firm));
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

        [Server]
        public void ServerBeginMeeting(int day, int totalDays)
        {
            _votes.Clear();
            _results.Clear();
            foreach (FirmId firm in new[] { FirmId.FirmA, FirmId.FirmB })
            {
                _reports[firm] = BuildReport(firm, day, totalDays);
                ServerShowSlide(firm, 0);
            }

            foreach (NetworkedPlayerController player in Players())
            {
                ServerResend(player);
            }

            _fails[FirmId.FirmA].Clear();
            _fails[FirmId.FirmB].Clear();
        }

        [Server]
        public void ServerEndMeeting()
        {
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
                if (_slideA >= 0 || _slideB >= 0)
                {
                    ServerEndMeeting();
                }

                return;
            }

            ServerAdvanceIfDue(FirmId.FirmA);
            ServerAdvanceIfDue(FirmId.FirmB);
        }

        [Server]
        private void ServerAdvanceIfDue(FirmId firm)
        {
            MeetingSlide slide = SlideOf(firm);
            if (slide == MeetingSlide.None || slide == MeetingSlide.Result)
            {
                return;
            }

            bool everyoneVoted = slide == MeetingSlide.Vote && Voters(firm) > 0 && VotesIn(firm) >= Voters(firm) && SecondsIntoSlide(firm) > 3f;
            if (SecondsLeftOnSlide(firm) <= 0f || everyoneVoted)
            {
                ServerNext(firm);
            }
        }

        [Server]
        private void ServerNext(FirmId firm)
        {
            if (SlideOf(firm) == MeetingSlide.Vote)
            {
                ServerCountVotes(firm);
            }

            ServerShowSlide(firm, (int)SlideOf(firm) + 1);
        }

        [Server]
        private void ServerShowSlide(FirmId firm, int slide)
        {
            double ends = NetworkTime.time + SlideSeconds[slide];
            if (firm == FirmId.FirmB)
            {
                _endsB = ends;
                _slideB = slide;
            }
            else
            {
                _endsA = ends;
                _slideA = slide;
            }
        }

        /// <summary>The Boss can hurry the slides along, but not cut the vote short.</summary>
        [Command(requiresAuthority = false)]
        public void CmdNextSlide(NetworkConnectionToClient sender = null)
        {
            ServerNextSlide(PlayerOf(sender));
        }

        [Server]
        public void ServerNextSlide(NetworkedPlayerController player)
        {
            if (player == null || player.role != FirmRole.Boss)
            {
                return;
            }

            MeetingSlide slide = SlideOf(player.firmId);
            if (slide != MeetingSlide.None && slide < MeetingSlide.Vote && SecondsIntoSlide(player.firmId) > 0.8f)
            {
                ServerNext(player.firmId);
            }
        }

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
            if (SlideOf(player.firmId) != MeetingSlide.Vote
                || !_reports.TryGetValue(player.firmId, out MeetingReport report)
                || (candidate != 0u && !report.candidateIds.Contains(candidate)))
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

        [Server]
        private void ServerCountVotes(FirmId firm)
        {
            Dictionary<uint, int> tally = new Dictionary<uint, int>();
            uint? bossChoice = null;
            foreach (NetworkedPlayerController player in Players())
            {
                if (player.firmId != firm || !_votes.TryGetValue(player.netId, out uint choice))
                {
                    continue;
                }

                // The Boss counts double and settles ties.
                bool boss = player.role == FirmRole.Boss;
                tally.TryGetValue(choice, out int soFar);
                tally[choice] = soFar + (boss ? 2 : 1);
                if (boss)
                {
                    bossChoice = choice;
                }
            }

            uint winner = 0u;
            if (tally.Count > 0)
            {
                int most = tally.Values.Max();
                List<uint> tied = tally.Where(t => t.Value == most).Select(t => t.Key).ToList();
                winner = bossChoice.HasValue && tied.Contains(bossChoice.Value) ? bossChoice.Value : tied[UnityEngine.Random.Range(0, tied.Count)];
            }

            VoteOutcome outcome = VoteOutcome.Nobody;
            string winnerName = string.Empty;
            FirmRole winnerRole = FirmRole.Unassigned;
            if (winner != 0u
                && NetworkServer.spawned.TryGetValue(winner, out NetworkIdentity identity)
                && identity != null
                && identity.TryGetComponent(out NetworkedPlayerController chosen))
            {
                winnerName = chosen.displayName;
                winnerRole = chosen.role;
                outcome = FirmSystemsManager.Instance != null && FirmSystemsManager.Instance.ServerAssignSaboteurByVote(firm, chosen)
                    ? VoteOutcome.Chosen
                    : VoteOutcome.TooExpensive;
            }

            _results[firm] = (outcome, winnerName, winnerRole);
            foreach (NetworkedPlayerController player in Players())
            {
                if (player.firmId == firm && player.connectionToClient != null)
                {
                    TargetResult(player.connectionToClient, outcome, winnerName, winnerRole);
                }
            }
        }

        [Server]
        private MeetingReport BuildReport(FirmId firm, int day, int totalDays)
        {
            MarketManager market = MarketManager.Instance;
            FirmFinanceState mine = market.GetFirmFinance(firm);
            FirmFinanceState rival = market.GetFirmFinance(firm == FirmId.FirmA ? FirmId.FirmB : FirmId.FirmA);
            MeetingReport report = new MeetingReport
            {
                firm = firm,
                day = day,
                totalDays = totalDays,
                startWorth = mine.dayStartNetWorth,
                endWorth = mine.netWorth,
                rivalChange = rival.netWorth - rival.dayStartNetWorth,
                bestTrader = string.Empty,
                bestTicker = string.Empty,
                worstTrader = string.Empty,
                worstTicker = string.Empty,
                starName = string.Empty
            };

            // What each trade turned out to be worth by the closing bell.
            foreach (TradeRecord trade in market.TradeLog)
            {
                if (trade.firmId != firm || trade.dayNumber != day || trade.isScandalLeaked)
                {
                    continue;
                }

                float worthNow = trade.shares * market.PriceOf(trade.ticker);
                float gain = trade.isBuy ? worthNow - trade.dollarAmount : trade.dollarAmount - worthNow;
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
            List<NetworkedPlayerController> candidates = Players()
                .Where(p => p.firmId == firm && !p.isAway && p.role != FirmRole.Boss && p.role != FirmRole.Intern)
                .OrderBy(p => p.netId)
                .Take(6)
                .ToList();
            report.candidateIds = candidates.Select(p => p.netId).ToArray();
            report.candidateNames = candidates.Select(p => p.displayName).ToArray();
            report.candidateRoles = candidates.Select(p => p.role).ToArray();
            return report;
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
