using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Saboteur Kit Locker located inside each firm's Boss Glass Office.
    /// Accessible by the Firm Boss (to purchase & claim) and by the Boss-assigned Saboteur
    /// (to claim today's assigned Saboteur Kit).
    /// </summary>
    public class SaboteurLockerInteractable : NetworkBehaviour, IInteractable
    {
        [Header("Locker Configuration")]
        [SerializeField] public FirmId ownerFirm = FirmId.FirmA;

        public bool CanInteract(NetworkedPlayerController interactor)
        {
            if (interactor == null || interactor.firmId != ownerFirm)
            {
                return false;
            }

            if (interactor.role == FirmRole.Boss)
            {
                return true;
            }

            return FirmSystemsManager.Instance != null
                && FirmSystemsManager.Instance.GetAssignedSaboteurNetId(ownerFirm) == interactor.netId;
        }

        public string GetInteractionPrompt(NetworkedPlayerController interactor)
        {
            FirmSystemsManager systems = FirmSystemsManager.Instance;
            if (systems != null && systems.IsSaboteurKitClaimed(ownerFirm))
            {
                return "Saboteur Kit Already Claimed Today";
            }

            if (interactor != null
                && systems != null
                && systems.GetAssignedSaboteurNetId(ownerFirm) == interactor.netId)
            {
                return "Claim Assigned Saboteur Kit";
            }

            if (systems != null && systems.IsSaboteurAssigned(ownerFirm))
            {
                return "Claim Saboteur Kit (Unlocked)";
            }

            return $"Purchase & Claim Saboteur Kit (${FirmSystemsManager.SaboteurKitCost:N0})";
        }

        [Server]
        public void ServerInteract(NetworkedPlayerController interactor)
        {
            if (!CanInteract(interactor))
            {
                return;
            }

            FirmSystemsManager systems = FirmSystemsManager.Instance;
            if (systems == null)
            {
                if (interactor.connectionToClient != null)
                {
                    interactor.TargetTradeFeedback(interactor.connectionToClient, false, "FirmSystemsManager is unavailable.");
                }
                return;
            }

            if (systems.IsSaboteurKitClaimed(ownerFirm))
            {
                if (interactor.connectionToClient != null)
                {
                    interactor.TargetTradeFeedback(
                        interactor.connectionToClient,
                        false,
                        "Today's Saboteur Kit has already been claimed from the locker.");
                }
                return;
            }

            string feedback;
            if (!systems.IsSaboteurAssigned(ownerFirm))
            {
                bool purchased = systems.ServerPurchaseUpgrade(interactor, "saboteur_kit", out feedback);
                if (!purchased)
                {
                    if (interactor.connectionToClient != null)
                    {
                        interactor.TargetTradeFeedback(interactor.connectionToClient, false, feedback);
                    }
                    return;
                }
            }
            else
            {
                bool isAssignedSaboteur = systems.GetAssignedSaboteurNetId(ownerFirm) == interactor.netId;
                feedback = isAssignedSaboteur
                    ? "Assigned Saboteur Kit claimed from locker!"
                    : "Saboteur Kit claimed from locker!";
            }

            systems.ServerMarkSaboteurKitClaimed(ownerFirm, true);

            PlayerInventory inventory = interactor.GetComponent<PlayerInventory>();
            if (inventory != null)
            {
                inventory.ServerGrantSaboteurKit();
            }

            if (interactor.connectionToClient != null)
            {
                interactor.TargetTradeFeedback(interactor.connectionToClient, true, feedback);
            }
        }
    }
}
