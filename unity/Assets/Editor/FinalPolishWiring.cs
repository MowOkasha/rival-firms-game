using System;
using Mirror;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RivalFirms.Editor
{
    /// <summary>
    /// Idempotent Final Polish Editor wiring utility for Rival Firms.
    /// Ensures GameplaySfxManager (with a NetworkIdentity) is present in both
    /// Assets/Scenes/AcrossTheHall.unity and Assets/Scenes/TestingPlayground.unity.
    /// </summary>
    public static class FinalPolishWiring
    {
        private const string AcrossTheHallScenePath = "Assets/Scenes/AcrossTheHall.unity";
        private const string TestingPlaygroundScenePath = "Assets/Scenes/TestingPlayground.unity";

        private static readonly string[] PreferredNetworkRoots = { "Milestone3Systems", "AllSystems" };
        private const string FallbackSystemsRootName = "FinalPolishSystems";

        [MenuItem("Rival Firms/Wire Final Polish SFX")]
        public static string WireFinalPolish()
        {
            string acrossStatus = WireSceneSfx(AcrossTheHallScenePath);
            string playgroundStatus = WireSceneSfx(TestingPlaygroundScenePath);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string summary =
                $"Final Polish SFX wired: " +
                $"AcrossTheHall.unity GameplaySfxManager ({acrossStatus}); " +
                $"TestingPlayground.unity GameplaySfxManager ({playgroundStatus}).";

            Debug.Log($"[FinalPolishWiring] {summary}");
            return summary;
        }

        private static string WireSceneSfx(string scenePath)
        {
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                throw new InvalidOperationException($"Could not open scene at {scenePath}");
            }

            GameObject[] roots = scene.GetRootGameObjects();

            // 1. Idempotency check: if GameplaySfxManager already exists in the scene, verify NetworkIdentity and save if changed
            for (int i = 0; i < roots.Length; i++)
            {
                GameObject root = roots[i];
                if (root == null)
                {
                    continue;
                }

                GameplaySfxManager existing = root.GetComponentInChildren<GameplaySfxManager>(true);
                if (existing != null)
                {
                    bool addedNetId = false;
                    if (existing.GetComponent<NetworkIdentity>() == null)
                    {
                        existing.gameObject.AddComponent<NetworkIdentity>();
                        addedNetId = true;
                        EditorUtility.SetDirty(existing.gameObject);
                        EditorSceneManager.MarkSceneDirty(scene);
                        if (!EditorSceneManager.SaveScene(scene, scenePath))
                        {
                            throw new InvalidOperationException($"Failed to save scene at {scenePath}");
                        }
                    }

                    return addedNetId
                        ? $"already present on '{existing.gameObject.name}' (added missing NetworkIdentity)"
                        : $"already present on '{existing.gameObject.name}'";
                }
            }

            // 2. Prefer reusing an existing networked systems root (Milestone3Systems or AllSystems)
            GameObject targetRoot = FindPreferredNetworkRoot(roots);
            bool createdFallback = false;

            if (targetRoot == null)
            {
                targetRoot = new GameObject(FallbackSystemsRootName);
                SceneManager.MoveGameObjectToScene(targetRoot, scene);
                targetRoot.AddComponent<NetworkIdentity>();
                createdFallback = true;
            }
            else if (targetRoot.GetComponent<NetworkIdentity>() == null)
            {
                targetRoot.AddComponent<NetworkIdentity>();
            }

            targetRoot.AddComponent<GameplaySfxManager>();
            EditorUtility.SetDirty(targetRoot);

            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene, scenePath);
            if (!saved)
            {
                throw new InvalidOperationException($"Failed to save scene at {scenePath}");
            }

            return createdFallback
                ? $"added on new '{targetRoot.name}' (with NetworkIdentity)"
                : $"added on existing '{targetRoot.name}'";
        }

        private static GameObject FindPreferredNetworkRoot(GameObject[] roots)
        {
            for (int p = 0; p < PreferredNetworkRoots.Length; p++)
            {
                string preferredName = PreferredNetworkRoots[p];
                for (int i = 0; i < roots.Length; i++)
                {
                    GameObject root = roots[i];
                    if (root != null && string.Equals(root.name, preferredName, StringComparison.Ordinal))
                    {
                        return root;
                    }
                }
            }

            return null;
        }
    }
}
