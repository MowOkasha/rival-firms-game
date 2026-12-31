using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace RivalFirms.Editor
{
    /// <summary>
    /// Replaces EVERY MVP graybox primitive visual in AcrossTheHall.unity, Player.prefab,
    /// and WorldPickupItem.prefab with Blender-authored FBX assets following docs/ART_BIBLE.md:
    ///   - Firm A: JK Morgan (Legacy Corporate — Dale & Dawson style)
    ///   - Firm B: Coldman Snacks (Modern Quant Trading Floor — Jane Street in Dale & Dawson low-poly style)
    ///   - Shared Neutral Lobby & Maintenance Corridor
    /// Preserves all NetworkIdentity, OfficeDoor, BossBlinds, colliders, spawn points, and interactables.
    /// </summary>
    public static class ArtDirectionUpgradeBuilder
    {
        private const string ScenePath = "Assets/Scenes/AcrossTheHall.unity";
        private const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";
        private const string PickupPrefabPath = "Assets/Prefabs/WorldPickupItem.prefab";
        private const string ArtMaterialsDir = "Assets/Materials/ArtDirection";

        private const string JmkDir = "Assets/Models/JKMorgan";
        private const string CsnDir = "Assets/Models/ColdmanSnacks";
        private const string ShdDir = "Assets/Models/Shared";

        private const string ArtVisualContainerName = "__ArtDirectionVisuals";

        [MenuItem("Rival Firms/Apply Art Direction (JK Morgan vs Coldman Snacks)")]
        public static void ApplyArtDirection()
        {
            EnsureFolders();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            ConfigureModelImporters();
            var mats = CreateOrUpdateArtMaterials();

            UpgradePlayerPrefab();
            UpgradePickupPrefab();
            UpgradeAcrossTheHallScene(mats);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[ArtDirectionUpgradeBuilder] Successfully replaced all MVP graybox assets with JK Morgan & Coldman Snacks Blender art direction.");
        }

        private static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Materials"))
                AssetDatabase.CreateFolder("Assets", "Materials");
            if (!AssetDatabase.IsValidFolder(ArtMaterialsDir))
                AssetDatabase.CreateFolder("Assets/Materials", "ArtDirection");
        }

        private static void ConfigureModelImporters()
        {
            string[] folders = { JmkDir, CsnDir, ShdDir };
            string[] guids = AssetDatabase.FindAssets("t:Model", folders);
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is ModelImporter importer)
                {
                    bool changed = false;
                    if (importer.materialImportMode != ModelImporterMaterialImportMode.ImportStandard)
                    {
                        importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                        changed = true;
                    }
                    if (importer.materialLocation != ModelImporterMaterialLocation.InPrefab)
                    {
                        importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
                        changed = true;
                    }
                    if (!importer.importBlendShapes)
                    {
                        importer.importBlendShapes = false;
                    }
                    if (changed)
                    {
                        importer.SaveAndReimport();
                    }
                }
            }
        }

        private struct ArtMaterials
        {
            // JK Morgan (Firm A)
            public Material JmkCarpet;
            public Material JmkWallTaupe;
            public Material JmkWallSage;
            public Material JmkCobaltAccent;
            public Material JmkCeilingGrid;

            // Coldman Snacks (Firm B)
            public Material CsnCarpet;
            public Material CsnWallWhite;
            public Material CsnPaleOakAccent;
            public Material CsnCeilingWhite;
            public Material CsnGlass;

            // Shared
            public Material NeutralFloor;
            public Material NeutralWall;
            public Material MaintFloor;
            public Material MaintWall;
        }

        private static ArtMaterials CreateOrUpdateArtMaterials()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null)
                throw new InvalidOperationException("Could not find 'Universal Render Pipeline/Lit' shader.");

            return new ArtMaterials
            {
                // Firm A — JK Morgan (Legacy Corporate)
                JmkCarpet = CreateLitMat(urpLit, "MAT_Env_JMK_Carpet", Hex("#262932"), 0.0f, 0.06f),
                JmkWallTaupe = CreateLitMat(urpLit, "MAT_Env_JMK_WallTaupe", Hex("#9E9382"), 0.0f, 0.15f),
                JmkWallSage = CreateLitMat(urpLit, "MAT_Env_JMK_WallSage", Hex("#55685E"), 0.0f, 0.18f),
                JmkCobaltAccent = CreateLitMat(urpLit, "MAT_Env_JMK_CobaltAccent", Hex("#263B8C"), 0.05f, 0.40f),
                JmkCeilingGrid = CreateLitMat(urpLit, "MAT_Env_JMK_CeilingGrid", Hex("#36393F"), 0.05f, 0.20f),

                // Firm B — Coldman Snacks (Modern Quant Floor)
                CsnCarpet = CreateLitMat(urpLit, "MAT_Env_CSN_Carpet", Hex("#2E3239"), 0.0f, 0.08f),
                CsnWallWhite = CreateLitMat(urpLit, "MAT_Env_CSN_WallWhite", Hex("#F0F2F5"), 0.0f, 0.28f),
                CsnPaleOakAccent = CreateLitMat(urpLit, "MAT_Env_CSN_PaleOak", Hex("#D2B892"), 0.0f, 0.38f),
                CsnCeilingWhite = CreateLitMat(urpLit, "MAT_Env_CSN_CeilingWhite", Hex("#F5F7FA"), 0.0f, 0.20f),
                CsnGlass = CreateGlassMat(urpLit, "MAT_Env_CSN_Glass", new Color(0.86f, 0.94f, 0.98f, 0.22f)),

                // Shared Neutral & Maintenance
                NeutralFloor = CreateLitMat(urpLit, "MAT_Env_SHD_NeutralFloor", Hex("#E4D8C4"), 0.0f, 0.35f),
                NeutralWall = CreateLitMat(urpLit, "MAT_Env_SHD_NeutralWall", Hex("#EFE6D5"), 0.0f, 0.20f),
                MaintFloor = CreateLitMat(urpLit, "MAT_Env_SHD_MaintFloor", Hex("#2E3238"), 0.05f, 0.22f),
                MaintWall = CreateLitMat(urpLit, "MAT_Env_SHD_MaintWall", Hex("#3F444C"), 0.05f, 0.18f),
            };
        }

        // --------------------------------------------------------------------
        // 1. Player.prefab Upgrade (JK Morgan Suited vs Coldman Snacks Quant)
        // --------------------------------------------------------------------

        private static void UpgradePlayerPrefab()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            if (root == null)
            {
                Debug.LogWarning($"[ArtDirectionUpgradeBuilder] Could not load {PlayerPrefabPath}");
                return;
            }

            try
            {
                // Disable old graybox primitives
                DisablePrimitiveRenderer(root.transform.Find("Body"));
                DisablePrimitiveRenderer(root.transform.Find("BadgeTorso"));
                Transform head = root.transform.Find("Head");
                if (head != null)
                {
                    DisablePrimitiveRenderer(head.Find("HeadVisual"));
                    DisablePrimitiveRenderer(head.Find("Visor"));
                }

                // Remove any previous upgraded character container
                DestroyChildIfExists(root.transform, "CharacterVisuals_ArtDirection");

                GameObject charContainer = new GameObject("CharacterVisuals_ArtDirection");
                charContainer.transform.SetParent(root.transform, false);

                GameObject jmkChar = InstantiateModel($"{JmkDir}/JMK_CharacterSuited.fbx", "JMK_CharacterSuited", charContainer.transform, Vector3.zero, Quaternion.identity);
                GameObject csnChar = InstantiateModel($"{CsnDir}/CSN_CharacterQuant.fbx", "CSN_CharacterQuant", charContainer.transform, Vector3.zero, Quaternion.identity);

                if (csnChar != null)
                {
                    csnChar.SetActive(false);
                }

                // Wire firmAVisualRoot and firmBVisualRoot on NetworkedPlayerController
                NetworkedPlayerController controller = root.GetComponent<NetworkedPlayerController>();
                if (controller != null)
                {
                    SerializedObject so = new SerializedObject(controller);
                    var propA = so.FindProperty("firmAVisualRoot");
                    var propB = so.FindProperty("firmBVisualRoot");
                    if (propA != null && jmkChar != null) propA.objectReferenceValue = jmkChar;
                    if (propB != null && csnChar != null) propB.objectReferenceValue = csnChar;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }

                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
                Debug.Log("[ArtDirectionUpgradeBuilder] Upgraded Player.prefab with JMK_CharacterSuited & CSN_CharacterQuant.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // --------------------------------------------------------------------
        // 2. WorldPickupItem.prefab Upgrade
        // --------------------------------------------------------------------

        private static void UpgradePickupPrefab()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PickupPrefabPath);
            if (root == null) return;

            try
            {
                // Disable default cube MeshRenderer on root if present
                MeshRenderer rootMr = root.GetComponent<MeshRenderer>();
                if (rootMr != null) rootMr.enabled = false;

                DestroyChildIfExists(root.transform, "PickupVisual_ArtDirection");
                GameObject vis = InstantiateModel($"{ShdDir}/SHD_PickupBriefcase.fbx", "PickupVisual_ArtDirection", root.transform, new Vector3(0f, -0.15f, 0f), Quaternion.identity);
                if (vis != null)
                {
                    StripColliders(vis);
                }

                PrefabUtility.SaveAsPrefabAsset(root, PickupPrefabPath);
                Debug.Log("[ArtDirectionUpgradeBuilder] Upgraded WorldPickupItem.prefab with SHD_PickupBriefcase.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // --------------------------------------------------------------------
        // 3. AcrossTheHall.unity Scene Upgrade
        // --------------------------------------------------------------------

        private static void UpgradeAcrossTheHallScene(ArtMaterials mats)
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
                throw new InvalidOperationException($"Could not open scene at {ScenePath}");

            GameObject envGo = FindRoot(scene, "Environment");
            GameObject doorsGo = FindRoot(scene, "InteractiveDoors");
            GameObject lightsGo = FindRoot(scene, "Lighting");

            if (envGo == null)
                throw new InvalidOperationException("Environment root not found in AcrossTheHall.unity");

            Transform envRoot = envGo.transform;

            // Remove previous art container so this script is 100% idempotent
            DestroyChildIfExists(envRoot, ArtVisualContainerName);
            Transform artRoot = new GameObject(ArtVisualContainerName).transform;
            artRoot.SetParent(envRoot, false);

            // Upgrade each wing
            Transform neutralZone = envRoot.Find("SharedNeutralZone");
            if (neutralZone != null)
                UpgradeSharedNeutralZone(neutralZone, artRoot, mats);

            Transform firmA = envRoot.Find("FirmA_Office");
            if (firmA != null)
                UpgradeJKMorganOffice(firmA, artRoot, mats);

            Transform firmB = envRoot.Find("FirmB_Office");
            if (firmB != null)
                UpgradeColdmanSnacksOffice(firmB, artRoot, mats);

            Transform maint = envRoot.Find("MaintenanceCorridor");
            if (maint != null)
                UpgradeMaintenanceCorridor(maint, artRoot, mats);

            if (doorsGo != null)
                UpgradeInteractiveDoors(doorsGo.transform);

            if (lightsGo != null)
                UpgradeLighting(lightsGo.transform);

            // Update Ambient Lighting for balanced contrast between moody JK Morgan and bright Coldman Snacks
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("#9FB6CE");
            RenderSettings.ambientEquatorColor = Hex("#8C8A84");
            RenderSettings.ambientGroundColor = Hex("#3A3530");

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException($"Failed to save {ScenePath}");

            Debug.Log("[ArtDirectionUpgradeBuilder] Saved upgraded AcrossTheHall.unity.");
        }

        // --------------------------------------------------------------------
        // Shared Neutral Zone (Lobby & Skyline Café)
        // --------------------------------------------------------------------

        private static void UpgradeSharedNeutralZone(Transform zone, Transform artRoot, ArtMaterials mats)
        {
            Transform shdArt = new GameObject("Art_SharedNeutralZone").transform;
            shdArt.SetParent(artRoot, false);

            SetMaterialIfExists(zone.Find("Neutral_Floor"), mats.NeutralFloor);
            SetMaterialIfExists(zone.Find("Neutral_FrontWall"), mats.NeutralWall);
            SetMaterialIfExists(zone.Find("Neutral_BackWall"), mats.NeutralWall);

            // Elevators
            Transform elevators = zone.Find("Elevators");
            if (elevators != null)
            {
                float[] xs = { -3.4f, 0f, 3.4f };
                for (int i = 0; i < xs.Length; i++)
                {
                    DisablePrimitiveRenderer(elevators.Find($"ElevatorFrame_{i + 1}"));
                    DisablePrimitiveRenderer(elevators.Find($"ElevatorDoors_{i + 1}"));
                    DisablePrimitiveRenderer(elevators.Find($"ElevatorIndicator_{i + 1}"));
                    InstantiateModelNoCol($"{ShdDir}/SHD_ElevatorFrame.fbx", $"SHD_Elevator_{i + 1}", shdArt,
                        new Vector3(xs[i], 0f, -9.80f), Quaternion.Euler(0f, 180f, 0f));
                }
            }

            // Main Lobby Reception & Benches
            Transform lobby = zone.Find("MainLobby");
            if (lobby != null)
            {
                DisablePrimitiveRenderer(lobby.Find("ReceptionDesk"));
                DisablePrimitiveRenderer(lobby.Find("ReceptionTop"));
                DisablePrimitiveRenderer(lobby.Find("ReceptionMonitor"));
                InstantiateModelNoCol($"{ShdDir}/SHD_ReceptionDesk.fbx", "SHD_ReceptionDesk", shdArt,
                    new Vector3(0f, 0f, -5.6f), Quaternion.Euler(0f, 180f, 0f));

                DisablePrimitiveRenderer(lobby.Find("LobbyBench_W"));
                DisablePrimitiveRenderer(lobby.Find("LobbyBench_E"));
                InstantiateModelNoCol($"{ShdDir}/SHD_LobbyBench.fbx", "SHD_LobbyBench_W", shdArt,
                    new Vector3(-4.5f, 0f, -6.5f), Quaternion.identity);
                InstantiateModelNoCol($"{ShdDir}/SHD_LobbyBench.fbx", "SHD_LobbyBench_E", shdArt,
                    new Vector3(4.5f, 0f, -6.5f), Quaternion.identity);
            }

            // Skyline Café
            Transform cafe = zone.Find("CoffeeShop_Cafe");
            if (cafe != null)
            {
                DisablePrimitiveRenderer(cafe.Find("CafeCounter"));
                DisablePrimitiveRenderer(cafe.Find("CafeCounterTop"));
                DisablePrimitiveRenderer(cafe.Find("CafeEspressoMachine"));
                DisablePrimitiveRenderer(cafe.Find("CafePastryCase"));
                InstantiateModelNoCol($"{ShdDir}/SHD_CafeCounter.fbx", "SHD_CafeCounter", shdArt,
                    new Vector3(0f, 0f, 7.6f), Quaternion.identity);

                Vector3[] tablePositions =
                {
                    new Vector3(-3.6f, 0f, 4.4f),
                    new Vector3(3.6f, 0f, 4.4f),
                    new Vector3(-3.6f, 0f, 1.6f),
                    new Vector3(3.6f, 0f, 1.6f)
                };
                for (int i = 0; i < tablePositions.Length; i++)
                {
                    Transform t = cafe.Find($"CafeTable_{i + 1}");
                    DisableAllChildRenderers(t);
                    InstantiateModelNoCol($"{ShdDir}/SHD_CafeTableSet.fbx", $"SHD_CafeTable_{i + 1}", shdArt,
                        tablePositions[i], Quaternion.identity);
                }
            }
        }

        // --------------------------------------------------------------------
        // Firm A: JK MORGAN (Legacy Corporate — West Wing, side = -1)
        // --------------------------------------------------------------------

        private static void UpgradeJKMorganOffice(Transform firmRoot, Transform artRoot, ArtMaterials mats)
        {
            const float side = -1f;
            Transform jmkArt = new GameObject("Art_JKMorgan_FirmA").transform;
            jmkArt.SetParent(artRoot, false);

            // Architectural materials
            SetMaterialIfExists(firmRoot.Find("FirmA_Floor"), mats.JmkCarpet);
            SetMaterialIfExists(firmRoot.Find("FirmA_Ceiling"), mats.JmkCeilingGrid);
            SetMaterialIfExists(firmRoot.Find("FirmA_EntranceSignBar"), mats.JmkCobaltAccent);
            UpdateTextMesh(firmRoot.Find("FirmA_EntranceLabel"), "JK MORGAN");

            foreach (Transform child in firmRoot)
            {
                string n = child.name;
                if (n.Contains("Wall") || n.Contains("Partition") || n.Contains("Header"))
                {
                    bool isBossWall = n.Contains("Boss");
                    SetMaterialIfExists(child, isBossWall ? mats.JmkWallSage : mats.JmkWallTaupe);
                }
                else if (n.Contains("Kick"))
                {
                    SetMaterialIfExists(child, mats.JmkCobaltAccent);
                }
            }

            // Drop-Ceiling Fluorescent Grid Tiles across JK Morgan (X: -26..-8, Z: -9..+9)
            Transform ceilingRoot = new GameObject("JMK_DropCeilingGrid").transform;
            ceilingRoot.SetParent(jmkArt, false);
            for (float x = -25f; x <= -9f; x += 4.0f)
            {
                for (float z = -8f; z <= 8f; z += 4.0f)
                {
                    InstantiateModelNoCol($"{JmkDir}/JMK_DropCeilingTile.fbx", $"JMK_CeilingTile_{x}_{z}",
                        ceilingRoot, new Vector3(x, 3.68f, z), Quaternion.identity);
                }
            }

            // 1. Trading Floor (Cubicle Desks, CRTs, Swivel Chairs, Dividers, Bookshelves, Whiteboard, Plants)
            Transform trading = firmRoot.Find("Room_TradingFloor");
            if (trading != null)
            {
                Vector3[] deskCoords =
                {
                    new Vector3(side * 11.0f, 0f, -5.5f),
                    new Vector3(side * 15.5f, 0f, -5.5f),
                    new Vector3(side * 11.0f, 0f, -0.5f),
                    new Vector3(side * 15.5f, 0f, -0.5f)
                };
                for (int i = 0; i < deskCoords.Length; i++)
                {
                    Transform deskTf = trading.Find($"AnalystDesk_{i + 1}");
                    DisableAllChildRenderers(deskTf);

                    Vector3 p = deskCoords[i];
                    InstantiateModelNoCol($"{JmkDir}/JMK_CubicleDesk.fbx", $"JMK_Desk_{i + 1}", jmkArt, p, Quaternion.identity);
                    InstantiateModelNoCol($"{JmkDir}/JMK_CRTWorkstation.fbx", $"JMK_CRT_{i + 1}", jmkArt, p + new Vector3(0f, 0.76f, -0.10f), Quaternion.identity);
                    InstantiateModelNoCol($"{JmkDir}/JMK_SwivelChair.fbx", $"JMK_Chair_{i + 1}", jmkArt, p + new Vector3(0f, 0f, 0.72f), Quaternion.Euler(0f, 180f, 0f));
                    InstantiateModelNoCol($"{JmkDir}/JMK_CubicleDivider.fbx", $"JMK_Divider_{i + 1}", jmkArt, p + new Vector3(0f, 0f, -0.48f), Quaternion.identity);
                    InstantiateModelNoCol($"{ShdDir}/SHD_TrashBin.fbx", $"JMK_Trash_{i + 1}", jmkArt, p + new Vector3(0.96f, 0f, 0.12f), Quaternion.identity);
                }

                // Perimeter Bookshelves, Whiteboard, Potted Plants
                InstantiateModelNoCol($"{JmkDir}/JMK_WoodBookshelf.fbx", "JMK_Bookshelf_1", jmkArt, new Vector3(-7.45f, 0f, 1.5f), Quaternion.Euler(0f, -90f, 0f));
                InstantiateModelNoCol($"{JmkDir}/JMK_WoodBookshelf.fbx", "JMK_Bookshelf_2", jmkArt, new Vector3(-17.8f, 0f, 3.65f), Quaternion.Euler(0f, 180f, 0f));
                InstantiateModelNoCol($"{JmkDir}/JMK_Whiteboard.fbx", "JMK_Whiteboard", jmkArt, new Vector3(-13.5f, 1.95f, 3.84f), Quaternion.Euler(0f, 180f, 0f));
                InstantiateModelNoCol($"{JmkDir}/JMK_PottedPlant.fbx", "JMK_Plant_1", jmkArt, new Vector3(-7.8f, 0f, -8.8f), Quaternion.identity);
                InstantiateModelNoCol($"{JmkDir}/JMK_PottedPlant.fbx", "JMK_Plant_2", jmkArt, new Vector3(-18.2f, 0f, -8.8f), Quaternion.identity);
            }

            // 2. Boss's Glass Office (Mahogany Exec Desk, Leather Couch, Bookshelf, Plant)
            Transform boss = firmRoot.Find("Room_BossGlassOffice");
            if (boss != null)
            {
                DisablePrimitiveRenderer(boss.Find("MainBuySellTerminal_Desk"));
                DisablePrimitiveRenderer(boss.Find("MainBuySellTerminal_Screen"));
                DisablePrimitiveRenderer(boss.Find("BossChair"));
                DisablePrimitiveRenderer(boss.Find("SecurityMonitor_Stand"));
                DisablePrimitiveRenderer(boss.Find("SecurityMonitor_Screens"));

                Vector3 deskPos = new Vector3(side * 23.5f, 0f, -6.2f);
                InstantiateModelNoCol($"{JmkDir}/JMK_ExecDesk.fbx", "JMK_BossExecDesk", jmkArt, deskPos, Quaternion.Euler(0f, -90f, 0f));
                InstantiateModelNoCol($"{JmkDir}/JMK_SwivelChair.fbx", "JMK_BossChair", jmkArt, deskPos + new Vector3(side * 1.15f, 0f, 0f), Quaternion.Euler(0f, 90f, 0f));
                InstantiateModelNoCol($"{JmkDir}/JMK_LeatherCouch.fbx", "JMK_BossCouch", jmkArt, new Vector3(side * 22.8f, 0f, -9.2f), Quaternion.identity);
                InstantiateModelNoCol($"{JmkDir}/JMK_CRTWorkstation.fbx", "JMK_BossSecRig", jmkArt, new Vector3(side * 25.8f, 0.76f, -3.2f), Quaternion.Euler(0f, 90f, 0f));
                InstantiateModelNoCol($"{JmkDir}/JMK_CubicleDesk.fbx", "JMK_BossSecDesk", jmkArt, new Vector3(side * 25.8f, 0f, -3.2f), Quaternion.Euler(0f, 90f, 0f));
                InstantiateModelNoCol($"{JmkDir}/JMK_PottedPlant.fbx", "JMK_BossPlant", jmkArt, new Vector3(side * 26.2f, 0f, -8.8f), Quaternion.identity);
            }

            // 3. Printer & Records Corner
            Transform printer = firmRoot.Find("Room_PrinterAndRecords");
            if (printer != null)
            {
                DisablePrimitiveRenderer(printer.Find("Printer_Base"));
                DisablePrimitiveRenderer(printer.Find("Printer_ScannerTop"));
                DisablePrimitiveRenderer(printer.Find("Printer_StatusLED"));
                DisablePrimitiveRenderer(printer.Find("FilingCabinet_1"));
                DisablePrimitiveRenderer(printer.Find("FilingCabinet_2"));
                DisablePrimitiveRenderer(printer.Find("FilingCabinet_3"));

                InstantiateModelNoCol($"{JmkDir}/JMK_LegacyPrinter.fbx", "JMK_Printer", jmkArt, new Vector3(side * 25.5f, 0f, 1.0f), Quaternion.Euler(0f, 90f, 0f));
                InstantiateModelNoCol($"{JmkDir}/JMK_FilingCabinet.fbx", "JMK_Filing_1", jmkArt, new Vector3(side * 26.2f, 0f, -1.0f), Quaternion.Euler(0f, 90f, 0f));
                InstantiateModelNoCol($"{JmkDir}/JMK_FilingCabinet.fbx", "JMK_Filing_2", jmkArt, new Vector3(side * 26.2f, 0f, 2.7f), Quaternion.Euler(0f, 90f, 0f));
                InstantiateModelNoCol($"{JmkDir}/JMK_FilingCabinet.fbx", "JMK_Filing_3", jmkArt, new Vector3(side * 22.0f, 0f, -1.35f), Quaternion.identity);
            }

            // 4. Breakroom
            Transform breakroom = firmRoot.Find("Room_Breakroom");
            if (breakroom != null)
            {
                DisablePrimitiveRenderer(breakroom.Find("Breakroom_Counter"));
                DisablePrimitiveRenderer(breakroom.Find("CoffeeMachine"));
                DisablePrimitiveRenderer(breakroom.Find("Microwave"));
                DisablePrimitiveRenderer(breakroom.Find("Toaster"));
                DisablePrimitiveRenderer(breakroom.Find("Watercooler_Base"));
                DisablePrimitiveRenderer(breakroom.Find("Watercooler_Jug"));
                DisableAllChildRenderers(breakroom.Find("Breakroom_Table"));

                InstantiateModelNoCol($"{JmkDir}/JMK_BreakroomSet.fbx", "JMK_BreakroomSet", jmkArt, new Vector3(side * 10.5f, 0f, 9.25f), Quaternion.Euler(0f, 180f, 0f));
                InstantiateModelNoCol($"{ShdDir}/SHD_CafeTableSet.fbx", "JMK_BreakroomTable", jmkArt, new Vector3(side * 10.8f, 0f, 6.6f), Quaternion.identity);
            }

            // 5. Server & Mail Room
            Transform server = firmRoot.Find("Room_ServerAndMail");
            if (server != null)
            {
                float[] rackXs = { 15.5f, 17.5f, 19.5f };
                for (int i = 0; i < rackXs.Length; i++)
                {
                    DisablePrimitiveRenderer(server.Find($"ServerRack_{i + 1}"));
                    DisablePrimitiveRenderer(server.Find($"ServerRack_LED_{i + 1}"));
                    InstantiateModelNoCol($"{JmkDir}/JMK_ServerRack.fbx", $"JMK_ServerRack_{i + 1}", jmkArt,
                        new Vector3(side * rackXs[i], 0f, 9.15f), Quaternion.Euler(0f, 180f, 0f));
                }
                DisablePrimitiveRenderer(server.Find("IT_Terminal_Desk"));
                DisablePrimitiveRenderer(server.Find("IT_Terminal_Monitor"));
                DisablePrimitiveRenderer(server.Find("MailSortingShelf"));

                InstantiateModelNoCol($"{JmkDir}/JMK_CubicleDesk.fbx", "JMK_ITDesk", jmkArt, new Vector3(side * 15.8f, 0f, 6.3f), Quaternion.Euler(0f, 180f, 0f));
                InstantiateModelNoCol($"{JmkDir}/JMK_CRTWorkstation.fbx", "JMK_ITCRT", jmkArt, new Vector3(side * 15.8f, 0.76f, 6.45f), Quaternion.Euler(0f, 180f, 0f));
                InstantiateModelNoCol($"{JmkDir}/JMK_WoodBookshelf.fbx", "JMK_MailShelf", jmkArt, new Vector3(side * 19.8f, 0f, 5.2f), Quaternion.identity);
            }

            // 6. Breaker Closet
            Transform breaker = firmRoot.Find("Room_BreakerCloset");
            if (breaker != null)
            {
                DisablePrimitiveRenderer(breaker.Find("BreakerPanel_Cabinet"));
                DisablePrimitiveRenderer(breaker.Find("BreakerPanel_WarningLight"));
                DisablePrimitiveRenderer(breaker.Find("BreakerPanel_MainSwitch"));
                DisablePrimitiveRenderer(breaker.Find("UtilityShelving"));

                InstantiateModelNoCol($"{JmkDir}/JMK_BreakerPanel.fbx", "JMK_BreakerPanel", jmkArt, new Vector3(side * 26.82f, 1.45f, 7.0f), Quaternion.Euler(0f, 90f, 0f));
                InstantiateModelNoCol($"{JmkDir}/JMK_FilingCabinet.fbx", "JMK_UtilityCabinet", jmkArt, new Vector3(side * 26.2f, 0f, 4.9f), Quaternion.Euler(0f, 90f, 0f));
            }
        }

        // --------------------------------------------------------------------
        // Firm B: COLDMAN SNACKS (Modern Quant Floor — East Wing, side = +1)
        // --------------------------------------------------------------------

        private static void UpgradeColdmanSnacksOffice(Transform firmRoot, Transform artRoot, ArtMaterials mats)
        {
            const float side = +1f;
            Transform csnArt = new GameObject("Art_ColdmanSnacks_FirmB").transform;
            csnArt.SetParent(artRoot, false);

            // Architectural materials (crisp matte white + charcoal quant carpet + pale oak accents)
            SetMaterialIfExists(firmRoot.Find("FirmB_Floor"), mats.CsnCarpet);
            SetMaterialIfExists(firmRoot.Find("FirmB_Ceiling"), mats.CsnCeilingWhite);
            SetMaterialIfExists(firmRoot.Find("FirmB_EntranceSignBar"), mats.CsnPaleOakAccent);
            UpdateTextMesh(firmRoot.Find("FirmB_EntranceLabel"), "COLDMAN SNACKS");

            foreach (Transform child in firmRoot)
            {
                string n = child.name;
                if (n.Contains("Wall") || n.Contains("Partition") || n.Contains("Header"))
                {
                    SetMaterialIfExists(child, mats.CsnWallWhite);
                }
                else if (n.Contains("Kick"))
                {
                    SetMaterialIfExists(child, mats.CsnPaleOakAccent);
                }
                else if (n.Contains("Pane"))
                {
                    SetMaterialIfExists(child, mats.CsnGlass);
                }
            }

            // Signature White Linear Acoustic LED Ceiling Coffers across Coldman Snacks
            Transform ceilingRoot = new GameObject("CSN_LinearCeilingGrid").transform;
            ceilingRoot.SetParent(csnArt, false);
            for (float x = 9f; x <= 25f; x += 4.0f)
            {
                for (float z = -8f; z <= 8f; z += 4.0f)
                {
                    InstantiateModelNoCol($"{CsnDir}/CSN_LinearCeilingCoffer.fbx", $"CSN_Coffer_{x}_{z}",
                        ceilingRoot, new Vector3(x, 3.60f, z), Quaternion.identity);
                }
            }

            // Signature Jane-Street Cantilevered Pale-Oak Mezzanine Facade along North Trading Wall (z = 3.70, y = 2.35)
            InstantiateModelNoCol($"{CsnDir}/CSN_MezzanineFacade.fbx", "CSN_Mezzanine_1", csnArt, new Vector3(9.5f, 2.35f, 3.65f), Quaternion.Euler(0f, 180f, 0f));
            InstantiateModelNoCol($"{CsnDir}/CSN_MezzanineFacade.fbx", "CSN_Mezzanine_2", csnArt, new Vector3(13.5f, 2.35f, 3.65f), Quaternion.Euler(0f, 180f, 0f));
            InstantiateModelNoCol($"{CsnDir}/CSN_MezzanineFacade.fbx", "CSN_Mezzanine_3", csnArt, new Vector3(17.5f, 2.35f, 3.65f), Quaternion.Euler(0f, 180f, 0f));

            // Tall Crisp White Structural Atrium Columns along Trading Floor perimeter
            InstantiateModelNoCol($"{CsnDir}/CSN_WhiteColumn.fbx", "CSN_Column_1", csnArt, new Vector3(7.65f, 0f, -9.2f), Quaternion.identity);
            InstantiateModelNoCol($"{CsnDir}/CSN_WhiteColumn.fbx", "CSN_Column_2", csnArt, new Vector3(7.65f, 0f, 2.8f), Quaternion.identity);
            InstantiateModelNoCol($"{CsnDir}/CSN_WhiteColumn.fbx", "CSN_Column_3", csnArt, new Vector3(18.5f, 0f, -9.2f), Quaternion.identity);

            // Black-mullioned Glass Partitions reinforcing the Boss's Glass Office wall (x = 19)
            InstantiateModelNoCol($"{CsnDir}/CSN_GlassPartition.fbx", "CSN_BossGlassMullion_1", csnArt, new Vector3(18.92f, 0f, -8.5f), Quaternion.Euler(0f, 90f, 0f));
            InstantiateModelNoCol($"{CsnDir}/CSN_GlassPartition.fbx", "CSN_BossGlassMullion_2", csnArt, new Vector3(18.92f, 0f, -6.5f), Quaternion.Euler(0f, 90f, 0f));

            // 1. Trading Floor (White Bench Desk Banks, 4-Monitor Silver Rigs, Ergonomic Chairs, Clutter, Yellow Pennants)
            Transform trading = firmRoot.Find("Room_TradingFloor");
            if (trading != null)
            {
                Vector3[] deskCoords =
                {
                    new Vector3(side * 11.0f, 0f, -5.5f),
                    new Vector3(side * 15.5f, 0f, -5.5f),
                    new Vector3(side * 11.0f, 0f, -0.5f),
                    new Vector3(side * 15.5f, 0f, -0.5f)
                };
                float[] chairJitter = { 168f, 194f, 174f, 188f };

                for (int i = 0; i < deskCoords.Length; i++)
                {
                    Transform deskTf = trading.Find($"AnalystDesk_{i + 1}");
                    DisableAllChildRenderers(deskTf);

                    Vector3 p = deskCoords[i];
                    InstantiateModelNoCol($"{CsnDir}/CSN_QuantDeskBank.fbx", $"CSN_DeskBank_{i + 1}", csnArt, p, Quaternion.identity);
                    InstantiateModelNoCol($"{CsnDir}/CSN_QuadMonitorRig.fbx", $"CSN_QuadRig_{i + 1}", csnArt, p + new Vector3(0f, 0.75f, -0.14f), Quaternion.identity);
                    InstantiateModelNoCol($"{CsnDir}/CSN_ErgonomicChair.fbx", $"CSN_ErgoChair_{i + 1}", csnArt, p + new Vector3(0f, 0f, 0.76f), Quaternion.Euler(0f, chairJitter[i], 0f));
                    InstantiateModelNoCol($"{CsnDir}/CSN_QuantClutterPack.fbx", $"CSN_Clutter_{i + 1}", csnArt, p + new Vector3(0.45f, 0.75f, 0.14f), Quaternion.Euler(0f, (i % 2 == 0 ? 15f : -20f), 0f));
                    InstantiateModelNoCol($"{ShdDir}/SHD_TrashBin.fbx", $"CSN_Trash_{i + 1}", csnArt, p + new Vector3(-1.05f, 0f, 0.15f), Quaternion.identity);
                }

                // Signature Yellow Quant Trading Pennant Flags along the aisle
                InstantiateModelNoCol($"{CsnDir}/CSN_TradingPennant.fbx", "CSN_Pennant_1", csnArt, new Vector3(13.2f, 0f, -6.2f), Quaternion.identity);
                InstantiateModelNoCol($"{CsnDir}/CSN_TradingPennant.fbx", "CSN_Pennant_2", csnArt, new Vector3(13.2f, 0f, -1.2f), Quaternion.Euler(0f, 180f, 0f));
            }

            // 2. Boss's Glass Office (Modern White & Pale-Oak Exec Desk, Ergonomic Chair, Smart Locker, Lime Acoustic Slats)
            Transform boss = firmRoot.Find("Room_BossGlassOffice");
            if (boss != null)
            {
                DisablePrimitiveRenderer(boss.Find("MainBuySellTerminal_Desk"));
                DisablePrimitiveRenderer(boss.Find("MainBuySellTerminal_Screen"));
                DisablePrimitiveRenderer(boss.Find("BossChair"));
                DisablePrimitiveRenderer(boss.Find("SecurityMonitor_Stand"));
                DisablePrimitiveRenderer(boss.Find("SecurityMonitor_Screens"));
                DisablePrimitiveRenderer(boss.Find("SaboteurKitLocker_Body"));
                DisablePrimitiveRenderer(boss.Find("SaboteurKitLocker_DoorTrim"));

                Vector3 deskPos = new Vector3(side * 23.5f, 0f, -6.2f);
                InstantiateModelNoCol($"{CsnDir}/CSN_ModernExecDesk.fbx", "CSN_BossExecDesk", csnArt, deskPos, Quaternion.Euler(0f, 90f, 0f));
                InstantiateModelNoCol($"{CsnDir}/CSN_ErgonomicChair.fbx", "CSN_BossChair", csnArt, deskPos + new Vector3(side * 1.15f, 0f, 0f), Quaternion.Euler(0f, -90f, 0f));
                InstantiateModelNoCol($"{CsnDir}/CSN_SaboteurLocker.fbx", "CSN_SaboteurLocker", csnArt, new Vector3(side * 25.4f, 0f, -9.2f), Quaternion.identity);
                InstantiateModelNoCol($"{CsnDir}/CSN_QuantDeskBank.fbx", "CSN_SecDesk", csnArt, new Vector3(side * 25.8f, 0f, -3.2f), Quaternion.Euler(0f, -90f, 0f));
                InstantiateModelNoCol($"{CsnDir}/CSN_QuadMonitorRig.fbx", "CSN_SecRig", csnArt, new Vector3(side * 25.8f, 0.75f, -3.2f), Quaternion.Euler(0f, -90f, 0f));

                // Signature Lime Acoustic Slat Accent Walls inside Boss's Glass Office
                InstantiateModelNoCol($"{CsnDir}/CSN_LimeAccentWall.fbx", "CSN_LimeAccent_1", csnArt, new Vector3(26.80f, 1.50f, -6.0f), Quaternion.Euler(0f, -90f, 0f));
                InstantiateModelNoCol($"{CsnDir}/CSN_LimeAccentWall.fbx", "CSN_LimeAccent_2", csnArt, new Vector3(22.5f, 1.50f, -9.80f), Quaternion.identity);
            }

            // 3. Printer & Records Corner
            Transform printer = firmRoot.Find("Room_PrinterAndRecords");
            if (printer != null)
            {
                DisablePrimitiveRenderer(printer.Find("Printer_Base"));
                DisablePrimitiveRenderer(printer.Find("Printer_ScannerTop"));
                DisablePrimitiveRenderer(printer.Find("Printer_StatusLED"));
                DisablePrimitiveRenderer(printer.Find("FilingCabinet_1"));
                DisablePrimitiveRenderer(printer.Find("FilingCabinet_2"));
                DisablePrimitiveRenderer(printer.Find("FilingCabinet_3"));

                InstantiateModelNoCol($"{CsnDir}/CSN_ModernPrinter.fbx", "CSN_Printer", csnArt, new Vector3(side * 25.5f, 0f, 1.0f), Quaternion.Euler(0f, -90f, 0f));
                InstantiateModelNoCol($"{CsnDir}/CSN_QuantDeskBank.fbx", "CSN_RecordsBench", csnArt, new Vector3(side * 22.0f, 0f, -1.25f), Quaternion.identity);
                InstantiateModelNoCol($"{CsnDir}/CSN_SaboteurLocker.fbx", "CSN_StorageCabinet_1", csnArt, new Vector3(side * 26.2f, 0f, 2.7f), Quaternion.Euler(0f, -90f, 0f));
            }

            // 4. Breakroom (Pale-Oak & Quartz Espresso Bar)
            Transform breakroom = firmRoot.Find("Room_Breakroom");
            if (breakroom != null)
            {
                DisablePrimitiveRenderer(breakroom.Find("Breakroom_Counter"));
                DisablePrimitiveRenderer(breakroom.Find("CoffeeMachine"));
                DisablePrimitiveRenderer(breakroom.Find("Microwave"));
                DisablePrimitiveRenderer(breakroom.Find("Toaster"));
                DisablePrimitiveRenderer(breakroom.Find("Watercooler_Base"));
                DisablePrimitiveRenderer(breakroom.Find("Watercooler_Jug"));
                DisableAllChildRenderers(breakroom.Find("Breakroom_Table"));

                InstantiateModelNoCol($"{CsnDir}/CSN_EspressoBreakBar.fbx", "CSN_EspressoBreakBar", csnArt, new Vector3(side * 10.5f, 0f, 9.25f), Quaternion.Euler(0f, 180f, 0f));
                InstantiateModelNoCol($"{ShdDir}/SHD_CafeTableSet.fbx", "CSN_BreakroomTable", csnArt, new Vector3(side * 10.8f, 0f, 6.6f), Quaternion.identity);
            }

            // 5. Server & Mail Room (High-Density Colocation Racks)
            Transform server = firmRoot.Find("Room_ServerAndMail");
            if (server != null)
            {
                float[] rackXs = { 15.5f, 17.5f, 19.5f };
                for (int i = 0; i < rackXs.Length; i++)
                {
                    DisablePrimitiveRenderer(server.Find($"ServerRack_{i + 1}"));
                    DisablePrimitiveRenderer(server.Find($"ServerRack_LED_{i + 1}"));
                    InstantiateModelNoCol($"{CsnDir}/CSN_ModernServerRack.fbx", $"CSN_ServerRack_{i + 1}", csnArt,
                        new Vector3(side * rackXs[i], 0f, 9.15f), Quaternion.Euler(0f, 180f, 0f));
                }
                DisablePrimitiveRenderer(server.Find("IT_Terminal_Desk"));
                DisablePrimitiveRenderer(server.Find("IT_Terminal_Monitor"));
                DisablePrimitiveRenderer(server.Find("MailSortingShelf"));

                InstantiateModelNoCol($"{CsnDir}/CSN_QuantDeskBank.fbx", "CSN_ITDesk", csnArt, new Vector3(side * 15.8f, 0f, 6.3f), Quaternion.Euler(0f, 180f, 0f));
                InstantiateModelNoCol($"{CsnDir}/CSN_QuadMonitorRig.fbx", "CSN_ITRig", csnArt, new Vector3(side * 15.8f, 0.75f, 6.45f), Quaternion.Euler(0f, 180f, 0f));
                InstantiateModelNoCol($"{CsnDir}/CSN_SaboteurLocker.fbx", "CSN_MailLocker", csnArt, new Vector3(side * 19.8f, 0f, 5.2f), Quaternion.identity);
            }

            // 6. Breaker Closet (Smart Power Distribution Cabinet)
            Transform breaker = firmRoot.Find("Room_BreakerCloset");
            if (breaker != null)
            {
                DisablePrimitiveRenderer(breaker.Find("BreakerPanel_Cabinet"));
                DisablePrimitiveRenderer(breaker.Find("BreakerPanel_WarningLight"));
                DisablePrimitiveRenderer(breaker.Find("BreakerPanel_MainSwitch"));
                DisablePrimitiveRenderer(breaker.Find("UtilityShelving"));

                InstantiateModelNoCol($"{CsnDir}/CSN_ModernBreakerPanel.fbx", "CSN_BreakerPanel", csnArt, new Vector3(side * 26.82f, 1.45f, 7.0f), Quaternion.Euler(0f, -90f, 0f));
                InstantiateModelNoCol($"{CsnDir}/CSN_SaboteurLocker.fbx", "CSN_UtilityLocker", csnArt, new Vector3(side * 26.2f, 0f, 4.9f), Quaternion.Euler(0f, -90f, 0f));
            }
        }

        // --------------------------------------------------------------------
        // Maintenance Corridor, Interactive Doors & Lighting Contrast
        // --------------------------------------------------------------------

        private static void UpgradeMaintenanceCorridor(Transform maint, Transform artRoot, ArtMaterials mats)
        {
            Transform maintArt = new GameObject("Art_MaintenanceCorridor").transform;
            maintArt.SetParent(artRoot, false);

            SetMaterialIfExists(maint.Find("Maint_Floor"), mats.MaintFloor);
            SetMaterialIfExists(maint.Find("Maint_Ceiling"), mats.MaintWall);
            SetMaterialIfExists(maint.Find("Maint_NorthWall"), mats.MaintWall);
            SetMaterialIfExists(maint.Find("Maint_WestWall"), mats.MaintWall);
            SetMaterialIfExists(maint.Find("Maint_EastWall"), mats.MaintWall);

            DisablePrimitiveRenderer(maint.Find("Maint_Pipe_1"));
            DisablePrimitiveRenderer(maint.Find("Maint_Pipe_2"));

            for (float x = -24f; x <= 24f; x += 4.0f)
            {
                InstantiateModelNoCol($"{ShdDir}/SHD_MaintPipeCluster.fbx", $"SHD_Pipes_{x}", maintArt,
                    new Vector3(x, 3.10f, 13.45f), Quaternion.identity);
            }
        }

        private static void UpgradeInteractiveDoors(Transform doorsRoot)
        {
            foreach (Transform doorRoot in doorsRoot)
            {
                Transform pivot = doorRoot.Find("DoorPivot");
                if (pivot == null) continue;

                Transform leaf = pivot.Find("DoorLeaf");
                if (leaf != null)
                {
                    DisablePrimitiveRenderer(leaf);
                    DisablePrimitiveRenderer(leaf.Find("DoorHandle"));
                }

                DestroyChildIfExists(pivot, "SHD_DoorVisual");
                GameObject doorVis = InstantiateModelNoCol($"{ShdDir}/SHD_DoorStandard.fbx", "SHD_DoorVisual",
                    pivot, Vector3.zero, Quaternion.identity);
                if (doorVis != null && doorRoot.name.Contains("MainEntrance"))
                {
                    // Slight scale up for 2.4m x 2.8m entrance doorways
                    doorVis.transform.localScale = new Vector3(1.10f, 1.04f, 1.0f);
                }
            }
        }

        private static void UpgradeLighting(Transform lightsRoot)
        {
            foreach (Transform lt in lightsRoot)
            {
                Light l = lt.GetComponent<Light>();
                if (l == null) continue;

                if (lt.name.Contains("FirmA"))
                {
                    // JK Morgan: moody warm-neutral fluorescent pools
                    l.color = Hex("#FFF0D8");
                    l.intensity = lt.name.Contains("Trading") ? 13f : 9.5f;
                }
                else if (lt.name.Contains("FirmB"))
                {
                    // Coldman Snacks: bright high-key cool-white quant atrium
                    l.color = Hex("#F2F7FF");
                    l.intensity = lt.name.Contains("Trading") ? 24f : 16f;
                }
            }
        }

        // --------------------------------------------------------------------
        // Helpers
        // --------------------------------------------------------------------

        private static GameObject InstantiateModelNoCol(string assetPath, string name, Transform parent, Vector3 pos, Quaternion rot)
        {
            GameObject go = InstantiateModel(assetPath, name, parent, pos, rot);
            if (go != null) StripColliders(go);
            return go;
        }

        private static GameObject InstantiateModel(string assetPath, string name, Transform parent, Vector3 pos, Quaternion rot)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null)
            {
                Debug.LogWarning($"[ArtDirectionUpgradeBuilder] Missing FBX asset at {assetPath}");
                return null;
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.name = name;
            instance.transform.position = pos;
            instance.transform.rotation = rot;
            return instance;
        }

        private static void StripColliders(GameObject go)
        {
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true))
            {
                UnityEngine.Object.DestroyImmediate(c);
            }
        }

        private static void DisablePrimitiveRenderer(Transform t)
        {
            if (t == null) return;
            MeshRenderer mr = t.GetComponent<MeshRenderer>();
            if (mr != null) mr.enabled = false;
        }

        private static void DisableAllChildRenderers(Transform t)
        {
            if (t == null) return;
            foreach (MeshRenderer mr in t.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (mr.GetComponent<TextMesh>() != null) continue;
                mr.enabled = false;
            }
        }

        private static void SetMaterialIfExists(Transform t, Material mat)
        {
            if (t == null || mat == null) return;
            Renderer r = t.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = mat;
        }

        private static void UpdateTextMesh(Transform t, string text)
        {
            if (t == null) return;
            TextMesh tm = t.GetComponent<TextMesh>();
            if (tm != null) tm.text = text;
        }

        private static void DestroyChildIfExists(Transform parent, string name)
        {
            Transform existing = parent.Find(name);
            if (existing != null)
            {
                UnityEngine.Object.DestroyImmediate(existing.gameObject);
            }
        }

        private static GameObject FindRoot(Scene scene, string name)
        {
            foreach (GameObject go in scene.GetRootGameObjects())
            {
                if (string.Equals(go.name, name, StringComparison.Ordinal))
                    return go;
            }
            return null;
        }

        private static Material CreateLitMat(Shader shader, string name, Color color, float metallic, float smoothness)
        {
            string path = $"{ArtMaterialsDir}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateGlassMat(Shader shader, string name, Color tint)
        {
            string path = $"{ArtMaterialsDir}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Metallic", 0.05f);
            mat.SetFloat("_Smoothness", 0.92f);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;
        }
    }
}
