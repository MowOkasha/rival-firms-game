using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Boss Office Security Camera Monitor interactable.
    /// Allows employees of <see cref="ownerFirm"/> to view live RenderTexture CCTV feeds
    /// and the Recent ID Badge Swipe Log via <see cref="SecurityCameraUI"/>.
    /// </summary>
    public class SecurityMonitorInteractable : NetworkBehaviour, IInteractable
    {
        [Header("Security Monitor Configuration")]
        [SerializeField] public FirmId ownerFirm = FirmId.FirmA;
        [SerializeField] public Transform seatPoint;
        [SerializeField] public MonitorScreen monitorScreen;
        [SerializeField] public Camera[] securityCameras;
        [SerializeField] public string[] cameraNames =
        {
            "Lobby Entrance",
            "Maintenance Backdoor",
            "Breakroom",
            "Printer Corner"
        };

        private void Start()
        {
            DisableAllCameras();
        }

        public bool CanInteract(NetworkedPlayerController interactor)
        {
            return interactor != null && interactor.firmId == ownerFirm;
        }

        public string GetInteractionPrompt(NetworkedPlayerController interactor)
        {
            return "Open Security Camera Monitor";
        }

        [Server]
        public void ServerInteract(NetworkedPlayerController interactor)
        {
            if (interactor == null || interactor.connectionToClient == null || !CanInteract(interactor))
            {
                return;
            }

            PlayerTasks.Done(interactor, TaskId.CheckCameras);
            TargetOpenSecurityMonitor(interactor.connectionToClient);
        }

        [TargetRpc]
        private void TargetOpenSecurityMonitor(NetworkConnectionToClient target)
        {
            if (SecurityCameraUI.Instance == null)
            {
                GameObject uiObj = new GameObject("SecurityCameraUI");
                uiObj.AddComponent<SecurityCameraUI>();
            }

            if (SecurityCameraUI.Instance != null)
            {
                NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
                if (local != null && seatPoint != null && monitorScreen != null)
                {
                    local.EnterSeatedComputerMode(
                        seatPoint.position,
                        seatPoint.rotation,
                        monitorScreen.mainScreen.transform.position,
                        monitorScreen,
                        () =>
                        {
                            if (SecurityCameraUI.Instance != null)
                            {
                                SecurityCameraUI.Instance.Close(false);
                            }
                        });
                }

                SecurityCameraUI.Instance.Open(this);
            }
        }

        public void DisableAllCameras()
        {
            if (securityCameras == null)
            {
                return;
            }

            for (int i = 0; i < securityCameras.Length; i++)
            {
                Camera cam = securityCameras[i];
                if (cam != null)
                {
                    cam.targetTexture = null;
                    cam.enabled = false;
                }
            }
        }
    }
}
