using System;
using System.Collections.Generic;
using Mirror;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace RivalFirms.Editor
{
    /// <summary>
    /// Idempotent Milestone 3 Editor wiring utility for "Rival Firms".
    /// Creates Assets/Prefabs/WorldPickupItem.prefab, updates Assets/Prefabs/Player.prefab
    /// with HandAnchor, PlayerInventory, and SlapController, and wires all Sabotage,
    /// IT/Hacker, Backdoor Alarm, and Fire Extinguisher pickup objects in
    /// Assets/Scenes/AcrossTheHall.unity.
    /// </summary>
    public static class Milestone3SceneWiring
    {
        private const string ScenePath = "Assets/Scenes/AcrossTheHall.unity";
        private const string PrefabsDir = "Assets/Prefabs";
        private const string MaterialsDir = "Assets/Materials/Graybox";
        private const string PlayerPrefabPath = PrefabsDir + "/Player.prefab";
        private const string WorldPickupPrefabPath = PrefabsDir + "/WorldPickupItem.prefab";
        private const string WorldPickupMatPath = MaterialsDir + "/Mat_WorldPickup.mat";

        private const string SystemsRootName = "Milestone3Systems";
        private const string PickupsRootName = "Milestone3Pickups";

        [MenuItem("Rival Firms/Wire Milestone 3 Sabotage & IT")]
        public static string WireMilestone3()
        {
            // 1. Create or update WorldPickupItem.prefab
            GameObject worldPickupPrefab = CreateOrUpdateWorldPickupPrefab();

            // 2. Update Player.prefab with HandAnchor, PlayerInventory, and SlapController
            UpdatePlayerPrefab(worldPickupPrefab);

            // 3. Open AcrossTheHall.unity if not already active
            Scene scene = SceneManager.GetActiveScene();
            if (!string.Equals(scene.path, ScenePath, StringComparison.OrdinalIgnoreCase))
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            if (!scene.IsValid())
            {
                throw new InvalidOperationException($"Could not open scene at {ScenePath}");
            }

            // 4. Register WorldPickupItem.prefab in RivalFirmsNetworkManager.spawnPrefabs (deduplicated)
            RegisterSpawnPrefab(scene, worldPickupPrefab);

            // 5. Idempotently replace Milestone3Systems & Milestone3Pickups roots
            WireSystemsRoot(scene);

            // 6. Wire Firm A & Firm B sabotage/IT interactables
            int breakersWired = 0;
            int breakroomsWired = 0;
            int lockersWired = 0;
            int serverTerminalsWired = 0;

            WireFirmInteractables(
                scene,
                "FirmA_Office",
                "FirmA",
                FirmId.FirmA,
                -1f,
                ref breakersWired,
                ref breakroomsWired,
                ref lockersWired,
                ref serverTerminalsWired);

            WireFirmInteractables(
                scene,
                "FirmB_Office",
                "FirmB",
                FirmId.FirmB,
                +1f,
                ref breakersWired,
                ref breakroomsWired,
                ref lockersWired,
                ref serverTerminalsWired);

            // 7. Wire Backdoor Alarms on Maintenance Backdoors
            int backdoorsWired = WireBackdoorAlarms(scene);

            // 8. Spawn 2 Fire Extinguisher pickups in Firm A & Firm B Breakrooms
            int pickupsWired = WireBreakroomPickups(scene, worldPickupPrefab);

            // 9. Save scene & assets
            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
            if (!saved)
            {
                throw new InvalidOperationException($"Failed to save scene at {ScenePath}");
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string summary =
                $"Milestone 3 wired in {ScenePath}: " +
                $"WorldPickupItem.prefab created & registered, Player.prefab updated (HandAnchor, PlayerInventory, SlapController), " +
                $"1 {SystemsRootName} root (FirmSystemsManager, ITHackerUI, InventoryHud), " +
                $"{breakersWired} Breakers, {breakroomsWired} Breakrooms, {lockersWired} Lockers, " +
                $"{serverTerminalsWired} Server Terminals, {backdoorsWired} Backdoors, {pickupsWired} Pickups.";

            Debug.Log($"[Milestone3SceneWiring] {summary}");
            return summary;
        }

        // --------------------------------------------------------------------
        // 1. WorldPickupItem Prefab
        // --------------------------------------------------------------------

        private static GameObject CreateOrUpdateWorldPickupPrefab()
        {
            EnsureFolder("Assets", "Prefabs");
            EnsureFolder("Assets", "Materials");
            EnsureFolder("Assets/Materials", "Graybox");

            Material pickupMat = CreateOrLoadPickupMaterial();

            GameObject root = new GameObject("WorldPickupItem");
            try
            {
                root.AddComponent<NetworkIdentity>();
                WorldPickupItem pickupComp = root.AddComponent<WorldPickupItem>();

                BoxCollider triggerCol = root.AddComponent<BoxCollider>();
                triggerCol.isTrigger = true;
                triggerCol.center = Vector3.zero;
                triggerCol.size = new Vector3(0.45f, 0.45f, 0.45f);

                // Child visual Cube mesh (0.25, 0.25, 0.25, no collider) using URP Lit material
                GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
                visual.name = "Visual";
                visual.transform.SetParent(root.transform, false);
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f);

                Collider visualCol = visual.GetComponent<Collider>();
                if (visualCol != null)
                {
                    UnityEngine.Object.DestroyImmediate(visualCol);
                }

                Renderer visualRenderer = visual.GetComponent<Renderer>();
                if (visualRenderer != null && pickupMat != null)
                {
                    visualRenderer.sharedMaterial = pickupMat;
                }

                SerializedObject pickupSo = new SerializedObject(pickupComp);
                TrySetObjectRef(pickupSo, visualRenderer, "visualRenderer", "meshRenderer", "itemRenderer");
                pickupSo.ApplyModifiedPropertiesWithoutUndo();

                GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, WorldPickupPrefabPath);
                if (savedPrefab == null)
                {
                    throw new InvalidOperationException($"Failed to save prefab at {WorldPickupPrefabPath}");
                }

                EditorUtility.SetDirty(savedPrefab);
                return savedPrefab;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static Material CreateOrLoadPickupMaterial()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null)
            {
                throw new InvalidOperationException("Could not find 'Universal Render Pipeline/Lit' shader.");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(WorldPickupMatPath);
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, WorldPickupMatPath);
            }
            else
            {
                mat.shader = urpLit;
            }

            mat.SetColor("_BaseColor", Hex("#E0483E"));
            mat.SetFloat("_Metallic", 0.15f);
            mat.SetFloat("_Smoothness", 0.45f);
            mat.SetFloat("_Surface", 0f);
            mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_EMISSION");
            mat.renderQueue = (int)RenderQueue.Geometry;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // --------------------------------------------------------------------
        // 2. Player Prefab Update
        // --------------------------------------------------------------------

        private static void UpdatePlayerPrefab(GameObject worldPickupPrefab)
        {
            GameObject existingAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            if (existingAsset == null)
            {
                throw new InvalidOperationException($"Player prefab not found at {PlayerPrefabPath}");
            }

            GameObject playerRoot = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                Transform head = playerRoot.transform.Find("Head");
                if (head == null)
                {
                    GameObject headGo = new GameObject("Head");
                    head = headGo.transform;
                    head.SetParent(playerRoot.transform, false);
                    head.localPosition = new Vector3(0f, 1.65f, 0f);
                }

                Transform handAnchor = head.Find("HandAnchor");
                if (handAnchor == null)
                {
                    GameObject anchorGo = new GameObject("HandAnchor");
                    handAnchor = anchorGo.transform;
                    handAnchor.SetParent(head, false);
                }

                handAnchor.localPosition = new Vector3(0.34f, -0.24f, 0.55f);
                handAnchor.localRotation = Quaternion.identity;
                handAnchor.localScale = Vector3.one;

                PlayerInventory inventory = GetOrAddComponent<PlayerInventory>(playerRoot);
                SerializedObject invSo = new SerializedObject(inventory);
                TrySetObjectRef(invSo, handAnchor, "handAnchor", "heldItemAnchor", "itemAnchor");
                TrySetObjectRef(invSo, worldPickupPrefab, "worldPickupPrefab", "pickupPrefab");
                invSo.ApplyModifiedPropertiesWithoutUndo();

                GetOrAddComponent<SlapController>(playerRoot);

                PrefabUtility.SaveAsPrefabAsset(playerRoot, PlayerPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(playerRoot);
            }
        }

        // --------------------------------------------------------------------
        // 3. NetworkManager spawnPrefabs Registration
        // --------------------------------------------------------------------

        private static void RegisterSpawnPrefab(Scene scene, GameObject worldPickupPrefab)
        {
            RivalFirmsNetworkManager netMgr = FindComponentInScene<RivalFirmsNetworkManager>(scene);
            if (netMgr == null)
            {
                Debug.LogWarning("[Milestone3SceneWiring] Could not find RivalFirmsNetworkManager in scene.");
                return;
            }

            if (netMgr.spawnPrefabs == null)
            {
                netMgr.spawnPrefabs = new List<GameObject>();
            }

            // Deduplicate and remove nulls
            List<GameObject> cleaned = new List<GameObject>(netMgr.spawnPrefabs.Count + 1);
            bool alreadyRegistered = false;
            for (int i = 0; i < netMgr.spawnPrefabs.Count; i++)
            {
                GameObject entry = netMgr.spawnPrefabs[i];
                if (entry == null)
                {
                    continue;
                }

                if (cleaned.Contains(entry))
                {
                    continue;
                }

                cleaned.Add(entry);
                if (entry == worldPickupPrefab)
                {
                    alreadyRegistered = true;
                }
            }

            if (!alreadyRegistered && worldPickupPrefab != null)
            {
                cleaned.Add(worldPickupPrefab);
            }

            netMgr.spawnPrefabs = cleaned;
            EditorUtility.SetDirty(netMgr);
            EditorUtility.SetDirty(netMgr.gameObject);
        }

        // --------------------------------------------------------------------
        // 4. Milestone3Systems Root
        // --------------------------------------------------------------------

        private static void WireSystemsRoot(Scene scene)
        {
            DestroyRootIfExists(scene, SystemsRootName);

            GameObject systemsRoot = new GameObject(SystemsRootName);
            SceneManager.MoveGameObjectToScene(systemsRoot, scene);

            systemsRoot.AddComponent<NetworkIdentity>();
            systemsRoot.AddComponent<FirmSystemsManager>();
            systemsRoot.AddComponent<ITHackerUI>();
            systemsRoot.AddComponent<InventoryHud>();

            EditorUtility.SetDirty(systemsRoot);
        }

        // --------------------------------------------------------------------
        // 5. Per-Firm Interactables (Breakers, Breakrooms, Lockers, IT Terminals)
        // --------------------------------------------------------------------

        private static void WireFirmInteractables(
            Scene scene,
            string firmOfficeName,
            string firmPrefix,
            FirmId firmId,
            float side,
            ref int breakersWired,
            ref int breakroomsWired,
            ref int lockersWired,
            ref int serverTerminalsWired)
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

            // Collect firm overhead lights from Lighting root
            UnityEngine.Object[] firmLights = CollectFirmLights(scene, firmPrefix);

            // 1. Breaker Panel in Room_BreakerCloset
            Transform breakerCloset = firmRoot.Find("Room_BreakerCloset");
            if (breakerCloset != null)
            {
                Transform panelTf = breakerCloset.Find("BreakerPanel_Cabinet")
                    ?? FindChildContaining(breakerCloset, "BreakerPanel");
                if (panelTf != null)
                {
                    WireBreakerPanel(panelTf.gameObject, firmId, side, firmLights);
                    breakersWired++;
                }
                else
                {
                    Debug.LogWarning($"[Milestone3SceneWiring] Missing BreakerPanel_Cabinet under {firmOfficeName}/Room_BreakerCloset");
                }
            }
            else
            {
                Debug.LogWarning($"[Milestone3SceneWiring] Missing Room_BreakerCloset under {firmOfficeName}");
            }

            // 2. Breakroom Appliances in Room_Breakroom
            Transform breakroom = firmRoot.Find("Room_Breakroom");
            if (breakroom != null)
            {
                Transform applianceTf = breakroom.Find("Microwave")
                    ?? breakroom.Find("Toaster")
                    ?? breakroom.Find("Breakroom_Counter");
                if (applianceTf != null)
                {
                    WireBreakroomFire(applianceTf.gameObject, firmId);
                    breakroomsWired++;
                }
                else
                {
                    Debug.LogWarning($"[Milestone3SceneWiring] Missing Breakroom appliances under {firmOfficeName}/Room_Breakroom");
                }
            }
            else
            {
                Debug.LogWarning($"[Milestone3SceneWiring] Missing Room_Breakroom under {firmOfficeName}");
            }

            // 3. Saboteur Kit Locker in Room_BossGlassOffice
            Transform bossOffice = firmRoot.Find("Room_BossGlassOffice");
            if (bossOffice != null)
            {
                Transform lockerTf = bossOffice.Find("SaboteurKitLocker_Body")
                    ?? FindChildContaining(bossOffice, "SaboteurKitLocker");
                if (lockerTf != null)
                {
                    WireSaboteurLocker(lockerTf.gameObject, firmId);
                    lockersWired++;
                }
                else
                {
                    Debug.LogWarning($"[Milestone3SceneWiring] Missing SaboteurKitLocker_Body under {firmOfficeName}/Room_BossGlassOffice");
                }
            }
            else
            {
                Debug.LogWarning($"[Milestone3SceneWiring] Missing Room_BossGlassOffice under {firmOfficeName}");
            }

            // 4. IT / Hacker Server Terminal in Room_ServerAndMail (or Room_ServerMailRoom)
            Transform serverRoom = firmRoot.Find("Room_ServerAndMail") ?? firmRoot.Find("Room_ServerMailRoom");
            if (serverRoom != null)
            {
                Transform itTerminalTf = serverRoom.Find("IT_Terminal_Monitor")
                    ?? serverRoom.Find("IT_Terminal_Desk")
                    ?? FindChildContaining(serverRoom, "IT_Terminal");
                if (itTerminalTf != null)
                {
                    WireServerTerminal(itTerminalTf.gameObject, firmId);
                    serverTerminalsWired++;
                }
                else
                {
                    Debug.LogWarning($"[Milestone3SceneWiring] Missing IT_Terminal under {firmOfficeName}/{serverRoom.name}");
                }
            }
            else
            {
                Debug.LogWarning($"[Milestone3SceneWiring] Missing Room_ServerAndMail under {firmOfficeName}");
            }
        }

        private static UnityEngine.Object[] CollectFirmLights(Scene scene, string firmPrefix)
        {
            Transform lightsRoot = FindRootTransform(scene, "Lighting");
            if (lightsRoot == null)
            {
                Debug.LogWarning("[Milestone3SceneWiring] Missing 'Lighting' root in scene.");
                return Array.Empty<UnityEngine.Object>();
            }

            string token = $"Light_{firmPrefix}_";
            List<UnityEngine.Object> lights = new List<UnityEngine.Object>();
            Light[] allLights = lightsRoot.GetComponentsInChildren<Light>(true);
            for (int i = 0; i < allLights.Length; i++)
            {
                Light l = allLights[i];
                if (l != null && l.gameObject.name.StartsWith(token, StringComparison.OrdinalIgnoreCase))
                {
                    lights.Add(l);
                }
            }

            return lights.ToArray();
        }

        private static void WireBreakerPanel(GameObject panelGo, FirmId firmId, float side, UnityEngine.Object[] firmLights)
        {
            GetOrAddComponent<NetworkIdentity>(panelGo);

            // BreakerPanel_Cabinet has localScale (0.28, 1.35, 1.05).
            // Local size (4.2, 1.4, 1.5) gives generous ~1.18m x 1.89m x 1.58m trigger bounds proud of the wall.
            BoxCollider col = GetOrAddComponent<BoxCollider>(panelGo);
            col.isTrigger = true;
            col.center = new Vector3(-side * 0.5f, 0f, 0f);
            col.size = new Vector3(4.2f, 1.4f, 1.5f);

            BreakerPanelInteractable breaker = GetOrAddComponent<BreakerPanelInteractable>(panelGo);
            SerializedObject so = new SerializedObject(breaker);
            TrySetEnum(so, (int)firmId, "ownerFirm", "firmId");
            TrySetObjectRefArray(so, firmLights, "firmLights", "officeLights", "lights");
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(panelGo);
        }

        private static void WireBreakroomFire(GameObject applianceGo, FirmId firmId)
        {
            GetOrAddComponent<NetworkIdentity>(applianceGo);

            // Microwave has localScale (0.68, 0.44, 0.48) centered between CoffeeMachine and Toaster.
            // Local size (4.5, 2.2, 2.4) yields generous ~3.06m x 0.97m x 1.15m trigger bounds across the appliance counter.
            BoxCollider col = GetOrAddComponent<BoxCollider>(applianceGo);
            col.isTrigger = true;
            col.center = new Vector3(0f, 0.1f, -0.35f);
            col.size = new Vector3(4.5f, 2.2f, 2.4f);

            BreakroomFireInteractable fire = GetOrAddComponent<BreakroomFireInteractable>(applianceGo);
            SerializedObject so = new SerializedObject(fire);
            TrySetEnum(so, (int)firmId, "ownerFirm", "firmId");
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(applianceGo);
        }

        private static void WireSaboteurLocker(GameObject lockerGo, FirmId firmId)
        {
            GetOrAddComponent<NetworkIdentity>(lockerGo);

            // SaboteurKitLocker_Body has localScale (1.1, 2.10, 0.7).
            // Local size (1.4, 1.1, 1.8) gives generous ~1.54m x 2.31m x 1.26m trigger bounds.
            BoxCollider col = GetOrAddComponent<BoxCollider>(lockerGo);
            col.isTrigger = true;
            col.center = new Vector3(0f, 0f, 0.25f);
            col.size = new Vector3(1.4f, 1.1f, 1.8f);

            SaboteurLockerInteractable locker = GetOrAddComponent<SaboteurLockerInteractable>(lockerGo);
            SerializedObject so = new SerializedObject(locker);
            TrySetEnum(so, (int)firmId, "ownerFirm", "firmId");
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(lockerGo);
        }

        private static void WireServerTerminal(GameObject terminalGo, FirmId firmId)
        {
            GetOrAddComponent<NetworkIdentity>(terminalGo);

            // IT_Terminal_Monitor has localScale (0.95, 0.48, 0.08).
            // Local size (1.8, 2.4, 14.0) gives generous ~1.71m x 1.15m x 1.12m trigger bounds covering monitor & desk.
            BoxCollider col = GetOrAddComponent<BoxCollider>(terminalGo);
            col.isTrigger = true;
            col.center = new Vector3(0f, -0.25f, -1.5f);
            col.size = new Vector3(1.8f, 2.4f, 14.0f);

            ServerTerminalInteractable terminal = GetOrAddComponent<ServerTerminalInteractable>(terminalGo);
            SerializedObject so = new SerializedObject(terminal);
            TrySetEnum(so, (int)firmId, "ownerFirm", "firmId");
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(terminalGo);
        }

        // --------------------------------------------------------------------
        // 6. Backdoor Alarms
        // --------------------------------------------------------------------

        private static int WireBackdoorAlarms(Scene scene)
        {
            Transform doorsRoot = FindRootTransform(scene, "InteractiveDoors");
            if (doorsRoot == null)
            {
                Debug.LogWarning("[Milestone3SceneWiring] Missing 'InteractiveDoors' root in scene.");
                return 0;
            }

            int count = 0;
            if (WireSingleBackdoor(doorsRoot, "FirmA_MaintenanceBackdoor", FirmId.FirmA))
            {
                count++;
            }

            if (WireSingleBackdoor(doorsRoot, "FirmB_MaintenanceBackdoor", FirmId.FirmB))
            {
                count++;
            }

            return count;
        }

        private static bool WireSingleBackdoor(Transform doorsRoot, string doorName, FirmId firmId)
        {
            Transform doorTf = doorsRoot.Find(doorName);
            if (doorTf == null)
            {
                Debug.LogWarning($"[Milestone3SceneWiring] Missing {doorName} under InteractiveDoors.");
                return false;
            }

            OfficeDoor door = doorTf.GetComponent<OfficeDoor>();
            if (door == null)
            {
                Debug.LogWarning($"[Milestone3SceneWiring] {doorName} has no OfficeDoor component.");
                return false;
            }

            SerializedObject so = new SerializedObject(door);
            TrySetEnum(so, (int)firmId, "backdoorAlarmFirm");
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(door);
            EditorUtility.SetDirty(doorTf.gameObject);
            return true;
        }

        // --------------------------------------------------------------------
        // 7. Breakroom Fire Extinguisher Pickups
        // --------------------------------------------------------------------

        private static int WireBreakroomPickups(Scene scene, GameObject worldPickupPrefab)
        {
            DestroyRootIfExists(scene, PickupsRootName);

            GameObject pickupsRoot = new GameObject(PickupsRootName);
            SceneManager.MoveGameObjectToScene(pickupsRoot, scene);

            int count = 0;

            // Place cleanly on top of each firm's Breakroom_Table (top surface y = 0.78m, center at side * 10.8, z = 6.6)
            // so pickups are immediately visible on entry and do not overlap the counter fire trigger.
            if (SpawnFireExtinguisherPickup(pickupsRoot.transform, worldPickupPrefab, "FireExtinguisher_FirmA", new Vector3(-10.8f, 0.94f, 6.6f)))
            {
                count++;
            }

            if (SpawnFireExtinguisherPickup(pickupsRoot.transform, worldPickupPrefab, "FireExtinguisher_FirmB", new Vector3(10.8f, 0.94f, 6.6f)))
            {
                count++;
            }

            EditorUtility.SetDirty(pickupsRoot);
            return count;
        }

        private static bool SpawnFireExtinguisherPickup(
            Transform parent,
            GameObject worldPickupPrefab,
            string instanceName,
            Vector3 worldPos)
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(worldPickupPrefab, parent);
            if (instance == null)
            {
                Debug.LogWarning($"[Milestone3SceneWiring] Failed to instantiate {instanceName} from {WorldPickupPrefabPath}.");
                return false;
            }

            instance.name = instanceName;
            instance.transform.position = worldPos;
            instance.transform.rotation = Quaternion.identity;

            WorldPickupItem pickup = instance.GetComponent<WorldPickupItem>();
            if (pickup != null)
            {
                SerializedObject so = new SerializedObject(pickup);
                TrySetEnum(so, (int)ItemType.FireExtinguisher, "itemType");
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(pickup);
            }

            EditorUtility.SetDirty(instance);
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

        private static T FindComponentInScene<T>(Scene scene) where T : Component
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] == null) continue;
                T found = roots[i].GetComponentInChildren<T>(true);
                if (found != null)
                {
                    return found;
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

        private static void EnsureFolder(string parent, string child)
        {
            string fullPath = $"{parent}/{child}";
            if (!AssetDatabase.IsValidFolder(fullPath))
            {
                AssetDatabase.CreateFolder(parent, child);
            }
        }

        private static void TrySetEnum(SerializedObject so, int enumIntValue, params string[] fieldNames)
        {
            foreach (string field in fieldNames)
            {
                SerializedProperty prop = so.FindProperty(field);
                if (prop != null && prop.propertyType == SerializedPropertyType.Enum)
                {
                    prop.intValue = enumIntValue;
                    return;
                }
            }
        }

        private static void TrySetObjectRef(SerializedObject so, UnityEngine.Object value, params string[] fieldNames)
        {
            if (value == null) return;
            foreach (string field in fieldNames)
            {
                SerializedProperty prop = so.FindProperty(field);
                if (prop != null && prop.propertyType == SerializedPropertyType.ObjectReference)
                {
                    prop.objectReferenceValue = value;
                    return;
                }
            }
        }

        private static void TrySetObjectRefArray(SerializedObject so, UnityEngine.Object[] items, params string[] fieldNames)
        {
            foreach (string field in fieldNames)
            {
                SerializedProperty prop = so.FindProperty(field);
                if (prop != null && prop.isArray)
                {
                    prop.arraySize = items.Length;
                    for (int i = 0; i < items.Length; i++)
                    {
                        prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
                    }
                    return;
                }
            }
        }

        private static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.white;
        }
    }
}
