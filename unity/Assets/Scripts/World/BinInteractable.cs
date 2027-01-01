using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>An office bin. A lighter sets it on fire, and if nobody puts it out the fire reaches the desks.</summary>
    public class BinInteractable : NetworkBehaviour, IHoldInteractable
    {
        private static readonly List<BinInteractable> Bins = new List<BinInteractable>();

        [SerializeField] public FirmId ownerFirm = FirmId.None;

        [SyncVar(hook = nameof(OnFire))]
        public bool isOnFire;

        private FireVisual _fire;

        public static IReadOnlyList<BinInteractable> All => Bins;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Bins.Clear();
        }

        private void OnEnable() => Bins.Add(this);

        private void OnDisable() => Bins.Remove(this);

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

        public bool CanInteract(NetworkedPlayerController player) => isOnFire || FireVisual.Holds(player, ItemType.Lighter);

        public string GetInteractionPrompt(NetworkedPlayerController player)
        {
            return !isOnFire ? "Set the bin on fire"
                : FireVisual.Holds(player, ItemType.FireExtinguisher) ? "Hold: put out the fire" : "On fire! (Need a fire extinguisher)";
        }

        public float HoldSeconds(NetworkedPlayerController player)
        {
            return isOnFire && FireVisual.Holds(player, ItemType.FireExtinguisher) ? FireVisual.PutOutSeconds : 0f;
        }

        [Server]
        public void ServerInteract(NetworkedPlayerController player)
        {
            if (!isOnFire)
            {
                if (!FireVisual.Holds(player, ItemType.Lighter))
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

                GameplaySfxManager.Instance?.RpcPlayFireAlarm(transform.position);
                player.TargetTradeFeedback(player.connectionToClient, true, "The bin is on fire. Walk away slowly.");
                return;
            }

            if (!FireVisual.Holds(player, ItemType.FireExtinguisher))
            {
                return;
            }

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
