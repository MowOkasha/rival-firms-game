using System;
using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Server-authoritative 4-Day Fiscal Quarter match loop manager.
    /// Drives Lobby -> Workday -> Boardroom -> ... -> MatchOver transitions and win conditions.
    /// </summary>
    public class MatchLoopManager : NetworkBehaviour
    {
        public static MatchLoopManager Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        [Header("Phase Durations (Seconds)")]
        public float workdayDuration = 300f;
        public float boardroomDuration = 60f;

        [Header("Boardroom Conference Room Seats")]
        [SerializeField] private Transform[] firmABoardroomSeats;
        [SerializeField] private Transform[] firmBBoardroomSeats;

        [Header("Synced Match State")]
        [SyncVar(hook = nameof(OnPhaseChanged))]
        public MatchPhase currentPhase = MatchPhase.Lobby;

        [SyncVar(hook = nameof(OnDayChanged))]
        public int currentDay = 1;

        [SyncVar]
        public int totalDays = 4;

        [SyncVar]
        public float phaseTimeRemaining;

        [SyncVar]
        public FirmId winningFirm = FirmId.None;

        [SyncVar]
        public WinReason winReason = WinReason.None;

        public event Action<MatchPhase> OnMatchPhaseChanged;
        public event Action<int> OnMatchDayChanged;
        public event Action<FirmId, WinReason> OnMatchEnded;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[MatchLoopManager] Multiple MatchLoopManager instances detected; keeping latest.", this);
            }

            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            if (!isServer)
            {
                return;
            }

            if (currentPhase != MatchPhase.Workday && currentPhase != MatchPhase.Boardroom)
            {
                return;
            }

            phaseTimeRemaining -= Time.deltaTime;
            if (phaseTimeRemaining <= 0f)
            {
                phaseTimeRemaining = 0f;
                ServerAdvancePhaseNow();
            }
        }

        [Server]
        public void ServerStartMatch()
        {
            if (Mirror.NetworkManager.singleton is RivalFirmsNetworkManager network)
            {
                network.ServerForgetAwayPlayers();
            }

            if (BotManager.Instance != null)
            {
                BotManager.Instance.ServerFillNow();
            }

            winningFirm = FirmId.None;
            winReason = WinReason.None;
            currentDay = 1;
            currentPhase = MatchPhase.Workday;
            phaseTimeRemaining = workdayDuration + SpawnSpots.IntroSeconds;

            if (MarketManager.Instance != null)
            {
                MarketManager.Instance.ServerResetMarketForNewMatch();
                MarketManager.Instance.ServerScheduleInitialTip(20f);
            }

            if (FirmSystemsManager.Instance != null)
            {
                FirmSystemsManager.Instance.ServerResetForNewMatch();
            }

            if (DemotionPoachingManager.Instance != null)
            {
                DemotionPoachingManager.Instance.ServerResetForNewMatch();
            }

            if (EvidencePhotoManager.Instance != null)
            {
                EvidencePhotoManager.Instance.ServerResetForNewMatch();
            }

            ServerResetWorldForNewMatch();

            if (SecretRoleManager.Instance != null)
            {
                SecretRoleManager.Instance.ServerAssignSecretRolesForMatch();
            }

            if (MeetingManager.Instance != null)
            {
                MeetingManager.Instance.ServerResetForNewMatch();
            }

            CaseFile.ServerNewDay();
            SpawnSpots.ServerPlaceEveryone();
            DayEventManager.Instance?.ServerNewDay();
            OfficeLoot.ServerNewDay();
            PlayerTasks.ServerAssignAll();
        }

        [Server]
        private void ServerResetWorldForNewMatch()
        {
            OfficeDoor[] doors = FindObjectsByType<OfficeDoor>();
            for (int i = 0; i < doors.Length; i++)
            {
                OfficeDoor door = doors[i];
                if (door == null)
                {
                    continue;
                }

                door.isOpen = false;
                if (door.backdoorAlarmFirm != FirmId.None)
                {
                    door.isLocked = true;
                }
            }

            BreakerPanelInteractable[] breakers = FindObjectsByType<BreakerPanelInteractable>();
            for (int i = 0; i < breakers.Length; i++)
            {
                if (breakers[i] != null)
                {
                    breakers[i].isPowerCut = false;
                }
            }

            BreakroomFireInteractable[] breakroomFires = FindObjectsByType<BreakroomFireInteractable>();
            for (int i = 0; i < breakroomFires.Length; i++)
            {
                BreakroomFireInteractable fire = breakroomFires[i];
                if (fire != null)
                {
                    fire.isOnFire = false;
                    fire.coffeeSpiked = false;
                }
            }

            CoffeeMachineInteractable[] coffeeMachines = FindObjectsByType<CoffeeMachineInteractable>();
            for (int i = 0; i < coffeeMachines.Length; i++)
            {
                if (coffeeMachines[i] != null)
                {
                    coffeeMachines[i].isSpiked = false;
                }
            }

            PrinterInteractable[] printers = FindObjectsByType<PrinterInteractable>();
            for (int i = 0; i < printers.Length; i++)
            {
                PrinterInteractable printer = printers[i];
                if (printer != null)
                {
                    printer.isJammed = false;
                    printer.isOnFire = false;
                }
            }

            BossBlinds[] blinds = FindObjectsByType<BossBlinds>();
            for (int i = 0; i < blinds.Length; i++)
            {
                if (blinds[i] != null)
                {
                    blinds[i].blindsClosed = false;
                }
            }

            Transform[] firmASpawns = DiscoverSeatsByPrefix("Spawn_FirmA_");
            Transform[] firmBSpawns = DiscoverSeatsByPrefix("Spawn_FirmB_");
            int firmASpawnIdx = 0;
            int firmBSpawnIdx = 0;

            foreach (NetworkIdentity identity in NetworkServer.spawned.Values)
            {
                if (identity == null)
                {
                    continue;
                }

                NetworkedPlayerController player = identity.GetComponent<NetworkedPlayerController>();
                if (player == null)
                {
                    continue;
                }

                if (player.TryGetComponent(out BonkIdentityController bonk))
                {
                    bonk.ServerResetBonkState();
                }

                if (player.TryGetComponent(out PlayerInventory inventory))
                {
                    inventory.ServerResetInventoryForNewMatch();
                }

                if (player.TryGetComponent(out HackSessionController hack))
                {
                    hack.ServerEndSession();
                }

                player.careerEarnings = MarketManager.StartingPay;
                player.matchResult = MatchResult.None;
                player.uncaughtMole = false;
                player.hiredFrom = FirmId.None;
                player.speedMultiplier = 1f;
                if (player.connectionToClient != null)
                {
                    player.TargetSetSpeedMultiplier(player.connectionToClient, 1f);
                }

                Transform spawn = null;
                if (player.firmId == FirmId.FirmA && firmASpawns.Length > 0)
                {
                    spawn = firmASpawns[firmASpawnIdx % firmASpawns.Length];
                    firmASpawnIdx++;
                }
                else if (player.firmId == FirmId.FirmB && firmBSpawns.Length > 0)
                {
                    spawn = firmBSpawns[firmBSpawnIdx % firmBSpawns.Length];
                    firmBSpawnIdx++;
                }

                if (spawn != null && player.connectionToClient != null)
                {
                    player.ServerTeleport(spawn.position, spawn.rotation);
                }
            }
        }

        [Server]
        public void ServerAdvancePhaseNow()
        {
            switch (currentPhase)
            {
                case MatchPhase.Lobby:
                    ServerStartMatch();
                    break;

                case MatchPhase.Workday:
                    DayEventManager.Instance?.ServerDayIsOver();
                    if (MarketManager.Instance != null)
                    {
                        MarketManager.Instance.ServerCloseAllOptions();
                        if (currentPhase != MatchPhase.Workday)
                        {
                            break; // The last bet bankrupted somebody.
                        }
                    }

                    if (currentDay >= totalDays)
                    {
                        ServerEndByClosingBell();
                    }
                    else
                    {
                        EnterBoardroom();
                    }
                    break;

                case MatchPhase.Boardroom:
                    currentDay++;
                    if (MarketManager.Instance != null)
                    {
                        MarketManager.Instance.SendDailyDigest(currentDay);
                        MarketManager.Instance.ServerSnapshotDayStartNetWorth();
                        MarketManager.Instance.ServerScheduleInitialTip(20f);
                    }

                    currentPhase = MatchPhase.Workday;
                    phaseTimeRemaining = workdayDuration;
                    ServerStandEveryoneUp();
                    CaseFile.ServerNewDay();
                    SpawnSpots.ServerPlaceEveryone();
                    DayEventManager.Instance?.ServerNewDay();
                    OfficeLoot.ServerNewDay();
                    PlayerTasks.ServerAssignAll();
                    break;

                case MatchPhase.MatchOver:
                    break;
            }
        }

        [Server]
        public void ServerTriggerEarlyEnd(FirmId winner, WinReason reason)
        {
            if (currentPhase == MatchPhase.MatchOver)
            {
                return;
            }

            if (SecretRoleManager.Instance != null)
            {
                SecretRoleManager.Instance.ServerPopulatePostMatchReveal();
            }

            DayEventManager.Instance?.ServerDayIsOver();
            winningFirm = winner;
            winReason = reason;
            phaseTimeRemaining = 0f;
            currentPhase = MatchPhase.MatchOver;
            VictoryStage.ServerGather();

            if (GameplaySfxManager.Instance != null)
            {
                GameplaySfxManager.Instance.RpcPlayClosingBell();
            }
        }

        [Server]
        public void ServerAttemptHostileTakeover(FirmId buyerFirm)
        {
            ServerTryHostileTakeover(buyerFirm, out _);
        }

        [Server]
        public bool ServerTryHostileTakeover(FirmId buyerFirm, out string feedback)
        {
            feedback = string.Empty;

            if (currentPhase != MatchPhase.Workday && currentPhase != MatchPhase.Boardroom)
            {
                feedback = "Hostile Takeover is only available during an active match.";
                return false;
            }

            if (buyerFirm != FirmId.FirmA && buyerFirm != FirmId.FirmB)
            {
                feedback = "Invalid buyer firm.";
                return false;
            }

            if (MarketManager.Instance == null)
            {
                feedback = "MarketManager is unavailable.";
                return false;
            }

            FirmId rivalFirm = buyerFirm == FirmId.FirmA ? FirmId.FirmB : FirmId.FirmA;
            FirmFinanceState buyerFinance = MarketManager.Instance.GetFirmFinance(buyerFirm);
            FirmFinanceState rivalFinance = MarketManager.Instance.GetFirmFinance(rivalFirm);

            if (rivalFinance.netWorth >= MarketManager.HostileTakeoverNetWorthThreshold)
            {
                feedback = $"Rival Net Worth must be below ${MarketManager.HostileTakeoverNetWorthThreshold:N0} for a Hostile Takeover.";
                return false;
            }

            float buyoutCost = Mathf.Max(0f, rivalFinance.netWorth);
            if (buyerFinance.liquidCash < buyoutCost)
            {
                feedback = $"Insufficient liquid cash for buyout (need ${buyoutCost:N0}, have ${buyerFinance.liquidCash:N0}).";
                return false;
            }

            if (!MarketManager.Instance.ServerDeductLiquidCash(buyerFirm, buyoutCost))
            {
                feedback = "Failed to process buyout funds.";
                return false;
            }

            ServerTriggerEarlyEnd(buyerFirm, WinReason.HostileTakeover);
            feedback = $"Hostile Takeover succeeded for ${buyoutCost:N0}!";
            return true;
        }

        /// <summary>
        /// Returns a Conference Room seat transform for the specified firm (wrapping by index),
        /// resolving scene seats on demand. Used for Boardroom teleports and late-join spawns.
        /// </summary>
        [Server]
        public Transform ServerGetBoardroomSeatForFirm(FirmId firm, int index)
        {
            EnsureBoardroomSeatsResolved();

            Transform[] seats = firm switch
            {
                FirmId.FirmA => firmABoardroomSeats,
                FirmId.FirmB => firmBBoardroomSeats,
                _ => null
            };

            if (seats == null || seats.Length == 0)
            {
                return null;
            }

            int safeIndex = index < 0 ? 0 : index % seats.Length;
            return seats[safeIndex];
        }

        [Server]
        private void EnterBoardroom()
        {
            currentPhase = MatchPhase.Boardroom;
            // The longest it can take. It ends sooner once both firms have seen their result.
            phaseTimeRemaining = MeetingManager.Instance != null ? MeetingManager.MaxSeconds : boardroomDuration;

            if (FirmSystemsManager.Instance != null)
            {
                FirmSystemsManager.Instance.ServerDismissSaboteurs();
            }

            if (MarketManager.Instance != null)
            {
                MarketManager.Instance.ServerRunPayroll(currentDay);
            }

            if (MeetingManager.Instance != null)
            {
                MeetingManager.Instance.ServerBeginMeeting(currentDay, totalDays);
            }

            if (GameplaySfxManager.Instance != null)
            {
                GameplaySfxManager.Instance.RpcPlayClosingBell();
            }

            EnsureBoardroomSeatsResolved();

            int firmASeatIdx = 0;
            int firmBSeatIdx = 0;

            foreach (NetworkIdentity identity in NetworkServer.spawned.Values)
            {
                if (identity == null)
                {
                    continue;
                }

                NetworkedPlayerController player = identity.GetComponent<NetworkedPlayerController>();
                if (player == null || player.connectionToClient == null)
                {
                    continue;
                }

                // Wake any knocked-out players so everyone attends the Conference Room stand-up.
                if (player.TryGetComponent(out BonkIdentityController bonk) && bonk.isKnockedOut)
                {
                    bonk.ServerResetBonkState();
                }

                int chair = 0;
                if (player.role != FirmRole.Boss)
                {
                    chair = player.firmId == FirmId.FirmB ? firmBSeatIdx++ : firmASeatIdx++;
                }

                ServerPlaceAtMeeting(player, chair);
            }
        }

        /// <summary>The Boss stands at the podium, everyone else gets a chair at the table.</summary>
        [Server]
        public void ServerPlaceAtMeeting(NetworkedPlayerController player, int chair)
        {
            Transform podium = player.role == FirmRole.Boss ? PodiumSpotOf(player.firmId) : null;
            if (podium != null)
            {
                player.ServerTeleport(podium.position, podium.rotation);
                return;
            }

            Transform seat = ServerGetBoardroomSeatForFirm(player.firmId, chair);
            if (seat != null)
            {
                player.ServerSitInMeeting(seat.position, seat.rotation);
            }
        }

        [Server]
        private static void ServerStandEveryoneUp()
        {
            foreach (NetworkIdentity identity in NetworkServer.spawned.Values)
            {
                if (identity != null && identity.TryGetComponent(out NetworkedPlayerController player))
                {
                    player.isSeatedAtDesk = false;
                }
            }
        }

        private readonly Dictionary<FirmId, Transform> _podiums = new Dictionary<FirmId, Transform>();

        /// <summary>Where the Boss stands to present, or null in rooms without a podium.</summary>
        public Transform PodiumSpotOf(FirmId firm)
        {
            if (!_podiums.TryGetValue(firm, out Transform spot))
            {
                GameObject found = GameObject.Find("PodiumSpot_" + firm);
                spot = found != null ? found.transform : null;
                _podiums[firm] = spot;
            }

            return spot;
        }

        private void EnsureBoardroomSeatsResolved()
        {
            if (firmABoardroomSeats == null || firmABoardroomSeats.Length == 0)
            {
                firmABoardroomSeats = DiscoverSeatsByPrefix("BoardroomSeat_FirmA_");
            }

            if (firmBBoardroomSeats == null || firmBBoardroomSeats.Length == 0)
            {
                firmBBoardroomSeats = DiscoverSeatsByPrefix("BoardroomSeat_FirmB_");
            }
        }

        private static Transform[] DiscoverSeatsByPrefix(string prefix)
        {
            Transform[] allTransforms = FindObjectsByType<Transform>();
            List<Transform> matches = new List<Transform>(6);

            for (int i = 0; i < allTransforms.Length; i++)
            {
                Transform t = allTransforms[i];
                if (t != null && t.name.StartsWith(prefix, StringComparison.Ordinal))
                {
                    matches.Add(t);
                }
            }

            matches.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return matches.ToArray();
        }

        [Server]
        private void ServerEndByClosingBell()
        {
            FirmId winner = FirmId.None;

            if (MarketManager.Instance != null)
            {
                MarketManager.Instance.ServerRunPayroll(currentDay);
            }

            if (MarketManager.Instance != null)
            {
                FirmFinanceState firmA = MarketManager.Instance.GetFirmFinance(FirmId.FirmA);
                FirmFinanceState firmB = MarketManager.Instance.GetFirmFinance(FirmId.FirmB);

                if (firmA.netWorth > firmB.netWorth)
                {
                    winner = FirmId.FirmA;
                }
                else if (firmB.netWorth > firmA.netWorth)
                {
                    winner = FirmId.FirmB;
                }
            }

            if (SecretRoleManager.Instance != null)
            {
                SecretRoleManager.Instance.ServerPopulatePostMatchReveal();
            }

            winningFirm = winner;
            winReason = WinReason.ClosingBell;
            phaseTimeRemaining = 0f;
            currentPhase = MatchPhase.MatchOver;
            VictoryStage.ServerGather();

            if (GameplaySfxManager.Instance != null)
            {
                GameplaySfxManager.Instance.RpcPlayClosingBell();
            }
        }

        private void OnPhaseChanged(MatchPhase oldPhase, MatchPhase newPhase)
        {
            OnMatchPhaseChanged?.Invoke(newPhase);

            if (newPhase == MatchPhase.MatchOver)
            {
                OnMatchEnded?.Invoke(winningFirm, winReason);
            }
        }

        private void OnDayChanged(int oldDay, int newDay)
        {
            OnMatchDayChanged?.Invoke(newDay);
        }
    }
}
