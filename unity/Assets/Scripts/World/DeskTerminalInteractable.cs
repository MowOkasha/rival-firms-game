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

            if (ownerFirm != FirmId.None && interactor.firmId != ownerFirm)
            {
                return false;
            }

            if (isBossTerminal && interactor.role != FirmRole.Boss)
            {
                return false;
            }

            return true;
        }

        public string GetInteractionPrompt(NetworkedPlayerController interactor)
        {
            if (interactor != null && ownerFirm != FirmId.None && interactor.firmId != ownerFirm)
            {
                return "Rival Firm PC";
            }

            if (isBossTerminal)
            {
                if (interactor == null || interactor.role != FirmRole.Boss)
                {
                    return "Boss Terminal (Boss Only)";
                }

                return "Use Boss Main Terminal";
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

            FirmId resolvedFirm = ownerFirm != FirmId.None ? ownerFirm : interactor.firmId;
            TargetOpenTerminal(interactor.connectionToClient, isBossTerminal, resolvedFirm);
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
