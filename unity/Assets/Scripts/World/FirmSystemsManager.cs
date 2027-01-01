using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Server-authoritative manager for per-firm infrastructure, Boardroom Shop upgrades,
    /// sabotage power outages, backdoor alarms, and IT intrusion alerts.
    /// </summary>
    public class FirmSystemsManager : NetworkBehaviour
    {
        public const float FirewallCost = 4000f;
        public const float BackdoorAlarmCost = 3000f;
        public const float EspressoCost = 2000f;
        public const float AlertAutoClearSeconds = 12f;
        public const float FireSpreadSeconds = 25f;
        public const int MaxBadgeLogEntries = 12;

        public static FirmSystemsManager Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        [Header("Power State")]
        [SyncVar] public bool firmAPowerCut;
        [SyncVar] public bool firmBPowerCut;

        [Header("Boardroom Shop Upgrades")]
        [SyncVar] public bool firmAHasFirewall;
        [SyncVar] public bool firmBHasFirewall;
        [SyncVar] public bool firmAHasBackdoorAlarm;
        [SyncVar] public bool firmBHasBackdoorAlarm;
        [SyncVar] public bool firmAHasEspresso;
        [SyncVar] public bool firmBHasEspresso;
        /// <summary>Who holds the Saboteur job is confidential to the firm, so it is never a public SyncVar.</summary>
        private struct SaboteurState
        {
            public uint netId;
        }

        // Server: authoritative state for both firms. Client: own firm only, filled by TargetRpc.
        private SaboteurState _firmASaboteur;
        private SaboteurState _firmBSaboteur;
        private readonly Dictionary<int, FirmId> _sentSaboteurFirm = new Dictionary<int, FirmId>();
        private float _nextSaboteurSyncPoll;

        [Header("Badge Access Logs")]
        public readonly SyncList<string> FirmABadgeLogs = new SyncList<string>();
        public readonly SyncList<string> FirmBBadgeLogs = new SyncList<string>();

        [Header("Active Security Alerts")]
        [SyncVar] public bool firmAIntrusionAlert;
        [SyncVar] public bool firmBIntrusionAlert;
        [SyncVar] public bool firmABackdoorAlert;
        [SyncVar] public bool firmBBackdoorAlert;

        private float _firmABackdoorClearAt;
        private float _firmBBackdoorClearAt;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[FirmSystemsManager] Multiple FirmSystemsManager instances detected; keeping latest.", this);
            }

            Instance = this;
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            _sentSaboteurFirm.Clear();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            if (!NetworkServer.active || netIdentity == null || !isServer)
            {
                return;
            }

            float now = Time.time;

            if (now >= _nextSaboteurSyncPoll)
            {
                _nextSaboteurSyncPoll = now + 0.25f;
                ServerSyncSaboteurAudience();
            }

            ServerSpreadFires();

            if (firmABackdoorAlert && _firmABackdoorClearAt > 0f && now >= _firmABackdoorClearAt)
            {
                firmABackdoorAlert = false;
                _firmABackdoorClearAt = 0f;
            }

            if (firmBBackdoorAlert && _firmBBackdoorClearAt > 0f && now >= _firmBBackdoorClearAt)
            {
                firmBBackdoorAlert = false;
                _firmBBackdoorClearAt = 0f;
            }
        }

        // ------------------------------------------------------------------
        // Fire
        // ------------------------------------------------------------------

        private readonly Dictionary<FirmId, float> _burningFor = new Dictionary<FirmId, float>();
        private BreakroomFireInteractable[] _kitchens;
        private PrinterInteractable[] _printers;
        private float _nextFireCheck;

        /// <summary>Where something is burning in this firm's office, if anything is.</summary>
        public Component FireIn(FirmId firm)
        {
            _kitchens ??= FindObjectsByType<BreakroomFireInteractable>();
            _printers ??= FindObjectsByType<PrinterInteractable>();
            foreach (BreakroomFireInteractable kitchen in _kitchens)
            {
                if (kitchen != null && kitchen.ownerFirm == firm && kitchen.isOnFire)
                {
                    return kitchen;
                }
            }

            foreach (PrinterInteractable printer in _printers)
            {
                if (printer != null && printer.ownerFirm == firm && printer.isOnFire)
                {
                    return printer;
                }
            }

            foreach (BinInteractable bin in BinInteractable.All)
            {
                if (bin.ownerFirm == firm && bin.isOnFire)
                {
                    return bin;
                }
            }

            return null;
        }

        /// <summary>Every so often a fire nobody puts out takes the nearest computer with it.</summary>
        [Server]
        private void ServerSpreadFires()
        {
            if (Time.time < _nextFireCheck)
            {
                return;
            }

            _nextFireCheck = Time.time + 1f;
            bool working = MatchLoopManager.Instance != null && MatchLoopManager.Instance.currentPhase == MatchPhase.Workday;
            foreach (FirmId firm in new[] { FirmId.FirmA, FirmId.FirmB })
            {
                Component fire = working ? FireIn(firm) : null;
                if (fire == null)
                {
                    _burningFor[firm] = 0f;
                    continue;
                }

                _burningFor.TryGetValue(firm, out float seconds);
                _burningFor[firm] = seconds + 1f;
                if (seconds + 1f < FireSpreadSeconds)
                {
                    continue;
                }

                _burningFor[firm] = 0f;
                DeskTerminalInteractable nearest = null;
                foreach (DeskTerminalInteractable desk in DeskTerminalInteractable.All)
                {
                    if (desk.ownerFirm == firm && !desk.isBossTerminal && desk.trouble != DeskTrouble.Burnt
                        && (nearest == null || (desk.transform.position - fire.transform.position).sqrMagnitude < (nearest.transform.position - fire.transform.position).sqrMagnitude))
                    {
                        nearest = desk;
                    }
                }

                if (nearest != null)
                {
                    nearest.ServerBreak(DeskTrouble.Burnt);
                    MeetingManager.RecordFail(firm, "The fire spread to a desk. A computer is now a toaster.");
                    GameplaySfxManager.Instance?.RpcPlayFireAlarm(nearest.transform.position);
                }
            }
        }

        public bool IsPowerCut(FirmId firm)
        {
            return firm switch
            {
                FirmId.FirmA => firmAPowerCut,
                FirmId.FirmB => firmBPowerCut,
                _ => false
            };
        }

        public bool HasFirewall(FirmId firm)
        {
            return firm switch
            {
                FirmId.FirmA => firmAHasFirewall,
                FirmId.FirmB => firmBHasFirewall,
                _ => false
            };
        }

        public bool HasBackdoorAlarm(FirmId firm)
        {
            return firm switch
            {
                FirmId.FirmA => firmAHasBackdoorAlarm,
                FirmId.FirmB => firmBHasBackdoorAlarm,
                _ => false
            };
        }

        public bool HasEspresso(FirmId firm)
        {
            return firm switch
            {
                FirmId.FirmA => firmAHasEspresso,
                FirmId.FirmB => firmBHasEspresso,
                _ => false
            };
        }

        private SaboteurState GetSaboteurState(FirmId firm)
        {
            return firm switch
            {
                FirmId.FirmA => _firmASaboteur,
                FirmId.FirmB => _firmBSaboteur,
                _ => default
            };
        }

        /// <summary>On clients these two only know about the local player's own firm.</summary>
        public bool IsSaboteurAssigned(FirmId firm) => GetSaboteurState(firm).netId != 0u;

        public uint GetAssignedSaboteurNetId(FirmId firm) => GetSaboteurState(firm).netId;


        [Server]
        private void ServerSetSaboteurState(FirmId firm, SaboteurState state)
        {
            if (firm == FirmId.FirmA)
            {
                _firmASaboteur = state;
            }
            else if (firm == FirmId.FirmB)
            {
                _firmBSaboteur = state;
            }
            else
            {
                return;
            }

            foreach (NetworkConnectionToClient conn in NetworkServer.connections.Values)
            {
                if (conn != null && _sentSaboteurFirm.TryGetValue(conn.connectionId, out FirmId sent) && sent == firm)
                {
                    TargetSyncSaboteur(conn, firm, state.netId);
                }
            }
        }

        /// <summary>Sends a player their firm's saboteur state when they join or change firm.</summary>
        [Server]
        private void ServerSyncSaboteurAudience()
        {
            foreach (NetworkConnectionToClient conn in NetworkServer.connections.Values)
            {
                if (conn == null || !conn.isReady || conn.identity == null
                    || !conn.identity.TryGetComponent(out NetworkedPlayerController player)
                    || (_sentSaboteurFirm.TryGetValue(conn.connectionId, out FirmId sent) && sent == player.firmId))
                {
                    continue;
                }

                _sentSaboteurFirm[conn.connectionId] = player.firmId;
                SaboteurState state = GetSaboteurState(player.firmId);
                TargetSyncSaboteur(conn, player.firmId, state.netId);
            }
        }

        [Server]
        public void ServerForgetConnection(int connectionId)
        {
            _sentSaboteurFirm.Remove(connectionId);
        }

        [TargetRpc]
        private void TargetSyncSaboteur(NetworkConnectionToClient target, FirmId firm, uint saboteurNetId)
        {
            // The host already holds the authoritative state for both firms.
            if (isServer)
            {
                return;
            }

            SaboteurState state = new SaboteurState { netId = saboteurNetId };
            _firmASaboteur = firm == FirmId.FirmA ? state : default;
            _firmBSaboteur = firm == FirmId.FirmB ? state : default;
        }

        public SyncList<string> GetBadgeLogs(FirmId firm)
        {
            return firm switch
            {
                FirmId.FirmA => FirmABadgeLogs,
                FirmId.FirmB => FirmBBadgeLogs,
                _ => null
            };
        }

        public bool HasIntrusionAlert(FirmId firm)
        {
            return firm switch
            {
                FirmId.FirmA => firmAIntrusionAlert,
                FirmId.FirmB => firmBIntrusionAlert,
                _ => false
            };
        }

        public bool HasBackdoorAlert(FirmId firm)
        {
            return firm switch
            {
                FirmId.FirmA => firmABackdoorAlert,
                FirmId.FirmB => firmBBackdoorAlert,
                _ => false
            };
        }

        [Server]
        public bool ServerPurchaseUpgrade(NetworkedPlayerController buyer, string upgradeId, out string feedback)
        {
            feedback = string.Empty;

            if (buyer == null)
            {
                feedback = "Invalid buyer.";
                return false;
            }

            if (buyer.firmId != FirmId.FirmA && buyer.firmId != FirmId.FirmB)
            {
                feedback = $"You must belong to {FirmNames.Get(FirmId.FirmA)} or {FirmNames.Get(FirmId.FirmB)} to purchase upgrades.";
                return false;
            }

            if (buyer.role != FirmRole.Boss)
            {
                feedback = "Only the Boss can purchase Boardroom upgrades.";
                return false;
            }

            if (MarketManager.Instance == null)
            {
                feedback = "MarketManager is unavailable.";
                return false;
            }

            string key = string.IsNullOrWhiteSpace(upgradeId) ? string.Empty : upgradeId.Trim().ToLowerInvariant();
            FirmId firm = buyer.firmId;

            switch (key)
            {
                case "firewall":
                    if (HasFirewall(firm))
                    {
                        feedback = "Firewall Upgrade is already installed.";
                        return false;
                    }

                    if (!MarketManager.Instance.ServerDeductLiquidCash(firm, FirewallCost))
                    {
                        feedback = $"Insufficient liquid cash for Firewall Upgrade (need ${FirewallCost:N0}).";
                        return false;
                    }

                    SetFirewall(firm, true);
                    feedback = $"Purchased Firewall Upgrade (${FirewallCost:N0})! Rival hacks slowed.";
                    return true;

                case "backdoor_alarm":
                    if (HasBackdoorAlarm(firm))
                    {
                        feedback = "Backdoor Alarm is already installed.";
                        return false;
                    }

                    if (!MarketManager.Instance.ServerDeductLiquidCash(firm, BackdoorAlarmCost))
                    {
                        feedback = $"Insufficient liquid cash for Backdoor Alarm (need ${BackdoorAlarmCost:N0}).";
                        return false;
                    }

                    SetBackdoorAlarm(firm, true);
                    feedback = $"Purchased Backdoor Alarm (${BackdoorAlarmCost:N0})! IT will be alerted on backdoor entry.";
                    return true;

                case "espresso":
                    if (HasEspresso(firm))
                    {
                        feedback = "Premium Espresso is already installed.";
                        return false;
                    }

                    if (!MarketManager.Instance.ServerDeductLiquidCash(firm, EspressoCost))
                    {
                        feedback = $"Insufficient liquid cash for Premium Espresso (need ${EspressoCost:N0}).";
                        return false;
                    }

                    SetEspresso(firm, true);
                    feedback = $"Purchased Premium Espresso (${EspressoCost:N0})! Breakroom coffee now grants a speed buff.";
                    return true;

                default:
                    feedback = $"Unknown upgrade '{upgradeId}'.";
                    return false;
            }
        }

        [Server]
        public bool ServerAssignSaboteur(NetworkedPlayerController boss, uint targetNetId, out string feedback)
        {
            feedback = string.Empty;

            if (boss == null)
            {
                feedback = "Invalid requester.";
                return false;
            }

            if (boss.firmId != FirmId.FirmA && boss.firmId != FirmId.FirmB)
            {
                feedback = $"You must belong to {FirmNames.Get(FirmId.FirmA)} or {FirmNames.Get(FirmId.FirmB)} to assign a Saboteur.";
                return false;
            }

            if (boss.role != FirmRole.Boss)
            {
                feedback = "Only the Boss can assign a Saboteur.";
                return false;
            }

            if (!NetworkServer.spawned.TryGetValue(targetNetId, out NetworkIdentity targetIdentity) || targetIdentity == null)
            {
                feedback = "Selected employee could not be found.";
                return false;
            }

            NetworkedPlayerController target = targetIdentity.GetComponent<NetworkedPlayerController>();
            if (target == null || target.firmId != boss.firmId)
            {
                feedback = "You can only assign an employee in your own firm as Saboteur.";
                return false;
            }

            if (target.role == FirmRole.Intern)
            {
                feedback = "Interns cannot be assigned as Saboteur.";
                return false;
            }

            SaboteurState assignedState = GetSaboteurState(boss.firmId);
            assignedState.netId = targetNetId;
            ServerSetSaboteurState(boss.firmId, assignedState);

            if (target.connectionToClient != null)
            {
                target.TargetTradeFeedback(
                    target.connectionToClient,
                    true,
                    "The Boss made YOU the Saboteur! Meet them at the tool closet.");
            }

            string targetName = string.IsNullOrWhiteSpace(target.displayName) ? "Employee" : target.displayName;
            feedback = $"Assigned {targetName} as Saboteur! Buy tools from the closet in your office and hand them over.";
            return true;
        }

        /// <summary>The meeting's vote.</summary>
        [Server]
        public void ServerAssignSaboteurByVote(FirmId firm, NetworkedPlayerController chosen)
        {
            ServerSetSaboteurState(firm, new SaboteurState { netId = chosen.netId });
            if (chosen.connectionToClient != null)
            {
                chosen.TargetTradeFeedback(chosen.connectionToClient, true, "You're tomorrow's Saboteur! The Boss buys your tools from the closet.");
            }
        }

        /// <summary>The job lasts one workday. Called when it ends, before the vote for the next one.</summary>
        [Server]
        public void ServerDismissSaboteurs()
        {
            ServerSetSaboteurState(FirmId.FirmA, default);
            ServerSetSaboteurState(FirmId.FirmB, default);
        }

        [Server]
        public void ServerRecordBadgeLog(FirmId firm, string entry)
        {
            if (string.IsNullOrWhiteSpace(entry))
            {
                return;
            }

            SyncList<string> log = GetBadgeLogs(firm);
            if (log == null)
            {
                return;
            }

            while (log.Count >= MaxBadgeLogEntries)
            {
                log.RemoveAt(0);
            }

            log.Add(entry);
        }

        [Server]
        public void ServerSetPowerCut(FirmId firm, bool cut)
        {
            if (firm == FirmId.FirmA)
            {
                firmAPowerCut = cut;
            }
            else if (firm == FirmId.FirmB)
            {
                firmBPowerCut = cut;
            }
        }

        [Server]
        public void ServerNotifyBackdoorOpened(FirmId firm)
        {
            if (!HasBackdoorAlarm(firm))
            {
                return;
            }

            float clearAt = Time.time + AlertAutoClearSeconds;
            if (firm == FirmId.FirmA)
            {
                firmABackdoorAlert = true;
                _firmABackdoorClearAt = clearAt;
            }
            else if (firm == FirmId.FirmB)
            {
                firmBBackdoorAlert = true;
                _firmBBackdoorClearAt = clearAt;
            }
        }

        /// <summary>Tells a whole firm that somebody is hacking them, for as long as it lasts.</summary>
        [Server]
        public void ServerSetIntrusionAlert(FirmId victim, bool active)
        {
            if (victim == FirmId.FirmA)
            {
                firmAIntrusionAlert = active;
            }
            else if (victim == FirmId.FirmB)
            {
                firmBIntrusionAlert = active;
            }
        }

        [Server]
        public void ServerResetForNewMatch()
        {
            firmAPowerCut = false;
            firmBPowerCut = false;

            firmAHasFirewall = false;
            firmBHasFirewall = false;
            firmAHasBackdoorAlarm = false;
            firmBHasBackdoorAlarm = false;
            firmAHasEspresso = false;
            firmBHasEspresso = false;
            ServerDismissSaboteurs();
            _burningFor.Clear();
            foreach (DeskTerminalInteractable desk in DeskTerminalInteractable.All)
            {
                desk.trouble = DeskTrouble.None;
            }

            foreach (BinInteractable bin in BinInteractable.All)
            {
                bin.isOnFire = false;
            }

            FirmABadgeLogs.Clear();
            FirmBBadgeLogs.Clear();

            firmAIntrusionAlert = false;
            firmBIntrusionAlert = false;
            firmABackdoorAlert = false;
            firmBBackdoorAlert = false;

            _firmABackdoorClearAt = 0f;
            _firmBBackdoorClearAt = 0f;
        }

        private void SetFirewall(FirmId firm, bool value)
        {
            if (firm == FirmId.FirmA) firmAHasFirewall = value;
            else if (firm == FirmId.FirmB) firmBHasFirewall = value;
        }

        private void SetBackdoorAlarm(FirmId firm, bool value)
        {
            if (firm == FirmId.FirmA) firmAHasBackdoorAlarm = value;
            else if (firm == FirmId.FirmB) firmBHasBackdoorAlarm = value;
        }

        private void SetEspresso(FirmId firm, bool value)
        {
            if (firm == FirmId.FirmA) firmAHasEspresso = value;
            else if (firm == FirmId.FirmB) firmBHasEspresso = value;
        }
    }
}
