using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    public enum TaskId : byte
    {
        None = 0,
        DrinkCoffee = 1,
        MakeTrade = 2,
        ReadEmail = 3,
        FlagEmail = 4,
        ThrowSomething = 5,
        PointAtSomething = 6,
        SlapSomeone = 7,
        CheckCameras = 8,
        CloseBlinds = 9,
        UseServerTerminal = 10,
        HackRival = 11,
        CheckId = 12,
        TextRivalBoss = 13,
        CafeCoffee = 14,
        SellProfit = 15,
        BuyTheDip = 16,
        OpenReport = 17,
        Dance = 18,
        ThumbsUp = 19,
        GreetReception = 20,
        UseVending = 21,
        Smoke = 22,
        PlaceBet = 23,
        BuyTool = 24,
        ScanEmail = 25,
        FixSomething = 26,

        // Double Agents only.
        MoleOpenDoor = 27,
        MoleFire = 28,
        MoleVirus = 29,
        MoleLoseMoney = 30,
        MoleFrame = 31
    }

    /// <summary>
    /// A few small errands per day, chosen for the player's job. Each pays a little and gives people a reason to
    /// move around, which makes it harder to tell who is up to something. Only the player can see their own list.
    /// </summary>
    public class PlayerTasks : NetworkBehaviour
    {
        public const int PayPerTask = 250;
        public const int BonusForAll = 500;
        private const int TasksPerDay = 3;
        public const int MissionPay = 1500;

        private static readonly TaskId[] Missions = { TaskId.MoleOpenDoor, TaskId.MoleFire, TaskId.MoleVirus, TaskId.MoleLoseMoney, TaskId.MoleFrame, TaskId.TextRivalBoss };

        private static readonly TaskId[] Everybody =
        {
            TaskId.DrinkCoffee, TaskId.CafeCoffee, TaskId.ThrowSomething, TaskId.PointAtSomething, TaskId.Dance, TaskId.ThumbsUp,
            TaskId.GreetReception, TaskId.UseVending, TaskId.Smoke, TaskId.CheckCameras
        };

        private static readonly TaskId[] ForAnalyst = { TaskId.MakeTrade, TaskId.SellProfit, TaskId.BuyTheDip, TaskId.ReadEmail, TaskId.FlagEmail, TaskId.OpenReport };
        private static readonly TaskId[] ForBoss = { TaskId.SlapSomeone, TaskId.CloseBlinds, TaskId.PlaceBet, TaskId.BuyTool, TaskId.ReadEmail, TaskId.ScanEmail };
        private static readonly TaskId[] ForIt = { TaskId.UseServerTerminal, TaskId.HackRival, TaskId.ScanEmail, TaskId.MakeTrade, TaskId.ReadEmail };
        private static readonly TaskId[] ForIntern = { TaskId.CheckId };

        // syncMode is Owner on the prefab: other players never receive these.
        private readonly SyncList<byte> _tasks = new SyncList<byte>();

        [SyncVar] private int _doneMask;

        public int Count => _tasks.Count;

        public TaskId TaskAt(int index) => (TaskId)_tasks[index];

        public bool IsDone(int index) => (_doneMask & (1 << index)) != 0;

        public override void OnStartServer()
        {
            base.OnStartServer();
            if (MatchLoopManager.Instance != null && MatchLoopManager.Instance.currentPhase == MatchPhase.Workday)
            {
                ServerAssign();
            }
        }

        /// <summary>New lists for everyone at the start of a workday.</summary>
        public static void ServerAssignAll()
        {
            foreach (NetworkIdentity identity in NetworkServer.spawned.Values)
            {
                if (identity != null && identity.TryGetComponent(out PlayerTasks tasks))
                {
                    tasks.ServerAssign();
                }
            }
        }

        // Shuffled decks. A task only comes back once the whole deck has been played, also across matches.
        private readonly List<TaskId> _jobDeck = new List<TaskId>();
        private readonly List<TaskId> _deck = new List<TaskId>();
        private readonly List<TaskId> _missionDeck = new List<TaskId>();

        /// <summary>A Double Agent's order for the day.</summary>
        public static bool IsMission(TaskId task) => System.Array.IndexOf(Missions, task) >= 0;

        private static TaskId[] JobTasks(FirmRole role)
        {
            return role switch
            {
                FirmRole.Boss => ForBoss,
                FirmRole.ITHacker => ForIt,
                FirmRole.Intern => ForIntern,
                _ => ForAnalyst
            };
        }

        private static TaskId Draw(TaskId[] all, List<TaskId> deck)
        {
            deck.RemoveAll(t => System.Array.IndexOf(all, t) < 0);
            if (deck.Count == 0)
            {
                deck.AddRange(all);
            }

            int pick = Random.Range(0, deck.Count);
            TaskId task = deck[pick];
            deck.RemoveAt(pick);
            return task;
        }

        [Server]
        public void ServerAssign()
        {
            if (!TryGetComponent(out NetworkedPlayerController player))
            {
                return;
            }

            _tasks.Clear();
            _doneMask = 0;
            if (DayEventManager.InBattle)
            {
                return; // One job today, and everybody has it.
            }

            // One that belongs to the job, the rest anything.
            List<TaskId> today = new List<TaskId> { Draw(JobTasks(player.role), _jobDeck) };
            while (today.Count < TasksPerDay)
            {
                TaskId next = JobTasks(player.role).Length > 1 && Random.value < 0.5f ? Draw(JobTasks(player.role), _jobDeck) : Draw(Everybody, _deck);
                if (!today.Contains(next))
                {
                    today.Add(next);
                }
            }

            foreach (TaskId task in today)
            {
                _tasks.Add((byte)task);
            }

            if (SecretRoleManager.Instance != null
                && SecretRoleManager.Instance.ServerTryGetAllegiance(player.netId, out SecretAllegiance secret)
                && (secret.isDoubleAgent || secret.isDoubleDoubleAgent))
            {
                _tasks.Add((byte)Draw(Missions, _missionDeck));
            }
        }

        /// <summary>Safe to call from anywhere on the host: ignored when the player doesn't have that task.</summary>
        public static void Done(NetworkedPlayerController player, TaskId task)
        {
            if (NetworkServer.active && player != null && player.TryGetComponent(out PlayerTasks tasks))
            {
                tasks.ServerComplete(task);
            }
        }

        [Server]
        private void ServerComplete(TaskId task)
        {
            for (int i = 0; i < _tasks.Count; i++)
            {
                if ((TaskId)_tasks[i] != task || IsDone(i))
                {
                    continue;
                }

                _doneMask |= 1 << i;
                NetworkedPlayerController player = GetComponent<NetworkedPlayerController>();
                if (IsMission(task))
                {
                    ServerCompleteMission(player);
                    return;
                }

                bool all = (_doneMask & ((1 << TasksPerDay) - 1)) == (1 << TasksPerDay) - 1;
                player.careerEarnings += PayPerTask + (all ? BonusForAll : 0);
                if (all && player.connectionToClient != null)
                {
                    player.TargetTradeFeedback(player.connectionToClient, true, $"All tasks done! +${PayPerTask + BonusForAll:N0}");
                }

                return;
            }
        }

        /// <summary>Pays the mole, and opens their office's books to the firm they really work for.</summary>
        [Server]
        private static void ServerCompleteMission(NetworkedPlayerController mole)
        {
            mole.careerEarnings += MissionPay;
            MarketManager.Instance?.ServerRevealRivalTo(mole.firmId == FirmId.FirmA ? FirmId.FirmB : FirmId.FirmA);
            if (mole.connectionToClient != null)
            {
                mole.TargetTradeFeedback(mole.connectionToClient, true, $"Mission done. +${MissionPay:N0}, and your real firm can see this one's money for a minute.");
            }
        }

        /// <summary>Opening the inbox only happens on the player's own screen, so they report it.</summary>
        [Command]
        public void CmdReadEmail()
        {
            if (TryGetComponent(out NetworkedPlayerController player) && player.isSeatedAtDesk)
            {
                ServerComplete(TaskId.ReadEmail);
            }
        }

        public static string TitleOf(TaskId task)
        {
            return task switch
            {
                TaskId.DrinkCoffee => "Drink a coffee",
                TaskId.MakeTrade => "Make a trade",
                TaskId.ReadEmail => "Read your email",
                TaskId.FlagEmail => "Flag a weird email",
                TaskId.ThrowSomething => "Hit someone with a throw",
                TaskId.PointAtSomething => "Point dramatically",
                TaskId.SlapSomeone => "Motivate someone",
                TaskId.CheckCameras => "Check the cameras",
                TaskId.CloseBlinds => "Close your blinds",
                TaskId.UseServerTerminal => "Log in to the servers",
                TaskId.HackRival => "Hack the rivals",
                TaskId.CheckId => "Check someone's ID",
                TaskId.TextRivalBoss => "Text your real boss",
                TaskId.CafeCoffee => "Get a fancy café coffee",
                TaskId.SellProfit => "Sell at a profit",
                TaskId.BuyTheDip => "Buy the dip",
                TaskId.OpenReport => "Open a real report",
                TaskId.Dance => "Dance at work",
                TaskId.ThumbsUp => "Give a thumbs up",
                TaskId.GreetReception => "Say hi to reception",
                TaskId.UseVending => "Buy from a vending machine",
                TaskId.Smoke => "Take a smoke break",
                TaskId.PlaceBet => "Place a call or a put",
                TaskId.BuyTool => "Buy from the tool closet",
                TaskId.ScanEmail => "Scan an email",
                TaskId.FixSomething => "Fix something broken",
                TaskId.MoleOpenDoor => "SECRET: unlock the back door",
                TaskId.MoleFire => "SECRET: burn something here",
                TaskId.MoleVirus => "SECRET: open a fake link",
                TaskId.MoleLoseMoney => "SECRET: lose $400 on a trade",
                TaskId.MoleFrame => "SECRET: get an honest one fired",
                _ => string.Empty
            };
        }

        public static string HintFor(TaskId task)
        {
            return task switch
            {
                TaskId.DrinkCoffee => "Breakroom machine, then R to drink",
                TaskId.MakeTrade => "Sit at a computer and buy or sell",
                TaskId.ReadEmail => "Open Email.exe on a desk computer",
                TaskId.FlagEmail => "Send a suspicious one to IT",
                TaskId.ThrowSomething => "Right click throws what you hold",
                TaskId.PointAtSomething => "Hold middle mouse",
                TaskId.SlapSomeone => "Press F next to them",
                TaskId.CheckCameras => "The monitors in the Boss's office",
                TaskId.CloseBlinds => "On the glass wall of your office",
                TaskId.UseServerTerminal => "The computer in the server room",
                TaskId.HackRival => "From the server room computer",
                TaskId.CheckId => "Press E on anyone in your office",
                TaskId.TextRivalBoss => "Burner phone, B. Don't be seen",
                TaskId.CafeCoffee => "The machine in the lobby",
                TaskId.SellProfit => "Sell shares you bought cheaper",
                TaskId.BuyTheDip => "Buy $1k or more at the bottom of a swing",
                TaskId.OpenReport => "Click a link in Email.exe. Check it first",
                TaskId.Dance => "Hold T",
                TaskId.ThumbsUp => "Hold T",
                TaskId.GreetReception => "Your own receptionist, in the lobby",
                TaskId.UseVending => "In the lobby, with your own pay",
                TaskId.Smoke => "Cigarettes, a lighter, then R",
                TaskId.PlaceBet => "Bets.exe on your computer",
                TaskId.BuyTool => "In your office",
                TaskId.ScanEmail => "The computer in the server room",
                TaskId.FixSomething => "Power, fires or computers",
                TaskId.MoleOpenDoor => "In the back room, from inside",
                TaskId.MoleFire => "Find a lighter. Bins burn nicely",
                TaskId.MoleVirus => "Look for a misspelled address",
                TaskId.MoleLoseMoney => "Buy the top, sell the bottom",
                TaskId.MoleFrame => "Blame somebody in the meeting",
                _ => string.Empty
            };
        }
    }
}
