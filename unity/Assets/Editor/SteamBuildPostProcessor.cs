using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEngine;

namespace RivalFirms.Editor
{
    /// <summary>
    /// Automatically deploys steam_appid.txt into exported standalone builds so
    /// Steamworks.NET initializes cleanly on Windows, macOS, and Linux without
    /// manual file copying.
    /// </summary>
    public static class SteamBuildPostProcessor
    {
        private const string SteamAppIdFileName = "steam_appid.txt";
        private const string DefaultSteamAppIdContent = "480\n";

        [PostProcessBuild(100)]
        public static void OnPostProcessBuild(BuildTarget target, string pathToBuiltProject)
        {
            if (string.IsNullOrEmpty(pathToBuiltProject))
            {
                return;
            }

            string normalizedPath = pathToBuiltProject.TrimEnd(
                Path.DirectorySeparatorChar,
                Path.AltDirectorySeparatorChar);

            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName;
            string sourceAppIdPath = string.IsNullOrEmpty(projectRoot)
                ? string.Empty
                : Path.Combine(projectRoot, SteamAppIdFileName);

            switch (target)
            {
                case BuildTarget.StandaloneWindows:
                case BuildTarget.StandaloneWindows64:
                case BuildTarget.StandaloneLinux64:
                {
                    string buildDir = Path.GetDirectoryName(normalizedPath);
                    CopyOrWriteSteamAppId(sourceAppIdPath, buildDir);
                    break;
                }

                case BuildTarget.StandaloneOSX:
                {
                    // Place beside the .app bundle
                    string besideAppDir = Path.GetDirectoryName(normalizedPath);
                    CopyOrWriteSteamAppId(sourceAppIdPath, besideAppDir);

                    // Also place inside <App>.app/Contents/MacOS/ so Steamworks.NET always finds it
                    string insideMacOsDir = Path.Combine(normalizedPath, "Contents", "MacOS");
                    CopyOrWriteSteamAppId(sourceAppIdPath, insideMacOsDir);
                    break;
                }
            }
        }

        private static void CopyOrWriteSteamAppId(string sourceAppIdPath, string destinationDir)
        {
            if (string.IsNullOrEmpty(destinationDir))
            {
                Debug.LogWarning("[SteamBuildPostProcessor] Destination directory was empty; skipping steam_appid.txt copy.");
                return;
            }

            if (!Directory.Exists(destinationDir))
            {
                Directory.CreateDirectory(destinationDir);
            }

            string destinationPath = Path.Combine(destinationDir, SteamAppIdFileName);

            if (!string.IsNullOrEmpty(sourceAppIdPath) && File.Exists(sourceAppIdPath))
            {
                File.Copy(sourceAppIdPath, destinationPath, true);
                Debug.Log($"[SteamBuildPostProcessor] Copied {SteamAppIdFileName} to {destinationPath}");
            }
            else
            {
                File.WriteAllText(destinationPath, DefaultSteamAppIdContent);
                Debug.Log($"[SteamBuildPostProcessor] Wrote default {SteamAppIdFileName} (480) to {destinationPath}");
            }
        }
    }
}
