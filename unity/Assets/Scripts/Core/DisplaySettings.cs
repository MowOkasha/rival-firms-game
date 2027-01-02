using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Matches the game's frames to the screen's refresh rate (VSync). Without it, half-finished frames reach the
    /// screen and the picture tears while turning or walking.
    /// </summary>
    public static class DisplaySettings
    {
        private const string VSyncKey = "RF_VSync";
        private const string FieldOfViewKey = "RF_FieldOfView";

        public const float NarrowestView = 60f;
        public const float WidestView = 100f;
        public const float NormalView = 70f;
        private static float _fieldOfView;

        /// <summary>How much you see around you, in degrees from top to bottom.</summary>
        public static float FieldOfView
        {
            get
            {
                if (_fieldOfView <= 0f)
                {
                    _fieldOfView = Mathf.Clamp(PlayerPrefs.GetFloat(FieldOfViewKey, NormalView), NarrowestView, WidestView);
                }

                return _fieldOfView;
            }
            set
            {
                _fieldOfView = Mathf.Clamp(Mathf.Round(value), NarrowestView, WidestView);
                PlayerPrefs.SetFloat(FieldOfViewKey, _fieldOfView);
            }
        }

        public static bool VSync
        {
            get => PlayerPrefs.GetInt(VSyncKey, 1) == 1;
            set
            {
                PlayerPrefs.SetInt(VSyncKey, value ? 1 : 0);
                PlayerPrefs.Save();
                Apply();
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Apply()
        {
            _fieldOfView = 0f;
            QualitySettings.vSyncCount = VSync ? 1 : 0;
            // With VSync off, still stop fast computers from running flat out for no benefit.
            Application.targetFrameRate = VSync ? -1 : 240;
        }
    }
}
