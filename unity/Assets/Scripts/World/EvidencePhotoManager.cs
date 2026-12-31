using System;
using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Mirror-serializable snapshot record captured by a Boss Spy Camera.
    /// </summary>
    [Serializable]
    public struct EvidencePhoto
    {
        public int photoId;
        public FirmId ownerFirm;
        public string photographerName;
        public string suspectName;
        public FirmId suspectActualFirm;
        public string offenseSummary;
        public bool isGuiltyEvidence;
        public bool isSubmittedToBoss;
        public bool isPresentedInBoardroom;
        public int dayTaken;
    }

    /// <summary>
    /// Server-authoritative manager for the Boss Spy Camera & Boardroom Evidence Photo system.
    /// Evaluates line-of-sight camera captures, tracks submitted photos, caches local-client
    /// live thumbnails, and levies $7,500 stand-up fines against offending rival firms.
    /// </summary>
    [RequireComponent(typeof(NetworkIdentity))]
    public class EvidencePhotoManager : NetworkBehaviour
    {
        public const float EvidenceFineAmount = 7500f;

        private const float MaxCaptureRange = 14f;
        private const float MaxCaptureConeAngle = 34f;
        private const float FirmOfficeBoundaryX = 7.0f;

        public static EvidencePhotoManager Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        [Header("Line-of-Sight Settings")]
        [SerializeField] private LayerMask wallOcclusionMask = ~0;

        public readonly SyncList<EvidencePhoto> Photos = new SyncList<EvidencePhoto>();

        public event Action OnPhotosUpdated;

        // Local-client thumbnail cache keyed by photoId (never synced over network).
        private readonly Dictionary<int, Texture2D> _localThumbnails = new Dictionary<int, Texture2D>();
        private int _nextPhotoId = 1;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[EvidencePhotoManager] Multiple EvidencePhotoManager instances detected; keeping latest.", this);
            }

            Instance = this;
            Photos.Callback += HandlePhotosChanged;
        }

        private void OnDestroy()
        {
            Photos.Callback -= HandlePhotosChanged;
            ClearLocalThumbnails();

            if (Instance == this)
            {
                Instance = null;
            }
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            OnPhotosUpdated?.Invoke();
        }

        // ------------------------------------------------------------------
        // Local-Client Thumbnail Cache
        // ------------------------------------------------------------------

        public void StoreLocalThumbnail(int photoId, Texture2D thumbnail)
        {
            if (photoId <= 0 || thumbnail == null)
            {
                return;
            }

            if (_localThumbnails.TryGetValue(photoId, out Texture2D existing) && existing != null && existing != thumbnail)
            {
                Destroy(existing);
            }

            _localThumbnails[photoId] = thumbnail;
            OnPhotosUpdated?.Invoke();
        }

        public Texture2D GetLocalThumbnail(int photoId)
        {
            if (_localThumbnails.TryGetValue(photoId, out Texture2D tex) && tex != null)
            {
                return tex;
            }

            return null;
        }

        public void ClearLocalThumbnails()
        {
            foreach (KeyValuePair<int, Texture2D> pair in _localThumbnails)
            {
                if (pair.Value != null)
                {
                    Destroy(pair.Value);
                }
            }

            _localThumbnails.Clear();
        }

        // ------------------------------------------------------------------
        // Server Match Lifecycle & Spy Camera Distribution
        // ------------------------------------------------------------------

        [Server]
        public void ServerResetForNewMatch()
        {
            Photos.Clear();
            _nextPhotoId = 1;
            RpcClearLocalThumbnails();
        }

        [ClientRpc]
        private void RpcClearLocalThumbnails()
        {
            ClearLocalThumbnails();
        }

        [Server]
        public bool ServerGiveSpyCamera(NetworkedPlayerController boss, uint targetNetId, out string feedback)
        {
            feedback = string.Empty;

            if (boss == null || boss.role != FirmRole.Boss)
            {
                feedback = "Only the Firm Boss can hand out the Boss Spy Camera.";
                return false;
            }

            if (boss.firmId != FirmId.FirmA && boss.firmId != FirmId.FirmB)
            {
                feedback = "You must belong to a firm to issue a Spy Camera.";
                return false;
            }

            if (!NetworkServer.spawned.TryGetValue(targetNetId, out NetworkIdentity targetIdentity) || targetIdentity == null)
            {
                feedback = "Target employee not found.";
                return false;
            }

            NetworkedPlayerController target = targetIdentity.GetComponent<NetworkedPlayerController>();
            if (target == null)
            {
                feedback = "Target is not a valid player.";
                return false;
            }

            if (target.firmId != boss.firmId)
            {
                feedback = "You can only hand a Boss Spy Camera to someone in your own firm.";
                return false;
            }

            if (!target.TryGetComponent(out PlayerInventory targetInventory))
            {
                feedback = "Target has no inventory.";
                return false;
            }

            if (targetInventory.visibleHandItem == ItemType.SpyCamera
                || targetInventory.ServerGetHiddenPocketItem() == ItemType.SpyCamera)
            {
                string label = target == boss ? "You already have" : $"{target.displayName} already has";
                feedback = $"{label} a Boss Spy Camera.";
                return false;
            }

            if (!targetInventory.ServerGiveItem(ItemType.SpyCamera))
            {
                string label = target == boss ? "Your" : $"{target.displayName}'s";
                feedback = $"{label} hands and hidden pocket are full — drop an item first.";
                return false;
            }

            if (target != boss && target.connectionToClient != null)
            {
                target.TargetTradeFeedback(
                    target.connectionToClient,
                    true,
                    "Your Boss handed you a Boss Spy Camera! Press [F / LMB / R] to snap saboteurs red-handed.");
            }

            feedback = target == boss
                ? "Equipped Boss Spy Camera! Press [F / LMB / R] to snap evidence."
                : $"Handed Boss Spy Camera to {target.displayName}!";
            return true;
        }

        // ------------------------------------------------------------------
        // Server Photo Capture, Submission & Boardroom Presentation
        // ------------------------------------------------------------------

        [Server]
        public bool ServerRecordPhoto(
            NetworkedPlayerController photographer,
            out EvidencePhoto createdPhoto,
            out string feedback)
        {
            createdPhoto = default;
            feedback = string.Empty;

            if (photographer == null)
            {
                feedback = "Invalid photographer.";
                return false;
            }

            if (photographer.firmId != FirmId.FirmA && photographer.firmId != FirmId.FirmB)
            {
                feedback = "You must belong to a firm to capture evidence.";
                return false;
            }

            Transform head = photographer.HeadTransform;
            Vector3 origin = head.position;
            Vector3 forward = head.forward;

            NetworkedPlayerController bestTarget = null;
            bool bestIsGuilty = false;
            string bestOffense = string.Empty;
            float bestScore = float.MaxValue;

            foreach (NetworkIdentity identity in NetworkServer.spawned.Values)
            {
                if (identity == null)
                {
                    continue;
                }

                NetworkedPlayerController candidate = identity.GetComponent<NetworkedPlayerController>();
                if (candidate == null || candidate == photographer || candidate.isAway)
                {
                    continue;
                }

                Vector3 targetPoint = candidate.HeadTransform != null
                    ? candidate.HeadTransform.position
                    : candidate.transform.position + Vector3.up * 1.4f;

                Vector3 toTarget = targetPoint - origin;
                float distance = toTarget.magnitude;
                if (distance <= 0.05f || distance > MaxCaptureRange)
                {
                    continue;
                }

                Vector3 dir = toTarget / distance;
                float angle = Vector3.Angle(forward, dir);
                if (angle > MaxCaptureConeAngle)
                {
                    continue;
                }

                if (HasBlockingWall(origin, targetPoint, photographer.transform, candidate.transform))
                {
                    continue;
                }

                bool guilty = EvaluateSuspect(photographer, candidate, out string offense);

                // Prefer guilty targets first, then targets closest to center of frame.
                float score = angle + distance * 0.5f;
                bool isBetter = bestTarget == null
                    || (guilty && !bestIsGuilty)
                    || (guilty == bestIsGuilty && score < bestScore);

                if (isBetter)
                {
                    bestTarget = candidate;
                    bestIsGuilty = guilty;
                    bestOffense = offense;
                    bestScore = score;
                }
            }

            if (bestTarget == null)
            {
                feedback = "Snap! Nobody was in frame — aim clearly at a suspect within 14m.";
                return false;
            }

            int dayNumber = MatchLoopManager.Instance != null ? MatchLoopManager.Instance.currentDay : 1;
            string photographerLabel = string.IsNullOrWhiteSpace(photographer.displayName) ? "Employee" : photographer.displayName;
            string suspectLabel = string.IsNullOrWhiteSpace(bestTarget.displayName) ? "Suspect" : bestTarget.displayName;

            createdPhoto = new EvidencePhoto
            {
                photoId = _nextPhotoId++,
                ownerFirm = photographer.firmId,
                photographerName = photographerLabel,
                suspectName = suspectLabel,
                suspectActualFirm = bestTarget.firmId,
                offenseSummary = bestOffense,
                isGuiltyEvidence = bestIsGuilty,
                isSubmittedToBoss = photographer.role == FirmRole.Boss,
                isPresentedInBoardroom = false,
                dayTaken = dayNumber
            };

            Photos.Add(createdPhoto);

            if (bestIsGuilty)
            {
                string submitHint = createdPhoto.isSubmittedToBoss
                    ? "Raise it in the Boardroom stand-up to fine the rival firm $7,500!"
                    : "Hand it to your Boss ([E] near Boss or in Boardroom) to fine the rival firm!";
                feedback = $"EVIDENCE CAPTURED! {suspectLabel}: {bestOffense} {submitHint}";
            }
            else
            {
                feedback = $"Snapped photo of {suspectLabel} ({bestOffense}).";
            }

            return true;
        }

        [Server]
        public bool ServerSubmitAllPhotosToBoss(NetworkedPlayerController photographer, out string feedback)
        {
            feedback = string.Empty;

            if (photographer == null)
            {
                feedback = "Invalid photographer.";
                return false;
            }

            if (photographer.firmId != FirmId.FirmA && photographer.firmId != FirmId.FirmB)
            {
                feedback = "You must belong to a firm to submit evidence photos.";
                return false;
            }

            int submittedCount = 0;
            int guiltyCount = 0;

            for (int i = 0; i < Photos.Count; i++)
            {
                EvidencePhoto photo = Photos[i];
                if (photo.ownerFirm != photographer.firmId || photo.isSubmittedToBoss)
                {
                    continue;
                }

                photo.isSubmittedToBoss = true;
                Photos[i] = photo;
                submittedCount++;
                if (photo.isGuiltyEvidence)
                {
                    guiltyCount++;
                }
            }

            if (submittedCount == 0)
            {
                feedback = "No unsubmitted evidence photos to hand to your Boss.";
                return false;
            }

            // Notify the firm's Boss if connected.
            string senderName = string.IsNullOrWhiteSpace(photographer.displayName) ? "An employee" : photographer.displayName;
            foreach (NetworkIdentity identity in NetworkServer.spawned.Values)
            {
                if (identity == null)
                {
                    continue;
                }

                NetworkedPlayerController candidate = identity.GetComponent<NetworkedPlayerController>();
                if (candidate == null || candidate == photographer)
                {
                    continue;
                }

                if (candidate.firmId == photographer.firmId
                    && candidate.role == FirmRole.Boss
                    && candidate.connectionToClient != null)
                {
                    string guiltyTag = guiltyCount > 0 ? $" ({guiltyCount} GUILTY!)" : string.Empty;
                    candidate.TargetTradeFeedback(
                        candidate.connectionToClient,
                        true,
                        $"{senderName} handed you {submittedCount} Evidence Photo(s){guiltyTag}! Raise them in the Boardroom stand-up.");
                }
            }

            feedback = $"Handed {submittedCount} Evidence Photo(s) to your Boss!";
            return true;
        }

        [Server]
        public bool ServerPresentPhotoInBoardroom(NetworkedPlayerController boss, int photoId, out string feedback)
        {
            feedback = string.Empty;

            if (boss == null || boss.role != FirmRole.Boss)
            {
                feedback = "Only the Firm Boss can raise Evidence Photos in the Boardroom stand-up.";
                return false;
            }

            if (boss.firmId != FirmId.FirmA && boss.firmId != FirmId.FirmB)
            {
                feedback = "Invalid firm.";
                return false;
            }

            int foundIndex = -1;
            for (int i = 0; i < Photos.Count; i++)
            {
                if (Photos[i].photoId == photoId && Photos[i].ownerFirm == boss.firmId)
                {
                    foundIndex = i;
                    break;
                }
            }

            if (foundIndex < 0)
            {
                feedback = "Evidence photo not found for your firm.";
                return false;
            }

            EvidencePhoto photo = Photos[foundIndex];
            if (!photo.isSubmittedToBoss)
            {
                feedback = "That photo has not been submitted to the Boss yet.";
                return false;
            }

            if (photo.isPresentedInBoardroom)
            {
                feedback = "That evidence photo has already been presented in the Boardroom.";
                return false;
            }

            photo.isPresentedInBoardroom = true;
            Photos[foundIndex] = photo;

            if (!photo.isGuiltyEvidence)
            {
                feedback = $"Raised photo of {photo.suspectName} in stand-up, but HR dismissed it (no crime visible).";
                return true;
            }

            FirmId offendingFirm = (photo.suspectActualFirm != FirmId.None && photo.suspectActualFirm != boss.firmId)
                ? photo.suspectActualFirm
                : (boss.firmId == FirmId.FirmA ? FirmId.FirmB : FirmId.FirmA);

            if (MarketManager.Instance != null)
            {
                MarketManager.Instance.ServerChargeEvidenceFine(
                    offendingFirm,
                    EvidenceFineAmount,
                    photo.suspectName,
                    photo.offenseSummary);
            }

            feedback = $"CAUGHT ON CAMERA! {FirmNames.Get(offendingFirm)} fined ${EvidenceFineAmount:N0} for {photo.suspectName}!";
            return true;
        }

        // ------------------------------------------------------------------
        // Query Helpers (Client & Server)
        // ------------------------------------------------------------------

        public int CountUnsubmittedPhotosForFirm(FirmId firm)
        {
            if (firm != FirmId.FirmA && firm != FirmId.FirmB)
            {
                return 0;
            }

            int count = 0;
            for (int i = 0; i < Photos.Count; i++)
            {
                if (Photos[i].ownerFirm == firm && !Photos[i].isSubmittedToBoss)
                {
                    count++;
                }
            }

            return count;
        }

        // ------------------------------------------------------------------
        // Internal Evaluation & Line-of-Sight Helpers
        // ------------------------------------------------------------------

        private static bool EvaluateSuspect(
            NetworkedPlayerController photographer,
            NetworkedPlayerController target,
            out string offenseSummary)
        {
            PlayerInventory targetInv = target.GetComponent<PlayerInventory>();
            ItemType heldItem = targetInv != null ? targetInv.visibleHandItem : ItemType.None;
            bool isDisguised = targetInv != null && targetInv.disguisedAsFirm != FirmId.None;

            bool isOpposingFirm = target.firmId != photographer.firmId;
            if (isOpposingFirm)
            {
                if (isDisguised)
                {
                    offenseSummary = "Caught infiltrating in disguise!";
                    return true;
                }

                if (IsOpposingContraband(heldItem))
                {
                    offenseSummary = $"Caught red-handed with {ItemMetadata.GetDisplayName(heldItem)}!";
                    return true;
                }

                if (IsInsideFirmOffice(target.transform.position, photographer.firmId))
                {
                    offenseSummary = $"Caught trespassing inside {FirmNames.Get(photographer.firmId)}!";
                    return true;
                }

                offenseSummary = "Looking suspicious (no crime visible)";
                return false;
            }

            if (IsSameFirmContraband(heldItem))
            {
                offenseSummary = $"Caught holding contraband ({ItemMetadata.GetDisplayName(heldItem)})!";
                return true;
            }

            offenseSummary = "Looking suspicious (no crime visible)";
            return false;
        }

        private static bool IsOpposingContraband(ItemType item)
        {
            return item switch
            {
                ItemType.WireCutters => true,
                ItemType.FakeEmailUsb => true,
                ItemType.Lighter => true,
                ItemType.BonkMallet => true,
                ItemType.CoffeeSpiker => true,
                ItemType.VisitorPass => true,
                _ => false
            };
        }

        private static bool IsSameFirmContraband(ItemType item)
        {
            return item switch
            {
                ItemType.WireCutters => true,
                ItemType.FakeEmailUsb => true,
                ItemType.Lighter => true,
                ItemType.BonkMallet => true,
                ItemType.CoffeeSpiker => true,
                ItemType.BurnerPhone => true,
                _ => false
            };
        }

        private static bool IsInsideFirmOffice(Vector3 worldPos, FirmId officeFirm)
        {
            return officeFirm switch
            {
                FirmId.FirmA => worldPos.x <= -FirmOfficeBoundaryX,
                FirmId.FirmB => worldPos.x >= FirmOfficeBoundaryX,
                _ => false
            };
        }

        private bool HasBlockingWall(Vector3 origin, Vector3 targetPoint, Transform photographerRoot, Transform targetRoot)
        {
            Vector3 delta = targetPoint - origin;
            float distance = delta.magnitude;
            if (distance <= 0.05f)
            {
                return false;
            }

            RaycastHit[] hits = Physics.RaycastAll(
                origin,
                delta / distance,
                distance,
                wallOcclusionMask,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null)
                {
                    continue;
                }

                Transform hitTransform = col.transform;
                if (hitTransform.IsChildOf(photographerRoot) || hitTransform.IsChildOf(targetRoot))
                {
                    continue;
                }

                return true;
            }

            return false;
        }

        private void HandlePhotosChanged(SyncList<EvidencePhoto>.Operation op, int index, EvidencePhoto oldItem, EvidencePhoto newItem)
        {
            OnPhotosUpdated?.Invoke();
        }
    }
}
