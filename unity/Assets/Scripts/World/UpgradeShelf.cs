using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>One upgrade for sale on the shop counter in the meeting room. Lasts all match once bought.</summary>
    public class UpgradeShelf : NetworkBehaviour, IInteractable
    {
        private static readonly List<UpgradeShelf> Shelves = new List<UpgradeShelf>();

        [SerializeField] public FirmId ownerFirm = FirmId.None;
        [SerializeField] public string upgradeId = "firewall";
        [SerializeField] public string title = "Firewall";
        [SerializeField] public string effect = string.Empty;
        [SerializeField] public int price;
        [SerializeField] public GameObject priceTag;
        [SerializeField] public GameObject ownedTag;

        public static IReadOnlyList<UpgradeShelf> All => Shelves;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Shelves.Clear();

        private void OnEnable() => Shelves.Add(this);

        private void OnDisable() => Shelves.Remove(this);

        public bool IsOwned
        {
            get
            {
                FirmSystemsManager systems = FirmSystemsManager.Instance;
                return systems != null && upgradeId switch
                {
                    "firewall" => systems.HasFirewall(ownerFirm),
                    "backdoor_alarm" => systems.HasBackdoorAlarm(ownerFirm),
                    _ => systems.HasEspresso(ownerFirm)
                };
            }
        }

        private void Update()
        {
            bool owned = IsOwned;
            if (ownedTag != null && ownedTag.activeSelf != owned)
            {
                ownedTag.SetActive(owned);
                priceTag.SetActive(!owned);
            }
        }

        public bool CanInteract(NetworkedPlayerController player) => player != null && player.firmId == ownerFirm;

        public string GetInteractionPrompt(NetworkedPlayerController player)
        {
            return IsOwned ? $"{title}: yours. {effect}"
                : player.role == FirmRole.Boss ? $"Buy {title} (${price:N0}). {effect}" : $"{title}, ${price:N0}. Only the Boss can buy. {effect}";
        }

        [Server]
        public void ServerInteract(NetworkedPlayerController player)
        {
            if (FirmSystemsManager.Instance != null)
            {
                bool bought = FirmSystemsManager.Instance.ServerPurchaseUpgrade(player, upgradeId, out string feedback);
                player.TargetTradeFeedback(player.connectionToClient, bought, feedback);
            }
        }
    }
}
