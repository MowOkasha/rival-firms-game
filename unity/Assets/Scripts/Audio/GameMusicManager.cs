using Mirror;
using UnityEngine;

namespace RivalFirms
{
    public enum MusicTrack
    {
        None = 0,
        Title = 1,
        Workday = 2,
        Boardroom = 3
    }

    /// <summary>
    /// Procedural multi-track theme music manager for Rival Firms.
    /// Synthesizes warm, seamless 8-second looping jazz/corporate themes at 44.1 kHz
    /// with zero external audio dependencies and smooth dual-AudioSource crossfading.
    /// </summary>
    public class GameMusicManager : MonoBehaviour
    {
        public const string MusicVolumePrefKey = "RF_Vol_Music";
        public const float DefaultMusicVolume = 0.42f;

        private const int SampleRate = 44100;
        private const float LoopDurationSeconds = 8.0f; // 4 bars at 120 BPM (0.5s per beat)
        private const float BeatSeconds = 0.5f;
        private const float TwoPi = Mathf.PI * 2f;

        public static GameMusicManager Instance { get; private set; }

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
        public static GameMusicManager EnsureInstance()
        {
            if (Instance != null)
            {
                return Instance;
            }

            GameMusicManager existing = FindAnyObjectByType<GameMusicManager>();
            if (existing != null)
            {
                Instance = existing;
                return Instance;
            }

            GameObject go = new GameObject("GameMusicManager");
            DontDestroyOnLoad(go);
            return go.AddComponent<GameMusicManager>();
        }

        [Header("Crossfade & Mixing")]
        [SerializeField] private float crossfadeDuration = 1.2f;
        [SerializeField, Range(0f, 1f)] private float titleTrackGain = 0.85f;
        [SerializeField, Range(0f, 1f)] private float workdayTrackGain = 0.58f;
        [SerializeField, Range(0f, 1f)] private float boardroomTrackGain = 0.72f;

        public float MusicVolume { get; private set; } = DefaultMusicVolume;
        public MusicTrack CurrentTrack { get; private set; } = MusicTrack.None;

        public AudioClip TitleThemeClip { get; private set; }
        public AudioClip WorkdayThemeClip { get; private set; }
        public AudioClip BoardroomThemeClip { get; private set; }

        private AudioSource _sourceA;
        private AudioSource _sourceB;
        private bool _usingSourceA = true;
        private float _fadeProgress = 1f;
        private float _outgoingStartGain;
        private float _incomingTargetGain;

        private AudioClip _titleClip;
        private AudioClip _workdayClip;
        private AudioClip _boardroomClip;
        private bool _clipsGenerated;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicVolumePrefKey, DefaultMusicVolume));
            EnsureAudioSources();
            GenerateClipsIfNeeded();

            PlayTrack(ResolveDesiredTrack(), immediate: true);
        }

        private void Update()
        {
            MusicTrack desired = ResolveDesiredTrack();
            if (desired != CurrentTrack)
            {
                PlayTrack(desired, immediate: false);
            }

            UpdateCrossfade();
            if (_sourceA != null && _sourceB != null)
            {
                // The video brings its own music.
                _sourceA.mute = _sourceB.mute = IntroVideo.IsPlaying;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            DestroyClip(ref _titleClip);
            DestroyClip(ref _workdayClip);
            DestroyClip(ref _boardroomClip);

            TitleThemeClip = null;
            WorkdayThemeClip = null;
            BoardroomThemeClip = null;
            _clipsGenerated = false;
        }

        /// <summary>
        /// Sets and persists the music volume (0..1) and updates active playback immediately.
        /// </summary>
        public void SetMusicVolume(float vol)
        {
            MusicVolume = Mathf.Clamp01(vol);
            PlayerPrefs.SetFloat(MusicVolumePrefKey, MusicVolume);
            PlayerPrefs.Save();
            ApplySourceVolumes();
        }

        /// <summary>
        /// Crossfades to the requested music track (or snaps immediately when immediate is true).
        /// </summary>
        public void PlayTrack(MusicTrack track, bool immediate = false)
        {
            GenerateClipsIfNeeded();
            EnsureAudioSources();

            if (track == CurrentTrack && !immediate)
            {
                return;
            }

            AudioClip nextClip = GetClipForTrack(track);
            float nextTrackGain = GetGainForTrack(track);
            CurrentTrack = track;

            AudioSource currentActive = _usingSourceA ? _sourceA : _sourceB;
            AudioSource nextActive = _usingSourceA ? _sourceB : _sourceA;

            if (immediate || currentActive == null || !currentActive.isPlaying)
            {
                if (currentActive != null)
                {
                    currentActive.Stop();
                    currentActive.volume = 0f;
                }

                _usingSourceA = !_usingSourceA;
                _outgoingStartGain = 0f;
                _incomingTargetGain = nextTrackGain;
                _fadeProgress = 1f;

                if (nextActive != null && nextClip != null)
                {
                    nextActive.clip = nextClip;
                    nextActive.time = 0f;
                    nextActive.volume = MusicVolume * nextTrackGain;
                    nextActive.Play();
                }

                return;
            }

            // Capture current normalized gain of the outgoing source before swapping.
            float currentNormalizedGain = MusicVolume > 0.0001f
                ? Mathf.Clamp01(currentActive.volume / MusicVolume)
                : _incomingTargetGain;

            _usingSourceA = !_usingSourceA;
            _outgoingStartGain = currentNormalizedGain;
            _incomingTargetGain = nextTrackGain;
            _fadeProgress = 0f;

            if (nextActive != null && nextClip != null)
            {
                nextActive.clip = nextClip;
                nextActive.time = 0f;
                nextActive.volume = 0f;
                nextActive.Play();
            }
        }

        private MusicTrack ResolveDesiredTrack()
        {
            bool isConnected = NetworkClient.isConnected || NetworkServer.active;
            if (!isConnected)
            {
                return MusicTrack.Title;
            }

            MatchLoopManager matchLoop = MatchLoopManager.Instance;
            if (matchLoop == null)
            {
                return MusicTrack.Title;
            }

            switch (matchLoop.currentPhase)
            {
                case MatchPhase.Workday:
                    return MusicTrack.Workday;
                case MatchPhase.Boardroom:
                    return MusicTrack.Boardroom;
                case MatchPhase.Lobby:
                case MatchPhase.MatchOver:
                default:
                    return MusicTrack.Title;
            }
        }

        private void UpdateCrossfade()
        {
            if (_fadeProgress < 1f)
            {
                float duration = Mathf.Max(0.05f, crossfadeDuration);
                _fadeProgress = Mathf.Clamp01(_fadeProgress + (Time.unscaledDeltaTime / duration));
                ApplySourceVolumes();

                if (_fadeProgress >= 1f)
                {
                    AudioSource outgoing = _usingSourceA ? _sourceB : _sourceA;
                    if (outgoing != null && outgoing.isPlaying)
                    {
                        outgoing.Stop();
                        outgoing.volume = 0f;
                    }
                }
            }
        }

        private void ApplySourceVolumes()
        {
            AudioSource incoming = _usingSourceA ? _sourceA : _sourceB;
            AudioSource outgoing = _usingSourceA ? _sourceB : _sourceA;

            // Smooth equal-power-like S-curve crossfade
            float t = _fadeProgress * _fadeProgress * (3f - 2f * _fadeProgress);

            if (incoming != null)
            {
                incoming.volume = Mathf.Clamp01(MusicVolume * _incomingTargetGain * t);
            }

            if (outgoing != null)
            {
                outgoing.volume = Mathf.Clamp01(MusicVolume * _outgoingStartGain * (1f - t));
            }
        }

        private void EnsureAudioSources()
        {
            if (_sourceA == null)
            {
                _sourceA = CreateMusicSource();
            }

            if (_sourceB == null)
            {
                _sourceB = CreateMusicSource();
            }
        }

        private AudioSource CreateMusicSource()
        {
            AudioSource src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = true;
            src.spatialBlend = 0f;
            src.volume = 0f;
            src.priority = 64;
            return src;
        }

        private AudioClip GetClipForTrack(MusicTrack track)
        {
            switch (track)
            {
                case MusicTrack.Title:
                    return _titleClip;
                case MusicTrack.Workday:
                    return _workdayClip;
                case MusicTrack.Boardroom:
                    return _boardroomClip;
                default:
                    return null;
            }
        }

        private float GetGainForTrack(MusicTrack track)
        {
            switch (track)
            {
                case MusicTrack.Title:
                    return titleTrackGain;
                case MusicTrack.Workday:
                    return workdayTrackGain;
                case MusicTrack.Boardroom:
                    return boardroomTrackGain;
                default:
                    return 0f;
            }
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
        // Procedural Multi-Track Musical Synthesis (44.1 kHz, 8s @ 120 BPM)
        // --------------------------------------------------------------------

        private void GenerateClipsIfNeeded()
        {
            if (_clipsGenerated)
            {
                return;
            }

            _titleClip = BuildTitleThemeClip();
            _workdayClip = BuildWorkdayThemeClip();
            _boardroomClip = BuildBoardroomThemeClip();

            TitleThemeClip = _titleClip;
            WorkdayThemeClip = _workdayClip;
            BoardroomThemeClip = _boardroomClip;
            _clipsGenerated = true;
        }

        /// <summary>
        /// "Wall Street Hustle" — Upbeat jazzy ii-V-I-VI major-7th electric piano chords,
        /// bouncy walking upright bassline, playful Rhodes motif, and light swing hi-hat.
        /// </summary>
        private static AudioClip BuildTitleThemeClip()
        {
            int totalSamples = Mathf.RoundToInt(SampleRate * LoopDurationSeconds);
            float[] mix = new float[totalSamples];

            // 1. Warm Rhodes Jazz Chords (Gm9 -> C13 -> Fmaj9 -> D9)
            int[][] chords =
            {
                new[] { 55, 58, 62, 65, 69 }, // Bar 1: Gm9  (G3 Bb3 D4 F4 A4)
                new[] { 52, 58, 62, 64, 69 }, // Bar 2: C13  (E3 Bb3 D4 E4 A4)
                new[] { 53, 57, 60, 64, 67 }, // Bar 3: Fmaj9 (F3 A3 C4 E4 G4)
                new[] { 54, 60, 62, 64, 69 }  // Bar 4: D9   (F#3 C4 D4 E4 A4)
            };

            float[] compBeats = { 0.0f, 1.5f, 3.0f };
            float[] compLengths = { 1.35f, 1.35f, 0.90f };
            float[] compAmps = { 0.13f, 0.105f, 0.095f };

            for (int bar = 0; bar < 4; bar++)
            {
                int[] chord = chords[bar];
                for (int hit = 0; hit < compBeats.Length; hit++)
                {
                    float startBeat = bar * 4f + compBeats[hit];
                    float durSec = compLengths[hit] * BeatSeconds;
                    for (int n = 0; n < chord.Length; n++)
                    {
                        float freq = MidiToFreq(chord[n]);
                        // Tiny strum offset for natural human electric piano feel
                        float strumSec = n * 0.008f;
                        AddRhodesNote(mix, startBeat * BeatSeconds + strumSec, durSec, freq, compAmps[hit] / chord.Length * 2.2f);
                    }
                }
            }

            // 2. Playful upbeat Rhodes melody motif
            (float beat, int midi, float lenBeats, float amp)[] melody =
            {
                (0.5f,  74, 0.50f, 0.11f), // D5
                (1.0f,  77, 0.65f, 0.12f), // F5
                (2.0f,  76, 0.50f, 0.11f), // E5
                (2.66f, 74, 0.65f, 0.10f), // D5
                (4.0f,  72, 0.90f, 0.12f), // C5
                (5.5f,  74, 0.50f, 0.11f), // D5
                (6.0f,  76, 0.85f, 0.12f), // E5
                (8.0f,  79, 0.95f, 0.12f), // G5
                (9.5f,  77, 0.50f, 0.11f), // F5
                (10.0f, 76, 0.65f, 0.11f), // E5
                (11.0f, 72, 0.75f, 0.10f), // C5
                (12.5f, 74, 0.50f, 0.11f), // D5
                (13.0f, 76, 0.70f, 0.11f), // E5
                (14.66f, 74, 0.85f, 0.10f) // D5
            };

            for (int i = 0; i < melody.Length; i++)
            {
                AddRhodesNote(mix, melody[i].beat * BeatSeconds, melody[i].lenBeats * BeatSeconds, MidiToFreq(melody[i].midi), melody[i].amp);
            }

            // 3. Bouncy walking upright bassline (16 quarter notes)
            int[] walkingBass =
            {
                43, 46, 50, 49, // Bar 1 (Gm7):   G2 Bb2 D3 C#3
                48, 43, 40, 46, // Bar 2 (C13):   C3 G2  E2 Bb2
                41, 45, 48, 40, // Bar 3 (Fmaj7): F2 A2  C3 E2
                38, 42, 45, 44  // Bar 4 (D9):    D2 F#2 A2 Ab2 -> walks smoothly to G2
            };

            for (int b = 0; b < walkingBass.Length; b++)
            {
                float amp = (b % 4 == 0 || b % 4 == 2) ? 0.30f : 0.25f;
                AddUprightBassNote(mix, b * BeatSeconds, 0.44f, MidiToFreq(walkingBass[b]), amp);
            }

            // 4. Crisp light swing hi-hat & soft brushed snare
            var rng = new System.Random(120401);
            for (int bar = 0; bar < 4; bar++)
            {
                float barStart = bar * 4f;
                AddSwingHiHat(mix, (barStart + 0.00f) * BeatSeconds, 0.055f, 0.032f, rng);
                AddSwingHiHat(mix, (barStart + 1.00f) * BeatSeconds, 0.075f, 0.042f, rng);
                AddSwingHiHat(mix, (barStart + 1.67f) * BeatSeconds, 0.048f, 0.025f, rng);
                AddSwingHiHat(mix, (barStart + 2.00f) * BeatSeconds, 0.055f, 0.032f, rng);
                AddSwingHiHat(mix, (barStart + 3.00f) * BeatSeconds, 0.075f, 0.042f, rng);
                AddSwingHiHat(mix, (barStart + 3.67f) * BeatSeconds, 0.048f, 0.025f, rng);

                // Soft brushed snare accent on beats 2 and 4
                AddSoftBrushSnare(mix, (barStart + 1.00f) * BeatSeconds, 0.042f, rng);
                AddSoftBrushSnare(mix, (barStart + 3.00f) * BeatSeconds, 0.042f, rng);
            }

            ApplyWarmLowPassCircular(mix, 0.38f);
            SoftLimitAndNormalize(mix, 0.62f);
            return CreateClip("MUS_WallStreetHustle", mix);
        }

        /// <summary>
        /// "Trading Floor Sneak" — Sneaky spy-jazz minor-7th groove with plucked upright bass,
        /// soft marimba/clavinet rhythmic pulse, and gentle minor-9th Rhodes accents.
        /// Mixed gently so proximity chat &amp; SFX stay crystal clear.
        /// </summary>
        private static AudioClip BuildWorkdayThemeClip()
        {
            int totalSamples = Mathf.RoundToInt(SampleRate * LoopDurationSeconds);
            float[] mix = new float[totalSamples];

            // 1. Sneaky plucked upright bass (Cm7 -> Cm7 -> Fm7 -> G7)
            (float beat, int midi, float len, float amp)[] sneakBass =
            {
                // Bar 1 (Cm7)
                (0.0f, 36, 0.40f, 0.28f), // C2
                (1.0f, 43, 0.32f, 0.23f), // G2
                (1.67f, 39, 0.30f, 0.22f), // Eb2
                (2.5f, 41, 0.30f, 0.22f), // F2
                (3.0f, 42, 0.35f, 0.24f), // F#2
                // Bar 2 (Cm7)
                (4.0f, 43, 0.40f, 0.27f), // G2
                (5.0f, 46, 0.32f, 0.23f), // Bb2
                (5.67f, 43, 0.30f, 0.22f), // G2
                (6.5f, 39, 0.32f, 0.22f), // Eb2
                (7.0f, 38, 0.35f, 0.23f), // D2
                // Bar 3 (Fm7)
                (8.0f, 41, 0.40f, 0.28f), // F2
                (9.0f, 48, 0.32f, 0.23f), // C3
                (9.67f, 44, 0.30f, 0.22f), // Ab2
                (10.5f, 43, 0.30f, 0.22f), // G2
                (11.0f, 41, 0.35f, 0.24f), // F2
                // Bar 4 (G7 -> Cm7 turnaround)
                (12.0f, 43, 0.40f, 0.28f), // G2
                (13.0f, 47, 0.32f, 0.23f), // B2
                (13.67f, 50, 0.30f, 0.22f), // D3
                (14.5f, 49, 0.30f, 0.22f), // Db3
                (15.0f, 35, 0.35f, 0.25f)  // B1 -> resolves to C2
            };

            for (int i = 0; i < sneakBass.Length; i++)
            {
                AddUprightBassNote(mix, sneakBass[i].beat * BeatSeconds, sneakBass[i].len * BeatSeconds, MidiToFreq(sneakBass[i].midi), sneakBass[i].amp);
            }

            // 2. Soft marimba / muted clavinet rhythmic spy pulse
            (float beat, int midi, float amp)[] marimbaGroove =
            {
                // Bar 1 (Cm7)
                (0.5f, 60, 0.11f), (1.5f, 63, 0.10f), (2.0f, 67, 0.11f), (3.5f, 62, 0.09f),
                // Bar 2 (Cm7)
                (4.5f, 63, 0.11f), (5.5f, 67, 0.10f), (6.0f, 70, 0.11f), (7.5f, 67, 0.09f),
                // Bar 3 (Fm7)
                (8.5f, 65, 0.11f), (9.5f, 68, 0.10f), (10.0f, 72, 0.11f), (11.5f, 68, 0.09f),
                // Bar 4 (G7)
                (12.5f, 67, 0.11f), (13.5f, 71, 0.10f), (14.0f, 69, 0.10f), (15.5f, 67, 0.09f)
            };

            for (int i = 0; i < marimbaGroove.Length; i++)
            {
                AddMarimbaNote(mix, marimbaGroove[i].beat * BeatSeconds, 0.22f, MidiToFreq(marimbaGroove[i].midi), marimbaGroove[i].amp);
            }

            // 3. Sparse warm Rhodes minor-9th stabs (gentle bed)
            int[] cm9 = { 60, 63, 67, 70, 74 };
            int[] fm9 = { 53, 56, 60, 63, 67 };
            int[] g7b9 = { 55, 59, 62, 65, 68 };

            for (int n = 0; n < cm9.Length; n++)
            {
                AddRhodesNote(mix, 0.0f + n * 0.01f, 1.35f, MidiToFreq(cm9[n]), 0.042f);
            }
            for (int n = 0; n < fm9.Length; n++)
            {
                AddRhodesNote(mix, 8.0f * BeatSeconds + n * 0.01f, 1.35f, MidiToFreq(fm9[n]), 0.042f);
            }
            for (int n = 0; n < g7b9.Length; n++)
            {
                AddRhodesNote(mix, 12.0f * BeatSeconds + n * 0.01f, 1.15f, MidiToFreq(g7b9[n]), 0.038f);
            }

            // 4. Very subtle sneaky swing shaker
            var rng = new System.Random(220809);
            for (int beat = 0; beat < 16; beat++)
            {
                AddSwingHiHat(mix, beat * BeatSeconds, 0.026f, 0.020f, rng);
                AddSwingHiHat(mix, (beat + 0.67f) * BeatSeconds, 0.018f, 0.016f, rng);
            }

            ApplyWarmLowPassCircular(mix, 0.30f);
            SoftLimitAndNormalize(mix, 0.50f);
            return CreateClip("MUS_TradingFloorSneak", mix);
        }

        /// <summary>
        /// "Tense Boardroom" — Subtle suspenseful corporate pulse + warm low evolving pad
        /// with a minimalist ticking boardroom motif in D minor.
        /// </summary>
        private static AudioClip BuildBoardroomThemeClip()
        {
            int totalSamples = Mathf.RoundToInt(SampleRate * LoopDurationSeconds);
            float[] mix = new float[totalSamples];

            // 1. Warm evolving low pad (Dm9 in bars 1-2, Bbmaj7 in bars 3-4)
            // Uses integer-cycle-friendly frequencies or smooth crossfaded pad envelopes wrapped seamlessly.
            float[] dmPad = { MidiToFreq(38), MidiToFreq(45), MidiToFreq(53), MidiToFreq(60), MidiToFreq(64) }; // D2 A2 F3 C4 E4
            float[] bbPad = { MidiToFreq(34), MidiToFreq(41), MidiToFreq(50), MidiToFreq(57), MidiToFreq(62) }; // Bb1 F2 D3 A3 D4

            AddWarmPadChord(mix, 0.0f, 4.4f, dmPad, 0.075f);
            AddWarmPadChord(mix, 4.0f, 4.4f, bbPad, 0.075f);

            // 2. Subtle suspenseful corporate heartbeat / sub-pulse (every bar: beat 1 and beat 2.5)
            float[] pulseBeats = { 0.0f, 1.5f, 4.0f, 5.5f, 8.0f, 9.5f, 12.0f, 13.5f };
            for (int i = 0; i < pulseBeats.Length; i++)
            {
                float rootFreq = i < 4 ? MidiToFreq(38) : MidiToFreq(34); // D2 -> Bb1
                float amp = (i % 2 == 0) ? 0.24f : 0.16f;
                AddSubPulse(mix, pulseBeats[i] * BeatSeconds, 0.42f, rootFreq, amp);
            }

            // 3. Minimalist boardroom clockwork marimba/piano motif
            (float beat, int midi, float amp)[] motif =
            {
                (0.0f,  69, 0.085f), // A4
                (1.0f,  65, 0.070f), // F4
                (2.0f,  64, 0.080f), // E4
                (3.0f,  62, 0.065f), // D4
                (4.0f,  69, 0.085f), // A4
                (5.0f,  65, 0.070f), // F4
                (6.0f,  67, 0.080f), // G4
                (7.0f,  64, 0.065f), // E4
                (8.0f,  69, 0.085f), // A4
                (9.0f,  65, 0.070f), // F4
                (10.0f, 62, 0.080f), // D4
                (11.0f, 65, 0.065f), // F4
                (12.0f, 64, 0.085f), // E4
                (13.0f, 62, 0.070f), // D4
                (14.0f, 61, 0.080f), // C#4 (subtle tension)
                (15.0f, 64, 0.065f)  // E4
            };

            for (int i = 0; i < motif.Length; i++)
            {
                AddMarimbaNote(mix, motif[i].beat * BeatSeconds, 0.30f, MidiToFreq(motif[i].midi), motif[i].amp);
            }

            // 4. Soft muted tick on every beat (like a boardroom conference clock)
            var rng = new System.Random(331103);
            for (int beat = 0; beat < 16; beat++)
            {
                float tickAmp = (beat % 4 == 0) ? 0.030f : 0.018f;
                AddSwingHiHat(mix, beat * BeatSeconds, tickAmp, 0.014f, rng);
            }

            ApplyWarmLowPassCircular(mix, 0.24f);
            SoftLimitAndNormalize(mix, 0.54f);
            return CreateClip("MUS_TenseBoardroom", mix);
        }

        // --------------------------------------------------------------------
        // Warm Instrument Voices (Zero Harsh Square Waves, Circular Loop Wrap)
        // --------------------------------------------------------------------

        private static void AddRhodesNote(float[] buffer, float startSec, float durationSec, float freq, float amplitude)
        {
            int total = buffer.Length;
            int startIdx = Mathf.RoundToInt(startSec * SampleRate);
            int lengthSamples = Mathf.RoundToInt((durationSec + 0.35f) * SampleRate);

            for (int k = 0; k < lengthSamples; k++)
            {
                float t = k / (float)SampleRate;
                float attack = Mathf.Clamp01(t / 0.009f);
                float release = t > durationSec ? Mathf.Exp(-(t - durationSec) * 9.5f) : 1f;
                float bodyDecay = Mathf.Exp(-t * 1.45f);
                float tineDecay = Mathf.Exp(-t * 16.0f);
                float tremolo = 0.93f + 0.07f * Mathf.Sin(TwoPi * 4.0f * t);

                float voice = Mathf.Sin(TwoPi * freq * t) * 0.78f
                    + Mathf.Sin(TwoPi * freq * 2f * t) * 0.16f * Mathf.Exp(-t * 3.2f)
                    + Mathf.Sin(TwoPi * freq * 4f * t) * 0.07f * tineDecay;

                int idx = (startIdx + k) % total;
                if (idx < 0)
                {
                    idx += total;
                }

                buffer[idx] += voice * attack * bodyDecay * release * tremolo * amplitude;
            }
        }

        private static void AddUprightBassNote(float[] buffer, float startSec, float durationSec, float freq, float amplitude)
        {
            int total = buffer.Length;
            int startIdx = Mathf.RoundToInt(startSec * SampleRate);
            int lengthSamples = Mathf.RoundToInt((durationSec + 0.18f) * SampleRate);

            for (int k = 0; k < lengthSamples; k++)
            {
                float t = k / (float)SampleRate;
                float attack = Mathf.Clamp01(t / 0.007f);
                float release = t > durationSec ? Mathf.Exp(-(t - durationSec) * 14f) : 1f;
                float bodyEnv = Mathf.Exp(-t * 3.4f);
                float pluckEnv = Mathf.Exp(-t * 28f);

                // Warm wooden upright bass: strong fundamental + decaying 2nd & subtle 3rd harmonic
                float voice = Mathf.Sin(TwoPi * freq * t) * 0.80f
                    + Mathf.Sin(TwoPi * freq * 2f * t) * 0.24f * Mathf.Exp(-t * 7.5f)
                    + Mathf.Sin(TwoPi * freq * 3f * t) * 0.07f * pluckEnv;

                int idx = (startIdx + k) % total;
                if (idx < 0)
                {
                    idx += total;
                }

                buffer[idx] += voice * attack * bodyEnv * release * amplitude;
            }
        }

        private static void AddMarimbaNote(float[] buffer, float startSec, float durationSec, float freq, float amplitude)
        {
            int total = buffer.Length;
            int startIdx = Mathf.RoundToInt(startSec * SampleRate);
            int lengthSamples = Mathf.RoundToInt((durationSec + 0.15f) * SampleRate);

            for (int k = 0; k < lengthSamples; k++)
            {
                float t = k / (float)SampleRate;
                float attack = Mathf.Clamp01(t / 0.004f);
                float env = Mathf.Exp(-t * 9.5f);
                float mallet = Mathf.Exp(-t * 42f);

                // Woody marimba: fundamental + soft 4x harmonic mallet strike
                float voice = Mathf.Sin(TwoPi * freq * t) * 0.84f
                    + Mathf.Sin(TwoPi * freq * 4f * t) * 0.16f * mallet;

                int idx = (startIdx + k) % total;
                if (idx < 0)
                {
                    idx += total;
                }

                buffer[idx] += voice * attack * env * amplitude;
            }
        }

        private static void AddWarmPadChord(float[] buffer, float startSec, float durationSec, float[] freqs, float amplitudePerVoice)
        {
            int total = buffer.Length;
            int startIdx = Mathf.RoundToInt(startSec * SampleRate);
            int lengthSamples = Mathf.RoundToInt(durationSec * SampleRate);
            const float fadeSec = 0.55f;

            for (int k = 0; k < lengthSamples; k++)
            {
                float t = k / (float)SampleRate;
                float fadeIn = Mathf.Clamp01(t / fadeSec);
                float fadeOut = Mathf.Clamp01((durationSec - t) / fadeSec);
                // Smooth cosine-shaped envelope
                float env = (0.5f - 0.5f * Mathf.Cos(Mathf.PI * fadeIn))
                    * (0.5f - 0.5f * Mathf.Cos(Mathf.PI * fadeOut));
                float breathe = 0.88f + 0.12f * Mathf.Sin(TwoPi * 0.25f * t);

                float sum = 0f;
                for (int f = 0; f < freqs.Length; f++)
                {
                    float freq = freqs[f];
                    sum += (Mathf.Sin(TwoPi * freq * t) * 0.72f
                        + Mathf.Sin(TwoPi * freq * 1.003f * t) * 0.20f
                        + Mathf.Sin(TwoPi * freq * 2f * t) * 0.08f);
                }

                int idx = (startIdx + k) % total;
                if (idx < 0)
                {
                    idx += total;
                }

                buffer[idx] += sum * env * breathe * amplitudePerVoice;
            }
        }

        private static void AddSubPulse(float[] buffer, float startSec, float durationSec, float freq, float amplitude)
        {
            int total = buffer.Length;
            int startIdx = Mathf.RoundToInt(startSec * SampleRate);
            int lengthSamples = Mathf.RoundToInt(durationSec * SampleRate);

            for (int k = 0; k < lengthSamples; k++)
            {
                float t = k / (float)SampleRate;
                float attack = Mathf.Clamp01(t / 0.015f);
                float env = Mathf.Exp(-t * 6.5f);
                float voice = Mathf.Sin(TwoPi * freq * t) * 0.85f + Mathf.Sin(TwoPi * freq * 2f * t) * 0.15f;

                int idx = (startIdx + k) % total;
                if (idx < 0)
                {
                    idx += total;
                }

                buffer[idx] += voice * attack * env * amplitude;
            }
        }

        private static void AddSwingHiHat(float[] buffer, float startSec, float amplitude, float decaySec, System.Random rng)
        {
            int total = buffer.Length;
            int startIdx = Mathf.RoundToInt(startSec * SampleRate);
            int lengthSamples = Mathf.RoundToInt(decaySec * 3.5f * SampleRate);
            float decayRate = 1f / Mathf.Max(0.005f, decaySec);

            float prev1 = 0f;
            float prev2 = 0f;
            for (int k = 0; k < lengthSamples; k++)
            {
                float t = k / (float)SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                // Crisp band-shaped high-pass noise (airy cymbal shimmer, not harsh)
                float hp = white - 0.82f * prev1 + 0.18f * prev2;
                prev2 = prev1;
                prev1 = white;

                float env = Mathf.Clamp01(t / 0.0015f) * Mathf.Exp(-t * decayRate);
                int idx = (startIdx + k) % total;
                if (idx < 0)
                {
                    idx += total;
                }

                buffer[idx] += hp * env * amplitude;
            }
        }

        private static void AddSoftBrushSnare(float[] buffer, float startSec, float amplitude, System.Random rng)
        {
            int total = buffer.Length;
            int startIdx = Mathf.RoundToInt(startSec * SampleRate);
            int lengthSamples = Mathf.RoundToInt(0.11f * SampleRate);

            float lp = 0f;
            float prev = 0f;
            for (int k = 0; k < lengthSamples; k++)
            {
                float t = k / (float)SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.35f * (white - lp);
                float bp = lp - prev * 0.5f;
                prev = lp;

                float env = Mathf.Clamp01(t / 0.004f) * Mathf.Exp(-t * 28f);
                int idx = (startIdx + k) % total;
                if (idx < 0)
                {
                    idx += total;
                }

                buffer[idx] += bp * env * amplitude;
            }
        }

        private static float MidiToFreq(int midiNote)
        {
            return 440f * Mathf.Pow(2f, (midiNote - 69) / 12f);
        }

        /// <summary>
        /// Applies a warm 1-pole low-pass filter around the loop with pre-warm so the seam stays seamless.
        /// </summary>
        private static void ApplyWarmLowPassCircular(float[] samples, float alpha)
        {
            int n = samples.Length;
            if (n == 0)
            {
                return;
            }

            float lp = 0f;
            int prewarm = Mathf.Min(n, SampleRate / 4);
            for (int i = n - prewarm; i < n; i++)
            {
                lp += alpha * (samples[i] - lp);
            }

            for (int i = 0; i < n; i++)
            {
                lp += alpha * (samples[i] - lp);
                samples[i] = lp;
            }
        }

        private static void SoftLimitAndNormalize(float[] samples, float targetPeak)
        {
            float peak = 0.0001f;
            for (int i = 0; i < samples.Length; i++)
            {
                float s = samples[i];
                // Warm analog-style soft saturation
                s = s / (1f + 0.35f * Mathf.Abs(s));
                samples[i] = s;
                float abs = Mathf.Abs(s);
                if (abs > peak)
                {
                    peak = abs;
                }
            }

            float scale = targetPeak / peak;
            for (int i = 0; i < samples.Length; i++)
            {
                samples[i] = Mathf.Clamp(samples[i] * scale, -1f, 1f);
            }
        }

        private static AudioClip CreateClip(string clipName, float[] samples)
        {
            AudioClip clip = AudioClip.Create(clipName, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
