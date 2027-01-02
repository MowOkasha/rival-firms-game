using System.Collections.Generic;
using System.Linq;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Each firm's safe, in the Archive. Cracking it is the reason to break in: the money is worth far more than
    /// anything a hacker sees, but only once somebody has carried it all the way home. Until then the firm that was
    /// robbed sees the bag on their map and can take it back.
    /// </summary>
    public class OfficeSafe : NetworkBehaviour, IKeyPuzzle
    {
        public const float Loot = 15000f;
        public const int ThiefPay = 1500;
        public const int FinderPay = 500;
        public const float RevealSeconds = 120f;
        public const float CarrySpeed = 0.85f;
        private const float Tick = 0.25f;

        private static readonly List<OfficeSafe> Safes = new List<OfficeSafe>();

        [SerializeField] public FirmId ownerFirm;
        [SerializeField] public Transform door;
        [SerializeField] public GameObject cash;

        [SyncVar(hook = nameof(OnEmpty))]
        public bool isEmpty;

        /// <summary>Stolen and not home yet.</summary>
        [SyncVar] public bool bagIsOut;
        [SyncVar] public Vector3 bagAt;

        private float _nextTick;
        private float _missing;

        public static IReadOnlyList<OfficeSafe> All => Safes;

        public static OfficeSafe Of(FirmId firm) => Safes.FirstOrDefault(s => s.ownerFirm == firm);

        /// <summary>The bag with this firm's money in it.</summary>
        public static ItemType BagOf(FirmId firm) => firm == FirmId.FirmA ? ItemType.CashJKMorgan : firm == FirmId.FirmB ? ItemType.CashColdman : ItemType.None;

        public ItemType Bag => BagOf(ownerFirm);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Safes.Clear();

        private void OnEnable() => Safes.Add(this);

        private void OnDisable() => Safes.Remove(this);

        private void Start() => OnEmpty(isEmpty, isEmpty);

        private void OnEmpty(bool before, bool now)
        {
            cash.SetActive(!now);
            door.localRotation = Quaternion.Euler(0f, now ? -112f : 0f, 0f);
        }

        // ------------------------------------------------------------------
        // Cracking it
        // ------------------------------------------------------------------

        private static bool Working => MatchLoopManager.Instance != null && MatchLoopManager.Instance.currentPhase == MatchPhase.Workday;

        private bool CanBeCrackedBy(NetworkedPlayerController player)
        {
            return player != null && !isEmpty && Working && player.firmId != FirmId.None && player.firmId != ownerFirm && !DayEventManager.Is(DayEvent.OpenDay);
        }

        public bool CanInteract(NetworkedPlayerController player) => player != null;

        public string GetInteractionPrompt(NetworkedPlayerController player)
        {
            if (player.firmId == ownerFirm)
            {
                return isEmpty ? bagIsOut ? "Our safe. ROBBED! The bag is on your map" : "Our safe. Empty until tomorrow" : $"Our safe. ${Loot:N0} inside";
            }

            return isEmpty ? "Empty" : DayEventManager.Is(DayEvent.OpenDay) ? "Bolted shut for Open Day" : $"Crack the safe (${Loot:N0})";
        }

        public KeyPuzzleRules PuzzleFor(NetworkedPlayerController player) => CanBeCrackedBy(player) ? new KeyPuzzleRules("CRACK THE SAFE", 4, 5, 5f) : default;

        public float BotSeconds(NetworkedPlayerController player) => CanBeCrackedBy(player) ? 12f : 0f;

        [Server]
        public void ServerInteract(NetworkedPlayerController player)
        {
            if (!CanBeCrackedBy(player) || !player.TryGetComponent(out PlayerInventory bag))
            {
                return;
            }

            if (bag.visibleHandItem != ItemType.None)
            {
                bag.ServerForceDropVisibleHand(-transform.forward);
            }

            bag.visibleHandItem = Bag;
            isEmpty = true;
            bagIsOut = true;
            bagAt = player.transform.position;
            _missing = 0f;
            BotWitness.Saw(player, Deed.RobbedSafe);
            MeetingManager.RecordFail(ownerFirm, $"Somebody walked out of our Archive with ${Loot:N0}.");
            Tell(player, true, $"${Loot:N0}! Carry it back to your own office. They can see the bag on their map.");

            // Without power there is no alarm.
            if (FirmSystemsManager.Instance == null || !FirmSystemsManager.Instance.IsPowerCut(ownerFirm))
            {
                GameplaySfxManager.Instance?.RpcPlayFireAlarm(transform.position);
                MarketManager.Instance?.ServerAnnounceHeadline($"THE SAFE AT {FirmNames.GetUpper(ownerFirm)} IS OPEN! STOP THAT BAG!");
            }

            TellFirm(ownerFirm, false, $"OUR SAFE! Somebody is running off with ${Loot:N0}. The bag is on your map.");
        }

        // ------------------------------------------------------------------
        // Getting it home, or back
        // ------------------------------------------------------------------

        private void Update()
        {
            if (!isServer || !bagIsOut || Time.time < _nextTick)
            {
                return;
            }

            _nextTick = Time.time + Tick;
            if (!Working)
            {
                // Too late. The money goes back overnight.
                ServerRemoveBag();
                bagIsOut = false;
                return;
            }

            NetworkedPlayerController carrier = BotManager.Everyone.FirstOrDefault(p => p != null && !p.isAway && p.TryGetComponent(out PlayerInventory hands) && hands.visibleHandItem == Bag);
            if (carrier != null)
            {
                _missing = 0f;
                bagAt = carrier.transform.position;
                if (carrier.firmId == ownerFirm)
                {
                    ServerReturned(carrier);
                }
                else if (OfficeZones.IsInsideOffice(carrier.firmId, carrier.transform.position))
                {
                    ServerDelivered(carrier);
                }

                return;
            }

            WorldPickupItem dropped = FindObjectsByType<WorldPickupItem>().FirstOrDefault(p => p.itemType == Bag);
            if (dropped != null)
            {
                _missing = 0f;
                bagAt = dropped.transform.position;
                return;
            }

            // In the air for a moment, or in a bin for good.
            _missing += Tick;
            if (_missing > 4f)
            {
                bagIsOut = false;
                TellFirm(ownerFirm, true, "The bag is gone for good, so the insurance paid. We lost nothing.");
            }
        }

        [Server]
        private void ServerReturned(NetworkedPlayerController finder)
        {
            finder.GetComponent<PlayerInventory>().ServerTakeHandItem();
            bagIsOut = false;
            finder.careerEarnings += FinderPay;
            Tell(finder, true, $"You saved our ${Loot:N0}! Here's ${FinderPay} for you.");
            TellFirm(ownerFirm, true, $"{finder.displayName} got our money back!", finder);
            if (finder.role == FirmRole.Intern)
            {
                DemotionPoachingManager.Instance?.ServerReinstatePlayer(finder, "Saved the firm's money!", out _);
            }
        }

        [Server]
        private void ServerDelivered(NetworkedPlayerController thief)
        {
            thief.GetComponent<PlayerInventory>().ServerTakeHandItem();
            bagIsOut = false;
            thief.careerEarnings += ThiefPay;
            MarketManager market = MarketManager.Instance;
            if (market != null)
            {
                market.ServerChargeRepair(thief.firmId, -Loot);
                market.ServerRevealRivalTo(thief.firmId, RevealSeconds);
                market.ServerRecordDrama($"{FirmNames.Get(ownerFirm)}'s safe was robbed. ${Loot:N0} turned up at {FirmNames.Get(thief.firmId)}.");
                market.ServerAnnounceHeadline($"{FirmNames.GetUpper(ownerFirm)} ROBBED! ${Loot:N0} GONE!");

                // Last, because losing this much can end the match.
                market.ServerChargeRepair(ownerFirm, Loot);
            }

            Tell(thief, true, $"HOME! The firm gets ${Loot:N0} and you get ${ThiefPay:N0}.");
            TellFirm(thief.firmId, true, $"{thief.displayName} robbed their safe! +${Loot:N0}, and we see their money for {RevealSeconds:0} seconds.", thief);
            TellFirm(ownerFirm, false, $"The bag got away. We lost ${Loot:N0}.");
        }

        [Server]
        private void ServerRemoveBag()
        {
            foreach (NetworkedPlayerController player in BotManager.Everyone)
            {
                if (player != null && player.TryGetComponent(out PlayerInventory hands) && hands.visibleHandItem == Bag)
                {
                    hands.ServerTakeHandItem();
                    Tell(player, false, "The bell rang before you got home. The money went back.");
                }
            }

            foreach (WorldPickupItem dropped in FindObjectsByType<WorldPickupItem>().Where(p => p.itemType == Bag))
            {
                NetworkServer.Destroy(dropped.gameObject);
            }
        }

        [Server]
        public static void ServerRefillAll()
        {
            foreach (OfficeSafe safe in Safes)
            {
                safe.ServerRemoveBag();
                safe.bagIsOut = false;
                safe.isEmpty = false;
            }
        }

        private static void Tell(NetworkedPlayerController who, bool good, string text)
        {
            if (who.connectionToClient != null)
            {
                who.TargetTradeFeedback(who.connectionToClient, good, text);
            }
        }

        [Server]
        private static void TellFirm(FirmId firm, bool good, string text, NetworkedPlayerController except = null)
        {
            foreach (NetworkedPlayerController player in BotManager.Everyone)
            {
                if (player != null && player.firmId == firm && player != except)
                {
                    Tell(player, good, text);
                }
            }
        }
    }
}
