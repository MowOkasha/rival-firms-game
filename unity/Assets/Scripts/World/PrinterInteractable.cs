using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Office Printer in each firm's Room_PrinterCorner.
    /// Allows firm Analysts, IT, or Boss (not Interns) to "Cook the Books" by printing a forged
    /// $5,000 trade receipt onto the Performance Board (+$0 real cash, vulnerable to rival IT scandal audits).
    /// Also supports slapstick sabotage: jamming with Wire Cutters, igniting with a Lighter,
    /// extinguishing with a Fire Extinguisher (reinstating Interns!), and repairing paper jams.
    /// </summary>
    public class PrinterInteractable : NetworkBehaviour, IHoldInteractable, IMultiInteractable, IBurnable
    {
        private const int Print = 1;
        private const int Repair = 2;
        private const int Burn = 3;
        private const int Jam = 4;

        [Header("Printer Configuration")]
        [SerializeField] public FirmId ownerFirm = FirmId.FirmA;
        [SerializeField] public GameObject fireVisualRoot;

        [Header("Synced Sabotage State")]
        [SyncVar]
        public bool isJammed;

        [SyncVar(hook = nameof(OnFireChanged))]
        public bool isOnFire;

        /// <summary>
        /// Local client timestamp of the last successful print action (used by WorldPropAnimator.PrinterVibrate).
        /// </summary>
        public float LastUsedTime { get; private set; } = -999f;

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

        public bool IsBurning => isOnFire;

        public FirmId BurnFirm => ownerFirm;

        public Vector3 FirePoint => transform.position + Vector3.up * 0.5f;

        private void OnEnable() => Burnables.Add(this);

        private void OnDisable() => Burnables.Remove(this);

        public float HoldSeconds(NetworkedPlayerController interactor)
        {
            return isOnFire && FireVisual.Holds(interactor, ItemType.FireExtinguisher) ? FireVisual.PutOutSeconds : 0f;
        }

        private bool MayPrint(NetworkedPlayerController player)
        {
            return (ownerFirm == FirmId.None || player.EffectiveFirm == ownerFirm) && player.role != FirmRole.Intern && player.role != FirmRole.Unassigned;
        }

        public void AddChoices(NetworkedPlayerController player, List<Choice> choices)
        {
            if (player == null || isOnFire)
            {
                return;
            }

            if (isJammed)
            {
                choices.Add(new Choice(Repair, "Fix the paper jam"));
            }
            else if (MayPrint(player))
            {
                choices.Add(new Choice(Print, "Print a fake trade"));
            }

            PlayerInventory bag = player.GetComponent<PlayerInventory>();
            if (bag.Has(ItemType.Lighter))
            {
                choices.Add(new Choice(Burn, "Burn the printer"));
            }

            if (!isJammed && bag.Has(ItemType.WireCutters))
            {
                choices.Add(new Choice(Jam, "Jam it with wire cutters"));
            }
        }

        public bool CanInteract(NetworkedPlayerController player)
        {
            if (player == null)
            {
                return false;
            }

            PlayerInventory bag = player.GetComponent<PlayerInventory>();
            return isOnFire || isJammed || MayPrint(player) || bag.Has(ItemType.Lighter) || bag.Has(ItemType.WireCutters);
        }

        /// <summary>What a bot means by pressing E: whatever it is holding says it.</summary>
        private int DefaultFor(NetworkedPlayerController player)
        {
            ItemType held = GetHeldItem(player);
            return held == ItemType.Lighter ? Burn : isJammed ? Repair : held == ItemType.WireCutters || !MayPrint(player) ? Jam : Print;
        }

        public string GetInteractionPrompt(NetworkedPlayerController player)
        {
            if (isOnFire)
            {
                return GetHeldItem(player) == ItemType.FireExtinguisher ? "Hold: put out the fire (or spray it)" : "On fire! (Need a fire extinguisher)";
            }

            return DefaultFor(player) switch
            {
                Burn => "Burn the printer",
                Repair => "Fix the paper jam",
                Jam => "Jam it with wire cutters",
                _ => "Print a fake trade"
            };
        }

        [Server]
        public void ServerDouse() => isOnFire = false;

        [Server]
        public void ServerPutOut(NetworkedPlayerController player)
        {
            isOnFire = false;
            PlayerTasks.Done(player, TaskId.FixSomething);
            player.TargetTradeFeedback(player.connectionToClient, true, "Printer fire out!");
            if (player.role == FirmRole.Intern && DemotionPoachingManager.Instance != null && player.firmId == ownerFirm)
            {
                DemotionPoachingManager.Instance.ServerReinstatePlayer(player, "Heroic printer fire rescue!", out _);
            }
        }

        [Server]
        public void ServerInteract(NetworkedPlayerController player)
        {
            if (player == null || !CanInteract(player))
            {
                return;
            }

            if (!isOnFire)
            {
                ServerChoose(player, DefaultFor(player));
            }
            else if (GetHeldItem(player) == ItemType.FireExtinguisher)
            {
                ServerPutOut(player);
            }
            else
            {
                player.TargetTradeFeedback(player.connectionToClient, false, "You need a fire extinguisher.");
            }
        }

        [Server]
        public void ServerChoose(NetworkedPlayerController player, int id)
        {
            PlayerInventory bag = player.GetComponent<PlayerInventory>();
            if (isOnFire)
            {
                return;
            }

            switch (id)
            {
                case Burn when bag.Has(ItemType.Lighter):
                    isOnFire = true;
                    BotWitness.Saw(player, Deed.StartedFire);
                    MarketManager.Instance?.ServerRecordDailyStat("fire");
                    MeetingManager.RecordFail(ownerFirm, "The printer was set on fire. Honestly, fair.");
                    player.TargetTradeFeedback(player.connectionToClient, true, $"You set {FirmNames.Get(ownerFirm)}'s printer on fire!");
                    return;
                case Repair when isJammed:
                    isJammed = false;
                    PlayerTasks.Done(player, TaskId.FixSomething);
                    player.TargetTradeFeedback(player.connectionToClient, true, "Jam cleared. The printer works again.");
                    return;
                case Jam when !isJammed && bag.Has(ItemType.WireCutters):
                    isJammed = true;
                    player.TargetTradeFeedback(player.connectionToClient, true, $"You jammed {FirmNames.Get(ownerFirm)}'s printer.");
                    return;
                case Print when !isJammed && MayPrint(player):
                    break;
                default:
                    return;
            }

            // 5. Cook the Books (normal working printer)
            if (MarketManager.Instance == null)
            {
                if (player.connectionToClient != null)
                {
                    player.TargetTradeFeedback(player.connectionToClient, false, "Market system is not available.");
                }
                return;
            }

            bool ok = MarketManager.Instance.ServerCookTheBooks(player, out string feedback);

            if (ok && player.TryGetComponent(out PlayerInventory inventory))
            {
                if (inventory.visibleHandItem == ItemType.None)
                {
                    inventory.ServerTryPickup(ItemType.TradeReceipt);
                }
            }

            if (ok)
            {
                RpcNotifyPrinterUsed();
            }

            if (player.connectionToClient != null)
            {
                if (ok)
                {
                    TargetPlayPrinterWhir(player.connectionToClient);
                }

                player.TargetTradeFeedback(player.connectionToClient, ok, feedback);
            }
        }

        [ClientRpc]
        private void RpcNotifyPrinterUsed()
        {
            LastUsedTime = Time.time;
        }

        [TargetRpc]
        private void TargetPlayPrinterWhir(NetworkConnectionToClient target)
        {
            if (OfficeAmbienceAndFoleyManager.Instance != null)
            {
                OfficeAmbienceAndFoleyManager.Instance.PlayPrinterWhir();
            }
        }

        private static ItemType GetHeldItem(NetworkedPlayerController player)
        {
            if (player == null)
            {
                return ItemType.None;
            }

            PlayerInventory inventory = player.GetComponent<PlayerInventory>();
            return inventory != null ? inventory.visibleHandItem : ItemType.None;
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
                fireVisualRoot = FireVisual.Create(transform, transform.position + Vector3.up * 0.4f, 1.05f).gameObject;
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
