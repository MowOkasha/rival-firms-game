using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// One thing for sale. In the Boss's closet the firm pays and only the Boss can buy. In the lobby's vending
    /// machines anybody buys with their own pay.
    /// </summary>
    public class ToolShelfItem : NetworkBehaviour, IInteractable
    {
        private static readonly List<ToolShelfItem> Shelves = new List<ToolShelfItem>();

        [SerializeField] public FirmId ownerFirm = FirmId.None;
        [SerializeField] public ItemType item;
        [SerializeField] public int price;
        [SerializeField] public int stockPerDay = 1;
        [SerializeField] public GameObject display;

        [SyncVar(hook = nameof(OnLeft))]
        public int left = 1;

        /// <summary>Paid from the buyer's own pocket.</summary>
        public bool IsPersonal => ownerFirm == FirmId.None;

        /// <summary>What it costs today.</summary>
        public int Price => IsPersonal && DayEventManager.Is(DayEvent.FreeStuff) ? 0 : price;

        public static IReadOnlyList<ToolShelfItem> All => Shelves;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Shelves.Clear();
        }

        private void OnEnable() => Shelves.Add(this);

        private void OnDisable() => Shelves.Remove(this);

        public override void OnStartClient()
        {
            base.OnStartClient();
            OnLeft(left, left);
        }

        private void OnLeft(int before, int now)
        {
            if (display != null)
            {
                display.SetActive(now > 0);
            }
        }

        public bool CanInteract(NetworkedPlayerController player) => player != null && (IsPersonal || player.firmId == ownerFirm);

        public string GetInteractionPrompt(NetworkedPlayerController player)
        {
            string name = ItemMetadata.GetDisplayName(item);
            if (left <= 0)
            {
                return $"{name}: sold out until tomorrow";
            }

            if (IsPersonal)
            {
                return $"Buy {name} (${Price:N0} of your own pay)";
            }

            return player.role == FirmRole.Boss ? $"Buy {name} (${Price:N0} of company money)" : $"{name}, ${Price:N0}. Only the Boss can buy";
        }

        [Server]
        public void ServerInteract(NetworkedPlayerController player)
        {
            bool bought = ServerBuy(player, out string feedback);
            if (player != null && player.connectionToClient != null)
            {
                player.TargetTradeFeedback(player.connectionToClient, bought, feedback);
            }
        }

        [Server]
        public bool ServerBuy(NetworkedPlayerController player, out string feedback)
        {
            string name = ItemMetadata.GetDisplayName(item);
            if (!CanInteract(player) || left <= 0 || !player.TryGetComponent(out PlayerInventory bag))
            {
                feedback = $"{name} is sold out until tomorrow.";
                return false;
            }

            if (!IsPersonal && player.role != FirmRole.Boss)
            {
                feedback = "Only the Boss can buy from the closet.";
                return false;
            }

            if (IsPersonal ? player.careerEarnings < Price : MarketManager.Instance == null || MarketManager.Instance.GetFirmFinance(ownerFirm).liquidCash < Price)
            {
                feedback = IsPersonal ? $"You need ${Price:N0} of your own. You have ${player.careerEarnings:N0}." : $"The firm needs ${Price:N0} in cash.";
                return false;
            }

            if (!bag.ServerTryPickup(item))
            {
                feedback = "Your hands are full.";
                return false;
            }

            if (IsPersonal)
            {
                player.careerEarnings -= Price;
                PlayerTasks.Done(player, TaskId.UseVending);
            }
            else
            {
                MarketManager.Instance.ServerDeductLiquidCash(ownerFirm, Price);
                PlayerTasks.Done(player, TaskId.BuyTool);
            }

            left--;
            feedback = IsPersonal ? $"Bought {name}." : ItemMetadata.IsSabotageTool(item) ? $"Bought {name}. Press E on your Saboteur to hand it over." : $"Bought {name}. Press E on someone to hand it over.";
            return true;
        }

        [Server]
        public static void ServerRestockAll()
        {
            foreach (ToolShelfItem shelf in Shelves)
            {
                shelf.left = shelf.stockPerDay * (shelf.IsPersonal && DayEventManager.Is(DayEvent.FreeStuff) ? 4 : 1);
            }
        }
    }
}
