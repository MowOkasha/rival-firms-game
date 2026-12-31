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
            QualitySettings.vSyncCount = VSync ? 1 : 0;
            // With VSync off, still stop fast computers from running flat out for no benefit.
            Application.targetFrameRate = VSync ? -1 : 240;
        }
    }
}
