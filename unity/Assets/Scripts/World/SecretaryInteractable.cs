using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Bribeable Lobby Secretary at the Shared Neutral Lobby Reception Desk.
    /// Accepts a $2,000 bribe from firm liquid cash in exchange for a 60-second
    /// Visitor Pass keycard into the opposing firm's office, and logs an anonymous
    /// daily gossip stat for the next morning's Daily Digest.
    /// </summary>
    public class SecretaryInteractable : NetworkBehaviour, IInteractable
    {
        public const float BribeCost = 2000f;
        public const float VisitorPassDuration = 60f;

        public bool CanInteract(NetworkedPlayerController player)
        {
            return player != null && player.firmId != FirmId.None;
        }

        public string GetInteractionPrompt(NetworkedPlayerController player)
        {
            if (player == null || player.firmId == FirmId.None)
            {
                return "Lobby Secretary";
            }

            FirmId rivalFirm = player.firmId == FirmId.FirmA ? FirmId.FirmB : FirmId.FirmA;
            PlayerInventory inventory = player.GetComponent<PlayerInventory>();
            if (inventory != null && inventory.HasValidVisitorPassFor(rivalFirm))
            {
                return "Lobby Secretary (Visitor Pass Active)";
            }

            return $"Bribe Secretary ($2,000 for 60s {FirmNames.Get(rivalFirm)} Visitor Keycard)";
        }

        [Server]
        public void ServerInteract(NetworkedPlayerController player)
        {
            if (player == null || player.firmId == FirmId.None)
            {
                return;
            }

            FirmId rivalFirm = player.firmId == FirmId.FirmA ? FirmId.FirmB : FirmId.FirmA;
            PlayerInventory inventory = player.GetComponent<PlayerInventory>();
            if (inventory == null)
            {
                return;
            }

            if (inventory.HasValidVisitorPassFor(rivalFirm))
            {
                if (player.connectionToClient != null)
                {
                    player.TargetTradeFeedback(
                        player.connectionToClient,
                        false,
                        $"You already have an active Visitor Pass for {FirmNames.Get(rivalFirm)}.");
                }
                return;
            }

            if (MarketManager.Instance == null)
            {
                if (player.connectionToClient != null)
                {
                    player.TargetTradeFeedback(
                        player.connectionToClient,
                        false,
                        "Firm accounts are currently unavailable.");
                }
                return;
            }

            bool paid = MarketManager.Instance.ServerDeductLiquidCash(player.firmId, BribeCost);
            if (!paid)
            {
                if (player.connectionToClient != null)
                {
                    player.TargetTradeFeedback(
                        player.connectionToClient,
                        false,
                        $"Insufficient liquid cash to bribe Secretary (need ${BribeCost:N0}).");
                }
                return;
            }

            inventory.ServerGrantVisitorPass(rivalFirm, VisitorPassDuration);

            // Also give the physical VisitorPass item if pocket or hand has room.
            if (inventory.visibleHandItem != ItemType.VisitorPass &&
                inventory.ServerGetHiddenPocketItem() != ItemType.VisitorPass)
            {
                inventory.ServerTryPickup(ItemType.VisitorPass);
            }

            MarketManager.Instance.ServerRecordDailyStat("bribe");

            if (player.connectionToClient != null)
            {
                player.TargetTradeFeedback(
                    player.connectionToClient,
                    true,
                    $"Bribed Secretary (-$2k)! You have a 60s Visitor Pass for {FirmNames.Get(rivalFirm)}.");
            }
        }
    }
}
