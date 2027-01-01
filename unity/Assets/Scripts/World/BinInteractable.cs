using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// A bin. Throw things away in it for good, or set it on fire with a lighter. If nobody puts it out, the sprinklers do.
    /// </summary>
    public class BinInteractable : NetworkBehaviour, IHoldInteractable, IMultiInteractable, IBurnable
    {
        private const int Burn = 1;
        private const int Throw = 2;
        private static readonly List<BinInteractable> Bins = new List<BinInteractable>();

        [SerializeField] public FirmId ownerFirm = FirmId.None;

        [SyncVar(hook = nameof(OnFire))]
        public bool isOnFire;

        private FireVisual _fire;

        public static IReadOnlyList<BinInteractable> All => Bins;

        public bool IsBurning => isOnFire;

        public FirmId BurnFirm => ownerFirm;

        public Vector3 FirePoint => transform.position + Vector3.up * 0.5f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Bins.Clear();
        }

        private void OnEnable()
        {
            Bins.Add(this);
            Burnables.Add(this);
        }

        private void OnDisable()
        {
            Bins.Remove(this);
            Burnables.Remove(this);
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            OnFire(false, isOnFire);
        }

        private void OnFire(bool before, bool burning)
        {
            if (burning && _fire == null)
            {
                _fire = FireVisual.Create(transform, transform.position + Vector3.up * 0.42f, 0.8f);
            }

            if (_fire != null)
            {
                _fire.gameObject.SetActive(burning);
            }
        }

        private static ItemType HandOf(NetworkedPlayerController player)
        {
            return player != null && player.TryGetComponent(out PlayerInventory bag) ? bag.visibleHandItem : ItemType.None;
        }

        public void AddChoices(NetworkedPlayerController player, List<Choice> choices)
        {
            if (isOnFire)
            {
                return;
            }

            if (FireVisual.HasLighter(player))
            {
                choices.Add(new Choice(Burn, "Set it on fire"));
            }

            ItemType hand = HandOf(player);
            if (hand != ItemType.None)
            {
                choices.Add(new Choice(Throw, $"Throw away the {ItemMetadata.GetDisplayName(hand).ToLowerInvariant()}"));
            }
        }

        public bool CanInteract(NetworkedPlayerController player) => isOnFire || FireVisual.HasLighter(player) || HandOf(player) != ItemType.None;

        public string GetInteractionPrompt(NetworkedPlayerController player)
        {
            return !isOnFire ? FireVisual.HasLighter(player) ? "Set the bin on fire" : "Throw it away"
                : FireVisual.Holds(player, ItemType.FireExtinguisher) ? "Hold: put out the fire (or spray it)" : "On fire! (Need a fire extinguisher)";
        }

        public float HoldSeconds(NetworkedPlayerController player)
        {
            return isOnFire && FireVisual.Holds(player, ItemType.FireExtinguisher) ? FireVisual.PutOutSeconds : 0f;
        }

        [Server]
        public void ServerInteract(NetworkedPlayerController player)
        {
            if (isOnFire)
            {
                if (FireVisual.Holds(player, ItemType.FireExtinguisher))
                {
                    ServerPutOut(player);
                }

                return;
            }

            ServerChoose(player, FireVisual.HasLighter(player) ? Burn : Throw);
        }

        [Server]
        public void ServerChoose(NetworkedPlayerController player, int id)
        {
            if (id == Throw)
            {
                ItemType gone = player.GetComponent<PlayerInventory>().ServerTakeHandItem();
                if (gone != ItemType.None)
                {
                    player.TargetTradeFeedback(player.connectionToClient, true, $"{ItemMetadata.GetDisplayName(gone)} binned. Nobody will ever find it.");
                }

                return;
            }

            if (isOnFire || !FireVisual.HasLighter(player))
            {
                return;
            }

            isOnFire = true;
            BotWitness.Saw(player, Deed.StartedFire);
            MarketManager.Instance?.ServerRecordDailyStat("fire");
            if (ownerFirm != FirmId.None)
            {
                MeetingManager.RecordFail(ownerFirm, "A bin was on fire. We all walked past it.");
            }

            player.TargetTradeFeedback(player.connectionToClient, true, "The bin is on fire. Walk away slowly.");
        }

        [Server]
        public void ServerDouse() => isOnFire = false;

        [Server]
        public void ServerPutOut(NetworkedPlayerController player)
        {
            isOnFire = false;
            PlayerTasks.Done(player, TaskId.FixSomething);
            player.TargetTradeFeedback(player.connectionToClient, true, "Fire out!");
            if (player.role == FirmRole.Intern && DemotionPoachingManager.Instance != null && player.firmId == ownerFirm)
            {
                DemotionPoachingManager.Instance.ServerReinstatePlayer(player, "Saved a bin!", out _);
            }
        }
    }
}
