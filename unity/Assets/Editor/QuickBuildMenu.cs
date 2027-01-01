#if UNITY_EDITOR
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace RivalFirms.Editor
{
    /// <summary>Makes the test builds and the zip files to send to friends.</summary>
    public static class QuickBuildMenu
    {
        // macOS replaces "&" with "_" in app names.
        private const string GameName = "Stock and Awe";
        private const string FileName = "StockAndAwe";
        private const string IconPath = "Assets/Textures/Branding/AppIcon.png";

        private static readonly string[] BuildScenes =
        {
            "Assets/Scenes/AcrossTheHall.unity",
            "Assets/Scenes/TestingPlayground.unity"
        };

        private static string BuildsFolder => Path.GetFullPath(Path.Combine(Application.dataPath, "../../Builds"));

        [MenuItem("Rival Firms/Build/Set Name, Icon and Splash")]
        public static string ApplyIdentity()
        {
            PlayerSettings.companyName = "OKSH studios";
            PlayerSettings.productName = GameName;
            PlayerSettings.bundleVersion = "0.15.0";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, "com.okshstudios.stockandawe");
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.resizableWindow = true;
            // Otherwise the game freezes, and misses invites, while another window is in front.
            PlayerSettings.runInBackground = true;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;

            // Unity's own logo on black, then the game shows the OKSH studios splash.
            PlayerSettings.SplashScreen.show = true;
            PlayerSettings.SplashScreen.showUnityLogo = true;
            PlayerSettings.SplashScreen.backgroundColor = Color.black;
            PlayerSettings.SplashScreen.unityLogoStyle = PlayerSettings.SplashScreen.UnityLogoStyle.LightOnDark;
            PlayerSettings.SplashScreen.animationMode = PlayerSettings.SplashScreen.AnimationMode.Static;
            PlayerSettings.SplashScreen.overlayOpacity = 1f;
            PlayerSettings.SplashScreen.logos = new PlayerSettings.SplashScreenLogo[0];

            if (AssetImporter.GetAtPath(IconPath) is TextureImporter importer
                && (importer.npotScale != TextureImporterNPOTScale.None || importer.textureCompression != TextureImporterCompression.Uncompressed || !importer.alphaIsTransparency))
            {
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }

            Texture2D icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            int count = PlayerSettings.GetIconSizes(NamedBuildTarget.Standalone, IconKind.Application).Length;
            Texture2D[] icons = new Texture2D[count];
            System.Array.Fill(icons, icon);
            PlayerSettings.SetIcons(NamedBuildTarget.Standalone, icons, IconKind.Application);
            AssetDatabase.SaveAssets();
            return $"{PlayerSettings.productName} {PlayerSettings.bundleVersion}, {count} icon sizes";
        }

        [MenuItem("Rival Firms/Build/Build macOS (.app + zip)")]
        public static string BuildMacOS()
        {
            ApplyIdentity();
            // Runs natively on both Apple silicon and Intel Macs.
            EditorUserBuildSettings.SetPlatformSettings("Standalone", "OSXUniversal", "Architecture", "x64ARM64");
            string folder = PrepareFolder("macOS");
            string app = Path.Combine(folder, FileName + ".app");
            string result = Build(BuildTarget.StandaloneOSX, app);
            if (!result.StartsWith("Succeeded", System.StringComparison.Ordinal))
            {
                return result;
            }

            // Unity signs before the last files are added. An app whose signature doesn't match shows up as "damaged".
            string signed = Run("/usr/bin/codesign", $"--force --deep --sign - \"{app}\"");
            WriteReadMe(folder, true);
            return $"{result}; sign: {signed}; {Zip(folder)}";
        }

        [MenuItem("Rival Firms/Build/Build Windows x64 (.exe + zip)")]
        public static string BuildWindows64()
        {
            ApplyIdentity();
            // On an Apple silicon Mac this defaults to ARM, which ordinary PCs can't run.
            EditorUserBuildSettings.SetPlatformSettings("Standalone", "Win64", "Architecture", "x64");
            string folder = PrepareFolder("Windows");
            string exe = Path.Combine(folder, FileName + ".exe");
            string result = Build(BuildTarget.StandaloneWindows64, exe);
            if (!result.StartsWith("Succeeded", System.StringComparison.Ordinal))
            {
                return result;
            }

            if (!RunsOnOrdinaryPcs(exe) || !RunsOnOrdinaryPcs(Path.Combine(folder, "UnityPlayer.dll")))
            {
                Debug.LogError("[QuickBuildMenu] This Windows build is not for x64 PCs, so no zip was made.");
                return "Failed: wrong processor type";
            }

            foreach (string pattern in new[] { "*DoNotShip*", "*DontShip*" })
            {
                foreach (string extra in Directory.GetDirectories(folder, pattern))
                {
                    Directory.Delete(extra, true);
                }
            }

            WriteReadMe(folder, false);
            return $"{result}; {Zip(folder)}";
        }

        /// <summary>Reads the processor type from the file's own header. 0x8664 is x64.</summary>
        private static bool RunsOnOrdinaryPcs(string path)
        {
            using BinaryReader reader = new BinaryReader(File.OpenRead(path));
            reader.BaseStream.Position = 0x3C;
            reader.BaseStream.Position = reader.ReadInt32() + 4;
            return reader.ReadUInt16() == 0x8664;
        }

        private static string Build(BuildTarget target, string path)
        {
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = BuildScenes,
                locationPathName = path,
                target = target,
                options = BuildOptions.None
            });
            string summary = $"{report.summary.result}: {path} ({report.summary.totalErrors} errors, {report.summary.totalSize / (1024f * 1024f):F1} MB)";
            Debug.Log("[QuickBuildMenu] " + summary);
            return summary;
        }

        /// <summary>Only ever clears folders this script made. Older builds elsewhere in Builds are left alone.</summary>
        private static string PrepareFolder(string platform)
        {
            string folder = Path.Combine(BuildsFolder, $"{FileName}-{platform}");
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }

            Directory.CreateDirectory(folder);
            return folder;
        }

        private static void WriteReadMe(string folder, bool mac)
        {
            string open = mac
                ? "2. Double-click StockAndAwe.\n" +
                  "   The first time, your Mac will say it can't check the app. That's because it's a test build.\n" +
                  "   Press Done, open System Settings > Privacy & Security, scroll down and press Open Anyway.\n"
                : "2. Double-click StockAndAwe.exe. Keep all the files in this folder together.\n" +
                  "   If Windows shows a blue warning, press More info, then Run anyway. It's a test build.\n" +
                  "   If it asks about the network, allow it.\n";
            File.WriteAllText(
                Path.Combine(folder, "READ ME FIRST.txt"),
                $"STOCK & AWE - test build {PlayerSettings.bundleVersion}\n\n" +
                "1. Open Steam and sign in. You need to be Steam friends with the host.\n" +
                open +
                "3. Steam will say you're playing \"Spacewar\". That's normal until the game has its own Steam page.\n" +
                "4. To play: Host a game, then press Invite next to a friend.\n" +
                "   To join: wait for the invite to pop up in the game, or choose Join a game and type the host's code.\n\n" +
                "Everyone needs this same version. In a game, press Esc for the menu and Tab for the controls.\n");
        }

        private static string Zip(string folder)
        {
            string zip = $"{folder}-{PlayerSettings.bundleVersion}.zip";
            if (File.Exists(zip))
            {
                File.Delete(zip);
            }

            // Keep only the newest version in view.
            string archive = Path.Combine(BuildsFolder, "Old Versions");
            foreach (string old in Directory.GetFiles(BuildsFolder, Path.GetFileName(folder) + "-*.zip"))
            {
                string destination = Path.Combine(archive, Path.GetFileName(old));
                if (!File.Exists(destination))
                {
                    Directory.CreateDirectory(archive);
                    File.Move(old, destination);
                }
            }

            Run("/usr/bin/ditto", $"-c -k --norsrc --keepParent \"{folder}\" \"{zip}\"");
            return File.Exists(zip) ? $"zip: {zip} ({new FileInfo(zip).Length / (1024f * 1024f):F0} MB)" : "zip failed";
        }

        private static string Run(string tool, string arguments)
        {
            using Process process = Process.Start(new ProcessStartInfo(tool, arguments)
            {
                UseShellExecute = false,
                RedirectStandardError = true
            });
            string errors = process.StandardError.ReadToEnd();
            process.WaitForExit();
            return process.ExitCode == 0 ? "ok" : $"failed ({errors.Trim()})";
        }
    }
}
#endif
