using System;
using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Server-authoritative QA Testing Sandbox runtime manager.
    /// Spawns 3 real networked dummy players (Firm A Analyst, Firm B Rival, Firm B Intern)
    /// and exposes host/tester QA Commands to switch firms, roles, secret allegiances,
    /// trigger colleague rescue / poach offer / forged email flows, and refill the 12-item rack.
    /// </summary>
    [RequireComponent(typeof(NetworkIdentity))]
    public class TestingSandboxManager : NetworkBehaviour
    {
        public static TestingSandboxManager Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        [Header("Dummy Spawn Points (0: Firm A Analyst, 1: Firm B Rival, 2: Firm B Intern)")]
        [SerializeField] public Transform[] dummySpawnPoints = Array.Empty<Transform>();

        [Header("Item Rack")]
        [SerializeField] public Transform itemRackOrigin;
        [SerializeField] private float itemRackSpacing = 0.8f;
        [SerializeField] private GameObject worldPickupPrefab;
        [SerializeField] private LayerMask groundMask = ~0;

        private static readonly Vector3[] FallbackDummyPositions =
        {
            new Vector3(-3.0f, 0.1f, 3.0f),
            new Vector3(0.0f, 0.1f, 3.0f),
            new Vector3(3.0f, 0.1f, 3.0f)
        };

        private readonly List<NetworkedPlayerController> _dummies = new List<NetworkedPlayerController>(3);
        private readonly Dictionary<ItemType, WorldPickupItem> _rackPickups = new Dictionary<ItemType, WorldPickupItem>(12);

        public IReadOnlyList<NetworkedPlayerController> Dummies => _dummies;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[TestingSandboxManager] Multiple instances detected; keeping latest.", this);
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

        public override void OnStartServer()
        {
            base.OnStartServer();
            ServerSpawnDummies();
            ServerRefillItemRack();
        }

        public override void OnStopServer()
        {
            base.OnStopServer();
            _dummies.Clear();
            _rackPickups.Clear();
        }

        // ------------------------------------------------------------------
        // Dummy Spawning & Item Rack Management (Server)
        // ------------------------------------------------------------------

        [Server]
        public void ServerResetDummies()
        {
            for (int i = _dummies.Count - 1; i >= 0; i--)
            {
                NetworkedPlayerController dummy = _dummies[i];
                if (dummy != null && dummy.gameObject != null)
                {
                    NetworkServer.Destroy(dummy.gameObject);
                }
            }

            _dummies.Clear();
            ServerSpawnDummies();
        }

        [Server]
        private void ServerSpawnDummies()
        {
            NetworkManager manager = NetworkManager.singleton;
            if (manager == null || manager.playerPrefab == null)
            {
                Debug.LogWarning("[TestingSandboxManager] Cannot spawn QA dummies: NetworkManager.singleton or playerPrefab is missing.", this);
                return;
            }

            SpawnSingleDummy(
                manager.playerPrefab,
                spawnIndex: 0,
                objectName: "Dummy_FirmA_Analyst",
                firm: FirmId.FirmA,
                role: FirmRole.Analyst,
                displayName: "Alex (Firm A)",
                defaultItem: ItemType.CoffeeCup,
                coffeeQuality: 1);

            SpawnSingleDummy(
                manager.playerPrefab,
                spawnIndex: 1,
                objectName: "Dummy_FirmB_Rival",
                firm: FirmId.FirmB,
                role: FirmRole.Analyst,
                displayName: "Dave (Firm B)",
                defaultItem: ItemType.WireCutters,
                coffeeQuality: 0);

            SpawnSingleDummy(
                manager.playerPrefab,
                spawnIndex: 2,
                objectName: "Dummy_FirmB_Intern",
                firm: FirmId.FirmB,
                role: FirmRole.Intern,
                displayName: "Pat (Firm B Intern)",
                defaultItem: ItemType.Broom,
                coffeeQuality: 0);
        }

        [Server]
        private void SpawnSingleDummy(
            GameObject playerPrefab,
            int spawnIndex,
            string objectName,
            FirmId firm,
            FirmRole role,
            string displayName,
            ItemType defaultItem,
            int coffeeQuality)
        {
            GetDummySpawnPose(spawnIndex, out Vector3 spawnPos, out Quaternion spawnRot);

            GameObject dummyObj = Instantiate(playerPrefab, spawnPos, spawnRot);
            dummyObj.name = objectName;

            if (dummyObj.TryGetComponent(out NetworkedPlayerController controller))
            {
                controller.firmId = firm;
                controller.role = role;

                // Nobody owns a dummy, so the server moves it.
                if (controller.TryGetComponent(out NetworkTransformBase dummyTransform))
                {
                    dummyTransform.syncDirection = SyncDirection.ServerToClient;
                }
                controller.displayName = displayName;
                _dummies.Add(controller);
            }

            NetworkServer.Spawn(dummyObj);

            if (dummyObj.TryGetComponent(out PlayerInventory inventory))
            {
                EquipDummyDefaultItem(inventory, defaultItem, coffeeQuality);
            }
        }

        [Server]
        private void ServerRestoreDummyDefaults()
        {
            for (int i = 0; i < _dummies.Count; i++)
            {
                NetworkedPlayerController dummy = _dummies[i];
                if (dummy == null)
                {
                    continue;
                }

                if (!dummy.TryGetComponent(out PlayerInventory inventory))
                {
                    continue;
                }

                if (inventory.visibleHandItem != ItemType.None)
                {
                    continue;
                }

                if (i == 0)
                {
                    EquipDummyDefaultItem(inventory, ItemType.CoffeeCup, 1);
                }
                else if (i == 1)
                {
                    EquipDummyDefaultItem(inventory, ItemType.WireCutters, 0);
                }
                else if (i == 2)
                {
                    EquipDummyDefaultItem(inventory, ItemType.Broom, 0);
                }
            }
        }

        [Server]
        private static void EquipDummyDefaultItem(PlayerInventory inventory, ItemType item, int coffeeQuality)
        {
            if (inventory == null || item == ItemType.None)
            {
                return;
            }

            if (item == ItemType.CoffeeCup)
            {
                inventory.ServerGiveCoffeeCup(coffeeQuality);
            }
            else
            {
                inventory.ServerGiveItem(item);
            }
        }

        private void GetDummySpawnPose(int index, out Vector3 position, out Quaternion rotation)
        {
            if (dummySpawnPoints != null && index >= 0 && index < dummySpawnPoints.Length && dummySpawnPoints[index] != null)
            {
                Transform t = dummySpawnPoints[index];
                position = t.position;
                rotation = t.rotation;
                return;
            }

            Vector3 fallbackOffset = index >= 0 && index < FallbackDummyPositions.Length
                ? FallbackDummyPositions[index]
                : new Vector3(index * 2.5f, 0.1f, 3.0f);

            position = transform.position + fallbackOffset;
            rotation = Quaternion.LookRotation(-Vector3.forward, Vector3.up);
        }

        /// <summary>
        /// Spawns any missing ItemTypes (WireCutters through CoffeeSpiker, all 12) along itemRackOrigin.
        /// </summary>
        [Server]
        public int ServerRefillItemRack()
        {
            GameObject prefab = ResolveWorldPickupPrefab();
            if (prefab == null)
            {
                Debug.LogWarning("[TestingSandboxManager] Cannot refill item rack: WorldPickupItem prefab not found in NetworkManager.spawnPrefabs.", this);
                return 0;
            }

            Vector3 originPos = itemRackOrigin != null
                ? itemRackOrigin.position
                : transform.position + new Vector3(0f, 0.25f, 5.5f);
            Vector3 rightDir = itemRackOrigin != null ? itemRackOrigin.right : Vector3.right;
            rightDir.y = 0f;
            if (rightDir.sqrMagnitude < 0.001f)
            {
                rightDir = Vector3.right;
            }
            rightDir.Normalize();

            // Gather existing live world pickups near the rack so we never duplicate items already sitting on it.
            WorldPickupItem[] existingPickups = FindObjectsByType<WorldPickupItem>();
            HashSet<ItemType> presentTypes = new HashSet<ItemType>();
            float rackCheckRadius = Mathf.Max(6f, itemRackSpacing * 7.5f);

            for (int i = 0; i < existingPickups.Length; i++)
            {
                WorldPickupItem existing = existingPickups[i];
                if (existing == null || existing.itemType == ItemType.None)
                {
                    continue;
                }

                if (Vector3.Distance(existing.transform.position, originPos) <= rackCheckRadius)
                {
                    presentTypes.Add(existing.itemType);
                    _rackPickups[existing.itemType] = existing;
                }
            }

            int spawnedCount = 0;
            const int firstItem = (int)ItemType.WireCutters;
            const int lastItem = (int)ItemType.CoffeeSpiker;
            int totalItems = lastItem - firstItem + 1;
            float halfSpan = (totalItems - 1) * 0.5f;

            for (int code = firstItem; code <= lastItem; code++)
            {
                ItemType itemType = (ItemType)code;

                if (presentTypes.Contains(itemType))
                {
                    continue;
                }

                if (_rackPickups.TryGetValue(itemType, out WorldPickupItem tracked)
                    && tracked != null
                    && tracked.itemType == itemType)
                {
                    continue;
                }

                int slotIndex = code - firstItem;
                float lateralOffset = (slotIndex - halfSpan) * itemRackSpacing;
                Vector3 rawPos = originPos + rightDir * lateralOffset;
                Vector3 spawnPos = ComputeGroundedPosition(rawPos);

                GameObject instance = Instantiate(prefab, spawnPos, Quaternion.identity);
                instance.name = $"QA_Pickup_{itemType}";
                if (instance.TryGetComponent(out WorldPickupItem pickup))
                {
                    pickup.itemType = itemType;
                    _rackPickups[itemType] = pickup;
                }

                NetworkServer.Spawn(instance);
                spawnedCount++;
            }

            return spawnedCount;
        }

        // ------------------------------------------------------------------
        // QA Server Commands (callable from TestingSandboxHud)
        // ------------------------------------------------------------------

        [Command(requiresAuthority = false)]
        public void CmdSwitchRole(FirmRole newRole, NetworkConnectionToClient sender = null)
        {
            if (!NetworkServer.active)
            {
                return;
            }

            NetworkedPlayerController player = ResolveSenderPlayer(sender);
            if (player == null)
            {
                return;
            }

            if (newRole == FirmRole.Unassigned)
            {
                return;
            }

            player.role = newRole;
            SendFeedback(player, true, $"[QA] Role switched to {newRole}.");
        }

        [Command(requiresAuthority = false)]
        public void CmdSwitchFirm(FirmId newFirm, NetworkConnectionToClient sender = null)
        {
            if (!NetworkServer.active)
            {
                return;
            }

            if (newFirm != FirmId.FirmA && newFirm != FirmId.FirmB)
            {
                return;
            }

            NetworkedPlayerController player = ResolveSenderPlayer(sender);
            if (player == null)
            {
                return;
            }

            player.firmId = newFirm;
            SendFeedback(player, true, $"[QA] Firm switched to {newFirm}.");
        }

        /// <summary>
        /// Sets the caller's secret allegiance:
        /// 0 = Loyal, 1 = Double Agent, 2 = Double-Double Agent.
        /// </summary>
        [Command(requiresAuthority = false)]
        public void CmdSetSecretAllegiance(int mode, NetworkConnectionToClient sender = null)
        {
            if (!NetworkServer.active)
            {
                return;
            }

            NetworkedPlayerController player = ResolveSenderPlayer(sender);
            if (player == null)
            {
                return;
            }

            if (SecretRoleManager.Instance == null)
            {
                SendFeedback(player, false, "[QA] SecretRoleManager is not present in this scene.");
                return;
            }

            FirmId currentFirm = player.firmId == FirmId.FirmB ? FirmId.FirmB : FirmId.FirmA;
            if (player.firmId == FirmId.None)
            {
                player.firmId = currentFirm;
            }

            FirmId rivalFirm = currentFirm == FirmId.FirmA ? FirmId.FirmB : FirmId.FirmA;

            switch (mode)
            {
                case 0:
                    SecretRoleManager.Instance.ServerSetPlayerAllegiance(
                        player,
                        isDoubleAgent: false,
                        isDoubleDoubleAgent: false,
                        trueFirm: currentFirm,
                        giveBurnerPhone: false);
                    SendFeedback(player, true, $"[QA] Secret Allegiance set to LOYAL ({currentFirm}).");
                    break;

                case 1:
                    SecretRoleManager.Instance.ServerSetPlayerAllegiance(
                        player,
                        isDoubleAgent: true,
                        isDoubleDoubleAgent: false,
                        trueFirm: rivalFirm,
                        giveBurnerPhone: true);
                    SendFeedback(player, true, $"[QA] Secret Allegiance set to DOUBLE AGENT (loyal to {rivalFirm}). Press [B] for Burner Phone!");
                    break;

                case 2:
                    SecretRoleManager.Instance.ServerSetPlayerAllegiance(
                        player,
                        isDoubleAgent: true,
                        isDoubleDoubleAgent: true,
                        trueFirm: rivalFirm,
                        giveBurnerPhone: true);
                    SendFeedback(player, true, $"[QA] Secret Allegiance set to DOUBLE-DOUBLE AGENT (loyal to {rivalFirm}). Press [B] for Burner Phone!");
                    break;

                default:
                    SendFeedback(player, false, $"[QA] Unknown allegiance mode: {mode}.");
                    break;
            }
        }

        [Command(requiresAuthority = false)]
        public void CmdResetDummies(NetworkConnectionToClient sender = null)
        {
            if (!NetworkServer.active)
            {
                return;
            }

            NetworkedPlayerController player = ResolveSenderPlayer(sender);
            ServerResetDummies();

            if (player != null)
            {
                SendFeedback(player, true, "[QA] Reset all 3 test dummies with their default items.");
            }
        }

        [Command(requiresAuthority = false)]
        public void CmdSimulateColleagueRescueOnBonkedDummy(NetworkConnectionToClient sender = null)
        {
            if (!NetworkServer.active)
            {
                return;
            }

            NetworkedPlayerController player = ResolveSenderPlayer(sender);

            BonkIdentityController knockedOutBonk = null;
            NetworkedPlayerController knockedOutDummy = null;

            for (int i = 0; i < _dummies.Count; i++)
            {
                NetworkedPlayerController dummy = _dummies[i];
                if (dummy != null && dummy.TryGetComponent(out BonkIdentityController bonk) && bonk.isKnockedOut)
                {
                    knockedOutDummy = dummy;
                    knockedOutBonk = bonk;
                    break;
                }
            }

            if (knockedOutBonk == null || knockedOutDummy == null)
            {
                if (player != null)
                {
                    SendFeedback(player, false, "[QA] No knocked-out dummy found. Bonk a rival dummy with the Bonk Mallet first!");
                }
                return;
            }

            // Find an awake same-firm dummy to act as the rescuer.
            NetworkedPlayerController rescuer = null;
            bool temporarilyAdjustedRescuer = false;
            FirmId originalRescuerFirm = FirmId.None;

            for (int i = 0; i < _dummies.Count; i++)
            {
                NetworkedPlayerController candidate = _dummies[i];
                if (candidate == null || candidate == knockedOutDummy)
                {
                    continue;
                }

                if (candidate.firmId == knockedOutDummy.firmId)
                {
                    rescuer = candidate;
                    break;
                }
            }

            // If no second dummy shares the victim's firm (e.g., Firm A only has 1 dummy),
            // temporarily borrow another dummy's identity for the ServerInteract call and restore it immediately.
            if (rescuer == null)
            {
                for (int i = 0; i < _dummies.Count; i++)
                {
                    NetworkedPlayerController candidate = _dummies[i];
                    if (candidate != null && candidate != knockedOutDummy)
                    {
                        rescuer = candidate;
                        originalRescuerFirm = candidate.firmId;
                        candidate.firmId = knockedOutDummy.firmId;
                        temporarilyAdjustedRescuer = true;
                        break;
                    }
                }
            }

            if (rescuer == null)
            {
                if (player != null)
                {
                    SendFeedback(player, false, "[QA] No rescuer dummy available. Click [Reset 3 Dummies] first.");
                }
                return;
            }

            knockedOutBonk.ServerInteract(rescuer);

            if (temporarilyAdjustedRescuer)
            {
                rescuer.firmId = originalRescuerFirm;
            }

            if (player != null)
            {
                SendFeedback(player, true, $"[QA] Simulated colleague rescue on {knockedOutDummy.displayName}!");
            }
        }

        [Command(requiresAuthority = false)]
        public void CmdTriggerSelfPoachOffer(NetworkConnectionToClient sender = null)
        {
            if (!NetworkServer.active)
            {
                return;
            }

            NetworkedPlayerController player = ResolveSenderPlayer(sender);
            if (player == null || player.connectionToClient == null)
            {
                return;
            }

            if (player.firmId != FirmId.FirmA && player.firmId != FirmId.FirmB)
            {
                player.firmId = FirmId.FirmA;
            }

            player.role = FirmRole.Intern;

            FirmId rivalFirm = player.firmId == FirmId.FirmA ? FirmId.FirmB : FirmId.FirmA;

            // Route through DemotionPoachingManager using an opposing-firm dummy as temporary Rival Boss
            // so _pendingPoachOffers is registered and choosing Defect / Double-Double works end-to-end.
            if (DemotionPoachingManager.Instance != null)
            {
                NetworkedPlayerController rivalDummy = FindDummyByFirm(rivalFirm);
                if (rivalDummy != null)
                {
                    FirmRole prevRole = rivalDummy.role;
                    rivalDummy.role = FirmRole.Boss;
                    bool sent = DemotionPoachingManager.Instance.ServerSendPoachOffer(rivalDummy, player.netId, out string feedback);
                    rivalDummy.role = prevRole;

                    if (sent)
                    {
                        SendFeedback(player, true, $"[QA] Role set to Intern. {feedback}");
                        return;
                    }
                }
            }

            // Fallback if DemotionPoachingManager or rival dummy is absent.
            TargetOpenSelfPoachOffer(player.connectionToClient, rivalFirm, $"{rivalFirm} Boss (QA)");
        }

        [Command(requiresAuthority = false)]
        public void CmdInjectTestForgedEmail(NetworkConnectionToClient sender = null)
        {
            if (!NetworkServer.active)
            {
                return;
            }

            NetworkedPlayerController player = ResolveSenderPlayer(sender);
            if (player == null)
            {
                return;
            }

            if (MarketManager.Instance == null)
            {
                SendFeedback(player, false, "[QA] MarketManager is not present in this scene.");
                return;
            }

            FirmId targetFirm = player.firmId == FirmId.FirmB ? FirmId.FirmB : FirmId.FirmA;
            if (player.firmId == FirmId.None)
            {
                player.firmId = targetFirm;
            }

            bool injected = MarketManager.Instance.ServerInjectForgedEmail(targetFirm, 0, true, out string feedback);
            if (!injected)
            {
                SendFeedback(player, false, $"[QA] Failed to inject forged email: {feedback}");
                return;
            }

            MarketManager.Instance.ServerFlagEmailForIT(player, MarketManager.Instance.ServerGetLatestEmailId(targetFirm));

            SendFeedback(player, true, $"[QA] {feedback} Flagged for IT Header Scan!");
        }

        [Command(requiresAuthority = false)]
        public void CmdRefillItemRack(NetworkConnectionToClient sender = null)
        {
            if (!NetworkServer.active)
            {
                return;
            }

            NetworkedPlayerController player = ResolveSenderPlayer(sender);
            int spawned = ServerRefillItemRack();

            if (player != null)
            {
                string msg = spawned > 0
                    ? $"[QA] Refilled item rack ({spawned} missing item(s) spawned)."
                    : "[QA] All 12 items are already on the item rack.";
                SendFeedback(player, true, msg);
            }
        }

        [Command(requiresAuthority = false)]
        public void CmdStartWorkday(NetworkConnectionToClient sender = null)
        {
            if (!NetworkServer.active || MatchLoopManager.Instance == null)
            {
                return;
            }

            MatchLoopManager.Instance.ServerStartMatch();
            ServerRestoreDummyDefaults();

            NetworkedPlayerController player = ResolveSenderPlayer(sender);
            if (player != null)
            {
                SendFeedback(player, true, "[QA] Started Workday (Day 1).");
            }
        }

        [Command(requiresAuthority = false)]
        public void CmdJumpToBoardroom(NetworkConnectionToClient sender = null)
        {
            if (!NetworkServer.active || MatchLoopManager.Instance == null)
            {
                return;
            }

            MatchLoopManager match = MatchLoopManager.Instance;
            if (match.currentPhase == MatchPhase.Lobby || match.currentPhase == MatchPhase.MatchOver)
            {
                match.ServerStartMatch();
                ServerRestoreDummyDefaults();
            }

            if (match.currentPhase == MatchPhase.Workday)
            {
                if (match.currentDay >= match.totalDays)
                {
                    match.currentDay = Mathf.Max(1, match.totalDays - 1);
                }

                match.ServerAdvancePhaseNow();
            }

            NetworkedPlayerController player = ResolveSenderPlayer(sender);
            if (player != null)
            {
                SendFeedback(player, true, "[QA] Jumped to Boardroom phase.");
            }
        }

        [TargetRpc]
        private void TargetOpenSelfPoachOffer(NetworkConnectionToClient target, FirmId offeringFirm, string bossName)
        {
            if (PoachOfferUI.Instance != null)
            {
                PoachOfferUI.Instance.ShowOffer(offeringFirm, bossName);
            }
        }

        // ------------------------------------------------------------------
        // Helpers
        // ------------------------------------------------------------------

        [Server]
        private NetworkedPlayerController FindDummyByFirm(FirmId firm)
        {
            for (int i = 0; i < _dummies.Count; i++)
            {
                NetworkedPlayerController dummy = _dummies[i];
                if (dummy != null && dummy.firmId == firm)
                {
                    return dummy;
                }
            }

            return null;
        }

        [Server]
        private static NetworkedPlayerController ResolveSenderPlayer(NetworkConnectionToClient sender)
        {
            NetworkConnectionToClient conn = sender ?? NetworkServer.localConnection;
            if (conn == null || conn.identity == null)
            {
                return null;
            }

            return conn.identity.GetComponent<NetworkedPlayerController>();
        }

        [Server]
        private static void SendFeedback(NetworkedPlayerController player, bool success, string message)
        {
            if (player != null && player.connectionToClient != null)
            {
                player.TargetTradeFeedback(player.connectionToClient, success, message);
            }
        }

        private GameObject ResolveWorldPickupPrefab()
        {
            if (worldPickupPrefab != null)
            {
                return worldPickupPrefab;
            }

            NetworkManager manager = NetworkManager.singleton;
            if (manager != null && manager.spawnPrefabs != null)
            {
                for (int i = 0; i < manager.spawnPrefabs.Count; i++)
                {
                    GameObject candidate = manager.spawnPrefabs[i];
                    if (candidate != null && candidate.GetComponent<WorldPickupItem>() != null)
                    {
                        worldPickupPrefab = candidate;
                        return worldPickupPrefab;
                    }
                }
            }

            return null;
        }

        private Vector3 ComputeGroundedPosition(Vector3 rawPos)
        {
            Vector3 rayOrigin = rawPos + Vector3.up * 1.2f;
            if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, 4.0f, groundMask, QueryTriggerInteraction.Ignore))
            {
                return hit.point + Vector3.up * 0.05f;
            }

            return rawPos;
        }
    }
}
