using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Zero-asset procedural office ambience, surface-aware footsteps, interaction foley,
    /// and PlayerPrefs-persisted audio settings manager for Rival Firms.
    /// </summary>
    public class OfficeAmbienceAndFoleyManager : MonoBehaviour
    {
        public const string MasterVolumePrefKey = "RF_Vol_Master";
        public const string SfxVolumePrefKey = "RF_Vol_Sfx";
        public const string AmbienceVolumePrefKey = "RF_Vol_Ambience";

        public const float DefaultMasterVolume = 0.85f;
        public const float DefaultSfxVolume = 0.85f;
        public const float DefaultAmbienceVolume = 0.45f;

        private const int SampleRate = 44100;
        private const float TwoPi = Mathf.PI * 2f;

        public static OfficeAmbienceAndFoleyManager Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            EnsureInstance();
        }

        /// <summary>
        /// Returns the active singleton instance, finding or creating a persistent one if needed.
        /// </summary>
        public static OfficeAmbienceAndFoleyManager EnsureInstance()
        {
            if (Instance != null)
            {
                return Instance;
            }

            OfficeAmbienceAndFoleyManager existing = FindAnyObjectByType<OfficeAmbienceAndFoleyManager>();
            if (existing != null)
            {
                Instance = existing;
                return Instance;
            }

            GameObject go = new GameObject("OfficeAmbienceAndFoleyManager");
            DontDestroyOnLoad(go);
            return go.AddComponent<OfficeAmbienceAndFoleyManager>();
        }

        [Header("Ambience Mixing")]
        [SerializeField, Range(0f, 1f)] private float officeAmbienceBaseGain = 0.22f;
        [SerializeField, Range(0f, 1f)] private float maintDroneBaseGain = 0.24f;
        [SerializeField] private float zoneCrossfadeSpeed = 2.2f;

        [Header("Footstep Cadence")]
        [SerializeField] private float walkStepInterval = 0.48f;
        [SerializeField] private float sprintStepInterval = 0.32f;
        [SerializeField] private float crouchStepInterval = 0.62f;
        [SerializeField] private float minStepSpeed = 0.35f;

        public float MasterVolume { get; private set; } = DefaultMasterVolume;
        public float SfxVolume { get; private set; } = DefaultSfxVolume;
        public float AmbienceVolume { get; private set; } = DefaultAmbienceVolume;

        public AudioClip OfficeHumClip { get; private set; }
        public AudioClip MaintDroneClip { get; private set; }

        private AudioSource _officeAmbienceSource;
        private AudioSource _maintAmbienceSource;
        private AudioSource _footstepSource;
        private AudioSource _foleySource;

        private AudioClip _officeHumClip;
        private AudioClip _maintDroneClip;
        private AudioClip _stepCarpetClip;
        private AudioClip _stepTileClip;
        private AudioClip _stepConcreteClip;
        private AudioClip _doorOpenClip;
        private AudioClip _doorCloseClip;
        private AudioClip _lockpickClickClip;
        private AudioClip _coffeePourClip;
        private AudioClip _coffeeSipClip;
        private AudioClip _printerWhirClip;
        private AudioClip _uiClickClip;

        private bool _clipsGenerated;
        private float _maintZoneBlend;
        private float _stepTimer;
        private NetworkedPlayerController _cachedLocalPlayer;
        private CharacterController _cachedCharacterController;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            LoadVolumesFromPrefs();
            EnsureAudioSources();
            GenerateClipsIfNeeded();
            StartAmbientLoops();
            ApplyVolumesInternal();
        }

        private void Start()
        {
            // Re-apply in Start so GameplaySfxManager (if initialized after our Awake) receives SfxVolume.
            ApplyVolumesInternal();
        }

        private void Update()
        {
            UpdateZoneAmbience();
            UpdateFootsteps();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            DestroyClip(ref _officeHumClip);
            DestroyClip(ref _maintDroneClip);
            DestroyClip(ref _stepCarpetClip);
            DestroyClip(ref _stepTileClip);
            DestroyClip(ref _stepConcreteClip);
            DestroyClip(ref _doorOpenClip);
            DestroyClip(ref _doorCloseClip);
            DestroyClip(ref _lockpickClickClip);
            DestroyClip(ref _coffeePourClip);
            DestroyClip(ref _coffeeSipClip);
            DestroyClip(ref _printerWhirClip);
            DestroyClip(ref _uiClickClip);

            OfficeHumClip = null;
            MaintDroneClip = null;
            _clipsGenerated = false;
        }

        // --------------------------------------------------------------------
        // Public Audio Settings API
        // --------------------------------------------------------------------

        /// <summary>
        /// Updates Master, SFX, and Ambience volumes, persists them to PlayerPrefs,
        /// updates AudioListener.volume and ambient sources, and syncs GameplaySfxManager.
        /// </summary>
        public void SetVolumes(float master, float sfx, float ambience)
        {
            MasterVolume = Mathf.Clamp01(master);
            SfxVolume = Mathf.Clamp01(sfx);
            AmbienceVolume = Mathf.Clamp01(ambience);

            PlayerPrefs.SetFloat(MasterVolumePrefKey, MasterVolume);
            PlayerPrefs.SetFloat(SfxVolumePrefKey, SfxVolume);
            PlayerPrefs.SetFloat(AmbienceVolumePrefKey, AmbienceVolume);
            PlayerPrefs.Save();

            ApplyVolumesInternal();
        }

        private void LoadVolumesFromPrefs()
        {
            MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MasterVolumePrefKey, DefaultMasterVolume));
            SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxVolumePrefKey, DefaultSfxVolume));
            AmbienceVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(AmbienceVolumePrefKey, DefaultAmbienceVolume));
        }

        private void ApplyVolumesInternal()
        {
            AudioListener.volume = MasterVolume;

            if (GameplaySfxManager.Instance != null)
            {
                GameplaySfxManager.Instance.SetMasterVolume(SfxVolume);
            }

            UpdateAmbientSourceVolumes();
        }

        // --------------------------------------------------------------------
        // Public Interaction Foley Helpers
        // --------------------------------------------------------------------

        public void PlayDoorLatch(bool opening)
        {
            GenerateClipsIfNeeded();
            PlayFoley(opening ? _doorOpenClip : _doorCloseClip, opening ? 0.58f : 0.62f, Random.Range(0.95f, 1.05f));
        }

        public void PlayLockpickClick()
        {
            GenerateClipsIfNeeded();
            PlayFoley(_lockpickClickClip, 0.65f, Random.Range(0.94f, 1.06f));
        }

        public void PlayCoffeePour()
        {
            GenerateClipsIfNeeded();
            PlayFoley(_coffeePourClip, 0.62f, Random.Range(0.96f, 1.04f));
        }

        public void PlayCoffeeSip()
        {
            GenerateClipsIfNeeded();
            PlayFoley(_coffeeSipClip, 0.68f, Random.Range(0.94f, 1.06f));
        }

        public void PlayPrinterWhir()
        {
            GenerateClipsIfNeeded();
            PlayFoley(_printerWhirClip, 0.60f, Random.Range(0.96f, 1.04f));
        }

        public void PlayUiClick()
        {
            GenerateClipsIfNeeded();
            PlayFoley(_uiClickClip, 0.45f, Random.Range(0.97f, 1.03f));
        }

        // --------------------------------------------------------------------
        // Zone Ambience & Surface-Aware Footsteps
        // --------------------------------------------------------------------

        private void UpdateZoneAmbience()
        {
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            float targetMaintBlend = 0f;

            if (local != null)
            {
                targetMaintBlend = local.transform.position.z > 10f ? 1f : 0f;
            }

            float dt = Time.unscaledDeltaTime;
            _maintZoneBlend = Mathf.MoveTowards(_maintZoneBlend, targetMaintBlend, zoneCrossfadeSpeed * dt);
            UpdateAmbientSourceVolumes();
        }

        private void UpdateAmbientSourceVolumes()
        {
            if (_officeAmbienceSource != null)
            {
                _officeAmbienceSource.volume = Mathf.Clamp01((1f - _maintZoneBlend) * officeAmbienceBaseGain * AmbienceVolume);
            }

            if (_maintAmbienceSource != null)
            {
                _maintAmbienceSource.volume = Mathf.Clamp01(_maintZoneBlend * maintDroneBaseGain * AmbienceVolume);
            }
        }

        private void UpdateFootsteps()
        {
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            if (local == null)
            {
                _cachedLocalPlayer = null;
                _cachedCharacterController = null;
                _stepTimer = 0f;
                return;
            }

            if (_cachedLocalPlayer != local)
            {
                _cachedLocalPlayer = local;
                _cachedCharacterController = local.GetComponent<CharacterController>();
                _stepTimer = 0.15f;
            }

            if (_cachedCharacterController == null || !_cachedCharacterController.enabled || !_cachedCharacterController.isGrounded)
            {
                _stepTimer = Mathf.Min(_stepTimer, 0.12f);
                return;
            }

            Vector3 velocity = _cachedCharacterController.velocity;
            float horizontalSpeed = new Vector2(velocity.x, velocity.z).magnitude;

            if (horizontalSpeed < minStepSpeed)
            {
                _stepTimer = Mathf.Min(_stepTimer, 0.10f);
                return;
            }

            bool isCrouching = _cachedCharacterController.height < 1.45f || horizontalSpeed < 3.0f;
            bool isSprinting = !isCrouching && horizontalSpeed > 5.4f;

            float interval = isCrouching
                ? crouchStepInterval
                : (isSprinting ? sprintStepInterval : walkStepInterval);

            _stepTimer -= Time.deltaTime;
            if (_stepTimer > 0f)
            {
                return;
            }

            _stepTimer = interval;

            Vector3 pos = local.transform.position;
            AudioClip stepClip = SelectFootstepClip(pos);
            float gaitGain = isCrouching ? 0.34f : (isSprinting ? 0.58f : 0.46f);
            PlayFootstep(stepClip, gaitGain);
        }

        private AudioClip SelectFootstepClip(Vector3 worldPos)
        {
            GenerateClipsIfNeeded();

            if (worldPos.z >= 10f)
            {
                return _stepConcreteClip;
            }

            if (Mathf.Abs(worldPos.x) <= 7f)
            {
                return _stepTileClip;
            }

            return _stepCarpetClip;
        }

        // --------------------------------------------------------------------
        // AudioSource Setup & Playback Helpers
        // --------------------------------------------------------------------

        private void EnsureAudioSources()
        {
            if (_officeAmbienceSource == null)
            {
                _officeAmbienceSource = Create2DSource(loop: true);
            }

            if (_maintAmbienceSource == null)
            {
                _maintAmbienceSource = Create2DSource(loop: true);
            }

            if (_footstepSource == null)
            {
                _footstepSource = Create2DSource(loop: false);
            }

            if (_foleySource == null)
            {
                _foleySource = Create2DSource(loop: false);
            }
        }

        private AudioSource Create2DSource(bool loop)
        {
            AudioSource source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            source.volume = 0f;
            return source;
        }

        private void StartAmbientLoops()
        {
            if (_officeAmbienceSource != null && _officeHumClip != null)
            {
                _officeAmbienceSource.clip = _officeHumClip;
                if (!_officeAmbienceSource.isPlaying)
                {
                    _officeAmbienceSource.Play();
                }
            }

            if (_maintAmbienceSource != null && _maintDroneClip != null)
            {
                _maintAmbienceSource.clip = _maintDroneClip;
                if (!_maintAmbienceSource.isPlaying)
                {
                    _maintAmbienceSource.Play();
                }
            }
        }

        private void PlayFootstep(AudioClip clip, float volumeScale)
        {
            if (clip == null || SfxVolume <= 0.001f)
            {
                return;
            }

            EnsureAudioSources();
            _footstepSource.pitch = Random.Range(0.92f, 1.08f);
            _footstepSource.volume = 1f;
            _footstepSource.PlayOneShot(clip, Mathf.Clamp01(SfxVolume * volumeScale));
        }

        private void PlayFoley(AudioClip clip, float volumeScale, float pitch)
        {
            if (clip == null || SfxVolume <= 0.001f)
            {
                return;
            }

            EnsureAudioSources();
            _foleySource.pitch = pitch;
            _foleySource.volume = 1f;
            _foleySource.PlayOneShot(clip, Mathf.Clamp01(SfxVolume * volumeScale));
        }

        private static void DestroyClip(ref AudioClip clip)
        {
            if (clip != null)
            {
                Destroy(clip);
                clip = null;
            }
        }

        // --------------------------------------------------------------------
        // Procedural AudioClip Synthesis
        // --------------------------------------------------------------------

        private void GenerateClipsIfNeeded()
        {
            if (_clipsGenerated)
            {
                return;
            }

            _officeHumClip = BuildOfficeHumClip();
            _maintDroneClip = BuildMaintDroneClip();
            _stepCarpetClip = BuildCarpetStepClip();
            _stepTileClip = BuildTileStepClip();
            _stepConcreteClip = BuildConcreteStepClip();
            _doorOpenClip = BuildDoorLatchClip(opening: true);
            _doorCloseClip = BuildDoorLatchClip(opening: false);
            _lockpickClickClip = BuildLockpickClickClip();
            _coffeePourClip = BuildCoffeePourClip();
            _coffeeSipClip = BuildCoffeeSipClip();
            _printerWhirClip = BuildPrinterWhirClip();
            _uiClickClip = BuildUiClickClip();

            OfficeHumClip = _officeHumClip;
            MaintDroneClip = _maintDroneClip;
            _clipsGenerated = true;
        }

        /// <summary>
        /// Soft warm low-pass filtered HVAC airflow + gentle distant office murmur (4s seamless loop).
        /// </summary>
        private static AudioClip BuildOfficeHumClip()
        {
            const float duration = 4.0f;
            int sampleCount = Mathf.RoundToInt(SampleRate * duration);
            int crossfadeSamples = Mathf.RoundToInt(SampleRate * 0.45f);
            float[] raw = new float[sampleCount + crossfadeSamples];

            var rng = new System.Random(104729);
            float lp1 = 0f;
            float lp2 = 0f;
            float murmurLp = 0f;

            for (int i = 0; i < raw.Length; i++)
            {
                float t = i / (float)SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);

                // Warm 2-stage low-pass HVAC airflow
                lp1 += 0.045f * (white - lp1);
                lp2 += 0.032f * (lp1 - lp2);

                // Soft distant office murmur (slowly modulated warm band)
                float white2 = (float)(rng.NextDouble() * 2.0 - 1.0);
                murmurLp += 0.08f * (white2 - murmurLp);
                float murmurMod = 0.5f + 0.5f * Mathf.Sin(TwoPi * 0.5f * t) * Mathf.Cos(TwoPi * 0.75f * t + 0.8f);

                // Subtle integer-cycle 60/120 Hz room HVAC hum
                float hum = Mathf.Sin(TwoPi * 60f * t) * 0.14f
                    + Mathf.Sin(TwoPi * 120f * t) * 0.06f
                    + Mathf.Sin(TwoPi * 180f * t) * 0.02f;

                raw[i] = (lp2 * 0.75f) + (murmurLp * murmurMod * 0.14f) + hum;
            }

            float[] data = ApplyLoopCrossfade(raw, sampleCount, crossfadeSamples, 0.55f);
            return CreateClip("AMB_OfficeHum", data);
        }

        /// <summary>
        /// Deeper industrial fluorescent ballast buzz + corridor duct drone (4s seamless loop).
        /// </summary>
        private static AudioClip BuildMaintDroneClip()
        {
            const float duration = 4.0f;
            int sampleCount = Mathf.RoundToInt(SampleRate * duration);
            int crossfadeSamples = Mathf.RoundToInt(SampleRate * 0.45f);
            float[] raw = new float[sampleCount + crossfadeSamples];

            var rng = new System.Random(224737);
            float lp1 = 0f;
            float lp2 = 0f;

            for (int i = 0; i < raw.Length; i++)
            {
                float t = i / (float)SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);

                // Deeper industrial duct rumble
                lp1 += 0.028f * (white - lp1);
                lp2 += 0.020f * (lp1 - lp2);

                // Slow 0.5 Hz industrial ballast shimmer (integer cycles over 4.0s)
                float shimmer = 0.85f + 0.15f * Mathf.Sin(TwoPi * 0.5f * t);

                // Industrial fluorescent 60/120/240 Hz hum + deep 55 Hz machinery drone
                float drone = Mathf.Sin(TwoPi * 55f * t) * 0.24f
                    + Mathf.Sin(TwoPi * 110f * t) * 0.12f
                    + (Mathf.Sin(TwoPi * 120f * t) * 0.18f
                        + Mathf.Sin(TwoPi * 240f * t) * 0.07f
                        + Mathf.Sin(TwoPi * 360f * t) * 0.03f) * shimmer;

                raw[i] = (lp2 * 0.58f) + drone;
            }

            float[] data = ApplyLoopCrossfade(raw, sampleCount, crossfadeSamples, 0.52f);
            return CreateClip("AMB_MaintDrone", data);
        }

        /// <summary>
        /// Soft muted thump on office carpet.
        /// </summary>
        private static AudioClip BuildCarpetStepClip()
        {
            const float duration = 0.11f;
            int sampleCount = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[sampleCount];

            var rng = new System.Random(3011);
            float lp = 0f;
            float phase = 0f;

            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)SampleRate;
                float freq = Mathf.Lerp(92f, 48f, t / duration);
                phase += TwoPi * freq / SampleRate;

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.09f * (white - lp);

                float thumpEnv = AttackDecay(t, 0.005f, 32f);
                float brushEnv = AttackDecay(t, 0.008f, 24f);

                float sample = Mathf.Sin(phase) * thumpEnv * 0.55f + lp * brushEnv * 0.55f;
                data[i] = Mathf.Clamp(sample * 0.72f, -1f, 1f);
            }

            return CreateClip("STEP_Carpet", data);
        }

        /// <summary>
        /// Crisp tile tap for the Shared Neutral Lobby / Café.
        /// </summary>
        private static AudioClip BuildTileStepClip()
        {
            const float duration = 0.09f;
            int sampleCount = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[sampleCount];

            var rng = new System.Random(4027);
            float prev = 0f;

            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float hp = white - prev * 0.65f;
                prev = white;

                float tapEnv = AttackDecay(t, 0.0015f, 68f);
                float bodyEnv = AttackDecay(t, 0.002f, 42f);

                float tap = (Mathf.Sin(TwoPi * 1180f * t) * 0.32f
                    + Mathf.Sin(TwoPi * 1840f * t) * 0.18f
                    + hp * 0.38f) * tapEnv;
                float body = Mathf.Sin(TwoPi * 310f * t) * 0.28f * bodyEnv;

                data[i] = Mathf.Clamp((tap + body) * 0.68f, -1f, 1f);
            }

            return CreateClip("STEP_Tile", data);
        }

        /// <summary>
        /// Hollow concrete step for the Maintenance Corridor.
        /// </summary>
        private static AudioClip BuildConcreteStepClip()
        {
            const float duration = 0.135f;
            int sampleCount = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[sampleCount];

            var rng = new System.Random(5039);
            float lp = 0f;
            float phase = 0f;

            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)SampleRate;
                float freq = Mathf.Lerp(155f, 72f, Mathf.Clamp01(t / 0.07f));
                phase += TwoPi * freq / SampleRate;

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.22f * (white - lp);

                float heelEnv = AttackDecay(t, 0.002f, 36f);
                float hollowEnv = AttackDecay(t, 0.004f, 22f);
                float gritEnv = AttackDecay(t, 0.002f, 48f);

                float heel = Mathf.Sin(phase) * 0.52f * heelEnv;
                float hollow = (Mathf.Sin(TwoPi * 340f * t) * 0.22f
                    + Mathf.Sin(TwoPi * 525f * t) * 0.12f) * hollowEnv;
                float grit = lp * 0.42f * gritEnv;

                data[i] = Mathf.Clamp((heel + hollow + grit) * 0.72f, -1f, 1f);
            }

            return CreateClip("STEP_Concrete", data);
        }

        /// <summary>
        /// Mechanical door latch click + soft wood/metal swing whoosh.
        /// </summary>
        private static AudioClip BuildDoorLatchClip(bool opening)
        {
            const float duration = 0.24f;
            int sampleCount = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[sampleCount];

            var rng = new System.Random(opening ? 6101 : 6113);
            float lp = 0f;

            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.11f * (white - lp);

                float sample = 0f;

                if (opening)
                {
                    // Crisp latch release at t=0.005s followed by soft swing whoosh
                    float lt = t - 0.004f;
                    if (lt >= 0f)
                    {
                        float latchEnv = AttackDecay(lt, 0.0015f, 75f);
                        sample += (Mathf.Sin(TwoPi * 1650f * lt) * 0.35f
                            + Mathf.Sin(TwoPi * 2900f * lt) * 0.20f
                            + Mathf.Sin(TwoPi * 260f * lt) * 0.28f) * latchEnv;
                    }

                    float whooshEnv = Mathf.Clamp01((t - 0.02f) / 0.06f) * Mathf.Clamp01((duration - t) / 0.14f);
                    sample += lp * whooshEnv * 0.45f;
                }
                else
                {
                    // Soft closing whoosh into solid wooden/metal frame thud + latch catch at t=0.09s
                    float whooshEnv = Mathf.Clamp01(t / 0.04f) * Mathf.Clamp01((0.12f - t) / 0.07f);
                    sample += lp * whooshEnv * 0.42f;

                    float ct = t - 0.085f;
                    if (ct >= 0f)
                    {
                        float thudEnv = AttackDecay(ct, 0.002f, 28f);
                        float clickEnv = AttackDecay(ct, 0.001f, 85f);
                        sample += (Mathf.Sin(TwoPi * 115f * ct) * 0.55f + Mathf.Sin(TwoPi * 210f * ct) * 0.22f) * thudEnv;
                        sample += (Mathf.Sin(TwoPi * 1420f * ct) * 0.26f + Mathf.Sin(TwoPi * 2450f * ct) * 0.14f) * clickEnv;
                    }
                }

                data[i] = Mathf.Clamp(sample * 0.72f, -1f, 1f);
            }

            return CreateClip(opening ? "FOLEY_DoorOpen" : "FOLEY_DoorClose", data);
        }

        /// <summary>
        /// Metallic pin rattle for lockpicking the maintenance backdoor.
        /// </summary>
        private static AudioClip BuildLockpickClickClip()
        {
            const float duration = 0.26f;
            int sampleCount = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[sampleCount];

            float[] hitTimes = { 0.010f, 0.082f, 0.158f };
            float[] baseFreqs = { 2350f, 2950f, 3480f };

            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)SampleRate;
                float sample = 0f;

                for (int h = 0; h < hitTimes.Length; h++)
                {
                    float lt = t - hitTimes[h];
                    if (lt < 0f)
                    {
                        continue;
                    }

                    float env = AttackDecay(lt, 0.001f, 70f + h * 10f);
                    float f = baseFreqs[h];
                    sample += (Mathf.Sin(TwoPi * f * lt) * 0.45f
                        + Mathf.Sin(TwoPi * (f * 1.52f) * lt) * 0.28f
                        + Mathf.Sin(TwoPi * (f * 2.13f) * lt) * 0.15f) * env;
                }

                data[i] = Mathf.Clamp(sample * 0.65f, -1f, 1f);
            }

            return CreateClip("FOLEY_LockpickClick", data);
        }

        /// <summary>
        /// Warm liquid pour / fizz with rising cup resonance.
        /// </summary>
        private static AudioClip BuildCoffeePourClip()
        {
            const float duration = 0.65f;
            int sampleCount = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[sampleCount];

            var rng = new System.Random(7127);
            float lp = 0f;
            float bpPrev = 0f;
            float bubblePhase = 0f;

            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)SampleRate;
                float norm = t / duration;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);

                // Warm hiss / liquid stream
                lp += Mathf.Lerp(0.14f, 0.26f, norm) * (white - lp);
                float fizz = lp - bpPrev * 0.55f;
                bpPrev = lp;

                // Subtle rising cup-fill resonance + gentle bubble modulation
                float resFreq = Mathf.Lerp(420f, 860f, norm * norm);
                bubblePhase += TwoPi * resFreq / SampleRate;
                float bubbleMod = 0.5f + 0.5f * Mathf.Sin(TwoPi * 17f * t + Mathf.Sin(TwoPi * 6f * t));

                float env = Mathf.Clamp01(t / 0.045f) * Mathf.Clamp01((duration - t) / 0.10f);
                float sample = (fizz * 0.62f + Mathf.Sin(bubblePhase) * bubbleMod * 0.16f) * env;

                data[i] = Mathf.Clamp(sample * 0.72f, -1f, 1f);
            }

            return CreateClip("FOLEY_CoffeePour", data);
        }

        /// <summary>
        /// Quick comedic coffee slurp + gulp.
        /// </summary>
        private static AudioClip BuildCoffeeSipClip()
        {
            const float duration = 0.34f;
            int sampleCount = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[sampleCount];

            var rng = new System.Random(8147);
            float lp = 0f;
            float gulpPhase = 0f;

            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)SampleRate;
                float sample = 0f;

                // Quick airy sip (0.00 - 0.11s)
                if (t < 0.12f)
                {
                    float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                    lp += 0.28f * (white - lp);
                    float sipEnv = Mathf.Clamp01(t / 0.02f) * Mathf.Clamp01((0.12f - t) / 0.035f);
                    sample += (lp * 0.45f + Mathf.Sin(TwoPi * Mathf.Lerp(720f, 1280f, t / 0.12f) * t) * 0.15f) * sipEnv;
                }

                // Comedic resonant gulp (0.11 - 0.33s)
                if (t >= 0.11f)
                {
                    float gt = t - 0.11f;
                    float gNorm = Mathf.Clamp01(gt / 0.22f);
                    float gulpFreq = gNorm < 0.55f
                        ? Mathf.Lerp(290f, 145f, gNorm / 0.55f)
                        : Mathf.Lerp(145f, 235f, (gNorm - 0.55f) / 0.45f);
                    gulpPhase += TwoPi * gulpFreq / SampleRate;

                    float gulpEnv = Mathf.Clamp01(gt / 0.02f) * Mathf.Clamp01((0.22f - gt) / 0.06f);
                    sample += (Mathf.Sin(gulpPhase) * 0.58f + Mathf.Sin(gulpPhase * 2f) * 0.18f) * gulpEnv;
                }

                data[i] = Mathf.Clamp(sample * 0.72f, -1f, 1f);
            }

            return CreateClip("FOLEY_CoffeeSip", data);
        }

        /// <summary>
        /// Brief mechanical printer motor whir + paper feed zip.
        /// </summary>
        private static AudioClip BuildPrinterWhirClip()
        {
            const float duration = 0.52f;
            int sampleCount = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[sampleCount];

            var rng = new System.Random(9157);
            float prev = 0f;
            float motorPhase = 0f;

            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)SampleRate;
                float norm = t / duration;

                // Stepper motor whir with subtle ramp
                float motorFreq = 185f + Mathf.Sin(norm * Mathf.PI) * 55f;
                motorPhase += TwoPi * motorFreq / SampleRate;
                float stepperMod = 0.78f + 0.22f * Mathf.Sin(TwoPi * 26f * t);

                float motorEnv = Mathf.Clamp01(t / 0.03f) * Mathf.Clamp01((duration - t) / 0.07f);
                float motor = (Mathf.Sin(motorPhase) * 0.34f
                    + Mathf.Sin(motorPhase * 2f) * 0.18f
                    + Mathf.Sin(motorPhase * 3f) * 0.09f) * stepperMod * motorEnv;

                // Crisp paper feed zip in the second half
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float hp = white - prev * 0.72f;
                prev = white;

                float paperEnv = 0f;
                if (t >= 0.16f && t <= 0.48f)
                {
                    float pt = t - 0.16f;
                    paperEnv = Mathf.Clamp01(pt / 0.03f) * Mathf.Clamp01((0.32f - pt) / 0.07f);
                }

                data[i] = Mathf.Clamp((motor + hp * 0.28f * paperEnv) * 0.70f, -1f, 1f);
            }

            return CreateClip("FOLEY_PrinterWhir", data);
        }

        /// <summary>
        /// Crisp subtle terminal key clack.
        /// </summary>
        private static AudioClip BuildUiClickClip()
        {
            const float duration = 0.055f;
            int sampleCount = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[sampleCount];

            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)SampleRate;
                float clickEnv = AttackDecay(t, 0.001f, 125f);
                float bodyEnv = AttackDecay(t, 0.0015f, 75f);

                float sample = (Mathf.Sin(TwoPi * 1950f * t) * 0.36f
                    + Mathf.Sin(TwoPi * 3420f * t) * 0.20f) * clickEnv
                    + Mathf.Sin(TwoPi * 260f * t) * 0.26f * bodyEnv;

                data[i] = Mathf.Clamp(sample * 0.65f, -1f, 1f);
            }

            return CreateClip("FOLEY_UiClick", data);
        }

        private static float[] ApplyLoopCrossfade(float[] raw, int sampleCount, int crossfadeSamples, float gain)
        {
            float[] output = new float[sampleCount];
            for (int i = 0; i < sampleCount; i++)
            {
                output[i] = raw[i];
            }

            // Seamlessly blend the tail overflow into the start of the loop buffer
            for (int i = 0; i < crossfadeSamples && i < sampleCount; i++)
            {
                float w = i / (float)crossfadeSamples;
                output[i] = output[i] * w + raw[sampleCount + i] * (1f - w);
            }

            for (int i = 0; i < sampleCount; i++)
            {
                output[i] = Mathf.Clamp(output[i] * gain, -1f, 1f);
            }

            return output;
        }

        private static float AttackDecay(float t, float attackSeconds, float decayRate)
        {
            float attack = attackSeconds > 0f ? Mathf.Clamp01(t / attackSeconds) : 1f;
            return attack * Mathf.Exp(-t * decayRate);
        }

        private static AudioClip CreateClip(string clipName, float[] samples)
        {
            AudioClip clip = AudioClip.Create(clipName, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
