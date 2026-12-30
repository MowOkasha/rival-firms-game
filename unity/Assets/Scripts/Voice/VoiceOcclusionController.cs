using System.Collections.Generic;
using System.Collections.ObjectModel;
using Unity.Services.Vivox;
using UnityEngine;

namespace RivalFirms.Voice
{
    /// <summary>
    /// Applies real-time wall, closed door, and closed Boss-office blinds muffling to Vivox 3D proximity voice.
    /// Periodically raycasts between the local player's head and each remote participant's head and adjusts
    /// per-participant local volume smoothly via <see cref="VivoxParticipant.SetLocalVolume(int)"/>.
    /// </summary>
    public class VoiceOcclusionController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private VivoxProximityVoiceManager voiceManager;
        [SerializeField] private Transform localHeadOverride;

        [Header("Occlusion Raycast Settings")]
        [Tooltip("Physics layers that can muffle voice (walls, doors, glass, Boss blinds).")]
        [SerializeField] private LayerMask occlusionLayerMask = ~0;

        [Tooltip("Rate (Hz) at which occlusion raycasts run.")]
        [SerializeField] private float occlusionUpdateRateHz = 5f;

        [Tooltip("Small offset along the ray from each head to avoid self-intersection.")]
        [SerializeField] private float rayEndpointPadding = 0.15f;

        [Header("Attenuation Levels (dB, Vivox range -50 to 50)")]
        [SerializeField] private int clearLineOfSightDb = 0;
        [SerializeField] private int singleBarrierDb = -12;
        [SerializeField] private int multiBarrierDb = -24;
        [SerializeField] private int maxAttenuationDb = -30;

        [Header("Smoothing")]
        [Tooltip("How fast per-participant volume transitions toward the target dB (dB per second).")]
        [SerializeField] private float volumeSmoothingDbPerSecond = 48f;

        private readonly Dictionary<string, Transform> _remoteHeadsByPlayerId = new Dictionary<string, Transform>();
        private readonly Dictionary<string, float> _currentVolumeDbByPlayerId = new Dictionary<string, float>();
        private readonly Dictionary<string, int> _lastAppliedVolumeDbByPlayerId = new Dictionary<string, int>();
        private readonly RaycastHit[] _raycastBuffer = new RaycastHit[32];
        private readonly HashSet<Collider> _countedBarriers = new HashSet<Collider>();

        private float _nextOcclusionCheckTime;
        private float _lastOcclusionCheckTime;

        private void Awake()
        {
            if (voiceManager == null)
            {
                voiceManager = GetComponent<VivoxProximityVoiceManager>();
            }
        }

        private void OnEnable()
        {
            if (voiceManager == null)
            {
                voiceManager = VivoxProximityVoiceManager.Instance;
            }

            if (voiceManager != null)
            {
                voiceManager.ParticipantRemoved += HandleParticipantRemoved;
            }

            _lastOcclusionCheckTime = Time.unscaledTime;
        }

        private void OnDisable()
        {
            if (voiceManager != null)
            {
                voiceManager.ParticipantRemoved -= HandleParticipantRemoved;
            }

            ResetAllParticipantVolumes();
        }

        private void Update()
        {
            if (voiceManager == null)
            {
                voiceManager = VivoxProximityVoiceManager.Instance;
                if (voiceManager == null)
                {
                    return;
                }
            }

            if (!voiceManager.IsVoiceReady)
            {
                return;
            }

            float now = Time.unscaledTime;
            if (now < _nextOcclusionCheckTime)
            {
                return;
            }

            float dt = Mathf.Max(0.001f, now - _lastOcclusionCheckTime);
            _lastOcclusionCheckTime = now;

            float interval = occlusionUpdateRateHz > 0f ? 1f / occlusionUpdateRateHz : 0.2f;
            _nextOcclusionCheckTime = now + interval;

            EvaluateOcclusion(dt);
        }

        /// <summary>
        /// Registers a remote player's head transform for occlusion raycasting, keyed by Vivox PlayerId.
        /// </summary>
        public void RegisterRemotePlayer(string playerId, Transform headTransform)
        {
            if (string.IsNullOrEmpty(playerId) || headTransform == null)
            {
                return;
            }

            _remoteHeadsByPlayerId[playerId] = headTransform;
        }

        /// <summary>
        /// Unregisters a remote player and clears cached attenuation state.
        /// </summary>
        public void UnregisterRemotePlayer(string playerId)
        {
            if (string.IsNullOrEmpty(playerId))
            {
                return;
            }

            _remoteHeadsByPlayerId.Remove(playerId);
            _currentVolumeDbByPlayerId.Remove(playerId);
            _lastAppliedVolumeDbByPlayerId.Remove(playerId);
        }

        /// <summary>
        /// Clears all registered remote player head transforms.
        /// </summary>
        public void ClearRemotePlayers()
        {
            _remoteHeadsByPlayerId.Clear();
            _currentVolumeDbByPlayerId.Clear();
            _lastAppliedVolumeDbByPlayerId.Clear();
        }

        /// <summary>
        /// Counts solid occluding barriers (walls, closed doors, closed Boss-office blinds) between two heads.
        /// Exposed for editor/runtime diagnostics or unit tests.
        /// </summary>
        public int CountOccludingBarriers(Transform localHead, Transform remoteHead)
        {
            if (localHead == null || remoteHead == null)
            {
                return 0;
            }

            Vector3 origin = localHead.position;
            Vector3 target = remoteHead.position;
            Vector3 delta = target - origin;
            float fullDistance = delta.magnitude;

            if (fullDistance <= rayEndpointPadding * 2f + 0.01f)
            {
                return 0;
            }

            Vector3 direction = delta / fullDistance;
            Vector3 paddedOrigin = origin + direction * rayEndpointPadding;
            float rayDistance = fullDistance - (rayEndpointPadding * 2f);

            int hitCount = Physics.RaycastNonAlloc(
                paddedOrigin,
                direction,
                _raycastBuffer,
                rayDistance,
                occlusionLayerMask,
                QueryTriggerInteraction.Ignore);

            if (hitCount <= 0)
            {
                return 0;
            }

            Transform localRoot = localHead.root;
            Transform remoteRoot = remoteHead.root;
            _countedBarriers.Clear();

            int barrierCount = 0;
            for (int i = 0; i < hitCount; i++)
            {
                Collider col = _raycastBuffer[i].collider;
                if (col == null || col.isTrigger || !col.enabled)
                {
                    continue;
                }

                Transform hitRoot = col.transform.root;
                if (hitRoot == localRoot || hitRoot == remoteRoot)
                {
                    continue;
                }

                if (!_countedBarriers.Add(col))
                {
                    continue;
                }

                if (IsOccludingBarrier(col))
                {
                    barrierCount++;
                }
            }

            return barrierCount;
        }

        /// <summary>
        /// Computes target local volume attenuation (dB) for a given number of occluding barriers.
        /// </summary>
        public int CalculateTargetVolumeDb(int barrierCount)
        {
            if (barrierCount <= 0)
            {
                return Mathf.Clamp(clearLineOfSightDb, -50, 50);
            }

            if (barrierCount == 1)
            {
                return Mathf.Clamp(singleBarrierDb, -50, 50);
            }

            // 2+ barriers start at multiBarrierDb and can drop down to maxAttenuationDb for deeper separation.
            int extraBarriers = barrierCount - 2;
            int step = Mathf.Min(0, multiBarrierDb - singleBarrierDb);
            int targetDb = multiBarrierDb + (extraBarriers * (step / 2));
            return Mathf.Clamp(Mathf.Max(maxAttenuationDb, targetDb), -50, 50);
        }

        private void EvaluateOcclusion(float deltaTime)
        {
            Transform localHead = ResolveLocalHead();
            if (localHead == null)
            {
                return;
            }

            if (!voiceManager.TryGetActiveChannelParticipants(out ReadOnlyCollection<VivoxParticipant> participants) ||
                participants == null)
            {
                return;
            }

            float maxStep = Mathf.Max(1f, volumeSmoothingDbPerSecond) * deltaTime;

            for (int i = 0; i < participants.Count; i++)
            {
                VivoxParticipant participant = participants[i];
                if (participant == null || participant.IsSelf)
                {
                    continue;
                }

                string playerId = participant.PlayerId;
                if (string.IsNullOrEmpty(playerId))
                {
                    continue;
                }

                int targetDb = clearLineOfSightDb;
                if (_remoteHeadsByPlayerId.TryGetValue(playerId, out Transform remoteHead) && remoteHead != null)
                {
                    int barriers = CountOccludingBarriers(localHead, remoteHead);
                    targetDb = CalculateTargetVolumeDb(barriers);
                }

                if (!_currentVolumeDbByPlayerId.TryGetValue(playerId, out float currentDb))
                {
                    currentDb = participant.LocalVolume;
                }

                float smoothedDb = Mathf.MoveTowards(currentDb, targetDb, maxStep);
                _currentVolumeDbByPlayerId[playerId] = smoothedDb;

                int roundedDb = Mathf.Clamp(Mathf.RoundToInt(smoothedDb), -50, 50);
                if (!_lastAppliedVolumeDbByPlayerId.TryGetValue(playerId, out int lastApplied) || lastApplied != roundedDb)
                {
                    participant.SetLocalVolume(roundedDb);
                    _lastAppliedVolumeDbByPlayerId[playerId] = roundedDb;
                }
            }
        }

        private Transform ResolveLocalHead()
        {
            if (localHeadOverride != null)
            {
                return localHeadOverride;
            }

            if (voiceManager != null && voiceManager.LocalHeadTransform != null)
            {
                return voiceManager.LocalHeadTransform;
            }

            Camera mainCam = Camera.main;
            return mainCam != null ? mainCam.transform : null;
        }

        private static bool IsOccludingBarrier(Collider col)
        {
            // Non-trigger colliders on the occlusion layer mask count as barriers by default
            // (solid walls, closed OfficeDoor panels, closed BossBlinds slats, office glass partitions).
            // Open doors/blinds either swing/slide out of the ray path or disable their solid collider.
            // Ignore any CharacterController or explicitly non-occluding player hitboxes.
            if (col is CharacterController)
            {
                return false;
            }

            // Explicit check for named/tagged office doors & Boss blinds guarantees they are treated
            // as barriers whenever their solid collider intersects the ray.
            string objName = col.gameObject.name;
            if (!string.IsNullOrEmpty(objName) &&
                (objName.IndexOf("OfficeDoor", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                 objName.IndexOf("BossBlinds", System.StringComparison.OrdinalIgnoreCase) >= 0))
            {
                return true;
            }

            return true;
        }

        private void HandleParticipantRemoved(VivoxParticipant participant)
        {
            if (participant == null || string.IsNullOrEmpty(participant.PlayerId))
            {
                return;
            }

            _currentVolumeDbByPlayerId.Remove(participant.PlayerId);
            _lastAppliedVolumeDbByPlayerId.Remove(participant.PlayerId);
        }

        private void ResetAllParticipantVolumes()
        {
            if (voiceManager != null &&
                voiceManager.TryGetActiveChannelParticipants(out ReadOnlyCollection<VivoxParticipant> participants) &&
                participants != null)
            {
                for (int i = 0; i < participants.Count; i++)
                {
                    VivoxParticipant participant = participants[i];
                    if (participant != null && !participant.IsSelf)
                    {
                        participant.SetLocalVolume(clearLineOfSightDb);
                    }
                }
            }

            _currentVolumeDbByPlayerId.Clear();
            _lastAppliedVolumeDbByPlayerId.Clear();
        }
    }
}
