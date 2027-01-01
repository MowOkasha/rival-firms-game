using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Hands out every sabotage tool for free in the testing playground.
    /// The real offices have a closet of <see cref="ToolShelfItem"/> instead.
    /// </summary>
    public class SaboteurLockerInteractable : NetworkBehaviour, IInteractable
    {
        [Header("Locker Configuration")]
        [SerializeField] public FirmId ownerFirm = FirmId.FirmA;

        public bool CanInteract(NetworkedPlayerController interactor) => interactor != null;

        public string GetInteractionPrompt(NetworkedPlayerController interactor) => "Take every tool (testing)";

        [Server]
        public void ServerInteract(NetworkedPlayerController interactor)
        {
            if (interactor != null && interactor.TryGetComponent(out PlayerInventory inventory))
            {
                inventory.ServerGrantSaboteurKit();
            }
        }
    }
}
