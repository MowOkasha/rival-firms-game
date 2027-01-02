using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>The bottom of the cable: climb back out, or pull it down if this is your office.</summary>
    public class ZipLineEnd : NetworkBehaviour, IHoldInteractable
    {
        public const float ClipSeconds = 1f;
        public const float PullSeconds = 2f;

        [SerializeField] public CeilingHatch hatch;

        private bool IsHome(NetworkedPlayerController player) => player.firmId == hatch.ownerFirm;

        public bool CanInteract(NetworkedPlayerController player) => player != null && hatch.isOpen && !OfficeZones.IsUpstairs(player.transform.position);

        public string GetInteractionPrompt(NetworkedPlayerController player) => IsHome(player) ? "Hold: pull the cable down and shut the ceiling" : "Hold: climb back up";

        public float HoldSeconds(NetworkedPlayerController player) => IsHome(player) ? PullSeconds : ClipSeconds;

        [Server]
        public void ServerInteract(NetworkedPlayerController player)
        {
            if (IsHome(player))
            {
                hatch.ServerSetOpen(false);
                player.TargetTradeFeedback(player.connectionToClient, true, "Nobody is coming through that ceiling now.");
                return;
            }

            player.GetComponent<LineRider>().ServerRide(new[] { hatch.bottom, hatch.top }, CeilingHatch.ClimbSeconds, true);
        }
    }
}
