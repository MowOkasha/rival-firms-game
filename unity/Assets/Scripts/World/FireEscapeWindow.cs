using System.Collections.Generic;
using System.Linq;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// The window from the fire escape into the Files room. Forcing it is quicker than the ceiling, but it screeches,
    /// and it sets off the back door alarm if the firm has one. From inside it opens for anybody.
    /// </summary>
    public class FireEscapeWindow : NetworkBehaviour, IHoldInteractable
    {
        public const float ForceSeconds = 4f;
        public const float EasySeconds = 0.8f;
        public const float ClimbSeconds = 0.9f;
        private const float StaysOpen = 2.5f;

        private static readonly List<FireEscapeWindow> Windows = new List<FireEscapeWindow>();

        [SerializeField] public FirmId ownerFirm;
        [SerializeField] public Transform sash;
        [SerializeField] public Vector3 outside;
        [SerializeField] public Vector3 sill;
        [SerializeField] public Vector3 inside;
        [SerializeField] public float raise = 0.62f;

        [SyncVar] private double _openUntil;
        private Vector3 _shut;

        public static FireEscapeWindow Of(FirmId firm) => Windows.FirstOrDefault(w => w.ownerFirm == firm);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Windows.Clear();

        private void OnEnable() => Windows.Add(this);

        private void OnDisable() => Windows.Remove(this);

        private void Awake() => _shut = sash.localPosition;

        private void Update()
        {
            Vector3 wanted = _shut + (NetworkTime.time < _openUntil ? Vector3.up * raise : Vector3.zero);
            sash.localPosition = Vector3.MoveTowards(sash.localPosition, wanted, Time.deltaTime * 3.2f);
        }

        private bool IsOutside(NetworkedPlayerController player) => player.transform.position.z > sill.z;

        private bool MustForce(NetworkedPlayerController player) => IsOutside(player) && player.firmId != ownerFirm && !DayEventManager.Is(DayEvent.OpenDay);

        public bool CanInteract(NetworkedPlayerController player) => player != null && !OfficeZones.IsUpstairs(player.transform.position);

        public string GetInteractionPrompt(NetworkedPlayerController player)
        {
            return MustForce(player) ? $"Hold: force {FirmNames.Get(ownerFirm)}'s window" : IsOutside(player) ? "Hold: climb in" : "Hold: climb out to the fire escape";
        }

        public float HoldSeconds(NetworkedPlayerController player) => MustForce(player) ? ForceSeconds : EasySeconds;

        [Server]
        public void ServerInteract(NetworkedPlayerController player)
        {
            bool goingIn = IsOutside(player);
            bool forced = MustForce(player);
            if (!player.GetComponent<LineRider>().ServerRide(goingIn ? new[] { outside, sill, inside } : new[] { inside, sill, outside }, ClimbSeconds, false))
            {
                return;
            }

            _openUntil = NetworkTime.time + StaysOpen;
            if (forced)
            {
                GameplaySfxManager.Instance?.RpcPlayAt(OfficeSound.WindowScreech, sill + Vector3.up * 0.6f);
                FirmSystemsManager.Instance?.ServerNotifyBackdoorOpened(ownerFirm);
            }
        }
    }
}
