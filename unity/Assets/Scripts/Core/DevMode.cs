using System;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Testing tools for the time before the game has its own Steam page.
    /// Add RF_PUBLIC_BUILD to the scripting defines for the store release and all of it disappears.
    /// </summary>
    public static class DevMode
    {
        /// <summary>Valve's shared test game ("Spacewar"). Every Steam account can use it.</summary>
        public const string TestAppId = "480";

        private const string PrefKey = "RF_DevMode";

        /// <summary>True in test builds. False in the public release.</summary>
        public static bool Available
        {
            get
            {
#if RF_PUBLIC_BUILD
                return false;
#else
                return true;
#endif
            }
        }

        /// <summary>The player's own switch. On by default in test builds.</summary>
        public static bool Enabled
        {
            get => Available && PlayerPrefs.GetInt(PrefKey, 1) == 1;
            set
            {
                PlayerPrefs.SetInt(PrefKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        public static string BuildLabel => $"v{Application.version}{(Available ? "  TEST BUILD" : string.Empty)}";

#if !RF_PUBLIC_BUILD
        /// <summary>
        /// Quick starts for testing from a terminal: "-host" opens a local office, "-join 192.168.1.20" joins one and
        /// "-rejoin" goes back to the last one.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void QuickStart()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (!Application.isEditor && Array.IndexOf(args, "-rejoin") >= 0 && RejoinService.Instance != null)
            {
                RejoinService.Instance.RejoinNow();
                return;
            }

            int join = Array.IndexOf(args, "-join");
            if (Application.isEditor || (join < 0 && Array.IndexOf(args, "-host") < 0)
                || !(Mirror.NetworkManager.singleton is RivalFirmsNetworkManager network) || !network.UseLocalTransport())
            {
                return;
            }

            if (join >= 0 && join + 1 < args.Length)
            {
                network.networkAddress = args[join + 1];
                network.StartClient();
            }
            else
            {
                network.StartHost();
            }
        }

        /// <summary>
        /// A test build isn't launched by Steam, so Steam has to be told which game this is before it starts.
        /// The steam_appid.txt file does the same, but macOS often can't find it when the app is double-clicked.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void TellSteamWhichGame()
        {
            foreach (string key in new[] { "SteamAppId", "SteamGameId" })
            {
                if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(key)))
                {
                    Environment.SetEnvironmentVariable(key, TestAppId);
                }
            }
        }
#endif
    }
}
