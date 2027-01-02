using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Networked office or maintenance corridor door.
    /// Smoothly rotates or slides its door panel, updates blocking collider state,
    /// and exposes BlocksVoice for Vivox 3D voice occlusion/muffling.
    /// </summary>
    public class OfficeDoor : NetworkBehaviour, IInteractable
    {
        public enum DoorMotionMode
        {
            Rotate,
            Slide
        }

        [Header("Networked State")]
        [SyncVar(hook = nameof(OnOpenStateChanged))]
        public bool isOpen;

        [SyncVar(hook = nameof(OnLockedStateChanged))]
        public bool isLocked;

        /// <summary>Which way the door is swung, 1 or -1. Chosen on opening so it moves away from whoever opened it.</summary>
        [SyncVar]
        private int _swing = 1;

        [Header("Door Setup")]
        [SerializeField] private Transform doorPanel;
        [SerializeField] private Collider blockingCollider;
        [SerializeField] private DoorMotionMode motionMode = DoorMotionMode.Rotate;
        [SerializeField] private Vector3 openEulerOffset = new Vector3(0f, 90f, 0f);
        [Tooltip("Direction for doors opened by the game rather than by a player.")]
        [SerializeField] public bool flipSwingDirection;
        [SerializeField] private Vector3 openPositionOffset = new Vector3(1.1f, 0f, 0f);
        [SerializeField] private float motionSpeed = 8f;

        [Header("Backdoor / Lock Behavior")]
        [Tooltip("If enabled, players on the local +Z (inside) side of the door can unlock a locked door by interacting.")]
        [SerializeField] private bool unlockableFromInside = true;

        [Tooltip("If set to FirmA or FirmB, opening this door pings that firm's Backdoor Alarm if purchased.")]
        [SerializeField] public FirmId backdoorAlarmFirm = FirmId.None;

        [Header("ID Keycard Access")]
        [Tooltip("If set to FirmA or FirmB, opening this door requires that firm's ID keycard (employee, stolen identity disguise, or Secretary Visitor Pass).")]
        [SerializeField] public FirmId requiredKeycardFirm = FirmId.None;

        private Vector3 _closedLocalPosition;
        private Quaternion _closedLocalRotation;
        private bool _cachedClosedPose;

        /// <summary>
        /// True when the door is closed and should muffle/occlude Vivox 3D voice across it.
        /// </summary>
        public bool BlocksVoice => !isOpen;

        private void Awake()
        {
            if (doorPanel == null)
            {
                doorPanel = transform;
            }

            CacheClosedPose();
        }

        private void Start()
        {
            ApplyImmediateVisualState();
            UpdateBlockingCollider();
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            CacheClosedPose();
            ApplyImmediateVisualState();
            UpdateBlockingCollider();
        }

        private void Update()
        {
            if (doorPanel == null)
            {
                return;
            }

            if (isServer && isOpen && ClosesItself && !DayEventManager.Is(DayEvent.OpenDay))
            {
                ServerCloseBehindPeople();
            }

            float t = 1f - Mathf.Exp(-motionSpeed * Time.deltaTime);

            if (motionMode == DoorMotionMode.Rotate)
            {
                Quaternion targetRot = isOpen
                    ? _closedLocalRotation * Quaternion.Euler(GetEffectiveOpenEulerOffset())
                    : _closedLocalRotation;
                doorPanel.localRotation = Quaternion.Slerp(doorPanel.localRotation, targetRot, t);
                doorPanel.localPosition = PositionAt(doorPanel.localRotation);
            }
            else
            {
                Vector3 targetPos = isOpen
                    ? _closedLocalPosition + openPositionOffset
                    : _closedLocalPosition;
                doorPanel.localPosition = Vector3.Lerp(doorPanel.localPosition, targetPos, t);
            }

            UpdateBlockingCollider();
        }

        /// <summary>An open leaf moves this far out of the doorway, so it never stands inside the wall it hangs on.</summary>
        private const float StandOff = 0.20f;

        private Vector3 PositionAt(Quaternion rotation)
        {
            float whole = Quaternion.Angle(Quaternion.identity, Quaternion.Euler(openEulerOffset));
            float open = whole > 1f ? Mathf.Clamp01(Quaternion.Angle(rotation, _closedLocalRotation) / whole) : 0f;
            Vector3 away = OpenDirection(_swing) * (StandOff * open);
            return _closedLocalPosition + (doorPanel.parent != null ? doorPanel.parent.InverseTransformVector(away) : away);
        }

        private const float CloseAfterSeconds = 2.5f;
        private const float ClearOfDoorway = 1.5f;
        private float _clearFor;

        /// <summary>Front and back doors. A badge or a bribe lets in one visit, not everybody behind you.</summary>
        private bool ClosesItself => requiredKeycardFirm != FirmId.None || backdoorAlarmFirm != FirmId.None;

        [Server]
        private void ServerCloseBehindPeople()
        {
            Vector3 middle = blockingCollider != null ? transform.position : doorPanel.position;
            foreach (NetworkedPlayerController player in BotManager.Everyone)
            {
                if (player != null && !player.isAway && BotNav.Flat(player.transform.position - middle).sqrMagnitude < ClearOfDoorway * ClearOfDoorway)
                {
                    _clearFor = 0f;
                    return;
                }
            }

            _clearFor += Time.deltaTime;
            if (_clearFor >= CloseAfterSeconds)
            {
                _clearFor = 0f;
                isOpen = false;
            }
        }

        /// <summary>After the bell, your own doors let you in whichever way you come from, so nobody misses the meeting.</summary>
        private bool LetsInForMeeting(NetworkedPlayerController player)
        {
            return player != null && MatchLoopManager.Instance != null && MatchLoopManager.Instance.currentPhase == MatchPhase.Boardroom
                && player.firmId != FirmId.None && (player.firmId == requiredKeycardFirm || player.firmId == backdoorAlarmFirm);
        }

        public bool HasAccess(NetworkedPlayerController player)
        {
            if (requiredKeycardFirm == FirmId.None || LetsInForMeeting(player))
            {
                return true;
            }

            if (isOpen || DayEventManager.Is(DayEvent.OpenDay))
            {
                return true;
            }

            if (player == null)
            {
                return false;
            }

            // Anybody can leave.
            if (OfficeZones.IsInsideOffice(requiredKeycardFirm, player.transform.position))
            {
                return true;
            }

            if (player.EffectiveFirm == requiredKeycardFirm)
            {
                return true;
            }

            PlayerInventory inventory = player.GetComponent<PlayerInventory>();
            if (inventory != null && inventory.HasValidVisitorPassFor(requiredKeycardFirm))
            {
                return true;
            }

            return false;
        }

        public bool CanInteract(NetworkedPlayerController interactor)
        {
            return interactor != null;
        }

        public string GetInteractionPrompt(NetworkedPlayerController interactor)
        {
            if (isLocked && LetsInForMeeting(interactor))
            {
                return isOpen ? "Close Door" : "Open Door";
            }

            if (isLocked)
            {
                if (unlockableFromInside && IsOnInsideSide(interactor))
                {
                    return "Unlock & Open Door";
                }

                if (CanLockpickFromOutside(interactor))
                {
                    return "Force / Pick Backdoor Lock (Wire Cutters)";
                }

                return "Locked";
            }

            if (!HasAccess(interactor))
            {
                return $"ID Keycard Required ({FirmNames.Get(requiredKeycardFirm)} ID or Secretary Visitor Pass)";
            }

            return isOpen ? "Close Door" : "Open Door";
        }

        [Server]
        public void ServerInteract(NetworkedPlayerController interactor)
        {
            if (interactor == null)
            {
                return;
            }

            if (isLocked && LetsInForMeeting(interactor))
            {
                // Stays locked for everybody else, and for tomorrow.
                if (isOpen)
                {
                    isOpen = false;
                }
                else
                {
                    OpenAwayFrom(interactor);
                }

                return;
            }

            if (isLocked)
            {
                if (unlockableFromInside && IsOnInsideSide(interactor))
                {
                    isLocked = false;
                    OpenAwayFrom(interactor);
                    NotifyBackdoorAlarmIfNeeded();
                    if (interactor.firmId == backdoorAlarmFirm)
                    {
                        CaseFile.NoteNearby(backdoorAlarmFirm, transform.position, "Was near the back door when it was unlocked from inside", 3);
                        PlayerTasks.Done(interactor, TaskId.MoleOpenDoor);
                    }
                }
                else if (CanLockpickFromOutside(interactor))
                {
                    isLocked = false;
                    OpenAwayFrom(interactor);
                    NotifyBackdoorAlarmIfNeeded();

                    if (interactor.connectionToClient != null)
                    {
                        TargetPlayLockpickClick(interactor.connectionToClient);
                        interactor.TargetTradeFeedback(
                            interactor.connectionToClient,
                            true,
                            "Picked the Maintenance Backdoor lock!");
                    }
                }

                return;
            }

            if (!isOpen && !HasAccess(interactor))
            {
                if (interactor.connectionToClient != null)
                {
                    interactor.TargetTradeFeedback(
                        interactor.connectionToClient,
                        false,
                        $"ID Keycard Required ({FirmNames.Get(requiredKeycardFirm)} ID or Secretary Visitor Pass).");

                    if (GameplaySfxManager.Instance != null)
                    {
                        GameplaySfxManager.Instance.TargetPlayDoorDenied(interactor.connectionToClient);
                    }
                }
                return;
            }

            if (isOpen)
            {
                isOpen = false;
            }
            else
            {
                OpenAwayFrom(interactor);
                NotifyBackdoorAlarmIfNeeded();
                RecordBadgeSwipeIfNeeded(interactor);
            }
        }

        [Server]
        private void OpenAwayFrom(NetworkedPlayerController interactor)
        {
            _swing = flipSwingDirection ? -1 : 1;
            if (motionMode == DoorMotionMode.Rotate && blockingCollider != null)
            {
                Vector3 toPlayer = interactor.transform.position - doorPanel.position;
                toPlayer.y = 0f;
                _swing = Vector3.Dot(OpenDirection(1), toPlayer) <= Vector3.Dot(OpenDirection(-1), toPlayer) ? 1 : -1;
            }

            isOpen = true;
        }

        /// <summary>Where the door leaf points, seen from its hinge, when swung open this way.</summary>
        private Vector3 OpenDirection(int swing)
        {
            Quaternion parent = doorPanel.parent != null ? doorPanel.parent.rotation : Quaternion.identity;
            Vector3 leaf = doorPanel.InverseTransformPoint(LeafCentre);
            leaf.y = 0f;
            return parent * _closedLocalRotation * Quaternion.Euler(openEulerOffset * swing) * leaf.normalized;
        }

        public Bounds LeafBounds => blockingCollider.bounds;

        public Collider Leaf => blockingCollider;

        /// <summary>Could this player get through, coming from where they are, if they tried the handle?</summary>
        public bool CouldOpen(NetworkedPlayerController player)
        {
            if (isOpen || !isLocked || LetsInForMeeting(player))
            {
                return isOpen || HasAccess(player);
            }

            // Back doors open from the office side. From the corridor they need wire cutters.
            bool comesFromOffice = player.transform.position.z < transform.position.z
                && (backdoorAlarmFirm == FirmId.None || player.firmId == backdoorAlarmFirm || OfficeZones.IsInsideOffice(backdoorAlarmFirm, player.transform.position));
            return (unlockableFromInside && comesFromOffice)
                || (player.TryGetComponent(out PlayerInventory inventory) && inventory.visibleHandItem == ItemType.WireCutters);
        }

        private Vector3 LeafCentre => blockingCollider is BoxCollider box ? box.transform.TransformPoint(box.center) : blockingCollider.transform.position;

        private bool CanLockpickFromOutside(NetworkedPlayerController interactor)
        {
            if (!isLocked || interactor == null || IsOnInsideSide(interactor))
            {
                return false;
            }

            PlayerInventory inventory = interactor.GetComponent<PlayerInventory>();
            return inventory != null && inventory.visibleHandItem == ItemType.WireCutters;
        }

        [Server]
        private void RecordBadgeSwipeIfNeeded(NetworkedPlayerController interactor)
        {
            if (requiredKeycardFirm == FirmId.None || interactor == null || FirmSystemsManager.Instance == null)
            {
                return;
            }

            bool viaFirmId = interactor.EffectiveFirm == requiredKeycardFirm;
            PlayerInventory inventory = interactor.GetComponent<PlayerInventory>();
            bool viaVisitorPass = !viaFirmId && inventory != null && inventory.HasValidVisitorPassFor(requiredKeycardFirm);

            string badgeHolder = viaVisitorPass
                ? "Visitor Pass"
                : (string.IsNullOrWhiteSpace(interactor.EffectiveDisplayName) ? "Employee" : interactor.EffectiveDisplayName);

            int day = MatchLoopManager.Instance != null ? MatchLoopManager.Instance.currentDay : 1;
            string timestamp = System.DateTime.Now.ToString("HH:mm:ss");
            FirmSystemsManager.Instance.ServerRecordBadgeLog(
                requiredKeycardFirm,
                $"[D{day} {timestamp}] {badgeHolder}");
        }

        [Server]
        private void NotifyBackdoorAlarmIfNeeded()
        {
            if (backdoorAlarmFirm != FirmId.None && FirmSystemsManager.Instance != null)
            {
                FirmSystemsManager.Instance.ServerNotifyBackdoorOpened(backdoorAlarmFirm);
            }
        }

        /// <summary>
        /// Server-only helper for locking or unlocking the door (e.g. Maintenance Corridor backdoors).
        /// Locking automatically closes the door.
        /// </summary>
        [Server]
        public void SetLocked(bool locked)
        {
            isLocked = locked;
            if (locked)
            {
                isOpen = false;
            }
        }

        private bool IsOnInsideSide(NetworkedPlayerController interactor)
        {
            if (interactor == null)
            {
                return false;
            }

            Vector3 toInteractor = interactor.transform.position - transform.position;
            toInteractor.y = 0f;
            return Vector3.Dot(transform.forward, toInteractor) > 0f;
        }

        private void CacheClosedPose()
        {
            if (_cachedClosedPose || doorPanel == null)
            {
                return;
            }

            _closedLocalPosition = doorPanel.localPosition;
            _closedLocalRotation = doorPanel.localRotation;
            _cachedClosedPose = true;
        }

        [TargetRpc]
        private void TargetPlayLockpickClick(NetworkConnectionToClient target)
        {
            if (OfficeAmbienceAndFoleyManager.Instance != null)
            {
                OfficeAmbienceAndFoleyManager.Instance.PlayLockpickClick();
            }
        }

        private void OnOpenStateChanged(bool oldValue, bool newValue)
        {
            UpdateBlockingCollider();

            if (oldValue != newValue && OfficeAmbienceAndFoleyManager.Instance != null)
            {
                OfficeAmbienceAndFoleyManager.Instance.PlayDoorLatch(newValue);
            }
        }

        private void OnLockedStateChanged(bool oldValue, bool newValue)
        {
            UpdateBlockingCollider();
        }

        /// <summary>
        /// The leaf can always be aimed at, so an open door can be closed again. It only stops people when it is shut.
        /// </summary>
        private void UpdateBlockingCollider()
        {
            if (blockingCollider == null)
            {
                return;
            }

            bool shut = !isOpen && IsAtClosedPose();
            if (shut && blockingCollider.isTrigger && LocalPlayerInDoorway())
            {
                shut = false; // wait for them to step out rather than shoving them
            }

            blockingCollider.enabled = true;
            blockingCollider.isTrigger = !shut;
        }

        private bool IsAtClosedPose()
        {
            return motionMode == DoorMotionMode.Rotate
                ? Quaternion.Angle(doorPanel.localRotation, _closedLocalRotation) < 4f
                : (doorPanel.localPosition - _closedLocalPosition).sqrMagnitude < 0.0025f;
        }

        private bool LocalPlayerInDoorway()
        {
            if (BotManager.IsBotWithin(blockingCollider.bounds, 0.34f))
            {
                return true;
            }

            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            if (local == null)
            {
                return false;
            }

            Vector3 middle = local.transform.position + Vector3.up;
            return (blockingCollider.bounds.ClosestPoint(middle) - middle).sqrMagnitude < 0.34f * 0.34f;
        }

        private void ApplyImmediateVisualState()
        {
            if (doorPanel == null)
            {
                return;
            }

            if (motionMode == DoorMotionMode.Rotate)
            {
                doorPanel.localRotation = isOpen
                    ? _closedLocalRotation * Quaternion.Euler(GetEffectiveOpenEulerOffset())
                    : _closedLocalRotation;
                doorPanel.localPosition = PositionAt(doorPanel.localRotation);
            }
            else
            {
                doorPanel.localPosition = isOpen
                    ? _closedLocalPosition + openPositionOffset
                    : _closedLocalPosition;
            }
        }

        private Vector3 GetEffectiveOpenEulerOffset()
        {
            return openEulerOffset * _swing;
        }
    }
}
