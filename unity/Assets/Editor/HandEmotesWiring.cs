using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RivalFirms.Editor
{
    /// <summary>
    /// Idempotent Editor wiring utility for Hand Signs &amp; the Radial Emote Wheel.
    /// Adds HandEmoteController to Assets/Prefabs/Player.prefab and wires EmoteWheelUI
    /// into both Assets/Scenes/AcrossTheHall.unity and Assets/Scenes/TestingPlayground.unity,
    /// leaving TestingPlayground.unity open at the end for immediate testing.
    /// </summary>
    public static class HandEmotesWiring
    {
        private const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";
        private const string AcrossTheHallScenePath = "Assets/Scenes/AcrossTheHall.unity";
        private const string TestingPlaygroundScenePath = "Assets/Scenes/TestingPlayground.unity";

        private const string PreferredSystemsRootName = "StepBSystems";
        private const string FallbackSystemsRootName = "EmoteSystems";

        [MenuItem("Rival Firms/Wire Hand Emotes Wheel")]
        public static string WireHandEmotes()
        {
            // 1. Update Assets/Prefabs/Player.prefab idempotently with HandEmoteController
            bool prefabComponentAdded = WirePlayerPrefab();

            // 2. Wire EmoteWheelUI into AcrossTheHall.unity and save
            string acrossStatus = WireSceneEmoteWheel(AcrossTheHallScenePath);

            // 3. Wire EmoteWheelUI into TestingPlayground.unity, save, and leave it open
            string playgroundStatus = WireSceneEmoteWheel(TestingPlaygroundScenePath);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string prefabStatus = prefabComponentAdded ? "added" : "already present";
            string summary =
                $"Hand Emotes wired: Player.prefab HandEmoteController ({prefabStatus}); " +
                $"AcrossTheHall.unity EmoteWheelUI ({acrossStatus}); " +
                $"TestingPlayground.unity EmoteWheelUI ({playgroundStatus}, left open).";

            Debug.Log($"[HandEmotesWiring] {summary}");
            return summary;
        }

        private static bool WirePlayerPrefab()
        {
            GameObject existingAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            if (existingAsset == null)
            {
                throw new InvalidOperationException($"Player prefab not found at {PlayerPrefabPath}");
            }

            GameObject playerRoot = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                bool added = false;
                HandEmoteController emoteController = playerRoot.GetComponent<HandEmoteController>();
                if (emoteController == null)
                {
                    emoteController = playerRoot.AddComponent<HandEmoteController>();
                    added = true;
                }

                EditorUtility.SetDirty(emoteController);
                EditorUtility.SetDirty(playerRoot);

                PrefabUtility.SaveAsPrefabAsset(playerRoot, PlayerPrefabPath);
                return added;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(playerRoot);
            }
        }

        private static string WireSceneEmoteWheel(string scenePath)
        {
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                throw new InvalidOperationException($"Could not open scene at {scenePath}");
            }

            // Idempotency check: if EmoteWheelUI already exists anywhere in the scene, keep it
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                GameObject root = roots[i];
                if (root == null)
                {
                    continue;
                }

                EmoteWheelUI existing = root.GetComponentInChildren<EmoteWheelUI>(true);
                if (existing != null)
                {
                    return $"already present on '{existing.gameObject.name}'";
                }
            }

            // Prefer attaching to existing StepBSystems root; otherwise create EmoteSystems root
            GameObject targetRoot = null;
            for (int i = 0; i < roots.Length; i++)
            {
                GameObject root = roots[i];
                if (root != null && string.Equals(root.name, PreferredSystemsRootName, StringComparison.Ordinal))
                {
                    targetRoot = root;
                    break;
                }
            }

            if (targetRoot == null)
            {
                targetRoot = new GameObject(FallbackSystemsRootName);
                SceneManager.MoveGameObjectToScene(targetRoot, scene);
            }

            targetRoot.AddComponent<EmoteWheelUI>();
            EditorUtility.SetDirty(targetRoot);

            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene, scenePath);
            if (!saved)
            {
                throw new InvalidOperationException($"Failed to save scene at {scenePath}");
            }

            return $"added on '{targetRoot.name}'";
        }
    }
}
