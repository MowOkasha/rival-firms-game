using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    public enum HackPhase : byte
    {
        Idle = 0,

        /// <summary>Breaking in, against the clock or against the rivals' IT.</summary>
        Breaching = 1,

        /// <summary>In. The rivals' mail and books are open.</summary>
        Connected = 2,

        /// <summary>Fighting off somebody else's hack.</summary>
        Defending = 3
    }

    /// <summary>
    /// The hacking duel. Starting a hack warns the whole rival firm at once. If their IT sits down in time, both play
    /// the same code-matching game and push one meter back and forth. The winner sees the loser's money for a minute,
    /// and a caught hacker also costs their firm a fine and its connection. The host runs all of it, so neither side
    /// can fake a win, and each player is only ever sent their own codes.
    /// </summary>
    public class HackSessionController : NetworkBehaviour
    {
        public const float DuelSeconds = 40f;
        public const float AccessSeconds = 30f;
        public const float LockoutSeconds = 45f;
        public const float RestSeconds = 30f;
        public const float CaughtFine = 5000f;
        public const int Choices = 4;
        private const float StartMeter = 0.45f;
        private const float FirewallStartMeter = 0.25f;
        private const float Push = 0.07f;
        private const float Slip = 0.05f;
        private const double PickDelay = 0.25d;
        private const double WrongDelay = 1d;
        private const float MaxTerminalDistance = 4f;

        private static readonly string[] HexCodes =
        {
            "0x7F", "0xA4", "0x3C", "0xE9", "0x5B", "0x92", "0xD1", "0x4E", "0xC8", "0x1A", "0x7A", "0xF7", "0x4A", "0xC3", "0x9E", "0xB5"
        };

        private class Duel
        {
            public HackSessionController attacker;
            public HackSessionController defender;
            public FirmId target;
            public float meter;
            public double endsAt;
        }

        // Host only.
        private static readonly List<Duel> Duels = new List<Duel>();
        private static readonly Dictionary<FirmId, double> OfflineUntil = new Dictionary<FirmId, double>();
        private Duel _duel;
        private double _accessEnds;
        private double _nextPick;
        private ServerTerminalInteractable _terminal;
        private NetworkedPlayerController _player;
        private FirmId _inside = FirmId.None;

        // This player's own screen.
        public HackPhase Phase { get; private set; }

        /// <summary>How close the attacker is to getting in, 0 to 1.</summary>
        public float Meter { get; private set; }
        public bool HasOpponent { get; private set; }
        public float SecondsLeft => Mathf.Max(0f, _localEnds - Time.time);
        public string TargetCode { get; private set; } = string.Empty;
        public string[] Options { get; private set; } = new string[Choices];
        public float FrozenUntil { get; private set; }
        private float _localEnds;

        /// <summary>Host: the firm whose network this player is inside, or None.</summary>
        public FirmId ServerBreachedFirm => _inside;

        /// <summary>Host: hacking, inside or defending.</summary>
        public bool ServerIsBusy => _duel != null || _inside != FirmId.None;

        public bool ServerIsDefending => _duel != null && _duel.defender == this;

        /// <summary>Host: which button on this player's own screen is right.</summary>
        public int ServerCorrectOption { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Duels.Clear();
            OfflineUntil.Clear();
        }

        /// <summary>The IT Hacker, or the Boss while the firm has nobody in IT.</summary>
        public static bool ActsAsIT(NetworkedPlayerController player)
        {
            if (player == null || player.role == FirmRole.ITHacker)
            {
                return player != null;
            }

            if (player.role != FirmRole.Boss)
            {
                return false;
            }

            foreach (NetworkIdentity identity in (NetworkServer.active ? NetworkServer.spawned : NetworkClient.spawned).Values)
            {
                if (identity != null && identity.TryGetComponent(out NetworkedPlayerController other)
                    && other.firmId == player.firmId && other.role == FirmRole.ITHacker && !other.isAway)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>A Boss can lend IT a hand with defending and scanning, but not hack or clear a virus.</summary>
        public static bool CanHelpIT(NetworkedPlayerController player) => player != null && (player.role == FirmRole.Boss || player.role == FirmRole.ITHacker);

        private void Awake()
        {
            _player = GetComponent<NetworkedPlayerController>();
        }

        public override void OnStopServer()
        {
            base.OnStopServer();
            ServerEndSession();
        }

        private void Update()
        {
            if (!isServer || (_duel == null && _inside == FirmId.None))
            {
                return;
            }

            if (_inside != FirmId.None)
            {
                if (!ServerCanUse(_terminal) || NetworkTime.time >= _accessEnds)
                {
                    ServerEndSession();
                }

                return;
            }

            if (!ServerCanUse(_terminal))
            {
                ServerEndSession();
            }
            else if (_duel.attacker == this && NetworkTime.time >= _duel.endsAt)
            {
                ServerFinish(_duel, attackerWins: false);
            }
        }

        // ------------------------------------------------------------------
        // Starting
        // ------------------------------------------------------------------

        /// <summary>Host: this firm has to wait before hacking again.</summary>
        public static bool IsOffline(FirmId firm) => OfflineUntil.TryGetValue(firm, out double until) && NetworkTime.time < until;

        [Command]
        public void CmdStartBreach() => ServerStartBreach();

        [Server]
        public void ServerStartBreach()
        {
            ServerTerminalInteractable terminal = FindOwnTerminal();
            if (ServerIsBusy || MatchLoopManager.Instance == null || MatchLoopManager.Instance.currentPhase != MatchPhase.Workday)
            {
                return;
            }

            if (!ActsAsIT(_player) || !ServerCanUse(terminal))
            {
                Tell(false, "You must be IT, at your firm's powered IT computer, to hack.");
                return;
            }

            if (OfflineUntil.TryGetValue(_player.firmId, out double until) && NetworkTime.time < until)
            {
                Tell(false, $"Our connection is down for {until - NetworkTime.time:0} more seconds.");
                return;
            }

            FirmId target = _player.firmId == FirmId.FirmA ? FirmId.FirmB : FirmId.FirmA;
            _terminal = terminal;
            _duel = new Duel
            {
                attacker = this,
                target = target,
                meter = FirmSystemsManager.Instance != null && FirmSystemsManager.Instance.HasFirewall(target) ? FirewallStartMeter : StartMeter,
                endsAt = NetworkTime.time + DuelSeconds
            };
            Duels.Add(_duel);
            FirmSystemsManager.Instance?.ServerSetIntrusionAlert(target, true);
            GameplaySfxManager.Instance?.RpcPlayEmailDing(target);
            ServerDeal();
            ServerPush(_duel);
        }

        [Command]
        public void CmdStartDefence() => ServerStartDefence();

        /// <summary>Joins the fight against whoever is hacking this player's firm.</summary>
        [Server]
        public bool ServerStartDefence()
        {
            ServerTerminalInteractable terminal = FindOwnTerminal();
            Duel duel = Duels.Find(d => d.target == _player.firmId && d.defender == null);
            if (ServerIsBusy || duel == null || !ServerCanUse(terminal))
            {
                return false;
            }

            _terminal = terminal;
            _duel = duel;
            duel.defender = this;
            duel.attacker.Tell(false, "Their IT is fighting back!");
            ServerDeal();
            ServerPush(duel);
            return true;
        }

        // ------------------------------------------------------------------
        // Playing
        // ------------------------------------------------------------------

        [Command]
        public void CmdPick(int option) => ServerPick(option);

        [Server]
        public void ServerPick(int option)
        {
            if (_duel == null || NetworkTime.time < _nextPick)
            {
                return;
            }

            bool right = option == ServerCorrectOption;
            _nextPick = NetworkTime.time + (right ? PickDelay : WrongDelay);
            float push = right ? Push : -Slip;
            _duel.meter = Mathf.Clamp01(_duel.meter + (_duel.attacker == this ? push : -push));
            if (!right && connectionToClient != null)
            {
                TargetFreeze(connectionToClient, (float)WrongDelay);
            }

            Duel duel = _duel;
            if (duel.meter >= 0.999f || (duel.meter <= 0.001f && duel.defender != null))
            {
                ServerFinish(duel, duel.meter > 0.5f);
                return;
            }

            ServerDeal();
            ServerPush(duel);
        }

        [Server]
        private void ServerFinish(Duel duel, bool attackerWins)
        {
            Duels.Remove(duel);
            FirmSystemsManager.Instance?.ServerSetIntrusionAlert(duel.target, false);
            HackSessionController attacker = duel.attacker;
            HackSessionController defender = duel.defender;
            FirmId home = attacker._player.firmId;
            attacker._duel = null;
            if (defender != null)
            {
                defender._duel = null;
            }

            OfflineUntil[home] = NetworkTime.time + RestSeconds;
            MarketManager market = MarketManager.Instance;
            if (attackerWins)
            {
                attacker._inside = duel.target;
                attacker._accessEnds = NetworkTime.time + AccessSeconds;
                PlayerTasks.Done(attacker._player, TaskId.HackRival);
                MeetingManager.RecordFail(duel.target, "The rivals hacked us and read everything. Even the birthday emails.");
                market?.ServerRevealRivalTo(home);
                market?.ServerRefreshInboxAccess();
                attacker.Tell(true, $"WE'RE IN! The whole firm can see {FirmNames.Get(duel.target)}'s money for {MarketManager.RevealSeconds:0} seconds.");
                defender?.Tell(false, "They got in. They can see our money and our email.");
            }
            else if (defender != null)
            {
                // Caught: a fine, no connection, and now they look at us.
                OfflineUntil[home] = NetworkTime.time + LockoutSeconds;
                market?.ServerRevealRivalTo(duel.target);
                market?.ServerChargeRepair(home, CaughtFine);
                market?.ServerAnnounceHeadline($"{FirmNames.GetUpper(home)} CAUGHT HACKING! FINED ${CaughtFine:N0}!");
                MeetingManager.RecordFail(home, "We got caught hacking. They traced it to our actual chair.");
                PlayerTasks.Done(defender._player, TaskId.HackRival);
                attacker.Tell(false, $"TRACED! We paid ${CaughtFine:N0}, we're offline, and they can see our money.");
                defender.Tell(true, $"HACKER CAUGHT! The whole firm can see {FirmNames.Get(home)}'s money for {MarketManager.RevealSeconds:0} seconds.");
            }
            else
            {
                attacker.Tell(false, "Too slow. The connection dropped.");
            }

            attacker.ServerSendIdleOrInside();
            defender?.ServerSendIdleOrInside();
        }

        [Command]
        public void CmdDisconnect() => ServerEndSession();

        /// <summary>Walking away. During a duel that counts as giving up.</summary>
        [Server]
        public void ServerEndSession()
        {
            if (_duel != null)
            {
                Duel duel = _duel;
                if (duel.attacker == this)
                {
                    ServerFinish(duel, attackerWins: false);
                }
                else
                {
                    // The hacker carries on against nobody.
                    duel.defender = null;
                    _duel = null;
                    ServerPush(duel);
                }
            }

            _inside = FirmId.None;
            _terminal = null;
            ServerSendIdleOrInside();
            MarketManager.Instance?.ServerRefreshInboxAccess();
        }

        [Command]
        public void CmdAuditBooks() => ServerAuditBooks();

        [Server]
        public void ServerAuditBooks()
        {
            if (MarketManager.Instance == null)
            {
                return;
            }

            if (_inside == FirmId.None)
            {
                Tell(false, "Hack them first.");
                return;
            }

            bool leaked = MarketManager.Instance.ServerAuditAndLeakScandal(_player, _inside, out string feedback);
            Tell(leaked, feedback);
        }

        // ------------------------------------------------------------------
        // Helpers
        // ------------------------------------------------------------------

        private void Tell(bool good, string message)
        {
            if (connectionToClient != null)
            {
                _player.TargetTradeFeedback(connectionToClient, good, message);
            }
        }

        [Server]
        private void ServerDeal()
        {
            List<string> deck = new List<string>(HexCodes);
            string[] options = new string[Choices];
            for (int i = 0; i < Choices; i++)
            {
                int pick = Random.Range(0, deck.Count);
                options[i] = deck[pick];
                deck.RemoveAt(pick);
            }

            ServerCorrectOption = Random.Range(0, Choices);
            if (connectionToClient != null)
            {
                TargetCodes(connectionToClient, options[ServerCorrectOption], options);
            }
        }

        [Server]
        private static void ServerPush(Duel duel)
        {
            float left = (float)(duel.endsAt - NetworkTime.time);
            duel.attacker.ServerSend(HackPhase.Breaching, duel.meter, duel.defender != null, left);
            if (duel.defender != null)
            {
                duel.defender.ServerSend(HackPhase.Defending, duel.meter, true, left);
            }
        }

        [Server]
        private void ServerSendIdleOrInside()
        {
            ServerSend(_inside != FirmId.None ? HackPhase.Connected : HackPhase.Idle, _inside != FirmId.None ? 1f : 0f, false, (float)(_accessEnds - NetworkTime.time));
        }

        [Server]
        private void ServerSend(HackPhase phase, float meter, bool opponent, float seconds)
        {
            if (connectionToClient != null && connectionToClient.isReady)
            {
                TargetState(connectionToClient, phase, meter, opponent, seconds);
            }
        }

        [Server]
        private bool ServerCanUse(ServerTerminalInteractable terminal)
        {
            if (terminal == null || _player == null || terminal.ownerFirm != _player.firmId || !CanHelpIT(_player)
                || (TryGetComponent(out BonkIdentityController bonk) && bonk.isKnockedOut)
                || (FirmSystemsManager.Instance != null && FirmSystemsManager.Instance.IsPowerCut(terminal.ownerFirm)))
            {
                return false;
            }

            Vector3 offset = terminal.transform.position - transform.position;
            offset.y = 0f;
            return offset.sqrMagnitude <= MaxTerminalDistance * MaxTerminalDistance;
        }

        private ServerTerminalInteractable FindOwnTerminal()
        {
            foreach (ServerTerminalInteractable terminal in FindObjectsByType<ServerTerminalInteractable>())
            {
                if (terminal.ownerFirm == _player.firmId)
                {
                    return terminal;
                }
            }

            return null;
        }

        [TargetRpc]
        private void TargetState(NetworkConnectionToClient target, HackPhase phase, float meter, bool opponent, float seconds)
        {
            Phase = phase;
            Meter = meter;
            HasOpponent = opponent;
            _localEnds = Time.time + seconds;
        }

        [TargetRpc]
        private void TargetCodes(NetworkConnectionToClient target, string answer, string[] options)
        {
            TargetCode = answer;
            Options = options;
        }

        [TargetRpc]
        private void TargetFreeze(NetworkConnectionToClient target, float seconds)
        {
            FrozenUntil = Time.time + seconds;
        }
    }
}
