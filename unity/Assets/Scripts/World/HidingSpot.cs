using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>A supply cupboard, big enough for a person. Anyone can look inside, which takes a moment.</summary>
    public class HidingSpot : NetworkBehaviour, IHoldInteractable
    {
        public const float LookSeconds = 1.5f;
        private static readonly List<HidingSpot> Spots = new List<HidingSpot>();

        [SerializeField] public FirmId ownerFirm = FirmId.None;

        // Host only. The prompt never gives away whether somebody is in there.
        [System.NonSerialized] public uint insideNetId;

        public static IReadOnlyList<HidingSpot> All => Spots;

        /// <summary>Who is really in here. Somebody who left the game doesn't keep the cupboard full.</summary>
        [Server]
        private BonkIdentityController ServerSleeper()
        {
            return insideNetId != 0u && NetworkServer.spawned.TryGetValue(insideNetId, out NetworkIdentity found) && found != null
                && found.TryGetComponent(out BonkIdentityController sleeper) && sleeper.hiddenInNetId == netId ? sleeper : null;
        }

        public Vector3 InFront => transform.position + transform.forward * 1.15f + Vector3.up * 0.08f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Spots.Clear();
        }

        private void OnEnable() => Spots.Add(this);

        private void OnDisable() => Spots.Remove(this);

        private static uint BodyWith(NetworkedPlayerController player)
        {
            return player != null && player.TryGetComponent(out BonkIdentityController hands) ? hands.DraggingNetId : 0u;
        }

        public bool CanInteract(NetworkedPlayerController player) => player != null;

        public string GetInteractionPrompt(NetworkedPlayerController player) => BodyWith(player) != 0u ? "Hide the body" : "Hold: look inside";

        public float HoldSeconds(NetworkedPlayerController player) => BodyWith(player) != 0u ? 0f : LookSeconds;

        [Server]
        public void ServerInteract(NetworkedPlayerController player)
        {
            uint carried = BodyWith(player);
            if (carried != 0u && NetworkServer.spawned.TryGetValue(carried, out NetworkIdentity body) && body.TryGetComponent(out BonkIdentityController victim))
            {
                if (ServerSleeper() != null)
                {
                    player.TargetTradeFeedback(player.connectionToClient, false, "It's full. Somebody had the same idea.");
                    return;
                }

                victim.ServerHideIn(this);
                player.TargetTradeFeedback(player.connectionToClient, true, victim.isTased ? "Hidden. Now their friends have to search." : $"Hidden. They'll sleep {BonkIdentityController.ExtraSleepWhenHidden:0} seconds longer.");
                return;
            }

            BonkIdentityController sleeper = ServerSleeper();
            if (sleeper == null)
            {
                player.TargetTradeFeedback(player.connectionToClient, false, "Just mops.");
                return;
            }

            NetworkedPlayerController found = sleeper.GetComponent<NetworkedPlayerController>();
            if (found.firmId == player.firmId)
            {
                sleeper.ServerRescue(player);
            }
            else
            {
                sleeper.ServerLeaveHiding();
                player.TargetTradeFeedback(player.connectionToClient, true, $"{found.displayName} fell out!");
            }
        }
    }
}
