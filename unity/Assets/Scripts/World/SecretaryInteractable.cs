using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Bribeable Reception Secretary (either firm-specific when guardedFirm is set, or neutral lobby).
    /// Own-firm employees get a friendly greeting; opposing-firm players can pay a $2,000 bribe
    /// from firm liquid cash for a 60-second Visitor Pass into the guarded firm's office.
    /// </summary>
    public class SecretaryInteractable : NetworkBehaviour, IInteractable
    {
        public const float BribeCost = 2000f;
        public const float VisitorPassDuration = 60f;

        [Header("Firm Reception Configuration")]
        [Tooltip("If set to FirmA or FirmB, this secretary guards that specific firm's reception.")]
        [SerializeField] public FirmId guardedFirm = FirmId.None;

        public bool CanInteract(NetworkedPlayerController player)
        {
            return player != null && player.firmId != FirmId.None;
        }

        public string GetInteractionPrompt(NetworkedPlayerController player)
        {
            if (player == null || player.firmId == FirmId.None)
            {
                return guardedFirm != FirmId.None
                    ? $"{FirmNames.Get(guardedFirm)} Secretary"
                    : "Lobby Secretary";
            }

            if (guardedFirm != FirmId.None)
            {
                string firmName = FirmNames.Get(guardedFirm);
                if (player.firmId == guardedFirm)
                {
                    return $"Speak to {firmName} Secretary";
                }

                PlayerInventory firmInv = player.GetComponent<PlayerInventory>();
                if (firmInv != null && firmInv.HasValidVisitorPassFor(guardedFirm))
                {
                    return $"{firmName} Secretary (Visitor Pass Active)";
                }

                return $"Bribe {firmName} Secretary ($2,000 for 60s Visitor Pass)";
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

            if (guardedFirm != FirmId.None && player.firmId == guardedFirm)
            {
                PlayerTasks.Done(player, TaskId.GreetReception);
                if (player.connectionToClient != null)
                {
                    player.TargetTradeFeedback(
                        player.connectionToClient,
                        true,
                        $"Welcome back to {FirmNames.Get(guardedFirm)}! Everything is quiet at reception.");
                }
                return;
            }

            FirmId targetFirm = guardedFirm != FirmId.None
                ? guardedFirm
                : (player.firmId == FirmId.FirmA ? FirmId.FirmB : FirmId.FirmA);

            PlayerInventory inventory = player.GetComponent<PlayerInventory>();
            if (inventory == null)
            {
                return;
            }

            if (inventory.HasValidVisitorPassFor(targetFirm))
            {
                if (player.connectionToClient != null)
                {
                    player.TargetTradeFeedback(
                        player.connectionToClient,
                        false,
                        $"You already have an active Visitor Pass for {FirmNames.Get(targetFirm)}.");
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

            inventory.ServerGrantVisitorPass(targetFirm, VisitorPassDuration);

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
                    $"Bribed {FirmNames.Get(targetFirm)} Secretary (-$2k)! You have a 60s Visitor Pass for {FirmNames.Get(targetFirm)}.");
            }
        }
    }
}
