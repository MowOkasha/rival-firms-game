using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RivalFirms.Editor
{
    /// <summary>
    /// Idempotent Milestone 6 Step B Editor wiring utility for "Rival Firms".
    /// Adds PlayerNameplate + depth-tested world TextMesh child to Assets/Prefabs/Player.prefab
    /// and wires StepBSystems (ControlsCheatSheetUI) in Assets/Scenes/AcrossTheHall.unity.
    /// </summary>
    public static class Milestone6StepBSceneWiring
    {
        private const string ScenePath = "Assets/Scenes/AcrossTheHall.unity";
        private const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";
        private const string WorldTextMatPath = "Assets/Materials/Graybox/Mat_WorldText.mat";

        private const string NameplateChildName = "Nameplate";
        private const string SystemsRootName = "StepBSystems";

        [MenuItem("Rival Firms/Wire Step B Playtest Readiness")]
        public static string WireStepB()
        {
            // 1. Update Assets/Prefabs/Player.prefab with PlayerNameplate + Nameplate TextMesh child
            (bool nameplateCompAdded, bool nameplateChildCreated) = UpdatePlayerPrefab();

            // 2. Open Assets/Scenes/AcrossTheHall.unity if not already active
            Scene scene = SceneManager.GetActiveScene();
            if (!string.Equals(scene.path, ScenePath, StringComparison.OrdinalIgnoreCase))
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            if (!scene.IsValid())
            {
                throw new InvalidOperationException($"Could not open scene at {ScenePath}");
            }

            // 3. Idempotently create/replace StepBSystems root with ControlsCheatSheetUI
            WireStepBSystemsRoot(scene);

            // 4. Save scene and assets
            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
            if (!saved)
            {
                throw new InvalidOperationException($"Failed to save scene at {ScenePath}");
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string compStatus = nameplateCompAdded ? "added" : "updated";
            string childStatus = nameplateChildCreated ? "created" : "updated";
            string summary =
                $"Step B Playtest Readiness wired in {ScenePath}: " +
                $"Player.prefab PlayerNameplate ({compStatus}) + child '{NameplateChildName}' TextMesh at (0, 2.15, 0) using {WorldTextMatPath} ({childStatus}); " +
                $"1 {SystemsRootName} root (ControlsCheatSheetUI).";

            Debug.Log($"[Milestone6StepBSceneWiring] {summary}");
            return summary;
        }

        // --------------------------------------------------------------------
        // 1. Player Prefab Update
        // --------------------------------------------------------------------

        private static (bool componentAdded, bool childCreated) UpdatePlayerPrefab()
        {
            GameObject existingAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            if (existingAsset == null)
            {
                throw new InvalidOperationException($"Player prefab not found at {PlayerPrefabPath}");
            }

            GameObject playerRoot = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                bool componentAdded = false;
                PlayerNameplate nameplate = playerRoot.GetComponent<PlayerNameplate>();
                if (nameplate == null)
                {
                    nameplate = playerRoot.AddComponent<PlayerNameplate>();
                    componentAdded = true;
                }

                bool childCreated = false;
                Transform nameplateTf = playerRoot.transform.Find(NameplateChildName);
                GameObject nameplateGo;
                if (nameplateTf == null)
                {
                    nameplateGo = new GameObject(NameplateChildName);
                    nameplateGo.transform.SetParent(playerRoot.transform, false);
                    childCreated = true;
                }
                else
                {
                    nameplateGo = nameplateTf.gameObject;
                }

                nameplateGo.transform.localPosition = new Vector3(0f, 2.15f, 0f);
                nameplateGo.transform.localRotation = Quaternion.identity;
                nameplateGo.transform.localScale = Vector3.one;

                TextMesh textMesh = nameplateGo.GetComponent<TextMesh>();
                if (textMesh == null)
                {
                    textMesh = nameplateGo.AddComponent<TextMesh>();
                }

                textMesh.text = "Employee";
                textMesh.fontSize = 36;
                textMesh.characterSize = 0.055f;
                textMesh.anchor = TextAnchor.MiddleCenter;
                textMesh.alignment = TextAlignment.Center;
                textMesh.color = Color.white;

                MeshRenderer meshRenderer = nameplateGo.GetComponent<MeshRenderer>();
                if (meshRenderer != null)
                {
                    Material worldTextMat = LoadOrCreateWorldTextMaterial(textMesh.font);
                    if (worldTextMat != null)
                    {
                        meshRenderer.sharedMaterial = worldTextMat;
                    }
                }

                TryAssignTextMeshField(nameplate, textMesh);

                EditorUtility.SetDirty(nameplateGo);
                EditorUtility.SetDirty(nameplate);
                EditorUtility.SetDirty(playerRoot);

                PrefabUtility.SaveAsPrefabAsset(playerRoot, PlayerPrefabPath);
                return (componentAdded, childCreated);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(playerRoot);
            }
        }

        private static void TryAssignTextMeshField(PlayerNameplate nameplate, TextMesh textMesh)
        {
            if (nameplate == null || textMesh == null)
            {
                return;
            }

            SerializedObject so = new SerializedObject(nameplate);
            SerializedProperty prop = so.GetIterator();
            bool modified = false;

            if (prop.NextVisible(true))
            {
                do
                {
                    if (prop.propertyType == SerializedPropertyType.ObjectReference)
                    {
                        string propType = prop.type;
                        if (string.Equals(propType, "PPtr<$TextMesh>", StringComparison.Ordinal))
                        {
                            prop.objectReferenceValue = textMesh;
                            modified = true;
                        }
                    }
                }
                while (prop.NextVisible(false));
            }

            if (modified)
            {
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static Material LoadOrCreateWorldTextMaterial(Font font)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(WorldTextMatPath);
            if (mat != null)
            {
                return mat;
            }

            Shader shader = Shader.Find("RivalFirms/WorldTextDepthTested");
            if (shader == null)
            {
                shader = Shader.Find("GUI/3D Text Shader");
            }

            if (shader == null)
            {
                Debug.LogWarning($"[Milestone6StepBSceneWiring] Could not find material at {WorldTextMatPath} or fallback shader.");
                return null;
            }

            mat = new Material(shader);
            if (font != null && font.material != null)
            {
                mat.SetTexture("_MainTex", font.material.mainTexture);
            }

            mat.SetColor("_Color", Color.white);
            AssetDatabase.CreateAsset(mat, WorldTextMatPath);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // --------------------------------------------------------------------
        // 2. StepBSystems Root
        // --------------------------------------------------------------------

        private static void WireStepBSystemsRoot(Scene scene)
        {
            DestroyRootIfExists(scene, SystemsRootName);

            GameObject systemsRoot = new GameObject(SystemsRootName);
            SceneManager.MoveGameObjectToScene(systemsRoot, scene);

            systemsRoot.AddComponent<ControlsCheatSheetUI>();

            EditorUtility.SetDirty(systemsRoot);
        }

        private static void DestroyRootIfExists(Scene scene, string rootName)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                GameObject go = roots[i];
                if (go != null && string.Equals(go.name, rootName, StringComparison.Ordinal))
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }
        }
    }
}
