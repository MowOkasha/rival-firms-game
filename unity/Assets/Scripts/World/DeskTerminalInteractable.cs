using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Interactive Desk PC or Boss Main Terminal.
    /// Validates firm membership and Boss-only access on the server, then opens
    /// the local DeskTerminalUI on the interacting client via TargetRpc.
    /// </summary>
    public class DeskTerminalInteractable : NetworkBehaviour, IInteractable
    {
        [Header("Terminal Configuration")]
        [SerializeField] public FirmId ownerFirm = FirmId.FirmA;
        [SerializeField] public bool isBossTerminal;
        [SerializeField] public string terminalLabel = "Analyst Desk PC";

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

            if (isBossTerminal)
            {
                if (ownerFirm != FirmId.None && interactor.firmId != ownerFirm)
                {
                    return false;
                }

                return interactor.role == FirmRole.Boss;
            }

            if (ownerFirm != FirmId.None && interactor.EffectiveFirm != ownerFirm)
            {
                return false;
            }

            return true;
        }

        public string GetInteractionPrompt(NetworkedPlayerController interactor)
        {
            bool powerCut = FirmSystemsManager.Instance != null && FirmSystemsManager.Instance.IsPowerCut(ownerFirm);
            if (powerCut)
            {
                return "PC Offline (Power Cut!)";
            }

            if (IsRivalWithFakeUsb(interactor))
            {
                return "Inject Fake-Email USB";
            }

            if (isBossTerminal)
            {
                if (interactor != null && ownerFirm != FirmId.None && interactor.firmId != ownerFirm)
                {
                    return "Rival Boss Terminal";
                }

                if (interactor == null || interactor.role != FirmRole.Boss)
                {
                    return "Boss Terminal (Boss Only)";
                }

                return "Use Boss Main Terminal";
            }

            if (interactor != null && ownerFirm != FirmId.None && interactor.EffectiveFirm != ownerFirm)
            {
                return "Rival Firm PC";
            }

            string label = string.IsNullOrWhiteSpace(terminalLabel) ? "Analyst Desk PC" : terminalLabel.Trim();
            return $"Use {label}";
        }

        [Server]
        public void ServerInteract(NetworkedPlayerController interactor)
        {
            if (interactor == null || interactor.connectionToClient == null)
            {
                return;
            }

            if (!CanInteract(interactor))
            {
                return;
            }

            if (FirmSystemsManager.Instance != null && FirmSystemsManager.Instance.IsPowerCut(ownerFirm))
            {
                interactor.TargetTradeFeedback(interactor.connectionToClient, false, "PC Offline (Power Cut!) — Repair the Breaker Panel.");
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

            FirmId resolvedFirm = ownerFirm != FirmId.None ? ownerFirm : interactor.EffectiveFirm;
            TargetOpenTerminal(interactor.connectionToClient, isBossTerminal, resolvedFirm);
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
        private void TargetOpenTerminal(NetworkConnectionToClient target, bool bossTerminal, FirmId firm)
        {
            if (DeskTerminalUI.Instance != null)
            {
                DeskTerminalUI.Instance.Open(bossTerminal, firm);
            }
        }
    }
}
