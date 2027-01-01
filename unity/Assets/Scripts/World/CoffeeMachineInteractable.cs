using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Physical Coffee Machine interactable for firm Breakrooms and the Shared Neutral Skyline Café.
    /// Pours physical CoffeeCup items into the player's Visible Hand (press [R] to drink)
    /// and allows Saboteurs / infiltrators to spike the machine.
    /// </summary>
    public class CoffeeMachineInteractable : NetworkBehaviour, IMultiInteractable
    {
        [Header("Coffee Machine Configuration")]
        [Tooltip("FirmA or FirmB for a firm breakroom machine, or FirmId.None for the Shared Neutral Skyline Café.")]
        [SerializeField] public FirmId ownerFirm = FirmId.FirmA;

        [Header("Synced State")]
        [SyncVar]
        public bool isSpiked;

        private const int Pour = 1;
        private const int Spike = 2;

        public void AddChoices(NetworkedPlayerController player, List<Choice> choices)
        {
            choices.Add(new Choice(Pour, ownerFirm == FirmId.None ? "Pour a café coffee" : "Pour a coffee"));
            if (!isSpiked && player != null && (player.GetComponent<PlayerInventory>().Has(ItemType.CoffeeSpiker) || ShouldSpike(player)))
            {
                choices.Add(new Choice(Spike, "Spike it"));
            }
        }

        [Server]
        public void ServerChoose(NetworkedPlayerController player, int id)
        {
            if (id == Spike)
            {
                ServerSpike(player);
            }
            else
            {
                ServerPour(player);
            }
        }

        public bool CanInteract(NetworkedPlayerController interactor)
        {
            return interactor != null;
        }

        public string GetInteractionPrompt(NetworkedPlayerController interactor)
        {
            if (ShouldSpike(interactor))
            {
                return "Spike Coffee Machine!";
            }

            if (ownerFirm == FirmId.None)
            {
                return "Pour Café Coffee Cup";
            }

            bool hasEspresso = FirmSystemsManager.Instance != null && FirmSystemsManager.Instance.HasEspresso(ownerFirm);
            return hasEspresso ? "Pour Premium Espresso Cup" : "Pour Breakroom Coffee Cup";
        }

        [Server]
        public void ServerInteract(NetworkedPlayerController interactor)
        {
            if (interactor == null)
            {
                return;
            }

            if (ShouldSpike(interactor))
            {
                ServerSpike(interactor);
            }
            else
            {
                ServerPour(interactor);
            }
        }

        [Server]
        private void ServerSpike(NetworkedPlayerController interactor)
        {
            isSpiked = true;
            BotWitness.Saw(interactor, Deed.SpikedCoffee);
            interactor.GetComponent<PlayerInventory>().ServerConsume(ItemType.CoffeeSpiker);
            interactor.TargetTradeFeedback(interactor.connectionToClient, true, "Coffee spiked. The next person will regret it.");
        }

        [Server]
        private void ServerPour(NetworkedPlayerController interactor)
        {
            PlayerInventory inv = interactor.GetComponent<PlayerInventory>();
            if (inv == null)
            {
                return;
            }

            bool hasEspresso = ownerFirm != FirmId.None
                && FirmSystemsManager.Instance != null
                && FirmSystemsManager.Instance.HasEspresso(ownerFirm);

            int quality = isSpiked ? -1 : (hasEspresso ? 1 : 0);
            bool given = inv.ServerGiveCoffeeCup(quality);

            if (!given)
            {
                if (interactor.connectionToClient != null)
                {
                    interactor.TargetTradeFeedback(
                        interactor.connectionToClient,
                        false,
                        "Your Visible Hand is full! Drop [G] or pocket [Q] your item before pouring coffee.");
                }
                return;
            }

            if (isSpiked)
            {
                isSpiked = false;
            }

            if (interactor.connectionToClient != null)
            {
                TargetPlayCoffeePour(interactor.connectionToClient);
                if (ownerFirm == FirmId.None)
                {
                    PlayerTasks.Done(interactor, TaskId.CafeCoffee);
                }

                string cupName = ownerFirm == FirmId.None
                    ? "Café Coffee"
                    : (hasEspresso ? "Premium Espresso" : "Breakroom Coffee");
                interactor.TargetTradeFeedback(
                    interactor.connectionToClient,
                    true,
                    $"Poured {cupName} Cup! Press [R] to drink.");
            }
        }

        [TargetRpc]
        private void TargetPlayCoffeePour(NetworkConnectionToClient target)
        {
            if (OfficeAmbienceAndFoleyManager.Instance != null)
            {
                OfficeAmbienceAndFoleyManager.Instance.PlayCoffeePour();
            }
        }

        private bool ShouldSpike(NetworkedPlayerController interactor)
        {
            if (interactor == null)
            {
                return false;
            }

            PlayerInventory inv = interactor.GetComponent<PlayerInventory>();
            ItemType held = inv != null ? inv.visibleHandItem : ItemType.None;

            if (held == ItemType.CoffeeSpiker)
            {
                return true;
            }

            // Infiltrators from the opposing firm can always spike rival coffee with an empty hand.
            if (ownerFirm != FirmId.None && interactor.firmId != ownerFirm && held == ItemType.None)
            {
                return true;
            }

            return false;
        }
    }
}
