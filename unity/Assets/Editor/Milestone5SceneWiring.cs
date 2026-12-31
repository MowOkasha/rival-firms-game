using System;
using Mirror;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RivalFirms.Editor
{
    /// <summary>
    /// Idempotent Milestone 5 Editor wiring utility for "Rival Firms".
    /// Updates Assets/Prefabs/Player.prefab with BonkIdentityController, configures
    /// ID-locked main entrance OfficeDoors for Firm A & Firm B, and spawns the
    /// Lobby Secretary NPC behind the Shared Neutral Lobby Reception Desk in
    /// Assets/Scenes/AcrossTheHall.unity.
    /// </summary>
    public static class Milestone5SceneWiring
    {
        private const string ScenePath = "Assets/Scenes/AcrossTheHall.unity";
        private const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";
        private const string MaterialsDir = "Assets/Materials/Graybox";
        private const string WorldTextMatPath = MaterialsDir + "/Mat_WorldText.mat";

        private const string SecretaryRootName = "Milestone5Secretary";

        [MenuItem("Rival Firms/Wire Milestone 5 ID Doors, Secretary & Bonk")]
        public static string WireMilestone5()
        {
            // 1. Idempotently add BonkIdentityController to Assets/Prefabs/Player.prefab
            bool bonkAdded = UpdatePlayerPrefab();

            // 2. Open AcrossTheHall.unity if not already active
            Scene scene = SceneManager.GetActiveScene();
            if (!string.Equals(scene.path, ScenePath, StringComparison.OrdinalIgnoreCase))
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            if (!scene.IsValid())
            {
                throw new InvalidOperationException($"Could not open scene at {ScenePath}");
            }

            // 3. Wire Firm A & Firm B ID-locked Main Entrance Doors
            int idDoorsWired = WireIdLockedFrontDoors(scene);

            // 4. Idempotently replace Milestone5Secretary behind the Shared Neutral Lobby Reception Desk
            int secretariesWired = WireLobbySecretary(scene);

            // 5. Save scene & assets
            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
            if (!saved)
            {
                throw new InvalidOperationException($"Failed to save scene at {ScenePath}");
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string bonkStatus = bonkAdded ? "added" : "already present";
            string summary =
                $"Milestone 5 wired in {ScenePath}: " +
                $"Player.prefab BonkIdentityController ({bonkStatus}), " +
                $"{idDoorsWired} ID-locked front doors wired (FirmA_MainEntranceDoor, FirmB_MainEntranceDoor), " +
                $"{secretariesWired} {SecretaryRootName} NPC wired behind ReceptionDesk.";

            Debug.Log($"[Milestone5SceneWiring] {summary}");
            return summary;
        }

        // --------------------------------------------------------------------
        // 1. Player Prefab Update
        // --------------------------------------------------------------------

        private static bool UpdatePlayerPrefab()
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
                if (playerRoot.GetComponent<BonkIdentityController>() == null)
                {
                    playerRoot.AddComponent<BonkIdentityController>();
                    added = true;
                }

                PrefabUtility.SaveAsPrefabAsset(playerRoot, PlayerPrefabPath);
                return added;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(playerRoot);
            }
        }

        // --------------------------------------------------------------------
        // 2. ID-Locked Front Doors (Firm A & Firm B)
        // --------------------------------------------------------------------

        private static int WireIdLockedFrontDoors(Scene scene)
        {
            Transform doorsRoot = FindRootTransform(scene, "InteractiveDoors");
            if (doorsRoot == null)
            {
                throw new InvalidOperationException("Could not find 'InteractiveDoors' root in scene.");
            }

            int count = 0;

            // AcrossTheHallSceneBuilder names these FirmA_MainEntranceDoor / FirmB_MainEntranceDoor
            if (WireSingleIdDoor(doorsRoot, FirmId.FirmA, "FirmA_MainEntranceDoor", "FirmA_MainEntrance"))
            {
                count++;
            }

            if (WireSingleIdDoor(doorsRoot, FirmId.FirmB, "FirmB_MainEntranceDoor", "FirmB_MainEntrance"))
            {
                count++;
            }

            return count;
        }

        private static bool WireSingleIdDoor(Transform doorsRoot, FirmId firmId, params string[] candidateNames)
        {
            Transform doorTf = null;
            foreach (string name in candidateNames)
            {
                doorTf = doorsRoot.Find(name);
                if (doorTf != null)
                {
                    break;
                }
            }

            if (doorTf == null)
            {
                Debug.LogWarning($"[Milestone5SceneWiring] Missing main entrance door for {firmId} under InteractiveDoors.");
                return false;
            }

            OfficeDoor door = doorTf.GetComponent<OfficeDoor>();
            if (door == null)
            {
                Debug.LogWarning($"[Milestone5SceneWiring] {doorTf.name} has no OfficeDoor component.");
                return false;
            }

            SerializedObject so = new SerializedObject(door);
            if (!TrySetEnum(so, (int)firmId, "requiredKeycardFirm"))
            {
                Debug.LogWarning($"[Milestone5SceneWiring] Could not find 'requiredKeycardFirm' enum field on OfficeDoor ({doorTf.name}).");
                return false;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(door);
            EditorUtility.SetDirty(doorTf.gameObject);
            return true;
        }

        // --------------------------------------------------------------------
        // 3. Lobby Secretary NPC (Behind Shared Neutral Lobby Reception Desk)
        // --------------------------------------------------------------------

        private static int WireLobbySecretary(Scene scene)
        {
            DestroyRootIfExists(scene, SecretaryRootName);

            // ReceptionDesk in AcrossTheHallSceneBuilder is at (0, 0.52, -5.6), size (3.4, 1.04, 1.0)
            // (z: -6.10 to -5.10, top surface y = 1.10, ReceptionMonitor at (0, 1.32, -5.45)).
            // Place the Secretary standing behind the desk at (0, 0, -6.70), facing +Z toward the
            // open lobby, Café, and both firm main entrances.
            GameObject root = new GameObject(SecretaryRootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            root.transform.position = new Vector3(0f, 0f, -6.70f);
            root.transform.rotation = Quaternion.identity;

            root.AddComponent<NetworkIdentity>();

            // Generous trigger BoxCollider reaching cleanly across the reception desk counter
            // (world x: -1.80..+1.80, y: 0.20..2.15, z: -7.15..-4.90) so players standing in front
            // of the desk (CharacterController stops at z = -4.75) always hit the trigger face
            // before the solid ReceptionDesk collider at z = -5.10 without starting inside it.
            BoxCollider interactCol = root.AddComponent<BoxCollider>();
            interactCol.isTrigger = true;
            interactCol.center = new Vector3(0f, 1.175f, 0.675f);
            interactCol.size = new Vector3(3.60f, 1.95f, 2.25f);

            root.AddComponent<SecretaryInteractable>();

            // Stylized graybox materials
            Material bodyMat = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/Mat_Player_Body.mat");
            Material headMat = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/Mat_Player_Head.mat");
            Material darkMat = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/Mat_Prop_Dark.mat");
            Material lightMat = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/Mat_Prop_Light.mat");
            Material woodMat = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/Mat_Neutral_Wood.mat");

            // Capsule body (no collider)
            CreatePrimitiveNoCollider(
                "SecretaryBody",
                PrimitiveType.Capsule,
                root.transform,
                new Vector3(0f, 0.90f, 0f),
                new Vector3(0.62f, 0.90f, 0.62f),
                bodyMat);

            // Subtle neutral blazer/badge torso accent (no collider)
            CreatePrimitiveNoCollider(
                "SecretaryBlazer",
                PrimitiveType.Cube,
                root.transform,
                new Vector3(0f, 1.10f, 0f),
                new Vector3(0.66f, 0.42f, 0.42f),
                woodMat != null ? woodMat : darkMat);

            // Sphere head (no collider)
            CreatePrimitiveNoCollider(
                "SecretaryHead",
                PrimitiveType.Sphere,
                root.transform,
                new Vector3(0f, 1.65f, 0f),
                new Vector3(0.34f, 0.36f, 0.34f),
                headMat);

            // Facing glasses/visor facing +Z toward players approaching the desk (no collider)
            CreatePrimitiveNoCollider(
                "SecretaryVisor",
                PrimitiveType.Cube,
                root.transform,
                new Vector3(0f, 1.67f, 0.15f),
                new Vector3(0.24f, 0.07f, 0.06f),
                darkMat);

            // Desk nameplate on the front (+Z) edge of the reception counter (world z = -5.06, y = 1.20)
            // positioned cleanly in front of ReceptionMonitor (z = -5.45) and readable from the lobby.
            CreatePrimitiveNoCollider(
                "NameplatePlaque",
                PrimitiveType.Cube,
                root.transform,
                new Vector3(0f, 1.20f, 1.64f),
                new Vector3(1.75f, 0.24f, 0.05f),
                lightMat);

            CreateWorldLabel(
                "NameplateText",
                root.transform,
                new Vector3(0f, 1.20f, 1.68f),
                180f,
                "RECEPTION (BRIBE $2K)",
                0.15f);

            EditorUtility.SetDirty(root);
            return 1;
        }

        // --------------------------------------------------------------------
        // Helpers
        // --------------------------------------------------------------------

        private static GameObject CreatePrimitiveNoCollider(
            string name,
            PrimitiveType type,
            Transform parent,
            Vector3 localPos,
            Vector3 localScale,
            Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = localScale;

            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                UnityEngine.Object.DestroyImmediate(col);
            }

            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null)
            {
                r.sharedMaterial = mat;
            }

            return go;
        }

        private static void CreateWorldLabel(
            string name,
            Transform parent,
            Vector3 localPos,
            float localYawDegrees,
            string text,
            float charSize)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, localYawDegrees, 0f);

            TextMesh tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.fontSize = 36;
            tm.characterSize = charSize * 0.28f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = Hex("#1A1D24");

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                Material worldTextMat = LoadOrCreateWorldTextMaterial(tm.font);
                if (worldTextMat != null)
                {
                    mr.sharedMaterial = worldTextMat;
                }
            }
        }

        private static Material LoadOrCreateWorldTextMaterial(Font font)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(WorldTextMatPath);
            if (mat != null)
            {
                return mat;
            }

            Shader shader = Shader.Find("RivalFirms/WorldTextDepthTested")
                ?? Shader.Find("GUI/3D Text Shader");
            if (shader == null)
            {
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

        private static void DestroyRootIfExists(Scene scene, string rootName)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] != null && roots[i].name == rootName)
                {
                    UnityEngine.Object.DestroyImmediate(roots[i]);
                }
            }
        }

        private static Transform FindRootTransform(Scene scene, string rootName)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] != null && roots[i].name == rootName)
                {
                    return roots[i].transform;
                }
            }

            return null;
        }

        private static bool TrySetEnum(SerializedObject so, int enumIntValue, params string[] fieldNames)
        {
            foreach (string field in fieldNames)
            {
                SerializedProperty prop = so.FindProperty(field);
                if (prop != null && prop.propertyType == SerializedPropertyType.Enum)
                {
                    prop.intValue = enumIntValue;
                    return true;
                }
            }

            return false;
        }

        private static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;
        }
    }
}
