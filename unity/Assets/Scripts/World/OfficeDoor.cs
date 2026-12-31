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

        [Header("Door Setup")]
        [SerializeField] private Transform doorPanel;
        [SerializeField] private Collider blockingCollider;
        [SerializeField] private DoorMotionMode motionMode = DoorMotionMode.Rotate;
        [SerializeField] private Vector3 openEulerOffset = new Vector3(0f, 90f, 0f);
        [Tooltip("When true, negates openEulerOffset.y so the door swings in the opposite direction around its hinge pivot.")]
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

            float t = 1f - Mathf.Exp(-motionSpeed * Time.deltaTime);

            if (motionMode == DoorMotionMode.Rotate)
            {
                Quaternion targetRot = isOpen
                    ? _closedLocalRotation * Quaternion.Euler(GetEffectiveOpenEulerOffset())
                    : _closedLocalRotation;
                doorPanel.localRotation = Quaternion.Slerp(doorPanel.localRotation, targetRot, t);
            }
            else
            {
                Vector3 targetPos = isOpen
                    ? _closedLocalPosition + openPositionOffset
                    : _closedLocalPosition;
                doorPanel.localPosition = Vector3.Lerp(doorPanel.localPosition, targetPos, t);
            }
        }

        public bool HasAccess(NetworkedPlayerController player)
        {
            if (requiredKeycardFirm == FirmId.None)
            {
                return true;
            }

            if (isOpen)
            {
                return true;
            }

            if (player == null)
            {
                return false;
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

            if (isLocked)
            {
                if (unlockableFromInside && IsOnInsideSide(interactor))
                {
                    isLocked = false;
                    isOpen = true;
                    NotifyBackdoorAlarmIfNeeded();
                }
                else if (CanLockpickFromOutside(interactor))
                {
                    isLocked = false;
                    isOpen = true;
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

            isOpen = !isOpen;
            if (isOpen)
            {
                NotifyBackdoorAlarmIfNeeded();
                RecordBadgeSwipeIfNeeded(interactor);
            }
        }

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

        private void UpdateBlockingCollider()
        {
            if (blockingCollider != null)
            {
                blockingCollider.enabled = !isOpen;
            }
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
            return flipSwingDirection
                ? new Vector3(openEulerOffset.x, -openEulerOffset.y, openEulerOffset.z)
                : openEulerOffset;
        }
    }
}
