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

        [Header("Seated Mode Targets (Optional)")]
        [SerializeField] public Transform seatPoint;
        [SerializeField] public Transform monitorLookTarget;
        [SerializeField] public MonitorScreen monitorScreen;

        /// <summary>
        /// Computes the chair seat position, facing rotation, and monitor look target for Seated Computer Mode.
        /// Uses seatPoint/monitorLookTarget if assigned, otherwise computes a clean chair pose 0.78m in front of the terminal.
        /// </summary>
        public void GetSeatPose(out Vector3 seatPos, out Quaternion seatRot, out Vector3 monitorPos)
        {
            monitorPos = monitorLookTarget != null
                ? monitorLookTarget.position
                : transform.position + Vector3.up * (transform.position.y < 0.5f ? 1.15f : 0.2f);

            if (seatPoint != null)
            {
                seatPos = seatPoint.position;
                seatRot = seatPoint.rotation;
                return;
            }

            Vector3 flatForward = transform.forward;
            flatForward.y = 0f;
            if (flatForward.sqrMagnitude < 0.0001f)
            {
                flatForward = Vector3.forward;
            }
            flatForward.Normalize();

            float floorY = NetworkedPlayerController.LocalPlayer != null
                ? NetworkedPlayerController.LocalPlayer.transform.position.y
                : transform.position.y;

            seatPos = new Vector3(
                transform.position.x + flatForward.x * 0.78f,
                floorY,
                transform.position.z + flatForward.z * 0.78f);

            Vector3 lookDir = monitorPos - seatPos;
            lookDir.y = 0f;
            seatRot = lookDir.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(lookDir.normalized, Vector3.up)
                : Quaternion.LookRotation(-flatForward, Vector3.up);
        }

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
                    BotWitness.Saw(interactor, Deed.PlantedEmail);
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
            PlayerTasks.Done(interactor, TaskId.UseServerTerminal);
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
            NetworkedPlayerController localPlayer = NetworkedPlayerController.LocalPlayer;
            if (localPlayer != null)
            {
                GetSeatPose(out Vector3 seatPos, out Quaternion seatRot, out Vector3 monitorPos);
                localPlayer.EnterSeatedComputerMode(seatPos, seatRot, monitorPos, monitorScreen, () =>
                {
                    if (ITHackerUI.Instance != null)
                    {
                        ITHackerUI.Instance.Close(false);
                    }
                });
            }

            if (ITHackerUI.Instance != null)
            {
                ITHackerUI.Instance.Open(firm, monitorScreen);
            }
        }
    }
}
