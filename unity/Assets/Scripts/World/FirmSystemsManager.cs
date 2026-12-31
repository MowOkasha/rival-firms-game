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
        [SyncVar] public bool firmASaboteurAssigned;
        [SyncVar] public bool firmBSaboteurAssigned;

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

        public bool IsSaboteurAssigned(FirmId firm)
        {
            return firm switch
            {
                FirmId.FirmA => firmASaboteurAssigned,
                FirmId.FirmB => firmBSaboteurAssigned,
                _ => false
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
                feedback = "You must belong to Firm A or Firm B to purchase upgrades.";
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
                        feedback = "Saboteur Kit is already unlocked for your firm.";
                        return false;
                    }

                    if (!MarketManager.Instance.ServerDeductLiquidCash(firm, SaboteurKitCost))
                    {
                        feedback = $"Insufficient liquid cash for Saboteur Kit (need ${SaboteurKitCost:N0}).";
                        return false;
                    }

                    SetSaboteurAssigned(firm, true);
                    feedback = $"Purchased Saboteur Kit (${SaboteurKitCost:N0})! Locker armed & kit issued.";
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
            firmASaboteurAssigned = false;
            firmBSaboteurAssigned = false;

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
            if (firm == FirmId.FirmA) firmASaboteurAssigned = value;
            else if (firm == FirmId.FirmB) firmBSaboteurAssigned = value;
        }
    }
}
