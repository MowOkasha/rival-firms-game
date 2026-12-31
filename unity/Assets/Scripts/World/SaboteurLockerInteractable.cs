using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Boss-only Saboteur Kit Locker located inside each firm's Boss Glass Office.
    /// Purchases the Saboteur Kit ($5,000) via FirmSystemsManager and issues the kit to the Boss's inventory.
    /// </summary>
    public class SaboteurLockerInteractable : NetworkBehaviour, IInteractable
    {
        [Header("Locker Configuration")]
        [SerializeField] public FirmId ownerFirm = FirmId.FirmA;

        public bool CanInteract(NetworkedPlayerController interactor)
        {
            if (interactor == null)
            {
                return false;
            }

            return interactor.firmId == ownerFirm && interactor.role == FirmRole.Boss;
        }

        public string GetInteractionPrompt(NetworkedPlayerController interactor)
        {
            if (FirmSystemsManager.Instance != null && FirmSystemsManager.Instance.IsSaboteurAssigned(ownerFirm))
            {
                return "Claim Saboteur Kit (Unlocked)";
            }

            return $"Purchase Saboteur Kit (${FirmSystemsManager.SaboteurKitCost:N0})";
        }

        [Server]
        public void ServerInteract(NetworkedPlayerController interactor)
        {
            if (!CanInteract(interactor))
            {
                return;
            }

            if (FirmSystemsManager.Instance == null)
            {
                if (interactor.connectionToClient != null)
                {
                    interactor.TargetTradeFeedback(interactor.connectionToClient, false, "FirmSystemsManager is unavailable.");
                }
                return;
            }

            string feedback;
            if (!FirmSystemsManager.Instance.IsSaboteurAssigned(ownerFirm))
            {
                bool purchased = FirmSystemsManager.Instance.ServerPurchaseUpgrade(interactor, "saboteur_kit", out feedback);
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
                feedback = "Saboteur Kit claimed from locker!";
            }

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
