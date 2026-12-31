using System;
using Mirror;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RivalFirms.Editor
{
    /// <summary>
    /// Idempotent Milestone 4 Editor wiring utility for "Rival Firms".
    /// Wires the Milestone4Systems manager/UI root (Double Agents, Burner Phone,
    /// Demotion/Poaching) and both Firm A & Firm B Printer stations in
    /// Assets/Scenes/AcrossTheHall.unity.
    /// </summary>
    public static class Milestone4SceneWiring
    {
        private const string ScenePath = "Assets/Scenes/AcrossTheHall.unity";
        private const string SystemsRootName = "Milestone4Systems";

        [MenuItem("Rival Firms/Wire Milestone 4 Double Agents & Printers")]
        public static string WireMilestone4()
        {
            // 1. Open AcrossTheHall.unity if not already active
            Scene scene = SceneManager.GetActiveScene();
            if (!string.Equals(scene.path, ScenePath, StringComparison.OrdinalIgnoreCase))
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            if (!scene.IsValid())
            {
                throw new InvalidOperationException($"Could not open scene at {ScenePath}");
            }

            // 2. Idempotently replace Milestone4Systems root
            WireSystemsRoot(scene);

            // 3. Wire Firm A & Firm B Printer stations
            int printersWired = 0;

            if (WireFirmPrinter(scene, "FirmA_Office", FirmId.FirmA, -1f))
            {
                printersWired++;
            }

            if (WireFirmPrinter(scene, "FirmB_Office", FirmId.FirmB, +1f))
            {
                printersWired++;
            }

            // 4. Save scene & assets
            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
            if (!saved)
            {
                throw new InvalidOperationException($"Failed to save scene at {ScenePath}");
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string summary =
                $"Milestone 4 wired in {ScenePath}: " +
                $"1 {SystemsRootName} root (NetworkIdentity, SecretRoleManager, DemotionPoachingManager, BurnerPhoneUI, PoachOfferUI), " +
                $"{printersWired} Printers wired (Room_PrinterAndRecords/Printer_Base).";

            Debug.Log($"[Milestone4SceneWiring] {summary}");
            return summary;
        }

        // --------------------------------------------------------------------
        // 1. Milestone4Systems Root
        // --------------------------------------------------------------------

        private static void WireSystemsRoot(Scene scene)
        {
            DestroyRootIfExists(scene, SystemsRootName);

            GameObject systemsRoot = new GameObject(SystemsRootName);
            SceneManager.MoveGameObjectToScene(systemsRoot, scene);

            systemsRoot.AddComponent<NetworkIdentity>();
            systemsRoot.AddComponent<SecretRoleManager>();
            systemsRoot.AddComponent<DemotionPoachingManager>();
            systemsRoot.AddComponent<BurnerPhoneUI>();
            systemsRoot.AddComponent<PoachOfferUI>();

            EditorUtility.SetDirty(systemsRoot);
        }

        // --------------------------------------------------------------------
        // 2. Printer Stations (Firm A & Firm B)
        // --------------------------------------------------------------------

        private static bool WireFirmPrinter(Scene scene, string firmOfficeName, FirmId firmId, float side)
        {
            Transform envRoot = FindRootTransform(scene, "Environment");
            if (envRoot == null)
            {
                throw new InvalidOperationException("Could not find 'Environment' root in scene.");
            }

            Transform firmRoot = envRoot.Find(firmOfficeName);
            if (firmRoot == null)
            {
                throw new InvalidOperationException($"Could not find '{firmOfficeName}' under Environment.");
            }

            // AcrossTheHallSceneBuilder creates Room_PrinterAndRecords (fallback to Room_PrinterCorner)
            Transform printerRoom = firmRoot.Find("Room_PrinterAndRecords")
                ?? firmRoot.Find("Room_PrinterCorner");
            if (printerRoom == null)
            {
                Debug.LogWarning($"[Milestone4SceneWiring] Missing Room_PrinterAndRecords under {firmOfficeName}.");
                return false;
            }

            Transform printerTf = printerRoom.Find("Printer_Base")
                ?? printerRoom.Find("Printer_ScannerTop")
                ?? FindChildContaining(printerRoom, "Printer");
            if (printerTf == null)
            {
                Debug.LogWarning($"[Milestone4SceneWiring] Missing Printer_Base under {firmOfficeName}/{printerRoom.name}.");
                return false;
            }

            GameObject printerGo = printerTf.gameObject;
            GetOrAddComponent<NetworkIdentity>(printerGo);

            // Preserve the solid BoxCollider on Printer_Base and attach/reuse a dedicated generous trigger BoxCollider.
            // Printer_Base has localScale (1.1, 0.96, 1.35) at x = side * 25.5 (outer wall at side * 27).
            // Local size (1.5, 1.5, 1.4) yields ~1.65m x 1.44m x 1.89m trigger bounds covering base + scanner top,
            // shifted slightly inward (-side) toward the room center for effortless raycast interaction.
            BoxCollider triggerCol = GetOrAddTriggerBoxCollider(printerGo);
            triggerCol.isTrigger = true;
            triggerCol.center = new Vector3(-side * 0.15f, 0.15f, 0f);
            triggerCol.size = new Vector3(1.5f, 1.5f, 1.4f);

            PrinterInteractable printer = GetOrAddComponent<PrinterInteractable>(printerGo);
            SerializedObject so = new SerializedObject(printer);
            if (!TrySetEnum(so, (int)firmId, "ownerFirm", "firmId"))
            {
                Debug.LogWarning($"[Milestone4SceneWiring] Could not find 'ownerFirm' enum field on PrinterInteractable ({printerGo.name}).");
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(printer);
            EditorUtility.SetDirty(printerGo);
            return true;
        }

        // --------------------------------------------------------------------
        // Helpers
        // --------------------------------------------------------------------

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

        private static Transform FindChildContaining(Transform parent, string nameFragment)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);
                if (child.name.IndexOf(nameFragment, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return child;
                }
            }

            return null;
        }

        private static T GetOrAddComponent<T>(GameObject go) where T : Component
        {
            T existing = go.GetComponent<T>();
            return existing != null ? existing : go.AddComponent<T>();
        }

        private static BoxCollider GetOrAddTriggerBoxCollider(GameObject go)
        {
            BoxCollider[] colliders = go.GetComponents<BoxCollider>();
            for (int i = 0; i < colliders.Length; i++)
            {
                if (colliders[i] != null && colliders[i].isTrigger)
                {
                    return colliders[i];
                }
            }

            BoxCollider added = go.AddComponent<BoxCollider>();
            added.isTrigger = true;
            return added;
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
    }
}
