using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace RivalFirms.Editor
{
    public static class QuickBuildMenu
    {
        private static readonly string[] BuildScenes =
        {
            "Assets/Scenes/AcrossTheHall.unity",
            "Assets/Scenes/TestingPlayground.unity"
        };

        [MenuItem("Rival Firms/Build/Build macOS (.app)")]
        public static string BuildMacOS()
        {
            string outPath = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Builds/macOS/RivalFirms.app"));
            Directory.CreateDirectory(Path.GetDirectoryName(outPath));
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = BuildScenes,
                locationPathName = outPath,
                target = BuildTarget.StandaloneOSX,
                options = BuildOptions.None
            });
            string summary = $"macOS build {report.summary.result}: {outPath} ({report.summary.totalErrors} errors, {report.summary.totalSize / (1024f * 1024f):F1} MB)";
            Debug.Log("[QuickBuildMenu] " + summary);
            return summary;
        }

        [MenuItem("Rival Firms/Build/Build Windows x64 (.exe)")]
        public static string BuildWindows64()
        {
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Builds/Windows"));
            if (Directory.Exists(outDir))
            {
                Directory.Delete(outDir, true);
            }
            Directory.CreateDirectory(outDir);
            string outPath = Path.Combine(outDir, "RivalFirms.exe");
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = BuildScenes,
                locationPathName = outPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });
            string summary = $"Windows x64 build {report.summary.result}: {outPath} ({report.summary.totalErrors} errors, {report.summary.totalSize / (1024f * 1024f):F1} MB)";
            Debug.Log("[QuickBuildMenu] " + summary);
            return summary;
        }
    }
}
