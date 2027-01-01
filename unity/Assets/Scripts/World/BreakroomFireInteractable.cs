using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Breakroom coffee counter & fire hazard interactable.
    /// Supports igniting fires with a Lighter, extinguishing with a Fire Extinguisher,
    /// and drinking Breakroom Coffee (with Premium Espresso speed buff or spiked slowdown).
    /// </summary>
    public class BreakroomFireInteractable : NetworkBehaviour, IHoldInteractable, IMultiInteractable, IBurnable
    {
        private const int Drink = 1;
        private const int Burn = 2;

        [Header("Breakroom Configuration")]
        [SerializeField] public FirmId ownerFirm = FirmId.FirmA;
        [SerializeField] public GameObject fireVisualRoot;

        [Header("Synced State")]
        [SyncVar(hook = nameof(OnFireChanged))]
        public bool isOnFire;

        [SyncVar]
        public bool coffeeSpiked;

        public bool IsBurning => isOnFire;

        public FirmId BurnFirm => ownerFirm;

        public Vector3 FirePoint => transform.position + Vector3.up * 0.3f;

        private void OnEnable() => Burnables.Add(this);

        private void OnDisable() => Burnables.Remove(this);

        private void Start()
        {
            EnsureFireVisual();
            ApplyFireVisual(isOnFire);
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            EnsureFireVisual();
            ApplyFireVisual(isOnFire);
        }

        public float HoldSeconds(NetworkedPlayerController interactor)
        {
            return isOnFire && FireVisual.Holds(interactor, ItemType.FireExtinguisher) ? FireVisual.PutOutSeconds : 0f;
        }

        public bool CanInteract(NetworkedPlayerController interactor)
        {
            return interactor != null;
        }

        private string DrinkLabel => FirmSystemsManager.Instance != null && FirmSystemsManager.Instance.HasEspresso(ownerFirm) ? "Drink an espresso" : "Drink a coffee";

        public void AddChoices(NetworkedPlayerController player, List<Choice> choices)
        {
            if (isOnFire)
            {
                return;
            }

            choices.Add(new Choice(Drink, DrinkLabel));
            if (FireVisual.HasLighter(player))
            {
                choices.Add(new Choice(Burn, "Burn the kitchen"));
            }
        }

        public string GetInteractionPrompt(NetworkedPlayerController interactor)
        {
            return !isOnFire ? FireVisual.Holds(interactor, ItemType.Lighter) ? "Burn the kitchen" : DrinkLabel
                : FireVisual.Holds(interactor, ItemType.FireExtinguisher) ? "Hold: put out the fire (or spray it)" : "On fire! (Need a fire extinguisher)";
        }

        [Server]
        public void ServerInteract(NetworkedPlayerController interactor)
        {
            if (interactor == null)
            {
                return;
            }

            if (!isOnFire)
            {
                ServerChoose(interactor, FireVisual.Holds(interactor, ItemType.Lighter) ? Burn : Drink);
            }
            else if (FireVisual.Holds(interactor, ItemType.FireExtinguisher))
            {
                ServerPutOut(interactor);
            }
            else
            {
                interactor.TargetTradeFeedback(interactor.connectionToClient, false, "You need a fire extinguisher.");
            }
        }

        [Server]
        public void ServerChoose(NetworkedPlayerController player, int id)
        {
            if (id == Burn)
            {
                if (isOnFire || !FireVisual.HasLighter(player))
                {
                    return;
                }

                isOnFire = true;
                BotWitness.Saw(player, Deed.StartedFire);
                MarketManager.Instance?.ServerRecordDailyStat("fire");
                MeetingManager.RecordFail(ownerFirm, "The breakroom was on fire. The coffee survived.");
                player.TargetTradeFeedback(player.connectionToClient, true, $"You set {FirmNames.Get(ownerFirm)}'s kitchen on fire!");
                return;
            }

            // A cup from the counter, drunk on the spot.
            bool espresso = FirmSystemsManager.Instance != null && FirmSystemsManager.Instance.HasEspresso(ownerFirm);
            PlayerInventory bag = player.GetComponent<PlayerInventory>();
            if (!bag.ServerGiveCoffeeCup(coffeeSpiked ? -1 : espresso ? 1 : 0))
            {
                player.TargetTradeFeedback(player.connectionToClient, false, "You need a free hand for the cup.");
                return;
            }

            bag.ServerUseHeldItem();
        }

        [Server]
        public void ServerDouse() => isOnFire = false;

        [Server]
        public void ServerPutOut(NetworkedPlayerController player)
        {
            isOnFire = false;
            PlayerTasks.Done(player, TaskId.FixSomething);
            player.TargetTradeFeedback(player.connectionToClient, true, "Kitchen fire out!");
            if (player.role == FirmRole.Intern && DemotionPoachingManager.Instance != null && player.firmId == ownerFirm)
            {
                DemotionPoachingManager.Instance.ServerReinstatePlayer(player, "Heroic office redemption!", out _);
            }
        }

        private void OnFireChanged(bool oldValue, bool newValue)
        {
            EnsureFireVisual();
            ApplyFireVisual(newValue);
        }

        private void EnsureFireVisual()
        {
            if (fireVisualRoot == null)
            {
                fireVisualRoot = FireVisual.Create(transform, transform.position + Vector3.up * 0.16f, 1.2f).gameObject;
            }
        }

        private void ApplyFireVisual(bool active)
        {
            if (fireVisualRoot != null)
            {
                fireVisualRoot.SetActive(active);
            }
        }
    }
}
