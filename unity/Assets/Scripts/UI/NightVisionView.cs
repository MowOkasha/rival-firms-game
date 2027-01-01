using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RivalFirms
{
    /// <summary>What you see through the goggles: everything green, grainy and bright. Only on your own screen.</summary>
    public class NightVisionView : MonoBehaviour
    {
        private static NightVisionView _instance;
        private Volume _volume;
        private VolumeProfile _profile;
        private Light _light;
        private ColorAdjustments _color;
        private float _glare;

        /// <summary>0 in the dark, 1 in a lit room: far too much light for goggles made for the night.</summary>
        public static float Glare => _instance != null ? _instance._glare : 0f;

        private static float GlareFor(NetworkedPlayerController local)
        {
            if (!BotSenses.IsDark(local.transform.position))
            {
                return 1f;
            }

            // Dark room, but somebody is shining a flashlight around. Usually you.
            float most = 0f;
            foreach (PlayerGadgets other in FindObjectsByType<PlayerGadgets>())
            {
                if (other.flashlightOn)
                {
                    most = Mathf.Max(most, 0.95f * Mathf.Clamp01(1.4f - Vector3.Distance(other.transform.position, local.transform.position) / 8f));
                }
            }

            return most;
        }
        private bool _on;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _instance = null;

        public static bool IsOn => _instance != null && _instance._on;

        public static void Show(bool on)
        {
            if (_instance == null)
            {
                if (!on)
                {
                    return;
                }

                _instance = new GameObject("NightVisionView").AddComponent<NightVisionView>();
                _instance.Build();
            }

            _instance._on = on;
        }

        private void Build()
        {
            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            ColorAdjustments color = _profile.Add<ColorAdjustments>(true);
            _color = color;
            // Every colour goes in as brightness and comes out green.
            ChannelMixer mix = _profile.Add<ChannelMixer>(true);
            mix.redOutRedIn.Override(8f);
            mix.redOutGreenIn.Override(14f);
            mix.redOutBlueIn.Override(4f);
            mix.greenOutRedIn.Override(34f);
            mix.greenOutGreenIn.Override(56f);
            mix.greenOutBlueIn.Override(22f);
            mix.blueOutRedIn.Override(9f);
            mix.blueOutGreenIn.Override(16f);
            mix.blueOutBlueIn.Override(6f);
            Vignette dark = _profile.Add<Vignette>(true);
            dark.intensity.Override(0.52f);
            dark.smoothness.Override(0.35f);
            FilmGrain grain = _profile.Add<FilmGrain>(true);
            grain.type.Override(FilmGrainLookup.Thin1);
            grain.intensity.Override(0.75f);
            _volume = gameObject.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = 50f;
            _volume.sharedProfile = _profile;
            _volume.weight = 0f;

            // The goggles bring their own invisible light. Nobody else's computer knows about it.
            _light = new GameObject("GogglesLight").AddComponent<Light>();
            _light.transform.SetParent(transform, false);
            _light.type = LightType.Point;
            _light.range = 17f;
            _light.intensity = 0f;
            _light.shadows = LightShadows.None;
        }

        private void LateUpdate()
        {
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            bool on = _on && local != null;
            _volume.weight = Mathf.MoveTowards(_volume.weight, on ? 1f : 0f, Time.unscaledDeltaTime * 5f);
            bool dark = local != null && BotSenses.IsDark(local.transform.position);
            _light.intensity = _volume.weight * (dark ? 1.3f * (1f - _glare) : 0f);
            if (on)
            {
                // Blinding at once, and slow to get used to the dark again.
                float glare = GlareFor(local);
                _glare = Mathf.MoveTowards(_glare, glare, Time.unscaledDeltaTime * (glare > _glare ? 6f : 1.2f));
            }

            _color.postExposure.Override(Mathf.Lerp(1.5f, 5.2f, _glare));
            _color.contrast.Override(Mathf.Lerp(22f, -45f, _glare));
            if (local != null)
            {
                _light.transform.position = local.HeadTransform.position;
            }
        }

        /// <summary>What is left of the picture drowns in green. Under the rest of the screen, so you can still read that.</summary>
        private void OnGUI()
        {
            GUI.depth = 900;
            if (Event.current.type != EventType.Repaint || _volume.weight * _glare <= 0.01f || VictoryStage.IsShowing)
            {
                return;
            }

            MenuGui.Begin();
            float flicker = 0.97f + 0.03f * Mathf.Sin(Time.unscaledTime * 23f);
            MenuGui.Fill(new Rect(0f, 0f, MenuGui.Width, MenuGui.Height), new Color(0.46f, 1f, 0.42f, 0.80f * _volume.weight * _glare * flicker));
        }

        private void OnDestroy()
        {
            Destroy(_profile);
        }
    }
}
