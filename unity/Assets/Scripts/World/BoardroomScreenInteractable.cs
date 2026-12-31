using System.Text;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Conference Room wall screen interactable for Firm A and Firm B.
    /// Displays a live Boardroom Stand-Up summary (Day, Net Worth, Cash, Day P&L,
    /// Active Upgrades, and Assigned Saboteur status) and opens the Boardroom Strategy & Shop Panel.
    /// </summary>
    public class BoardroomScreenInteractable : NetworkBehaviour, IInteractable
    {
        [Header("Screen Setup")]
        [SerializeField] public FirmId ownerFirm = FirmId.FirmA;
        [SerializeField] public TextMesh screenTextMesh;

        [Header("Refresh")]
        [SerializeField, Min(0.1f)] private float refreshInterval = 0.5f;

        private readonly StringBuilder _builder = new StringBuilder(512);
        private float _nextRefreshTime;
        private string _lastRenderedText = string.Empty;

        private void Awake()
        {
            if (screenTextMesh == null)
            {
                screenTextMesh = GetComponentInChildren<TextMesh>();
            }
        }

        private void OnEnable()
        {
            RefreshDisplay();
        }

        private void Start()
        {
            RefreshDisplay();
        }

        private void Update()
        {
            if (Time.unscaledTime >= _nextRefreshTime)
            {
                _nextRefreshTime = Time.unscaledTime + refreshInterval;
                RefreshDisplay();
            }
        }

        public bool CanInteract(NetworkedPlayerController player)
        {
            return player != null && player.firmId == ownerFirm;
        }

        public string GetInteractionPrompt(NetworkedPlayerController player)
        {
            return "Open Boardroom Strategy & Shop Panel";
        }

        [Server]
        public void ServerInteract(NetworkedPlayerController player)
        {
            if (!CanInteract(player) || player.connectionToClient == null)
            {
                return;
            }

            TargetOpenBoardroomPanel(player.connectionToClient);
        }

        [TargetRpc]
        private void TargetOpenBoardroomPanel(NetworkConnectionToClient target)
        {
            if (MatchHud.Instance != null)
            {
                MatchHud.Instance.SetBoardroomPanelOpen(true);
            }
        }

        /// <summary>
        /// Rebuilds the Conference Room wall screen summary text for ownerFirm.
        /// </summary>
        public void RefreshDisplay()
        {
            if (screenTextMesh == null)
            {
                return;
            }

            MatchLoopManager match = MatchLoopManager.Instance;
            MarketManager market = MarketManager.Instance;
            FirmSystemsManager systems = FirmSystemsManager.Instance;

            int day = match != null ? Mathf.Max(1, match.currentDay) : 1;
            string firmLabel = FormatFirmLabel(ownerFirm);

            _builder.Clear();
            _builder.Append("BOARDROOM STAND-UP | DAY ").Append(day).Append("  (").Append(firmLabel).Append(")\n");

            if (market != null)
            {
                FirmFinanceState finance = market.GetFirmFinance(ownerFirm);
                float dayDelta = finance.netWorth - finance.dayStartNetWorth;
                string deltaSign = dayDelta >= 0f ? "+" : "-";

                _builder.Append("Net Worth: $").Append(finance.netWorth.ToString("N0"))
                    .Append("  |  Cash: $").Append(finance.liquidCash.ToString("N0")).Append('\n');
                _builder.Append("Day P&L: ").Append(deltaSign).Append('$').Append(Mathf.Abs(dayDelta).ToString("N0")).Append('\n');
            }
            else
            {
                _builder.Append("Net Worth: --  |  Cash: --\n");
                _builder.Append("Day P&L: --\n");
            }

            _builder.Append("Upgrades: ");
            if (systems != null)
            {
                bool anyUpgrade = false;
                if (systems.HasFirewall(ownerFirm))
                {
                    _builder.Append("Firewall");
                    anyUpgrade = true;
                }

                if (systems.HasBackdoorAlarm(ownerFirm))
                {
                    if (anyUpgrade) _builder.Append(", ");
                    _builder.Append("Backdoor Alarm");
                    anyUpgrade = true;
                }

                if (systems.HasEspresso(ownerFirm))
                {
                    if (anyUpgrade) _builder.Append(", ");
                    _builder.Append("Espresso");
                    anyUpgrade = true;
                }

                if (!anyUpgrade)
                {
                    _builder.Append("None");
                }
            }
            else
            {
                _builder.Append("None");
            }

            _builder.Append('\n');
            _builder.Append("Saboteur: ").Append(FormatSaboteurStatus(systems)).Append('\n');
            _builder.Append("[E] Open Boardroom Strategy & Shop Panel");

            string rendered = _builder.ToString();
            if (rendered != _lastRenderedText)
            {
                _lastRenderedText = rendered;
                screenTextMesh.text = rendered;
            }
        }

        private string FormatSaboteurStatus(FirmSystemsManager systems)
        {
            if (systems == null)
            {
                return "Unassigned";
            }

            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            if (local == null || local.firmId != ownerFirm)
            {
                return "[CONFIDENTIAL]";
            }

            uint saboteurNetId = systems.GetAssignedSaboteurNetId(ownerFirm);
            bool kitUnlocked = systems.IsSaboteurAssigned(ownerFirm);
            bool kitClaimed = systems.IsSaboteurKitClaimed(ownerFirm);

            if (saboteurNetId != 0)
            {
                string assignedName = ResolvePlayerName(saboteurNetId);
                string claimState = kitClaimed ? "Kit Claimed" : "Kit Ready in Locker";
                return $"{assignedName} ({claimState})";
            }

            if (kitUnlocked)
            {
                return kitClaimed ? "Kit Unlocked (Claimed)" : "Kit Unlocked (Ready in Locker)";
            }

            return $"Unassigned (${FirmSystemsManager.SaboteurKitCost:N0})";
        }

        private static string ResolvePlayerName(uint targetNetId)
        {
            if (NetworkClient.spawned.TryGetValue(targetNetId, out NetworkIdentity clientIdentity) && clientIdentity != null)
            {
                NetworkedPlayerController player = clientIdentity.GetComponent<NetworkedPlayerController>();
                if (player != null && !string.IsNullOrWhiteSpace(player.displayName))
                {
                    return player.displayName;
                }
            }

            if (NetworkServer.active && NetworkServer.spawned.TryGetValue(targetNetId, out NetworkIdentity serverIdentity) && serverIdentity != null)
            {
                NetworkedPlayerController player = serverIdentity.GetComponent<NetworkedPlayerController>();
                if (player != null && !string.IsNullOrWhiteSpace(player.displayName))
                {
                    return player.displayName;
                }
            }

            return "Assigned Employee";
        }

        private static string FormatFirmLabel(FirmId firm)
        {
            return firm == FirmId.None ? "FIRM" : FirmNames.GetUpper(firm);
        }
    }
}
