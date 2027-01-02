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
        public uint photographerNetId;
        public uint suspectNetId;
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
            _pictures.Clear();
            _nextPhotoId = 1;
            RpcClearLocalThumbnails();
        }

        [ClientRpc]
        private void RpcClearLocalThumbnails()
        {
            ClearLocalThumbnails();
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
                dayTaken = dayNumber,
                photographerNetId = photographer.netId,
                suspectNetId = bestTarget.netId
            };

            Photos.Add(createdPhoto);

            if (bestIsGuilty)
            {
                string submitHint = createdPhoto.isSubmittedToBoss
                    ? "Press P in the meeting to show everybody!"
                    : "Press P in the meeting to show everybody!";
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

        // ------------------------------------------------------------------
        // Showing a photo to the whole meeting
        // ------------------------------------------------------------------

        public const int MaxPictureBytes = 48 * 1024;
        public const int PictureWidth = 400;
        public const int PictureHeight = 250;

        // Host only. What the photographer's camera really saw, kept until somebody shows it.
        private readonly Dictionary<int, byte[]> _pictures = new Dictionary<int, byte[]>();

        [Server]
        public void ServerKeepPicture(NetworkedPlayerController photographer, int photoId, byte[] jpg)
        {
            int index = Photos.FindIndex(p => p.photoId == photoId);
            if (photographer != null && jpg != null && jpg.Length > 0 && jpg.Length <= MaxPictureBytes && index >= 0 && Photos[index].photographerNetId == photographer.netId)
            {
                _pictures[photoId] = jpg;
            }
        }

        /// <summary>The picture itself, for anybody at the firm that owns it.</summary>
        [Server]
        public byte[] ServerPictureFor(NetworkedPlayerController viewer, int photoId)
        {
            int index = Photos.FindIndex(p => p.photoId == photoId);
            return viewer != null && index >= 0 && Photos[index].ownerFirm == viewer.firmId && _pictures.TryGetValue(photoId, out byte[] jpg) ? jpg : null;
        }

        /// <summary>A photo this person could show now: their own, or any of the firm's if they're the Boss.</summary>
        public static bool MayShow(EvidencePhoto photo, NetworkedPlayerController player)
        {
            return player != null && photo.ownerFirm == player.firmId && !photo.isPresentedInBoardroom
                && (photo.photographerNetId == player.netId || (player.role == FirmRole.Boss && photo.isSubmittedToBoss));
        }

        public int CountShowable(NetworkedPlayerController player)
        {
            int count = 0;
            foreach (EvidencePhoto photo in Photos)
            {
                count += MayShow(photo, player) ? 1 : 0;
            }

            return count;
        }

        /// <summary>Shows the newest photo this person has, guilty ones first.</summary>
        [Server]
        public bool ServerShowNext(NetworkedPlayerController player, out string feedback)
        {
            int best = -1;
            for (int i = 0; i < Photos.Count; i++)
            {
                if (MayShow(Photos[i], player) && (best < 0 || Photos[i].isGuiltyEvidence || !Photos[best].isGuiltyEvidence))
                {
                    best = i;
                }
            }

            if (best < 0)
            {
                feedback = "You have no photos to show.";
                return false;
            }

            return ServerPresentPhoto(player, Photos[best].photoId, out feedback);
        }

        /// <summary>
        /// Puts a photo on the meeting TV. A rival's crime costs their firm a fine. A colleague's becomes evidence, so
        /// they can be voted out.
        /// </summary>
        [Server]
        public bool ServerPresentPhoto(NetworkedPlayerController player, int photoId, out string feedback)
        {
            int index = Photos.FindIndex(p => p.photoId == photoId);
            if (index < 0 || !MayShow(Photos[index], player))
            {
                feedback = "You can't show that photo.";
                return false;
            }

            EvidencePhoto photo = Photos[index];
            _pictures.TryGetValue(photoId, out byte[] jpg);
            if (MeetingManager.Instance == null || !MeetingManager.Instance.ServerShowPhoto(player, photo, jpg))
            {
                feedback = "Photos can be shown in the meeting, before the vote for tomorrow's Saboteur.";
                return false;
            }

            photo.isPresentedInBoardroom = true;
            Photos[index] = photo;
            _pictures.Remove(photoId);
            if (!photo.isGuiltyEvidence)
            {
                feedback = $"Everybody looked at a photo of {photo.suspectName} doing nothing.";
                return true;
            }

            if (photo.suspectActualFirm == player.firmId)
            {
                feedback = $"{photo.suspectName} has some explaining to do.";
                return true;
            }

            MarketManager.Instance?.ServerChargeEvidenceFine(photo.suspectActualFirm, EvidenceFineAmount, photo.suspectName, photo.offenseSummary);
            feedback = $"CAUGHT ON CAMERA! {FirmNames.Get(photo.suspectActualFirm)} fined ${EvidenceFineAmount:N0}!";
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
            if (target.TryGetComponent(out BonkIdentityController hands) && hands.DraggingNetId != 0u)
            {
                offenseSummary = "Caught dragging a body!";
                return true;
            }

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

        private static bool IsOpposingContraband(ItemType item) => ItemMetadata.IsSabotageTool(item) || ItemMetadata.IsLoot(item) || item == ItemType.VisitorPass;

        private static bool IsSameFirmContraband(ItemType item) => ItemMetadata.IsSabotageTool(item) || item == ItemType.BurnerPhone;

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
