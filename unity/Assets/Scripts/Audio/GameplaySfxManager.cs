using System;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Lightweight, zero-asset procedural gameplay SFX manager for Rival Firms.
    /// Synthesizes crisp AudioClips at runtime via AudioClip.Create and exposes
    /// server-callable Mirror ClientRpc/TargetRpc audio triggers with clean local fallbacks.
    /// </summary>
    public class GameplaySfxManager : NetworkBehaviour
    {
        private const int SampleRate = 44100;

        public static GameplaySfxManager Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        [Header("Audio Settings")]
        [SerializeField, Range(0f, 1f)] private float masterVolume = 0.72f;
        [SerializeField] private bool isMuted;

        public AudioClip TradeChimeClip { get; private set; }
        public AudioClip MegaBetChimeClip { get; private set; }
        public AudioClip EmailDingClip { get; private set; }
        public AudioClip PowerDownClip { get; private set; }
        public AudioClip FireAlarmClip { get; private set; }
        public AudioClip DoorDeniedClip { get; private set; }
        public AudioClip ClosingBellClip { get; private set; }

        private AudioSource _2dSource;
        private bool _clipsGenerated;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[GameplaySfxManager] Multiple GameplaySfxManager instances detected; keeping latest.", this);
            }

            Instance = this;
            EnsureAudioSource();
            GenerateClipsIfNeeded();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            DestroyClip(ref _tradeChime);
            DestroyClip(ref _megaBetChime);
            DestroyClip(ref _emailDing);
            DestroyClip(ref _powerDown);
            DestroyClip(ref _fireAlarm);
            DestroyClip(ref _doorDenied);
            DestroyClip(ref _closingBell);
            DestroyClip(ref _fanfare);
            DestroyClip(ref _womp);

            TradeChimeClip = null;
            MegaBetChimeClip = null;
            EmailDingClip = null;
            PowerDownClip = null;
            FireAlarmClip = null;
            DoorDeniedClip = null;
            ClosingBellClip = null;
            _clipsGenerated = false;
        }

        // Backing clip references for clean disposal
        private AudioClip _tradeChime;
        private AudioClip _megaBetChime;
        private AudioClip _emailDing;
        private AudioClip _powerDown;
        private AudioClip _fireAlarm;
        private AudioClip _doorDenied;
        private AudioClip _closingBell;

        public void SetMuted(bool muted)
        {
            isMuted = muted;
        }

        public void SetMasterVolume(float volume)
        {
            masterVolume = Mathf.Clamp01(volume);
        }

        // --------------------------------------------------------------------
        // Mirror RPCs (Server -> Clients)
        // --------------------------------------------------------------------

        /// <summary>
        /// Plays the trade or Mega-Bet chime for local players belonging to <paramref name="firm"/>
        /// (or all players if <paramref name="firm"/> is <see cref="FirmId.None"/>).
        /// </summary>
        [ClientRpc]
        public void RpcPlayTradeChime(FirmId firm, bool isMegaBet)
        {
            if (firm != FirmId.None && !IsLocalPlayerOnFirm(firm))
            {
                return;
            }

            PlayTradeChimeLocal(isMegaBet);
        }

        /// <summary>
        /// Plays the office inbox ping for local players belonging to <paramref name="targetFirm"/>
        /// (or all players if <paramref name="targetFirm"/> is <see cref="FirmId.None"/>).
        /// </summary>
        [ClientRpc]
        public void RpcPlayEmailDing(FirmId targetFirm)
        {
            if (targetFirm != FirmId.None && !IsLocalPlayerOnFirm(targetFirm))
            {
                return;
            }

            PlayEmailDingLocal();
        }

        /// <summary>
        /// Plays the descending electric power-down hum at the breaker's world position
        /// (plus a subtle global cue so everyone in the office feels the blackout).
        /// </summary>
        [ClientRpc]
        public void RpcPlayBreakerPowerCut(Vector3 worldPos)
        {
            PlayBreakerPowerCutLocal(worldPos);
        }

        /// <summary>
        /// Plays the urgent 2-beep office smoke alarm at the fire's world position.
        /// </summary>
        [ClientRpc]
        public void RpcPlayFireAlarm(Vector3 worldPos)
        {
            PlayFireAlarmLocal(worldPos);
        }

        /// <summary>Something everybody close enough can hear.</summary>
        [ClientRpc]
        public void RpcPlayAt(OfficeSound sound, Vector3 worldPos)
        {
            if (!_officeSounds.TryGetValue(sound, out AudioClip clip) || clip == null)
            {
                clip = BuildOfficeSound(sound);
                _officeSounds[sound] = clip;
            }

            PlayWorld(clip, worldPos, 0.95f);
        }

        private readonly System.Collections.Generic.Dictionary<OfficeSound, AudioClip> _officeSounds = new System.Collections.Generic.Dictionary<OfficeSound, AudioClip>();

        private static AudioClip BuildOfficeSound(OfficeSound sound)
        {
            float seconds = sound == OfficeSound.ElevatorDing ? 1.1f : sound == OfficeSound.ZipLine ? 1.3f : 0.9f;
            float[] data = new float[Mathf.CeilToInt(SampleRate * seconds)];
            System.Random random = new System.Random((int)sound + 11);
            float phase = 0f;
            float rough = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)SampleRate;
                float part = t / seconds;
                float noise = (float)random.NextDouble() * 2f - 1f;
                float fade = Mathf.Clamp01(t * 30f) * Mathf.Clamp01((seconds - t) * 8f);
                switch (sound)
                {
                    case OfficeSound.ElevatorDing:
                        data[i] = (Mathf.Sin(TwoPi * 1046f * t) + 0.4f * Mathf.Sin(TwoPi * 2093f * t)) * Mathf.Exp(-t * 4.5f) * 0.45f;
                        break;
                    case OfficeSound.ZipLine:
                        phase += TwoPi * Mathf.Lerp(260f, 760f, part) / SampleRate;
                        rough = Mathf.Lerp(rough, noise, 0.35f);
                        data[i] = (Mathf.Sin(phase) * 0.22f + rough * 0.5f) * fade;
                        break;
                    case OfficeSound.PanelScrape:
                        rough = Mathf.Lerp(rough, noise, 0.10f);
                        data[i] = rough * (0.7f + 0.3f * Mathf.Sin(TwoPi * 13f * t)) * fade * 1.1f;
                        break;
                    default:
                        // An old window that hasn't moved in years.
                        phase += TwoPi * (1150f + 420f * Mathf.Sin(part * 9f) + noise * 130f) / SampleRate;
                        data[i] = (Mathf.Sin(phase) * 0.34f + Mathf.Sin(phase * 1.52f) * 0.18f) * fade;
                        break;
                }
            }

            return CreateClip("SFX_" + sound, data);
        }

        /// <summary>
        /// Plays the resonant metallic NYSE Closing Bell globally for all players.
        /// </summary>
        [ClientRpc]
        public void RpcPlayClosingBell()
        {
            PlayClosingBellLocal();
        }

        /// <summary>
        /// Plays the short low double-buzz exclusively for the denied player.
        /// </summary>
        [TargetRpc]
        public void TargetPlayDoorDenied(NetworkConnectionToClient target)
        {
            PlayDoorDeniedLocal();
        }

        // --------------------------------------------------------------------
        // Local Fallback Helpers
        // --------------------------------------------------------------------

        public void PlayTradeChimeLocal(bool isMegaBet)
        {
            GenerateClipsIfNeeded();
            Play2D(isMegaBet ? _megaBetChime : _tradeChime, isMegaBet ? 0.95f : 0.78f);
        }

        public void PlayEmailDingLocal()
        {
            GenerateClipsIfNeeded();
            Play2D(_emailDing, 0.70f);
        }

        public void PlayBreakerPowerCutLocal(Vector3 worldPos)
        {
            GenerateClipsIfNeeded();
            PlayWorld(_powerDown, worldPos, 0.95f);
            // Subtle global low-volume bed so distant players still register the power cut
            Play2D(_powerDown, 0.25f);
        }

        public void PlayFireAlarmLocal(Vector3 worldPos)
        {
            GenerateClipsIfNeeded();
            PlayWorld(_fireAlarm, worldPos, 0.95f);
            // Subtle global alert bed so the office hears the smoke alarm
            Play2D(_fireAlarm, 0.22f);
        }

        public void PlayClosingBellLocal()
        {
            GenerateClipsIfNeeded();
            Play2D(_closingBell, 0.95f);
        }

        private AudioClip _fanfare;
        private AudioClip _womp;

        /// <summary>Brass and applause for the winners, a sad trombone for everyone else.</summary>
        public void PlayResultLocal(bool won)
        {
            if (won)
            {
                _fanfare ??= BuildFanfare();
                Play2D(_fanfare, 0.9f);
            }
            else
            {
                _womp ??= BuildSadTrombone();
                Play2D(_womp, 0.9f);
            }
        }

        private static AudioClip BuildFanfare()
        {
            float[] data = new float[Mathf.CeilToInt(SampleRate * 4.6f)];
            (float start, float length, float[] chord)[] notes =
            {
                (0.00f, 0.15f, new[] { 392.00f }), (0.16f, 0.15f, new[] { 392.00f }), (0.32f, 0.15f, new[] { 392.00f }),
                (0.48f, 0.42f, new[] { 523.25f, 329.63f }), (0.92f, 0.20f, new[] { 392.00f, 261.63f }),
                (1.14f, 1.35f, new[] { 659.25f, 523.25f, 392.00f, 261.63f })
            };
            foreach ((float start, float length, float[] chord) in notes)
            {
                foreach (float pitch in chord)
                {
                    AddBrass(data, start, length, pitch, pitch, 0.20f / Mathf.Sqrt(chord.Length), 0f);
                }
            }

            // Applause: lots of tiny claps that thin out.
            System.Random random = new System.Random(7);
            for (int clap = 0; clap < 520; clap++)
            {
                float when = 1.0f + (float)random.NextDouble() * 3.3f;
                float loud = 0.10f * Mathf.Clamp01((when - 1.0f) * 2f) * Mathf.Clamp01((4.5f - when) / 1.8f) * (0.4f + (float)random.NextDouble() * 0.6f);
                int from = (int)(when * SampleRate);
                int count = (int)(SampleRate * 0.018f);
                float last = 0f;
                for (int i = 0; i < count && from + i < data.Length; i++)
                {
                    float noise = (float)random.NextDouble() * 2f - 1f;
                    data[from + i] += (noise - last * 0.6f) * loud * Mathf.Exp(-i / (SampleRate * 0.0045f));
                    last = noise;
                }
            }

            return ToClip("ResultFanfare", data);
        }

        private static AudioClip BuildSadTrombone()
        {
            float[] data = new float[Mathf.CeilToInt(SampleRate * 3.1f)];
            AddBrass(data, 0.00f, 0.42f, 233.08f, 226f, 0.26f, 0f);
            AddBrass(data, 0.48f, 0.42f, 220.00f, 213f, 0.26f, 0f);
            AddBrass(data, 0.96f, 0.42f, 207.65f, 201f, 0.26f, 0f);
            AddBrass(data, 1.44f, 1.50f, 196.00f, 178f, 0.28f, 5.2f);
            return ToClip("ResultSadTrombone", data);
        }

        /// <summary>One horn note: a stack of harmonics that opens up as it gets louder.</summary>
        private static void AddBrass(float[] data, float start, float length, float fromPitch, float toPitch, float volume, float wobble)
        {
            int first = (int)(start * SampleRate);
            int count = (int)(length * SampleRate);
            float phase = 0f;
            for (int i = 0; i < count && first + i < data.Length; i++)
            {
                float t = i / (float)SampleRate;
                float along = i / (float)count;
                float loud = Mathf.Clamp01(t / 0.035f) * Mathf.Clamp01((1f - along) * length / 0.10f);
                float bend = wobble > 0f ? 1f + Mathf.Sin(TwoPi * wobble * t) * 0.018f * Mathf.Clamp01(t * 2f) : 1f;
                phase += TwoPi * Mathf.Lerp(fromPitch, toPitch, along) * bend / SampleRate;
                float sample = 0f;
                for (int h = 1; h <= 7; h++)
                {
                    sample += Mathf.Sin(phase * h) / h * Mathf.Clamp01(1.25f - h * 0.13f * (1.6f - loud));
                }

                data[first + i] += sample * volume * loud;
            }
        }

        private static AudioClip ToClip(string clipName, float[] data)
        {
            for (int i = 0; i < data.Length; i++)
            {
                data[i] = Mathf.Clamp(data[i], -0.98f, 0.98f);
            }

            AudioClip clip = AudioClip.Create(clipName, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public void PlayDoorDeniedLocal()
        {
            GenerateClipsIfNeeded();
            Play2D(_doorDenied, 0.80f);
        }

        // --------------------------------------------------------------------
        // Playback Helpers
        // --------------------------------------------------------------------

        private void EnsureAudioSource()
        {
            if (_2dSource != null)
            {
                return;
            }

            _2dSource = GetComponent<AudioSource>();
            if (_2dSource == null)
            {
                _2dSource = gameObject.AddComponent<AudioSource>();
            }

            _2dSource.playOnAwake = false;
            _2dSource.loop = false;
            _2dSource.spatialBlend = 0f;
        }

        private void Play2D(AudioClip clip, float volumeScale)
        {
            if (isMuted || clip == null || masterVolume <= 0.001f)
            {
                return;
            }

            EnsureAudioSource();
            if (_2dSource != null)
            {
                _2dSource.PlayOneShot(clip, Mathf.Clamp01(masterVolume * volumeScale));
            }
        }

        private void PlayWorld(AudioClip clip, Vector3 worldPos, float volumeScale)
        {
            if (isMuted || clip == null || masterVolume <= 0.001f)
            {
                return;
            }

            float finalVolume = Mathf.Clamp01(masterVolume * volumeScale);
            AudioSource.PlayClipAtPoint(clip, worldPos, finalVolume);
        }

        private static bool IsLocalPlayerOnFirm(FirmId targetFirm)
        {
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            if (local == null)
            {
                return false;
            }

            return local.firmId == targetFirm || local.EffectiveFirm == targetFirm;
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

            _tradeChime = BuildTradeChime();
            _megaBetChime = BuildMegaBetChime();
            _emailDing = BuildEmailDing();
            _powerDown = BuildPowerDown();
            _fireAlarm = BuildFireAlarm();
            _doorDenied = BuildDoorDenied();
            _closingBell = BuildClosingBell();

            TradeChimeClip = _tradeChime;
            MegaBetChimeClip = _megaBetChime;
            EmailDingClip = _emailDing;
            PowerDownClip = _powerDown;
            FireAlarmClip = _fireAlarm;
            DoorDeniedClip = _doorDenied;
            ClosingBellClip = _closingBell;

            _clipsGenerated = true;
        }

        /// <summary>
        /// Bright ascending two-tone coin / cha-ching (B5 -> E6 with crisp harmonic shimmer).
        /// </summary>
        private static AudioClip BuildTradeChime()
        {
            const float duration = 0.36f;
            int sampleCount = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[sampleCount];

            const float freq1 = 987.77f;  // B5
            const float freq2 = 1318.51f; // E6
            const float splitTime = 0.085f;

            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)SampleRate;
                float sample = 0f;

                if (t < splitTime)
                {
                    float env = AttackDecay(t, 0.004f, 14f);
                    sample += (Mathf.Sin(TwoPi * freq1 * t) * 0.72f
                        + Mathf.Sin(TwoPi * freq1 * 2f * t) * 0.22f) * env;
                }

                if (t >= splitTime)
                {
                    float t2 = t - splitTime;
                    float env = AttackDecay(t2, 0.004f, 10.5f);
                    sample += (Mathf.Sin(TwoPi * freq2 * t2) * 0.68f
                        + Mathf.Sin(TwoPi * freq2 * 2f * t2) * 0.24f
                        + Mathf.Sin(TwoPi * freq2 * 3f * t2) * 0.08f) * env;
                }

                data[i] = Mathf.Clamp(sample * 0.65f, -1f, 1f);
            }

            return CreateClip("SFX_TradeChime", data);
        }

        /// <summary>
        /// Rich 3-note major chord fanfare (C5 -> E5 -> G5 -> bright C6 chord shimmer).
        /// </summary>
        private static AudioClip BuildMegaBetChime()
        {
            const float duration = 0.68f;
            int sampleCount = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[sampleCount];

            float[] freqs = { 523.25f, 659.25f, 783.99f, 1046.50f }; // C5, E5, G5, C6
            float[] starts = { 0.00f, 0.065f, 0.13f, 0.195f };
            float[] decays = { 6.5f, 6.0f, 5.5f, 4.2f };

            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)SampleRate;
                float sample = 0f;

                for (int n = 0; n < freqs.Length; n++)
                {
                    if (t < starts[n])
                    {
                        continue;
                    }

                    float nt = t - starts[n];
                    float env = AttackDecay(nt, 0.005f, decays[n]);
                    float f = freqs[n];
                    sample += (Mathf.Sin(TwoPi * f * nt) * 0.65f
                        + Mathf.Sin(TwoPi * f * 2f * nt) * 0.22f
                        + Mathf.Sin(TwoPi * f * 3f * nt) * 0.08f) * env;
                }

                data[i] = Mathf.Clamp(sample * 0.42f, -1f, 1f);
            }

            return CreateClip("SFX_MegaBetChime", data);
        }

        /// <summary>
        /// Pleasant office inbox notification ping (soft two-partial chime).
        /// </summary>
        private static AudioClip BuildEmailDing()
        {
            const float duration = 0.32f;
            int sampleCount = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[sampleCount];

            const float f1 = 783.99f;  // G5
            const float f2 = 1174.66f; // D6

            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)SampleRate;
                float env1 = AttackDecay(t, 0.006f, 12f);
                float s1 = (Mathf.Sin(TwoPi * f1 * t) * 0.75f
                    + Mathf.Sin(TwoPi * f1 * 2f * t) * 0.15f) * env1;

                float s2 = 0f;
                if (t >= 0.055f)
                {
                    float t2 = t - 0.055f;
                    float env2 = AttackDecay(t2, 0.005f, 11f);
                    s2 = (Mathf.Sin(TwoPi * f2 * t2) * 0.72f
                        + Mathf.Sin(TwoPi * f2 * 2f * t2) * 0.18f) * env2;
                }

                data[i] = Mathf.Clamp((s1 + s2) * 0.48f, -1f, 1f);
            }

            return CreateClip("SFX_EmailDing", data);
        }

        /// <summary>
        /// Descending electric hum + breaker clunk for cutting firm power.
        /// </summary>
        private static AudioClip BuildPowerDown()
        {
            const float duration = 0.76f;
            int sampleCount = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[sampleCount];

            float phase = 0f;
            float buzzPhase = 0f;

            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)SampleRate;
                float norm = t / duration;

                // Exponential frequency drop from 240 Hz down to 38 Hz
                float freq = Mathf.Lerp(240f, 38f, 1f - Mathf.Pow(1f - norm, 2.2f));
                phase += TwoPi * freq / SampleRate;
                buzzPhase += TwoPi * (freq * 2f) / SampleRate;

                float fadeOut = 1f - norm * norm;
                float attack = Mathf.Clamp01(t / 0.012f);
                float env = attack * fadeOut;

                // Softly clipped hum + subtle switch clunk at t < 0.03s
                float hum = Mathf.Sin(phase) * 0.65f + Mathf.Sin(buzzPhase) * 0.25f + Mathf.Sin(phase * 3f) * 0.12f;
                float clunk = t < 0.035f
                    ? Mathf.Sin(TwoPi * 95f * t) * Mathf.Exp(-t * 95f) * 0.75f
                    : 0f;

                data[i] = Mathf.Clamp((hum * env * 0.62f) + clunk, -1f, 1f);
            }

            return CreateClip("SFX_PowerDown", data);
        }

        /// <summary>
        /// Urgent 2-beep office smoke / fire alarm (~2.95 kHz piezo chirp).
        /// </summary>
        private static AudioClip BuildFireAlarm()
        {
            const float duration = 0.56f;
            int sampleCount = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[sampleCount];

            const float freq = 2950f;

            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)SampleRate;
                bool inBeep1 = t >= 0.01f && t <= 0.19f;
                bool inBeep2 = t >= 0.29f && t <= 0.47f;

                if (!inBeep1 && !inBeep2)
                {
                    data[i] = 0f;
                    continue;
                }

                float localT = inBeep1 ? (t - 0.01f) : (t - 0.29f);
                const float beepLen = 0.18f;
                float edgeEnv = Mathf.Clamp01(localT / 0.006f) * Mathf.Clamp01((beepLen - localT) / 0.008f);

                // Crisp piezo tone with slight square-wave bite
                float raw = Mathf.Sin(TwoPi * freq * t) * 0.75f
                    + Mathf.Sin(TwoPi * freq * 2f * t) * 0.18f
                    + Mathf.Sin(TwoPi * 980f * t) * 0.12f;

                data[i] = Mathf.Clamp(raw * edgeEnv * 0.45f, -1f, 1f);
            }

            return CreateClip("SFX_FireAlarm", data);
        }

        /// <summary>
        /// Short low double-buzz for denied keycard / locked access.
        /// </summary>
        private static AudioClip BuildDoorDenied()
        {
            const float duration = 0.32f;
            int sampleCount = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[sampleCount];

            const float freq1 = 165f;
            const float freq2 = 138f;

            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)SampleRate;
                bool pulse1 = t >= 0.005f && t <= 0.115f;
                bool pulse2 = t >= 0.165f && t <= 0.295f;

                if (!pulse1 && !pulse2)
                {
                    data[i] = 0f;
                    continue;
                }

                float f = pulse1 ? freq1 : freq2;
                float localT = pulse1 ? (t - 0.005f) : (t - 0.165f);
                float pulseLen = pulse1 ? 0.11f : 0.13f;
                float env = Mathf.Clamp01(localT / 0.006f) * Mathf.Clamp01((pulseLen - localT) / 0.012f);

                // Buzzy odd harmonics (soft-clipped square character)
                float buzz = Mathf.Sin(TwoPi * f * t) * 0.60f
                    + Mathf.Sin(TwoPi * f * 3f * t) * 0.28f
                    + Mathf.Sin(TwoPi * f * 5f * t) * 0.14f;

                data[i] = Mathf.Clamp(buzz * env * 0.58f, -1f, 1f);
            }

            return CreateClip("SFX_DoorDenied", data);
        }

        /// <summary>
        /// Resonant metallic NYSE brass bell strike with inharmonic bell partials and clapper transient.
        /// </summary>
        private static AudioClip BuildClosingBell()
        {
            const float duration = 1.45f;
            int sampleCount = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[sampleCount];

            const float fundamental = 880f; // A5 brass bell base
            // Classic metallic bell partial ratios, amplitudes, and decay rates
            float[] ratios = { 1.00f, 2.00f, 2.756f, 4.07f, 5.404f };
            float[] amps = { 0.52f, 0.30f, 0.22f, 0.14f, 0.08f };
            float[] decays = { 2.4f, 3.6f, 4.8f, 6.5f, 9.0f };

            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)SampleRate;
                float attack = Mathf.Clamp01(t / 0.0025f);
                float tailFade = Mathf.Clamp01((duration - t) / 0.08f);

                float bell = 0f;
                for (int p = 0; p < ratios.Length; p++)
                {
                    float freq = fundamental * ratios[p];
                    // Slight beating shimmer on lower partials for authentic brass resonance
                    float detune = p == 0 ? 1.0025f : 1f;
                    float partial = Mathf.Sin(TwoPi * freq * t);
                    if (p == 0)
                    {
                        partial = (partial + Mathf.Sin(TwoPi * freq * detune * t)) * 0.5f;
                    }

                    bell += partial * amps[p] * Mathf.Exp(-t * decays[p]);
                }

                // Bright metallic clapper strike transient
                float clapper = t < 0.025f
                    ? (Mathf.Sin(TwoPi * 3620f * t) + Mathf.Sin(TwoPi * 4980f * t) * 0.6f) * Mathf.Exp(-t * 140f) * 0.28f
                    : 0f;

                data[i] = Mathf.Clamp((bell + clapper) * attack * tailFade * 0.72f, -1f, 1f);
            }

            return CreateClip("SFX_ClosingBell", data);
        }

        private const float TwoPi = Mathf.PI * 2f;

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

    public enum OfficeSound : byte
    {
        ElevatorDing,
        ZipLine,
        PanelScrape,
        WindowScreech
    }
}
