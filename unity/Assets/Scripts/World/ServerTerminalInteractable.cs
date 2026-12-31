using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Server & Mail Room terminal for each firm.
    /// Allows rival saboteurs holding a Fake-Email USB to inject forged tips,
    /// and allows own-firm IT/Hacker (or Boss for solo testing) to open the ITHackerUI.
    /// </summary>
    public class ServerTerminalInteractable : NetworkBehaviour, IInteractable
    {
        [Header("Terminal Configuration")]
        [SerializeField] public FirmId ownerFirm = FirmId.FirmA;

        public bool CanInteract(NetworkedPlayerController interactor)
        {
            if (interactor == null)
            {
                return false;
            }

            if (IsRivalWithFakeUsb(interactor))
            {
                return true;
            }

            bool isOwnFirm = ownerFirm == FirmId.None || interactor.firmId == ownerFirm;
            if (!isOwnFirm)
            {
                return false;
            }

            return interactor.role == FirmRole.ITHacker || interactor.role == FirmRole.Boss;
        }

        public string GetInteractionPrompt(NetworkedPlayerController interactor)
        {
            if (IsRivalWithFakeUsb(interactor))
            {
                return "Inject Fake-Email USB";
            }

            return "Open IT / Hacker Terminal";
        }

        [Server]
        public void ServerInteract(NetworkedPlayerController interactor)
        {
            if (interactor == null || interactor.connectionToClient == null || !CanInteract(interactor))
            {
                return;
            }

            if (IsRivalWithFakeUsb(interactor))
            {
                if (MarketManager.Instance == null || MarketManager.Instance.Stocks.Count == 0)
                {
                    interactor.TargetTradeFeedback(interactor.connectionToClient, false, "Market feed unavailable.");
                    return;
                }

                int stockIndex = Random.Range(0, MarketManager.Instance.Stocks.Count);
                bool fakeSurge = Random.value >= 0.5f;

                bool injected = MarketManager.Instance.ServerInjectForgedEmail(
                    ownerFirm,
                    stockIndex,
                    fakeSurge,
                    out string feedback);

                if (injected)
                {
                    PlayerInventory inventory = interactor.GetComponent<PlayerInventory>();
                    if (inventory != null)
                    {
                        inventory.ServerConsumeVisibleHandItem(ItemType.FakeEmailUsb);
                    }
                }

                interactor.TargetTradeFeedback(interactor.connectionToClient, injected, feedback);
                return;
            }

            FirmId resolvedFirm = ownerFirm != FirmId.None ? ownerFirm : interactor.firmId;
            TargetOpenITTerminal(interactor.connectionToClient, resolvedFirm);
        }

        private bool IsRivalWithFakeUsb(NetworkedPlayerController interactor)
        {
            if (interactor == null || ownerFirm == FirmId.None || interactor.firmId == ownerFirm)
            {
                return false;
            }

            PlayerInventory inventory = interactor.GetComponent<PlayerInventory>();
            return inventory != null && inventory.visibleHandItem == ItemType.FakeEmailUsb;
        }

        [TargetRpc]
        private void TargetOpenITTerminal(NetworkConnectionToClient target, FirmId firm)
        {
            if (ITHackerUI.Instance != null)
            {
                ITHackerUI.Instance.Open(firm);
            }
        }
    }
}
