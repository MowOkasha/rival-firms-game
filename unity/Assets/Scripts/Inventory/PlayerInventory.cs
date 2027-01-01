using System.Collections;
using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RivalFirms
{
    /// <summary>
    /// 2-Slot Physical Inventory for Rival Firms:
    /// - Visible Hand: public [SyncVar] rendered as a 3D prop on the player's right hand; dropped when slapped.
    /// - Hidden Pocket: STRICTLY server-authoritative and synced ONLY to the owning client via [TargetRpc].
    /// Also manages the short-duration Temp Disguise Badge override.
    /// </summary>
    [RequireComponent(typeof(NetworkedPlayerController))]
    public class PlayerInventory : NetworkBehaviour
    {
        private static readonly int BaseColorPropertyId = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColorPropertyId = Shader.PropertyToID("_Color");

        [Header("Public Visible Hand")]
        [SyncVar(hook = nameof(OnVisibleHandChanged))]
        public ItemType visibleHandItem = ItemType.None;

        [Header("Disguise & Stolen Identity")]
        [SyncVar(hook = nameof(OnDisguiseChanged))]
        public FirmId disguisedAsFirm = FirmId.None;

        [SyncVar]
        public double disguiseExpiresAt;

        [SyncVar]
        public string disguisedDisplayName = string.Empty;

        // Server-only: syncing this would expose the disguise to every client.
        [System.NonSerialized] public uint disguisedVictimNetId;

        [SerializeField] private float disguiseDuration = 20f;

        [Header("Visitor Pass")]
        [SyncVar]
        public FirmId visitorPassFirm = FirmId.None;

        [SyncVar]
        public double visitorPassExpiresAt;

        [Header("References")]
        [SerializeField] public Transform handAnchor;
        [SerializeField] public GameObject worldPickupPrefab;

        [Header("Drop Settings")]
        [SerializeField] private float dropForwardOffset = 0.95f;
        [SerializeField] private float dropHeightOffset = 0.85f;
        [SerializeField] private LayerMask dropGroundMask = ~0;

        // STRICT HIDDEN-STATE SECURITY: Never expose Hidden Pocket contents in a public [SyncVar].
        private ItemType _serverHiddenPocketItem = ItemType.None;
        private double _serverDisguiseEndTime;

        // Server-only coffee cup quality: 0 = standard, 1 = Premium Espresso (+35% speed), -1 = Spiked (-35% slow).
        private int _serverCoffeeQuality;
        private Coroutine _serverCoffeeSpeedCoroutine;

        private NetworkedPlayerController _playerController;
        private GameObject _handItemVisual;
        private Renderer _handItemRenderer;
        private MaterialPropertyBlock _propertyBlock;

        /// <summary>
        /// Owning client's private view of their Hidden Pocket slot, updated exclusively via TargetRpc.
        /// </summary>
        public ItemType LocalHiddenPocketItem { get; private set; } = ItemType.None;

        /// <summary>
        /// Remaining seconds on a timed Temp Disguise Badge, or 0 if not on a timed disguise
        /// (persistent stolen identities have disguiseExpiresAt == 0 until blown).
        /// </summary>
        public float DisguiseTimeRemaining =>
            disguisedAsFirm != FirmId.None && disguiseExpiresAt > 0d
                ? Mathf.Max(0f, (float)(disguiseExpiresAt - NetworkTime.time))
                : 0f;

        /// <summary>
        /// True when the player is wearing a persistent stolen-identity suit/keycard (Option A).
        /// </summary>
        public bool HasPersistentStolenIdentity =>
            disguisedAsFirm != FirmId.None && disguiseExpiresAt <= 0d;

        /// <summary>
        /// Remaining seconds on an active Visitor Pass, or 0 if none/expired.
        /// </summary>
        public float VisitorPassTimeRemaining =>
            visitorPassFirm != FirmId.None
                ? Mathf.Max(0f, (float)(visitorPassExpiresAt - NetworkTime.time))
                : 0f;

        /// <summary>
        /// Returns true if this player holds an unexpired Visitor Pass granting access to <paramref name="firm"/>.
        /// </summary>
        public bool HasValidVisitorPassFor(FirmId firm)
        {
            return firm != FirmId.None
                && visitorPassFirm == firm
                && visitorPassExpiresAt > NetworkTime.time;
        }

        /// <summary>In the hand or the pocket. Only the host and the owner can answer for the pocket.</summary>
        public bool Has(ItemType item)
        {
            return item != ItemType.None && (visibleHandItem == item || (isServer ? _serverHiddenPocketItem : LocalHiddenPocketItem) == item);
        }

        private void Awake()
        {
            _playerController = GetComponent<NetworkedPlayerController>();
            _propertyBlock = new MaterialPropertyBlock();
            EnsureHandVisual();
        }

        private void Start()
        {
            ApplyHandVisual(visibleHandItem);
            ApplyDisguiseVisual(disguisedAsFirm);
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            EnsureHandVisual();
            ApplyHandVisual(visibleHandItem);
            ApplyDisguiseVisual(disguisedAsFirm);
        }

        public override void OnStartLocalPlayer()
        {
            base.OnStartLocalPlayer();
            EnsureHandVisual();
            ApplyHandVisual(visibleHandItem);
            ApplyDisguiseVisual(disguisedAsFirm);
        }

        private void Update()
        {
            if (isServer)
            {
                // Only auto-expire timed badges (disguiseExpiresAt > 0).
                // Persistent stolen identities (disguiseExpiresAt <= 0) remain active until blown.
                if (disguisedAsFirm != FirmId.None && disguiseExpiresAt > 0d && NetworkTime.time >= _serverDisguiseEndTime)
                {
                    ServerBlowDisguise();
                }

                // Auto-clear expired Visitor Pass on server.
                if (visitorPassFirm != FirmId.None && NetworkTime.time >= visitorPassExpiresAt)
                {
                    visitorPassFirm = FirmId.None;
                    visitorPassExpiresAt = 0d;
                }
            }

            if (!isLocalPlayer)
            {
                return;
            }

            if (_playerController == null || !_playerController.CanControlCharacter || DayEventManager.InBattle)
            {
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            if (keyboard.qKey.wasPressedThisFrame)
            {
                CmdSwapHandAndPocket();
            }
            else if (keyboard.gKey.wasPressedThisFrame)
            {
                CmdDropVisibleHandItem();
            }
            else if (keyboard.rKey.wasPressedThisFrame)
            {
                CmdUseHeldItem();
            }
        }

        // ------------------------------------------------------------------
        // Client -> Server Commands
        // ------------------------------------------------------------------

        [Command]
        private void CmdSwapHandAndPocket()
        {
            ServerSwapHandAndPocket();
        }

        [Server]
        public void ServerSwapHandAndPocket()
        {
            if (visibleHandItem == ItemType.None && _serverHiddenPocketItem == ItemType.None)
            {
                return;
            }

            // Validate that any item moving from Visible Hand into Hidden Pocket actually fits.
            if (visibleHandItem != ItemType.None && !ItemMetadata.FitsInHiddenPocket(visibleHandItem))
            {
                if (_playerController != null && connectionToClient != null)
                {
                    _playerController.TargetTradeFeedback(
                        connectionToClient,
                        false,
                        $"{ItemMetadata.GetDisplayName(visibleHandItem)} is too large for your Hidden Pocket.");
                }
                return;
            }

            ItemType previousHand = visibleHandItem;
            ItemType previousPocket = _serverHiddenPocketItem;

            visibleHandItem = previousPocket;
            ServerSetHiddenPocket(previousHand);
        }

        [Command]
        private void CmdDropVisibleHandItem()
        {
            if (visibleHandItem == ItemType.None)
            {
                return;
            }

            Vector3 forward = _playerController != null
                ? _playerController.HeadTransform.forward
                : transform.forward;
            ServerForceDropVisibleHand(forward);
        }

        public const float SmokeSeconds = 8f;

        [SyncVar] private double _smokingUntil;
        private float _nextPuff;

        public bool IsSmoking => NetworkTime.time < _smokingUntil;

        /// <summary>A cigarette and a lighter, one in the hand and one in the pocket.</summary>
        [Server]
        private void ServerSmoke()
        {
            ItemType other = visibleHandItem == ItemType.Lighter ? ItemType.Cigarettes : ItemType.Lighter;
            if (_serverHiddenPocketItem != other)
            {
                _playerController.TargetTradeFeedback(connectionToClient, false, other == ItemType.Lighter ? "You need a lighter in your pocket." : "You need cigarettes in your pocket.");
                return;
            }

            if (IsSmoking)
            {
                return;
            }

            _smokingUntil = NetworkTime.time + SmokeSeconds;
            PlayerTasks.Done(_playerController, TaskId.Smoke);
            ServerApplyCoffeeSpeedEffect(1.12f, 20f);
            _playerController.TargetTradeFeedback(connectionToClient, true, "Smoke break. You feel cool, and 12% faster.");
        }

        /// <summary>Little grey clouds that everybody can see.</summary>
        private void LateUpdate()
        {
            if (!isClient || !IsSmoking || Time.time < _nextPuff || _playerController == null)
            {
                return;
            }

            _nextPuff = Time.time + 0.45f;
            SmokePuff.Spawn(_playerController.HeadTransform.position + _playerController.HeadTransform.forward * 0.28f - Vector3.up * 0.1f);
        }

        [Command]
        private void CmdUseHeldItem()
        {
            ServerUseHeldItem();
        }

        [Server]
        public void ServerUseHeldItem()
        {
            if (visibleHandItem == ItemType.None)
            {
                return;
            }

            if (visibleHandItem == ItemType.TempDisguiseBadge)
            {
                FirmId ownFirm = _playerController != null ? _playerController.firmId : FirmId.None;
                FirmId rivalFirm = ownFirm == FirmId.FirmA ? FirmId.FirmB : FirmId.FirmA;

                visibleHandItem = ItemType.None;
                _serverDisguiseEndTime = NetworkTime.time + disguiseDuration;
                disguiseExpiresAt = _serverDisguiseEndTime;
                disguisedDisplayName = string.Empty;
                disguisedVictimNetId = 0;
                disguisedAsFirm = rivalFirm;
                return;
            }

            if (visibleHandItem == ItemType.Cigarettes || visibleHandItem == ItemType.Lighter)
            {
                ServerSmoke();
                return;
            }

            if (visibleHandItem == ItemType.CoffeeCup && !_drinking)
            {
                StartCoroutine(ServerDrinkCoffee());
            }
        }

        public const float DrinkSeconds = 1.25f;
        private bool _drinking;

        /// <summary>Lifts the cup, drinks, and only then feels it. Slap the cup away in time and nothing happens.</summary>
        private IEnumerator ServerDrinkCoffee()
        {
            _drinking = true;
            if (TryGetComponent(out PlayerGadgets gadgets))
            {
                gadgets.ServerShowDrink();
            }

            if (connectionToClient != null)
            {
                TargetPlayCoffeeSip(connectionToClient);
            }

            yield return new WaitForSeconds(DrinkSeconds);
            _drinking = false;
            if (visibleHandItem != ItemType.CoffeeCup)
            {
                yield break;
            }

            PlayerTasks.Done(_playerController, TaskId.DrinkCoffee);
            int quality = _serverCoffeeQuality;
            _serverCoffeeQuality = 0;
            visibleHandItem = ItemType.None;

            if (quality == 1)
            {
                ServerApplyCoffeeSpeedEffect(1.35f, 15f);
                if (_playerController != null && connectionToClient != null)
                {
                    _playerController.TargetTradeFeedback(
                        connectionToClient,
                        true,
                        "Drank Premium Espresso! (+35% speed for 15s)");
                }
            }
            else if (quality == -1)
            {
                ServerApplyCoffeeSpeedEffect(0.65f, 8f);
                if (connectionToClient != null)
                {
                    TargetApplyCameraTrauma(connectionToClient, 0.25f);
                }

                if (_playerController != null && connectionToClient != null)
                {
                    _playerController.TargetTradeFeedback(
                        connectionToClient,
                        false,
                        "Ugh! That coffee was SPIKED! (-35% speed & dizzy for 8s)");
                }
            }
            else
            {
                ServerApplyCoffeeSpeedEffect(1.08f, 8f);
                if (_playerController != null && connectionToClient != null)
                {
                    _playerController.TargetTradeFeedback(
                        connectionToClient,
                        true,
                        "Drank coffee! (+8% speed for 8s)");
                }
            }
        }

        // ------------------------------------------------------------------
        // Server APIs for World Pickups, Slap, Sabotage, and Locker
        // ------------------------------------------------------------------

        /// <summary>
        /// Attempts to place an item into Visible Hand first, or Hidden Pocket if small and empty.
        /// </summary>
        [Server]
        public bool ServerTryPickup(ItemType item)
        {
            if (item == ItemType.None)
            {
                return false;
            }

            if (visibleHandItem == ItemType.None)
            {
                visibleHandItem = item;
                return true;
            }

            if (_serverHiddenPocketItem == ItemType.None && ItemMetadata.FitsInHiddenPocket(item))
            {
                ServerSetHiddenPocket(item);
                return true;
            }

            return false;
        }

        /// <summary>
        /// Grants an item into the player's inventory using the same slot rules as picking up.
        /// </summary>
        [Server]
        public bool ServerGiveItem(ItemType item)
        {
            return ServerTryPickup(item);
        }

        /// <summary>
        /// Pours a physical Coffee Cup into the player's Visible Hand and records its server-side quality
        /// (0 = standard, 1 = Premium Espresso, -1 = Spiked).
        /// </summary>
        [Server]
        public bool ServerGiveCoffeeCup(int quality)
        {
            if (visibleHandItem != ItemType.None)
            {
                return false;
            }

            visibleHandItem = ItemType.CoffeeCup;
            _serverCoffeeQuality = quality;
            return true;
        }

        [Server]
        private void ServerApplyCoffeeSpeedEffect(float multiplier, float durationSeconds)
        {
            if (_serverCoffeeSpeedCoroutine != null)
            {
                StopCoroutine(_serverCoffeeSpeedCoroutine);
            }

            _serverCoffeeSpeedCoroutine = StartCoroutine(ServerCoffeeSpeedRoutine(multiplier, durationSeconds));
        }

        private IEnumerator ServerCoffeeSpeedRoutine(float multiplier, float durationSeconds)
        {
            if (_playerController != null)
            {
                _playerController.speedMultiplier = multiplier;
                if (connectionToClient != null)
                {
                    _playerController.TargetSetSpeedMultiplier(connectionToClient, multiplier);
                }
            }

            yield return new WaitForSeconds(durationSeconds);

            if (_playerController != null)
            {
                _playerController.speedMultiplier = 1f;
                if (connectionToClient != null)
                {
                    _playerController.TargetSetSpeedMultiplier(connectionToClient, 1f);
                }
            }

            _serverCoffeeSpeedCoroutine = null;
        }

        /// <summary>
        /// Consumes the item in the Visible Hand if it matches <paramref name="expected"/>.
        /// </summary>
        [Server]
        public bool ServerConsumeVisibleHandItem(ItemType expected)
        {
            if (expected == ItemType.None || visibleHandItem != expected)
            {
                return false;
            }

            if (expected == ItemType.CoffeeCup)
            {
                _serverCoffeeQuality = 0;
            }

            visibleHandItem = ItemType.None;
            return true;
        }

        /// <summary>Into the hidden pocket if there's room there, otherwise wherever it fits.</summary>
        [Server]
        public void ServerSlipInPocket(ItemType item)
        {
            if (_serverHiddenPocketItem == ItemType.None && ItemMetadata.FitsInHiddenPocket(item))
            {
                ServerSetHiddenPocket(item);
            }
            else
            {
                ServerTryPickup(item);
            }
        }

        /// <summary>Uses up an item, wherever it is carried.</summary>
        [Server]
        public void ServerConsume(ItemType item)
        {
            if (!ServerConsumeVisibleHandItem(item) && item != ItemType.None && _serverHiddenPocketItem == item)
            {
                ServerSetHiddenPocket(ItemType.None);
            }
        }

        /// <summary>
        /// Forces the player to drop whatever is in their Visible Hand onto the floor
        /// (used by manual Drop [G] and the Boss Slap Drop Rule).
        /// </summary>
        [Server]
        public void ServerForceDropVisibleHand(Vector3 tossDirection)
        {
            if (visibleHandItem == ItemType.None)
            {
                return;
            }

            ItemType droppedItem = visibleHandItem;
            if (droppedItem == ItemType.CoffeeCup)
            {
                _serverCoffeeQuality = 0;
            }
            visibleHandItem = ItemType.None;

            Vector3 flatDir = tossDirection;
            flatDir.y = 0f;
            if (flatDir.sqrMagnitude < 0.001f)
            {
                flatDir = transform.forward;
                flatDir.y = 0f;
            }
            flatDir.Normalize();

            Vector3 spawnPos = ComputeGroundedDropPosition(transform.position + flatDir * dropForwardOffset + Vector3.up * dropHeightOffset);
            ServerSpawnWorldPickup(droppedItem, spawnPos);
        }

        /// <summary>Empties the hand without dropping anything. The caller decides what happens to the item.</summary>
        [Server]
        public ItemType ServerTakeHandItem()
        {
            ItemType item = visibleHandItem;
            visibleHandItem = ItemType.None;
            _serverCoffeeQuality = 0;
            return item;
        }

        /// <summary>Puts an item on whatever is below this point.</summary>
        [Server]
        public void ServerDropAt(ItemType item, Vector3 point)
        {
            ServerSpawnWorldPickup(item, ComputeGroundedDropPosition(point + Vector3.up * 0.1f));
        }

        /// <summary>
        /// Server-only accessor for the player's Hidden Pocket contents.
        /// </summary>
        [Server]
        public ItemType ServerGetHiddenPocketItem()
        {
            return _serverHiddenPocketItem;
        }

        /// <summary>
        /// Grants a timed Visitor Pass allowing access to <paramref name="targetFirm"/>'s office doors.
        /// </summary>
        [Server]
        public void ServerGrantVisitorPass(FirmId targetFirm, float durationSeconds = 60f)
        {
            if (targetFirm == FirmId.None)
            {
                visitorPassFirm = FirmId.None;
                visitorPassExpiresAt = 0d;
                return;
            }

            visitorPassFirm = targetFirm;
            visitorPassExpiresAt = NetworkTime.time + Mathf.Max(1f, durationSeconds);
        }

        /// <summary>
        /// Applies a persistent stolen-identity disguise (Option A: no auto-expiry; stays active
        /// until blown by a Boss slap, early colleague rescue, or Workday end).
        /// </summary>
        [Server]
        public void ServerApplyStolenIdentity(FirmId stolenFirm, string stolenName, uint victimNetId)
        {
            if (stolenFirm == FirmId.None)
            {
                ServerBlowDisguise();
                return;
            }

            disguisedDisplayName = stolenName ?? string.Empty;
            disguisedVictimNetId = victimNetId;
            disguiseExpiresAt = 0d;
            _serverDisguiseEndTime = 0d;
            disguisedAsFirm = stolenFirm;
            ApplyDisguiseVisual(stolenFirm);
        }

        /// <summary>
        /// Clears hand, private hidden pocket, disguise, visitor pass, and coffee buffs for a fresh match.
        /// </summary>
        [Server]
        public void ServerResetInventoryForNewMatch()
        {
            if (_serverCoffeeSpeedCoroutine != null)
            {
                StopCoroutine(_serverCoffeeSpeedCoroutine);
                _serverCoffeeSpeedCoroutine = null;
            }

            GetComponent<PlayerGadgets>()?.ServerReset();
            _serverCoffeeQuality = 0;
            _drinking = false;
            visibleHandItem = ItemType.None;
            ServerSetHiddenPocket(ItemType.None);
            ServerBlowDisguise();
            visitorPassFirm = FirmId.None;
            visitorPassExpiresAt = 0d;
        }

        /// <summary>
        /// Immediately blows any active disguise (timed or stolen identity) and restores normal firm visuals.
        /// </summary>
        [Server]
        public void ServerBlowDisguise()
        {
            uint victimId = disguisedVictimNetId;

            disguisedAsFirm = FirmId.None;
            disguisedDisplayName = string.Empty;
            disguisedVictimNetId = 0;
            disguiseExpiresAt = 0d;
            _serverDisguiseEndTime = 0d;
            ApplyDisguiseVisual(FirmId.None);

            // Restore the original victim's suit visual if they are still in the scene.
            if (victimId != 0 && NetworkServer.spawned.TryGetValue(victimId, out NetworkIdentity victimIdentity) && victimIdentity != null)
            {
                if (victimIdentity.TryGetComponent(out BonkIdentityController victimBonk))
                {
                    victimBonk.hasSuitStolen = false;
                }
            }
        }

        /// <summary>
        /// Grants the 4-piece Saboteur Kit: equips Wire Cutters in Visible Hand and Fake-Email USB
        /// in Hidden Pocket, and spawns Lighter + Bonk Mallet cleanly in front so nothing is lost.
        /// </summary>
        [Server]
        public void ServerGrantSaboteurKit()
        {
            Vector3 forward = transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.001f)
            {
                forward = Vector3.forward;
            }
            forward.Normalize();

            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;

            // Preserve any currently held items by dropping them gently in front.
            if (visibleHandItem != ItemType.None)
            {
                ServerForceDropVisibleHand(forward);
            }

            if (_serverHiddenPocketItem != ItemType.None)
            {
                ItemType previousPocket = _serverHiddenPocketItem;
                ServerSetHiddenPocket(ItemType.None);
                Vector3 prevPos = ComputeGroundedDropPosition(transform.position + forward * 0.8f + Vector3.up * dropHeightOffset);
                ServerSpawnWorldPickup(previousPocket, prevPos);
            }

            visibleHandItem = ItemType.WireCutters;
            ServerSetHiddenPocket(ItemType.FakeEmailUsb);

            Vector3 lighterPos = ComputeGroundedDropPosition(
                transform.position + forward * 1.05f - right * 0.42f + Vector3.up * dropHeightOffset);
            Vector3 malletPos = ComputeGroundedDropPosition(
                transform.position + forward * 1.05f + right * 0.42f + Vector3.up * dropHeightOffset);
            Vector3 spikerPos = ComputeGroundedDropPosition(
                transform.position + forward * 1.25f + Vector3.up * dropHeightOffset);

            ServerSpawnWorldPickup(ItemType.Lighter, lighterPos);
            ServerSpawnWorldPickup(ItemType.BonkMallet, malletPos);
            ServerSpawnWorldPickup(ItemType.CoffeeSpiker, spikerPos);
        }

        [Server]
        private void ServerSetHiddenPocket(ItemType item)
        {
            _serverHiddenPocketItem = item;
            if (connectionToClient != null)
            {
                TargetSyncHiddenPocket(connectionToClient, item);
            }
        }

        [Server]
        private void ServerSpawnWorldPickup(ItemType item, Vector3 position)
        {
            if (item == ItemType.None)
            {
                return;
            }

            GameObject prefab = ResolveWorldPickupPrefab();
            if (prefab == null)
            {
                Debug.LogWarning("[PlayerInventory] No WorldPickupItem prefab assigned or registered in NetworkManager.spawnPrefabs.", this);
                return;
            }

            GameObject instance = Instantiate(prefab, position, Quaternion.identity);
            if (instance.TryGetComponent(out WorldPickupItem pickup))
            {
                pickup.itemType = item;
            }

            NetworkServer.Spawn(instance);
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

        private Vector3 ComputeGroundedDropPosition(Vector3 origin)
        {
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 3.0f, dropGroundMask, QueryTriggerInteraction.Ignore))
            {
                return hit.point + Vector3.up * 0.05f;
            }

            return new Vector3(origin.x, transform.position.y + 0.05f, origin.z);
        }

        // ------------------------------------------------------------------
        // TargetRpc & SyncVar Hooks
        // ------------------------------------------------------------------

        [Server]
        public void ServerResendPocket()
        {
            TargetSyncHiddenPocket(connectionToClient, _serverHiddenPocketItem);
        }

        [TargetRpc]
        private void TargetSyncHiddenPocket(NetworkConnectionToClient target, ItemType pocketItem)
        {
            LocalHiddenPocketItem = pocketItem;
        }

        [TargetRpc]
        private void TargetApplyCameraTrauma(NetworkConnectionToClient target, float amount)
        {
            if (_playerController == null)
            {
                _playerController = GetComponent<NetworkedPlayerController>();
            }

            if (_playerController != null)
            {
                _playerController.AddCameraTrauma(amount);
            }
        }

        [TargetRpc]
        private void TargetPlayCoffeeSip(NetworkConnectionToClient target)
        {
            if (OfficeAmbienceAndFoleyManager.Instance != null)
            {
                OfficeAmbienceAndFoleyManager.Instance.PlayCoffeeSip();
            }
        }

        private void OnVisibleHandChanged(ItemType oldItem, ItemType newItem)
        {
            ApplyHandVisual(newItem);
        }

        private void OnDisguiseChanged(FirmId oldFirm, FirmId newFirm)
        {
            ApplyDisguiseVisual(newFirm);
        }

        private void ApplyDisguiseVisual(FirmId firm)
        {
            if (_playerController == null)
            {
                _playerController = GetComponent<NetworkedPlayerController>();
            }

            if (_playerController != null)
            {
                _playerController.SetDisguiseOverride(firm);
            }
        }

        private void EnsureHandVisual()
        {
            if (handAnchor == null)
            {
                Transform parent = _playerController != null ? _playerController.HeadTransform : transform;
                Transform existing = parent.Find("HandAnchor");
                if (existing != null)
                {
                    handAnchor = existing;
                }
                else
                {
                    GameObject anchorObj = new GameObject("HandAnchor");
                    anchorObj.transform.SetParent(parent, false);
                    anchorObj.transform.localPosition = new Vector3(0.34f, -0.24f, 0.52f);
                    anchorObj.transform.localRotation = Quaternion.identity;
                    handAnchor = anchorObj.transform;
                }
            }

            if (_handItemVisual == null)
            {
                Transform existingVisual = handAnchor.Find("HandItemVisual");
                if (existingVisual != null)
                {
                    _handItemVisual = existingVisual.gameObject;
                    _handItemRenderer = _handItemVisual.GetComponent<Renderer>();
                }
                else
                {
                    _handItemVisual = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    _handItemVisual.name = "HandItemVisual";
                    _handItemVisual.transform.SetParent(handAnchor, false);
                    _handItemVisual.transform.localPosition = Vector3.zero;
                    _handItemVisual.transform.localRotation = Quaternion.identity;
                    if (_handItemVisual.TryGetComponent(out Collider col))
                    {
                        Destroy(col);
                    }
                    _handItemRenderer = _handItemVisual.GetComponent<Renderer>();
                }
            }
        }

        private void ApplyHandVisual(ItemType item)
        {
            EnsureHandVisual();

            if (_handItemVisual == null)
            {
                return;
            }

            bool hasItem = item != ItemType.None;
            _handItemVisual.SetActive(hasItem);
            if (!hasItem)
            {
                return;
            }

            if (ItemVisuals.Show(_handItemVisual.transform, item) != null)
            {
                _handItemVisual.transform.localScale = Vector3.one;
                if (_handItemRenderer != null)
                {
                    _handItemRenderer.enabled = false;
                }
                return;
            }

            _handItemVisual.transform.localScale = ItemMetadata.GetVisualScale(item);

            if (_handItemRenderer != null)
            {
                _handItemRenderer.enabled = true;
                if (_propertyBlock == null)
                {
                    _propertyBlock = new MaterialPropertyBlock();
                }

                Color color = ItemMetadata.GetItemColor(item);
                _handItemRenderer.GetPropertyBlock(_propertyBlock);
                _propertyBlock.SetColor(BaseColorPropertyId, color);
                _propertyBlock.SetColor(LegacyColorPropertyId, color);
                _handItemRenderer.SetPropertyBlock(_propertyBlock);
            }
        }
    }
}
