using System.Collections.Generic;
using System.Linq;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// The maintenance hole in the empty floor above each office. Lift the panels out and a cable drops into the room
    /// below. It is slow to open but nobody hears it. The cable stays, so it is also a way out, until somebody who
    /// works there pulls it down.
    /// </summary>
    public class CeilingHatch : NetworkBehaviour, IHoldInteractable
    {
        public const float OpenSeconds = 5f;
        public const float SlideSeconds = 1.25f;
        public const float ClimbSeconds = 2.6f;

        private static readonly List<CeilingHatch> Hatches = new List<CeilingHatch>();

        [SerializeField] public FirmId ownerFirm;
        [SerializeField] public GameObject[] whenShut = new GameObject[0];
        [SerializeField] public GameObject[] whenOpen = new GameObject[0];
        [SerializeField] public Collider cableEnd;
        [SerializeField] public Vector3 top;
        [SerializeField] public Vector3 bottom;

        [SyncVar(hook = nameof(OnOpen))]
        public bool isOpen;

        public static CeilingHatch Of(FirmId firm) => Hatches.FirstOrDefault(h => h.ownerFirm == firm);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Hatches.Clear();

        private void OnEnable() => Hatches.Add(this);

        private void OnDisable() => Hatches.Remove(this);

        private void Start() => Show();

        private void OnOpen(bool before, bool now) => Show();

        private void Show()
        {
            foreach (GameObject part in whenShut)
            {
                part.SetActive(!isOpen);
            }

            foreach (GameObject part in whenOpen)
            {
                part.SetActive(isOpen);
            }

            cableEnd.enabled = isOpen;
        }

        public bool CanInteract(NetworkedPlayerController player) => player != null && OfficeZones.IsUpstairs(player.transform.position);

        public string GetInteractionPrompt(NetworkedPlayerController player) => isOpen ? "Zip down" : $"Hold: lift out the ceiling panels above {FirmNames.Get(ownerFirm)}";

        public float HoldSeconds(NetworkedPlayerController player) => isOpen ? 0f : OpenSeconds;

        [Server]
        public void ServerInteract(NetworkedPlayerController player)
        {
            if (!isOpen)
            {
                ServerSetOpen(true);
                return;
            }

            if (player.GetComponent<LineRider>().ServerRide(new[] { top, bottom }, SlideSeconds, true))
            {
                GameplaySfxManager.Instance?.RpcPlayAt(OfficeSound.ZipLine, (top + bottom) * 0.5f);
            }
        }

        [Server]
        public void ServerSetOpen(bool open)
        {
            isOpen = open;
            Show();
            GameplaySfxManager.Instance?.RpcPlayAt(OfficeSound.PanelScrape, top);
        }

        [Server]
        public static void ServerShutAll()
        {
            foreach (CeilingHatch hatch in Hatches)
            {
                hatch.isOpen = false;
                hatch.Show();
            }
        }
    }
}
