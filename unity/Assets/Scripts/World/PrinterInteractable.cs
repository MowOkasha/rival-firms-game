using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Office Printer in each firm's Room_PrinterCorner.
    /// Allows firm Analysts, IT, or Boss (not Interns) to "Cook the Books" by printing a forged
    /// $5,000 trade receipt onto the Performance Board (+$0 real cash, vulnerable to rival IT scandal audits).
    /// </summary>
    public class PrinterInteractable : NetworkBehaviour, IInteractable
    {
        [Header("Printer Configuration")]
        [SerializeField] public FirmId ownerFirm = FirmId.FirmA;

        public bool CanInteract(NetworkedPlayerController player)
        {
            if (player == null)
            {
                return false;
            }

            if (ownerFirm != FirmId.None && player.EffectiveFirm != ownerFirm)
            {
                return false;
            }

            if (player.role == FirmRole.Intern || player.role == FirmRole.Unassigned)
            {
                return false;
            }

            bool isWorkday = MatchLoopManager.Instance != null
                && MatchLoopManager.Instance.currentPhase == MatchPhase.Workday;
            bool isConnectedForTesting = NetworkClient.isConnected || NetworkServer.active;

            return isWorkday || isConnectedForTesting;
        }

        public string GetInteractionPrompt(NetworkedPlayerController player)
        {
            return "Cook the Books (Print Fake Trade)";
        }

        [Server]
        public void ServerInteract(NetworkedPlayerController player)
        {
            if (player == null || !CanInteract(player))
            {
                return;
            }

            if (MarketManager.Instance == null)
            {
                if (player.connectionToClient != null)
                {
                    player.TargetTradeFeedback(player.connectionToClient, false, "Market system is not available.");
                }
                return;
            }

            bool ok = MarketManager.Instance.ServerCookTheBooks(player, out string feedback);

            if (ok && player.TryGetComponent(out PlayerInventory inventory))
            {
                if (inventory.visibleHandItem == ItemType.None)
                {
                    inventory.ServerTryPickup(ItemType.TradeReceipt);
                }
            }

            if (player.connectionToClient != null)
            {
                player.TargetTradeFeedback(player.connectionToClient, ok, feedback);
            }
        }
    }
}
