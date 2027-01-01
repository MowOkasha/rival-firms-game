using System.Collections.Generic;
using System.Linq;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    public enum DayEvent : byte
    {
        None = 0,
        BonkDay = 1,
        WetFloor = 2,
        BigHeads = 3,
        TinyBosses = 4,
        EveryoneIsDave = 5,
        CoffeeLeak = 6,
        MarketMadness = 8,
        FreeStuff = 9,
        SlapDay = 10,
        Dodgeball = 11,
        OpenDay = 12,
        HotDesks = 13,
        DanceOrDrop = 14
    }

    /// <summary>
    /// One stupid thing per day. The host draws from a shuffled deck that carries on into the next match, so nothing
    /// repeats until all of them have happened. Other code only asks <see cref="Is"/>.
    /// </summary>
    public partial class DayEventManager : NetworkBehaviour
    {
        public const float AlarmSeconds = 6f;
        public const float FloorSeconds = 3f;

        public static DayEventManager Instance { get; private set; }

        [SyncVar] private DayEvent _today;
        [SyncVar] private double _alarmEnds;

        private readonly List<DayEvent> _deck = new List<DayEvent>();
        private readonly Dictionary<uint, double> _dancedAt = new Dictionary<uint, double>();
        private float _next;
        private bool _ringing;

        /// <summary>For tests and hosts who want a favourite: used once, then the deck takes over again.</summary>
        public static DayEvent ForceNext;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            ForceNext = DayEvent.None;
        }

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public static DayEvent Today
        {
            get
            {
                MatchLoopManager match = MatchLoopManager.Instance;
                return Instance != null && match != null && (match.currentPhase == MatchPhase.Workday || match.currentPhase == MatchPhase.Boardroom) ? Instance._today : DayEvent.None;
            }
        }

        private static bool Working => MatchLoopManager.Instance != null && MatchLoopManager.Instance.currentPhase == MatchPhase.Workday;

        /// <summary>Is this today's event? Meetings count, so heads stay big on the slides.</summary>
        public static bool Is(DayEvent what) => what != DayEvent.None && Today == what;

        /// <summary>Seconds left to start dancing, or 0.</summary>
        public static float AlarmLeft => Is(DayEvent.DanceOrDrop) && Working ? Mathf.Max(0f, (float)(Instance._alarmEnds - NetworkTime.time)) : 0f;

        public static float SpeedFactor => Is(DayEvent.CoffeeLeak) ? 1.6f : 1f;

        public static (string title, string line) Describe(DayEvent what)
        {
            return what switch
            {
                DayEvent.BonkDay => ("BONK DAY", "No work today. Two teams, one lobby. First to win two rounds gets $10,000."),
                DayEvent.WetFloor => ("WET FLOOR DAY", "The cleaner used butter. Good luck stopping."),
                DayEvent.BigHeads => ("BIG HEAD DAY", "HR said we need bigger thinkers."),
                DayEvent.TinyBosses => ("TINY BOSS DAY", "The Bosses shrank in the wash. Their slaps did not."),
                DayEvent.EveryoneIsDave => ("EVERYONE IS DAVE", "Same clothes. Same name. Who are you? Dave."),
                DayEvent.CoffeeLeak => ("COFFEE LEAK", "It's in the water. It's in the air. You are very fast."),
                DayEvent.MarketMadness => ("MARKET MADNESS", "Prices have lost their minds. Dips everywhere. Peaks everywhere."),
                DayEvent.FreeStuff => ("FREE STUFF DAY", "The vending machines are broken. Everything in them is free."),
                DayEvent.SlapDay => ("SLAP DAY", "Today everybody is management. F to slap."),
                DayEvent.Dodgeball => ("DODGEBALL DAY", "Somebody spilled the wrenches. Right click to throw."),
                DayEvent.OpenDay => ("OPEN DAY", "All doors are open and visitors are welcome. Nobody can be thrown out."),
                DayEvent.HotDesks => ("HOT DESK DAY", "The chairs throw everybody out now and then. It's good for teamwork."),
                DayEvent.DanceOrDrop => ("DANCE OR DROP", "When the alarm goes, dance (hold T). Or hit the floor."),
                _ => (string.Empty, string.Empty)
            };
        }

        // ------------------------------------------------------------------
        // Host
        // ------------------------------------------------------------------

        [Server]
        public void ServerNewDay()
        {
            ServerCleanUp();
            if (ForceNext != DayEvent.None)
            {
                _today = ForceNext;
                ForceNext = DayEvent.None;
            }
            else
            {
                if (_deck.Count == 0)
                {
                    _deck.AddRange(((DayEvent[])System.Enum.GetValues(typeof(DayEvent))).Where(e => e != DayEvent.None && e != _today));
                }

                int pick = Random.Range(0, _deck.Count);
                if (_deck[pick] == DayEvent.BonkDay && !ServerCanBattle() && _deck.Count > 1)
                {
                    // Nobody to fight. It stays in the deck for when there is.
                    pick = (pick + 1) % _deck.Count;
                }

                _today = _deck[pick];
                _deck.RemoveAt(pick);
            }

            if (_today == DayEvent.BonkDay && !ServerCanBattle())
            {
                _today = DayEvent.BigHeads;
            }

            _ringing = false;
            _alarmEnds = 0d;
            _next = Time.time + 30f;
            _dancedAt.Clear();
            switch (_today)
            {
                case DayEvent.BonkDay:
                    ServerStartBattle();
                    break;
                case DayEvent.OpenDay:
                    foreach (OfficeDoor door in FindObjectsByType<OfficeDoor>())
                    {
                        door.isLocked = false;
                        door.isOpen = true;
                    }

                    break;
            }
        }

        [Server]
        private void ServerCleanUp()
        {
            if (_today == DayEvent.BonkDay)
            {
                ServerDayIsOver();
            }
            else if (_today == DayEvent.OpenDay)
            {
                foreach (OfficeDoor door in FindObjectsByType<OfficeDoor>())
                {
                    door.SetLocked(door.backdoorAlarmFirm != FirmId.None);
                    door.isOpen = false;
                }
            }
        }

        private static IEnumerable<NetworkedPlayerController> Everyone()
        {
            return NetworkServer.spawned.Values.Where(i => i != null).Select(i => i.GetComponent<NetworkedPlayerController>()).Where(p => p != null && !p.isAway).ToList();
        }

        private void Update()
        {
            if (!isServer || !Working)
            {
                return;
            }

            if (_today == DayEvent.BonkDay)
            {
                ServerRunBattle();
                return;
            }

            if (_ringing && NetworkTime.time >= _alarmEnds)
            {
                _ringing = false;
                ServerDropTheLazy();
            }

            if (Time.time < _next)
            {
                return;
            }

            switch (_today)
            {
                case DayEvent.HotDesks:
                    _next = Time.time + Random.Range(32f, 50f);
                    foreach (NetworkedPlayerController player in Everyone().Where(p => p.isSeatedAtDesk))
                    {
                        Vector3 away = -player.transform.forward * 7f + Vector3.up * 3f;
                        ServerEject(player, away);
                    }

                    break;
                case DayEvent.DanceOrDrop:
                    _next = Time.time + Random.Range(45f, 65f);
                    _ringing = true;
                    _alarmEnds = NetworkTime.time + AlarmSeconds;
                    GameplaySfxManager.Instance?.RpcPlayClosingBell();
                    break;
                default:
                    _next = float.MaxValue;
                    break;
            }
        }

        [Server]
        public static void ServerEject(NetworkedPlayerController player, Vector3 push)
        {
            player.isSeatedAtDesk = false;
            ServerPush(player, push, eject: true);
        }

        /// <summary>Sends somebody flying, whoever controls them.</summary>
        [Server]
        public static void ServerPush(NetworkedPlayerController player, Vector3 push, bool eject = false)
        {
            player.Bot?.Push(push);
            if (Instance != null && !player.isBot && player.connectionToClient != null)
            {
                Instance.TargetPush(player.connectionToClient, push, eject);
            }
        }

        [TargetRpc]
        private void TargetPush(NetworkConnectionToClient target, Vector3 push, bool eject)
        {
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            if (local == null)
            {
                return;
            }

            if (eject && local.IsSeatedLocally)
            {
                local.ExitSeatedComputerMode();
            }

            local.ApplyExternalImpulse(push);
            local.AddCameraTrauma(0.5f);
        }

        [Server]
        public void ServerNoteDance(NetworkedPlayerController player)
        {
            _dancedAt[player.netId] = NetworkTime.time;
        }

        [Server]
        private void ServerDropTheLazy()
        {
            foreach (NetworkedPlayerController player in Everyone())
            {
                bool danced = _dancedAt.TryGetValue(player.netId, out double when) && NetworkTime.time - when < AlarmSeconds + 1f;
                if (!danced && player.TryGetComponent(out BonkIdentityController bonk) && !bonk.isKnockedOut)
                {
                    ServerEject(player, Vector3.zero);
                    bonk.ServerDaze(FloorSeconds);
                }
            }
        }
    }
}
