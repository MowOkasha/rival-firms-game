using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>A chair at the meeting table. Staff pick one and sit down with E. The Boss stands at the podium.</summary>
    public class MeetingSeat : NetworkBehaviour, IInteractable
    {
        private static readonly List<MeetingSeat> Seats = new List<MeetingSeat>();

        [SerializeField] public FirmId ownerFirm = FirmId.None;

        /// <summary>Who sits here, or 0.</summary>
        [SyncVar] private uint _sitter;

        private Collider _collider;

        public static IReadOnlyList<MeetingSeat> All => Seats;

        public bool IsFree => _sitter == 0u;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Seats.Clear();

        private void Awake() => _collider = GetComponent<Collider>();

        private void OnEnable() => Seats.Add(this);

        private void OnDisable() => Seats.Remove(this);

        /// <summary>The chair this player sits on, or null.</summary>
        public static MeetingSeat Of(NetworkedPlayerController player)
        {
            if (player == null || !player.isSeatedAtDesk)
            {
                return null;
            }

            foreach (MeetingSeat seat in Seats)
            {
                if (seat._sitter == player.netId)
                {
                    return seat;
                }
            }

            return null;
        }

        private void Update()
        {
            // A taken chair must not get in the way of looking at the person on it.
            if (_collider.enabled != IsFree)
            {
                _collider.enabled = IsFree;
            }

            if (isServer && _sitter != 0u && !IsStillSitting())
            {
                _sitter = 0u;
            }
        }

        private bool IsStillSitting()
        {
            return NetworkServer.spawned.TryGetValue(_sitter, out NetworkIdentity who) && who != null
                && who.TryGetComponent(out NetworkedPlayerController player) && player.isSeatedAtDesk && !player.isAway;
        }

        public bool CanInteract(NetworkedPlayerController player)
        {
            return player != null && IsFree && player.firmId == ownerFirm && player.role != FirmRole.Boss
                && MatchLoopManager.Instance != null && MatchLoopManager.Instance.currentPhase == MatchPhase.Boardroom;
        }

        public string GetInteractionPrompt(NetworkedPlayerController player) => "Sit here";

        [Server]
        public void ServerInteract(NetworkedPlayerController player)
        {
            if (!CanInteract(player))
            {
                return;
            }

            foreach (MeetingSeat seat in Seats)
            {
                if (seat._sitter == player.netId)
                {
                    seat._sitter = 0u;
                }
            }

            _sitter = player.netId;
            player.ServerSitInMeeting(transform.position, transform.rotation);
        }
    }
}
