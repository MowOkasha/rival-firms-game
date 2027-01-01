using System.Collections.Generic;
using System.Linq;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Fills empty seats with bots while people wait for the game to start, keeps the jobs sensible, and gives a bot's
    /// seat to anyone real who turns up. Only does anything on the host.
    /// </summary>
    public class BotManager : MonoBehaviour
    {
        private const string SizeKey = "bots.teamSize";
        private const string SkillKey = "bots.skill";
        private const string SceneName = "AcrossTheHall";

        private static readonly string[] Names =
        {
            "Brenda", "Kyle", "Deborah", "Todd", "Priya", "Gary", "Chad", "Mei", "Oswald", "Fatima", "Greg", "Ingrid", "Hank", "Yusuf", "Carol", "Dmitri"
        };

        private static readonly List<NetworkedPlayerController> Cast = new List<NetworkedPlayerController>();

        private readonly List<BotBrain> _brains = new List<BotBrain>();
        private float _nextCheck;
        private float _nextCast;
        private int _baseLimit;

        public static BotManager Instance { get; private set; }

        /// <summary>Everybody in the building, refreshed a few times a second.</summary>
        public static IReadOnlyList<NetworkedPlayerController> Everyone => Cast;

        public static int BotCount => Instance != null ? Instance._brains.Count : 0;

        public IReadOnlyList<BotBrain> Brains => _brains;

        /// <summary>Bots top each firm up to this many. Zero means no bots.</summary>
        public static int TeamSize
        {
            get => PlayerPrefs.GetInt(SizeKey, 3);
            set => PlayerPrefs.SetInt(SizeKey, Mathf.Clamp(value, 0, 6));
        }

        public static BotSkill Skill
        {
            get => (BotSkill)Mathf.Clamp(PlayerPrefs.GetInt(SkillKey, (int)BotSkill.Hard), 0, 2);
            set
            {
                PlayerPrefs.SetInt(SkillKey, (int)value);
                if (Instance != null)
                {
                    foreach (BotBrain brain in Instance._brains)
                    {
                        brain.SetSkill(value);
                    }
                }
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            Cast.Clear();
            Diary.Clear();
        }

        private void Awake()
        {
            Instance = this;
        }

        public void ServerBegin()
        {
            _brains.Clear();
            Cast.Clear();
            _baseLimit = NetworkServer.maxConnections;
            BotNav.Clear();
        }

        public void ServerEnd()
        {
            _brains.Clear();
            Cast.Clear();
            BotNav.Clear();
        }

        private static readonly Dictionary<uint, int> BonkDays = new Dictionary<uint, int>();

        private static int Today => MatchLoopManager.Instance != null ? MatchLoopManager.Instance.currentDay : 0;

        /// <summary>Once a day is funny. Twice is bullying.</summary>
        public static bool WasBonkedToday(NetworkedPlayerController player) => BonkDays.TryGetValue(player.netId, out int day) && day == Today;

        public static void NoteBonk(NetworkedPlayerController victim) => BonkDays[victim.netId] = Today;

        /// <summary>The last few hundred things bots said and did, for tuning them.</summary>
        public static readonly List<string> Diary = new List<string>();

        public static void Log(string line)
        {
            if (Diary.Count > 600)
            {
                Diary.RemoveRange(0, 200);
            }

            MatchLoopManager match = MatchLoopManager.Instance;
            Diary.Add(match != null ? $"d{match.currentDay} {match.phaseTimeRemaining:F0}s {line}" : line);
        }

        public static int PeopleIn(FirmId firm)
        {
            return NetworkServer.connections.Values.Count(c => !(c is BotConnection)
                && c.identity != null
                && c.identity.TryGetComponent(out NetworkedPlayerController player)
                && player.firmId == firm);
        }

        public static bool IsBotWithin(Bounds bounds, float reach)
        {
            if (!NetworkServer.active || Instance == null)
            {
                return false;
            }

            foreach (BotBrain brain in Instance._brains)
            {
                Vector3 middle = brain.transform.position + Vector3.up;
                if ((bounds.ClosestPoint(middle) - middle).sqrMagnitude < reach * reach)
                {
                    return true;
                }
            }

            return false;
        }

        private void Update()
        {
            if (!NetworkServer.active)
            {
                return;
            }

            if (Time.unscaledTime >= _nextCast)
            {
                _nextCast = Time.unscaledTime + 0.25f;
                RefreshCast();
            }

            if (Time.unscaledTime < _nextCheck || MatchLoopManager.Instance == null)
            {
                return;
            }

            _nextCheck = Time.unscaledTime + 0.35f;
            if (MatchLoopManager.Instance.currentPhase == MatchPhase.Lobby && NetworkedPlayerController.LocalPlayer != null && CanHaveBots())
            {
                KeepFull(FirmId.FirmA);
                KeepFull(FirmId.FirmB);
                SortOutJobs(FirmId.FirmA);
                SortOutJobs(FirmId.FirmB);
            }
        }

        /// <summary>The day is starting, so everyone still missing turns up at once.</summary>
        public void ServerFillNow()
        {
            RefreshCast();
            if (!CanHaveBots())
            {
                return;
            }

            for (int i = 0; i < 12; i++)
            {
                KeepFull(FirmId.FirmA);
                KeepFull(FirmId.FirmB);
                SortOutJobs(FirmId.FirmA);
                SortOutJobs(FirmId.FirmB);
            }

            BonkDays.Clear();
            foreach (BotBrain brain in _brains)
            {
                brain.StartAfresh();
            }
        }

        private static void RefreshCast()
        {
            Cast.Clear();
            foreach (NetworkIdentity identity in NetworkServer.spawned.Values)
            {
                if (identity != null && identity.TryGetComponent(out NetworkedPlayerController player))
                {
                    Cast.Add(player);
                }
            }
        }

        private static bool CanHaveBots()
        {
            if (TeamSize == 0 && BotCount == 0)
            {
                return false;
            }

            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != SceneName)
            {
                return false;
            }

            if (!BotNav.Ready)
            {
                BotNav.Build();
            }

            return BotNav.Ready;
        }

        /// <summary>One bot in or out at a time, so they wander in like people do.</summary>
        private void KeepFull(FirmId firm)
        {
            int wanted = Mathf.Max(0, TeamSize - PeopleIn(firm));
            List<BotBrain> here = _brains.Where(b => b.Me.firmId == firm).ToList();
            if (here.Count < wanted)
            {
                ServerAddBot(firm);
            }
            else if (here.Count > wanted)
            {
                ServerRemoveBot(here.OrderBy(b => b.Me.role == FirmRole.Boss ? 2 : b.Me.role == FirmRole.ITHacker ? 1 : 0).ThenBy(b => b.Me.hiredFrom != FirmId.None ? 1 : 0).First());
            }
        }

        /// <summary>A Boss and an IT in every firm, and never a bot giving orders to a person.</summary>
        private static void SortOutJobs(FirmId firm)
        {
            List<NetworkedPlayerController> staff = Cast.Where(p => p != null && p.firmId == firm && !p.isAway).ToList();
            List<NetworkedPlayerController> people = staff.Where(p => !p.isBot).ToList();
            NetworkedPlayerController boss = staff.FirstOrDefault(p => p.role == FirmRole.Boss);
            if (boss != null && boss.isBot && people.Count > 0)
            {
                (people[0].role, boss.role) = (FirmRole.Boss, people[0].role);
            }
            else if (boss == null && staff.Count > 0)
            {
                (people.Count > 0 ? people[0] : staff[0]).role = FirmRole.Boss;
            }

            if (staff.Count > 1 && staff.Count(p => p.role == FirmRole.ITHacker) < NetworkedPlayerController.ITNeeded(staff.Count))
            {
                NetworkedPlayerController spare = staff.Where(p => p.role == FirmRole.Analyst).OrderByDescending(p => p.isBot).FirstOrDefault();
                if (spare != null)
                {
                    spare.role = FirmRole.ITHacker;
                }
            }
        }

        public BotBrain ServerAddBot(FirmId firm)
        {
            string prefix = $"Spawn_{firm}_";
            Transform[] spawns = NetworkManager.startPositions.Where(t => t != null && t.name.StartsWith(prefix, System.StringComparison.Ordinal)).ToArray();
            if (spawns.Length == 0)
            {
                spawns = FindObjectsByType<Transform>().Where(t => t.name.StartsWith(prefix, System.StringComparison.Ordinal)).ToArray();
            }

            Transform spawn = spawns.OrderByDescending(s => Cast.Where(p => p != null).Select(p => (p.transform.position - s.position).sqrMagnitude).DefaultIfEmpty(0f).Min()).First();
            GameObject body = Instantiate(NetworkManager.singleton.playerPrefab, spawn.position, spawn.rotation);
            NetworkedPlayerController player = body.GetComponent<NetworkedPlayerController>();
            string called = Names.Where(n => Cast.All(p => p == null || p.displayName != n)).OrderBy(_ => Random.value).FirstOrDefault() ?? "Temp";
            body.name = $"Bot {called}";
            player.firmId = firm;
            player.role = Cast.Any(p => p != null && p.firmId == firm && p.role == FirmRole.Boss)
                ? Cast.Any(p => p != null && p.firmId == firm && p.role == FirmRole.ITHacker) ? FirmRole.Analyst : FirmRole.ITHacker
                : FirmRole.Boss;
            player.displayName = called;
            player.isBot = true;

            // People report their own position. A bot's comes from here.
            if (body.TryGetComponent(out NetworkTransformBase movement))
            {
                movement.syncDirection = SyncDirection.ServerToClient;
            }

            player.Bot = body.AddComponent<BotBody>();
            body.AddComponent<BotSenses>();
            BotBrain brain = body.AddComponent<BotBrain>();
            brain.SetSkill(Skill);

            BotConnection connection = new BotConnection();
            NetworkServer.AddConnection(connection);
            NetworkServer.AddPlayerForConnection(connection, body);
            _brains.Add(brain);
            NetworkServer.maxConnections = _baseLimit + _brains.Count;
            RefreshCast();
            return brain;
        }

        public void ServerRemoveBot(BotBrain brain)
        {
            _brains.Remove(brain);
            NetworkConnectionToClient connection = brain.Me.connectionToClient;
            NetworkServer.SetClientNotReady(connection);
            NetworkServer.RemovePlayerForConnection(connection, RemovePlayerOptions.Destroy);
            Forget(connection);
            RefreshCast();
        }

        private void Forget(NetworkConnectionToClient connection)
        {
            NetworkServer.RemoveConnection(connection.connectionId);
            MarketManager.Instance?.ServerForgetConnection(connection.connectionId);
            FirmSystemsManager.Instance?.ServerForgetConnection(connection.connectionId);
            NetworkServer.maxConnections = _baseLimit + _brains.Count;
        }

        /// <summary>
        /// Joining a running match means taking over from a bot: its job, pay, items and any secrets. The newcomer gets
        /// the Boss's chair if no person has it yet.
        /// </summary>
        public bool ServerTryGiveSeat(NetworkConnectionToClient newcomer)
        {
            MatchPhase phase = MatchLoopManager.Instance != null ? MatchLoopManager.Instance.currentPhase : MatchPhase.Lobby;
            if (_brains.Count == 0 || (phase != MatchPhase.Workday && phase != MatchPhase.Boardroom))
            {
                return false;
            }

            BotBrain chosen = _brains
                .OrderBy(b => PeopleIn(b.Me.firmId))
                .ThenBy(b => b.Me.role == FirmRole.Boss ? 0 : b.Me.role == FirmRole.Intern ? 2 : 1)
                .ThenBy(b => b.Body.IsDown)
                .First();
            NetworkedPlayerController player = chosen.Me;
            string was = player.displayName;
            NetworkConnectionToClient old = player.connectionToClient;
            _brains.Remove(chosen);
            chosen.Retire();
            NetworkServer.SetClientNotReady(old);
            NetworkServer.RemovePlayerForConnection(old, RemovePlayerOptions.KeepActive);
            Forget(old);

            player.isBot = false;
            player.Bot = null;
            if (player.TryGetComponent(out NetworkTransformBase movement))
            {
                movement.syncDirection = SyncDirection.ClientToServer;
                movement.ResetState();
            }

            NetworkServer.AddPlayerForConnection(newcomer, player.gameObject);
            player.ServerWelcomeBack();
            Debug.Log($"[BotManager] A player took over from {was} ({player.firmId}, {player.role}).");
            return true;
        }
    }
}
