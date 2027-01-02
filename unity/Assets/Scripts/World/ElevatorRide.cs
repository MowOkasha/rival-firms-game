using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>The lobby elevator, and its doors one floor up. Everybody in the lobby can see who takes it.</summary>
    public class ElevatorRide : NetworkBehaviour, IHoldInteractable
    {
        public const float RideSeconds = 1.5f;

        [SerializeField] public Vector3 exit;
        [SerializeField] public float exitYaw;
        [SerializeField] public bool goesUp;

        private static bool Working => MatchLoopManager.Instance != null && MatchLoopManager.Instance.currentPhase == MatchPhase.Workday;

        // Nobody gets stuck upstairs: going down always works.
        public bool CanInteract(NetworkedPlayerController player) => player != null && (!goesUp || Working);

        public string GetInteractionPrompt(NetworkedPlayerController player) => goesUp ? "Hold: ride up to the empty floor" : "Hold: ride down to the lobby";

        public float HoldSeconds(NetworkedPlayerController player) => RideSeconds;

        [Server]
        public void ServerInteract(NetworkedPlayerController player)
        {
            if (player.TryGetComponent(out BonkIdentityController hands) && hands.DraggingNetId != 0u)
            {
                hands.ServerLetGo();
            }

            player.ServerTeleport(exit, Quaternion.Euler(0f, exitYaw, 0f));
            GameplaySfxManager.Instance?.RpcPlayAt(OfficeSound.ElevatorDing, transform.position + Vector3.up * 1.5f);
            GameplaySfxManager.Instance?.RpcPlayAt(OfficeSound.ElevatorDing, exit + Vector3.up * 1.5f);
        }
    }
}
