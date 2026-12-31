using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Procedural character body animator attached to Player.prefab (runs on both local & remote clients).
    /// Animates visual body children (Body, BadgeTorso, __ArtDirectionVisuals / CharacterVisuals_ArtDirection)
    /// without touching CharacterController or NetworkTransformReliable:
    /// - Subtle sinusoidal idle breathing
    /// - Speed-proportional comedic walk/sprint waddle, vertical bob, and torso sway (computed from world delta)
    /// - Snappy 0.22s forward torso twist & lunge via <see cref="TriggerActionSwing"/> (for Slap & Bonk)
    /// - Automatically pauses while <see cref="BonkIdentityController.isKnockedOut"/> is true.
    /// </summary>
    public class PlayerProceduralAnimator : MonoBehaviour
    {
        private const float ActionSwingDuration = 0.22f;
        private const float TeleportResetDistance = 3.0f;
        private const float ReferenceSprintSpeed = 7.0f;

        [Header("Idle Breathing")]
        [SerializeField] private float breathFrequency = 2.2f;
        [SerializeField] private float breathBobAmplitude = 0.014f;
        [SerializeField] private float breathScaleAmplitude = 0.016f;

        [Header("Walk / Sprint Stride")]
        [SerializeField] private float strideBaseFrequency = 9.0f;
        [SerializeField] private float strideMaxBobHeight = 0.075f;
        [SerializeField] private float strideMaxRollDegrees = 6.5f;
        [SerializeField] private float strideMaxYawDegrees = 5.0f;
        [SerializeField] private float speedSmoothing = 12f;

        [Header("Action Swing (Slap / Bonk)")]
        [SerializeField] private float lungeForwardDistance = 0.16f;
        [SerializeField] private float lungePitchDegrees = 18f;
        [SerializeField] private float lungeYawTwistDegrees = -26f;

        private struct VisualTarget
        {
            public Transform transform;
            public Vector3 restLocalPos;
            public Quaternion restLocalRot;
            public Vector3 restLocalScale;
        }

        private VisualTarget[] _targets;
        private BonkIdentityController _bonkController;

        private Vector3 _lastWorldPosition;
        private bool _hasLastPosition;
        private float _smoothedHorizontalSpeed;
        private float _stridePhase;
        private float _breathPhaseOffset;

        private float _actionSwingTimer;
        private bool _wasKnockedOut;

        private void Awake()
        {
            _bonkController = GetComponent<BonkIdentityController>();
            _breathPhaseOffset = Random.Range(0f, Mathf.PI * 2f);
            CacheVisualTargets();
        }

        private void Start()
        {
            if (_targets == null || _targets.Length == 0)
            {
                CacheVisualTargets();
            }

            _lastWorldPosition = transform.position;
            _hasLastPosition = true;
        }

        private void OnDisable()
        {
            ResetTargetsToRest();
        }

        /// <summary>
        /// Triggers a snappy 0.22s forward torso twist & lunge (called by SlapController & BonkIdentityController).
        /// </summary>
        public void TriggerActionSwing()
        {
            if (_bonkController != null && _bonkController.isKnockedOut)
            {
                return;
            }

            _actionSwingTimer = ActionSwingDuration;
        }

        private void LateUpdate()
        {
            if (_targets == null || _targets.Length == 0)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0.00001f)
            {
                return;
            }

            // Track horizontal movement speed from world position delta (works identically on local & remote clients).
            Vector3 currentPos = transform.position;
            if (!_hasLastPosition)
            {
                _lastWorldPosition = currentPos;
                _hasLastPosition = true;
            }

            Vector3 delta = currentPos - _lastWorldPosition;
            _lastWorldPosition = currentPos;
            delta.y = 0f;

            float horizontalDist = delta.magnitude;
            float instantSpeed = horizontalDist > TeleportResetDistance ? 0f : (horizontalDist / dt);
            float speedLerp = 1f - Mathf.Exp(-speedSmoothing * dt);
            _smoothedHorizontalSpeed = Mathf.Lerp(_smoothedHorizontalSpeed, instantSpeed, speedLerp);

            // Pause procedural animation while knocked out so BonkIdentityController owns the collapsed pose.
            bool knockedOut = _bonkController != null && _bonkController.isKnockedOut;
            if (knockedOut)
            {
                _wasKnockedOut = true;
                _actionSwingTimer = 0f;
                _smoothedHorizontalSpeed = 0f;
                return;
            }

            if (_wasKnockedOut)
            {
                _wasKnockedOut = false;
                ResetTargetsToRest();
            }

            // Compute normalized stride intensity (0 = idle, ~0.64 = walk, 1.0 = sprint).
            float moveFactor = Mathf.Clamp01(_smoothedHorizontalSpeed / ReferenceSprintSpeed);
            float idleFactor = 1f - Mathf.Clamp01(_smoothedHorizontalSpeed / 1.2f);

            // Advance stride phase proportionally to horizontal speed.
            if (moveFactor > 0.02f)
            {
                float strideFreq = Mathf.Lerp(strideBaseFrequency * 0.72f, strideBaseFrequency * 1.25f, moveFactor);
                _stridePhase += dt * strideFreq;
            }

            // 1. Idle breathing (subtle vertical bob + squash/stretch).
            float breathSin = Mathf.Sin(Time.time * breathFrequency + _breathPhaseOffset);
            float idleBobY = breathSin * breathBobAmplitude * idleFactor;
            float idleScaleY = 1f + breathSin * breathScaleAmplitude * idleFactor;
            float idleScaleXZ = 1f - breathSin * (breathScaleAmplitude * 0.45f) * idleFactor;

            // 2. Comedic walk/sprint waddle & vertical double-bounce.
            float strideBounce = Mathf.Abs(Mathf.Sin(_stridePhase)) * strideMaxBobHeight * moveFactor;
            float strideRoll = Mathf.Sin(_stridePhase) * strideMaxRollDegrees * moveFactor;
            float strideYaw = Mathf.Cos(_stridePhase) * strideMaxYawDegrees * moveFactor;
            float strideForwardLean = 5.5f * moveFactor;
            float strideStretch = Mathf.Sin(_stridePhase * 2f) * 0.028f * moveFactor;

            // 3. Snappy 0.22s Slap / Bonk forward torso twist & lunge.
            float lungeZ = 0f;
            float lungePitch = 0f;
            float lungeYaw = 0f;
            if (_actionSwingTimer > 0f)
            {
                _actionSwingTimer = Mathf.Max(0f, _actionSwingTimer - dt);
                float normalized = 1f - (_actionSwingTimer / ActionSwingDuration);
                // Fast punch out (first 32%), smooth eased snap back (remaining 68%).
                float envelope = normalized < 0.32f
                    ? Mathf.Sin((normalized / 0.32f) * Mathf.PI * 0.5f)
                    : Mathf.Pow(1f - ((normalized - 0.32f) / 0.68f), 2f);

                lungeZ = lungeForwardDistance * envelope;
                lungePitch = lungePitchDegrees * envelope;
                lungeYaw = lungeYawTwistDegrees * envelope;
            }

            Vector3 posOffset = new Vector3(0f, idleBobY + strideBounce, lungeZ);
            Quaternion rotOffset = Quaternion.Euler(strideForwardLean + lungePitch, strideYaw + lungeYaw, strideRoll);
            Vector3 scaleMult = new Vector3(
                idleScaleXZ - strideStretch * 0.5f,
                idleScaleY + strideStretch,
                idleScaleXZ - strideStretch * 0.5f);

            for (int i = 0; i < _targets.Length; i++)
            {
                VisualTarget target = _targets[i];
                if (target.transform == null)
                {
                    continue;
                }

                target.transform.localPosition = target.restLocalPos + posOffset;
                target.transform.localRotation = target.restLocalRot * rotOffset;
                target.transform.localScale = Vector3.Scale(target.restLocalScale, scaleMult);
            }
        }

        private void CacheVisualTargets()
        {
            // Collect up to 4 standard visual body children without allocating temporary Lists in Update.
            Transform[] candidates =
            {
                transform.Find("Body"),
                transform.Find("BadgeTorso"),
                transform.Find("__ArtDirectionVisuals"),
                transform.Find("CharacterVisuals_ArtDirection")
            };

            int count = 0;
            for (int i = 0; i < candidates.Length; i++)
            {
                if (candidates[i] != null)
                {
                    count++;
                }
            }

            _targets = new VisualTarget[count];
            int idx = 0;
            for (int i = 0; i < candidates.Length; i++)
            {
                if (candidates[i] == null)
                {
                    continue;
                }

                Transform t = candidates[i];
                _targets[idx++] = new VisualTarget
                {
                    transform = t,
                    restLocalPos = t.localPosition,
                    restLocalRot = t.localRotation,
                    restLocalScale = t.localScale
                };
            }
        }

        private void ResetTargetsToRest()
        {
            if (_targets == null)
            {
                return;
            }

            for (int i = 0; i < _targets.Length; i++)
            {
                VisualTarget target = _targets[i];
                if (target.transform == null)
                {
                    continue;
                }

                target.transform.localPosition = target.restLocalPos;
                target.transform.localRotation = target.restLocalRot;
                target.transform.localScale = target.restLocalScale;
            }
        }
    }
}
