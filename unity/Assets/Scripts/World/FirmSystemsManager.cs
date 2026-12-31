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
        public const float SaboteurKitCost = 5000f;
        public const float FirewallCost = 4000f;
        public const float BackdoorAlarmCost = 3000f;
        public const float EspressoCost = 2000f;
        public const float AlertAutoClearSeconds = 12f;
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
            public bool assigned;
            public uint netId;
            public bool claimed;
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

        private float _firmAIntrusionClearAt;
        private float _firmBIntrusionClearAt;
        private float _firmABackdoorClearAt;
        private float _firmBBackdoorClearAt;

        private uint _firmAActiveHackerNetId;
        private uint _firmBActiveHackerNetId;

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

            if (firmAIntrusionAlert && _firmAIntrusionClearAt > 0f && now >= _firmAIntrusionClearAt)
            {
                firmAIntrusionAlert = false;
                _firmAIntrusionClearAt = 0f;
                _firmAActiveHackerNetId = 0;
            }

            if (firmBIntrusionAlert && _firmBIntrusionClearAt > 0f && now >= _firmBIntrusionClearAt)
            {
                firmBIntrusionAlert = false;
                _firmBIntrusionClearAt = 0f;
                _firmBActiveHackerNetId = 0;
            }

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

        /// <summary>On clients these three only know about the local player's own firm.</summary>
        public bool IsSaboteurAssigned(FirmId firm) => GetSaboteurState(firm).assigned;

        public uint GetAssignedSaboteurNetId(FirmId firm) => GetSaboteurState(firm).netId;

        public bool IsSaboteurKitClaimed(FirmId firm) => GetSaboteurState(firm).claimed;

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
                    TargetSyncSaboteur(conn, firm, state.assigned, state.netId, state.claimed);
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
                TargetSyncSaboteur(conn, player.firmId, state.assigned, state.netId, state.claimed);
            }
        }

        [Server]
        public void ServerForgetConnection(int connectionId)
        {
            _sentSaboteurFirm.Remove(connectionId);
        }

        [TargetRpc]
        private void TargetSyncSaboteur(NetworkConnectionToClient target, FirmId firm, bool assigned, uint saboteurNetId, bool claimed)
        {
            // The host already holds the authoritative state for both firms.
            if (isServer)
            {
                return;
            }

            SaboteurState state = new SaboteurState { assigned = assigned, netId = saboteurNetId, claimed = claimed };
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
                case "saboteur_kit":
                    if (IsSaboteurAssigned(firm))
                    {
                        feedback = "Your firm already bought a Saboteur Kit for this day.";
                        return false;
                    }

                    if (!MarketManager.Instance.ServerDeductLiquidCash(firm, SaboteurKitCost))
                    {
                        feedback = $"Insufficient liquid cash for Saboteur Kit (need ${SaboteurKitCost:N0}).";
                        return false;
                    }

                    SetSaboteurAssigned(firm, true);
                    feedback = $"Purchased Saboteur Kit (${SaboteurKitCost:N0})! Claim it from the Boss Office Locker.";
                    return true;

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

            if (!IsSaboteurAssigned(boss.firmId))
            {
                bool purchased = ServerPurchaseUpgrade(boss, "saboteur_kit", out feedback);
                if (!purchased)
                {
                    return false;
                }
            }

            SaboteurState assignedState = GetSaboteurState(boss.firmId);
            assignedState.netId = targetNetId;
            ServerSetSaboteurState(boss.firmId, assignedState);

            if (target.connectionToClient != null)
            {
                target.TargetTradeFeedback(
                    target.connectionToClient,
                    true,
                    "The Boss assigned YOU as today's Saboteur! Claim the kit from the Boss Office Locker!");
            }

            string targetName = string.IsNullOrWhiteSpace(target.displayName) ? "Employee" : target.displayName;
            feedback = $"Assigned {targetName} as today's Saboteur! They can claim the kit from the Boss Office Locker.";
            return true;
        }

        /// <summary>The meeting's vote. The firm pays for the kit unless the Boss already bought it.</summary>
        [Server]
        public bool ServerAssignSaboteurByVote(FirmId firm, NetworkedPlayerController chosen)
        {
            if (chosen == null || chosen.firmId != firm || MarketManager.Instance == null)
            {
                return false;
            }

            if (!IsSaboteurAssigned(firm))
            {
                if (!MarketManager.Instance.ServerDeductLiquidCash(firm, SaboteurKitCost))
                {
                    return false;
                }

                SetSaboteurAssigned(firm, true);
            }

            SaboteurState state = GetSaboteurState(firm);
            state.netId = chosen.netId;
            ServerSetSaboteurState(firm, state);
            if (chosen.connectionToClient != null)
            {
                chosen.TargetTradeFeedback(chosen.connectionToClient, true, "You're tomorrow's Saboteur! Get the kit from the locker in the Boss's office.");
            }

            return true;
        }

        [Server]
        public void ServerMarkSaboteurKitClaimed(FirmId firm, bool claimed)
        {
            SaboteurState state = GetSaboteurState(firm);
            state.claimed = claimed;
            ServerSetSaboteurState(firm, state);
        }

        /// <summary>
        /// The Saboteur Kit is a one-day purchase. Called when a workday ends, so anything bought
        /// in the Boardroom that follows applies to the next day.
        /// </summary>
        [Server]
        public void ServerExpireSaboteurKits()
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

        [Server]
        public void ServerTriggerIntrusionAlert(FirmId victimFirm, uint hackerNetId)
        {
            float clearAt = Time.time + AlertAutoClearSeconds;
            if (victimFirm == FirmId.FirmA)
            {
                firmAIntrusionAlert = true;
                _firmAActiveHackerNetId = hackerNetId;
                _firmAIntrusionClearAt = clearAt;
            }
            else if (victimFirm == FirmId.FirmB)
            {
                firmBIntrusionAlert = true;
                _firmBActiveHackerNetId = hackerNetId;
                _firmBIntrusionClearAt = clearAt;
            }
        }

        [Server]
        public void ServerTraceAndKickHacker(FirmId victimFirm)
        {
            uint hackerNetId = victimFirm == FirmId.FirmA
                ? _firmAActiveHackerNetId
                : (victimFirm == FirmId.FirmB ? _firmBActiveHackerNetId : 0u);

            if (hackerNetId != 0 && NetworkServer.spawned.TryGetValue(hackerNetId, out NetworkIdentity hackerIdentity) && hackerIdentity != null)
            {
                NetworkedPlayerController hacker = hackerIdentity.GetComponent<NetworkedPlayerController>();
                if (hacker != null && hacker.TryGetComponent(out HackSessionController session))
                {
                    session.ServerEndSession();
                }

                if (hacker != null && hacker.connectionToClient != null)
                {
                    hacker.TargetKickedFromHack(hacker.connectionToClient);
                }
            }

            if (victimFirm == FirmId.FirmA)
            {
                firmAIntrusionAlert = false;
                _firmAActiveHackerNetId = 0;
                _firmAIntrusionClearAt = 0f;
            }
            else if (victimFirm == FirmId.FirmB)
            {
                firmBIntrusionAlert = false;
                _firmBActiveHackerNetId = 0;
                _firmBIntrusionClearAt = 0f;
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
            ServerExpireSaboteurKits();

            FirmABadgeLogs.Clear();
            FirmBBadgeLogs.Clear();

            firmAIntrusionAlert = false;
            firmBIntrusionAlert = false;
            firmABackdoorAlert = false;
            firmBBackdoorAlert = false;

            _firmAIntrusionClearAt = 0f;
            _firmBIntrusionClearAt = 0f;
            _firmABackdoorClearAt = 0f;
            _firmBBackdoorClearAt = 0f;
            _firmAActiveHackerNetId = 0;
            _firmBActiveHackerNetId = 0;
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

        private void SetSaboteurAssigned(FirmId firm, bool value)
        {
            SaboteurState state = GetSaboteurState(firm);
            state.assigned = value;
            ServerSetSaboteurState(firm, state);
        }
    }
}
