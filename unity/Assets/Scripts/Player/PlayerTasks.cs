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
        TextRivalBoss = 13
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

        private static readonly TaskId[] ForAnalyst = { TaskId.MakeTrade, TaskId.ReadEmail, TaskId.DrinkCoffee, TaskId.FlagEmail, TaskId.ThrowSomething, TaskId.PointAtSomething };
        private static readonly TaskId[] ForBoss = { TaskId.SlapSomeone, TaskId.CheckCameras, TaskId.CloseBlinds, TaskId.MakeTrade, TaskId.PointAtSomething, TaskId.DrinkCoffee };
        private static readonly TaskId[] ForIt = { TaskId.UseServerTerminal, TaskId.HackRival, TaskId.DrinkCoffee, TaskId.ThrowSomething, TaskId.PointAtSomething };
        private static readonly TaskId[] ForIntern = { TaskId.CheckId, TaskId.DrinkCoffee, TaskId.PointAtSomething, TaskId.ThrowSomething };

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

        [Server]
        public void ServerAssign()
        {
            if (!TryGetComponent(out NetworkedPlayerController player))
            {
                return;
            }

            List<TaskId> pool = new List<TaskId>(player.role switch
            {
                FirmRole.Boss => ForBoss,
                FirmRole.ITHacker => ForIt,
                FirmRole.Intern => ForIntern,
                _ => ForAnalyst
            });

            _tasks.Clear();
            _doneMask = 0;
            // The first of each list is the core of the job, so it is always there.
            _tasks.Add((byte)pool[0]);
            pool.RemoveAt(0);
            while (_tasks.Count < TasksPerDay && pool.Count > 0)
            {
                int pick = Random.Range(0, pool.Count);
                _tasks.Add((byte)pool[pick]);
                pool.RemoveAt(pick);
            }

            if (SecretRoleManager.Instance != null
                && SecretRoleManager.Instance.ServerTryGetAllegiance(player.netId, out SecretAllegiance secret)
                && (secret.isDoubleAgent || secret.isDoubleDoubleAgent))
            {
                _tasks.Add((byte)TaskId.TextRivalBoss);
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
                bool all = _doneMask == (1 << _tasks.Count) - 1;
                player.careerEarnings += PayPerTask + (all ? BonusForAll : 0);
                if (all && player.connectionToClient != null)
                {
                    player.TargetTradeFeedback(player.connectionToClient, true, $"All tasks done! +${PayPerTask + BonusForAll:N0}");
                }

                return;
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
                TaskId.CheckCameras => "The monitor in your office",
                TaskId.CloseBlinds => "On the glass wall of your office",
                TaskId.UseServerTerminal => "The computer in the server room",
                TaskId.HackRival => "From the server room computer",
                TaskId.CheckId => "Press E on anyone in your office",
                TaskId.TextRivalBoss => "Burner phone, B. Don't be seen",
                _ => string.Empty
            };
        }
    }
}
