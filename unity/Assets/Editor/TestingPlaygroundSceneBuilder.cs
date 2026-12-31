using System;
using System.Collections.Generic;
using kcp2k;
using Mirror;
#if !DISABLESTEAMWORKS
using Mirror.FizzySteam;
#endif
using RivalFirms;
using RivalFirms.Voice;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace RivalFirms.Editor
{
    /// <summary>
    /// Builds the dedicated QA Testing Playground scene ("TestingPlayground.unity")
    /// featuring a bright 36m x 28m open hall with 6 clearly labeled stations containing
    /// every interactable, all 12 WorldPickupItems, 4 live URP security cameras,
    /// boardroom seats, test dummy pads, and all networked game & sandbox managers.
    /// </summary>
    public static class TestingPlaygroundSceneBuilder
    {
        private const string MaterialsDir = "Assets/Materials/Graybox";
        private const string PrefabsDir = "Assets/Prefabs";
        private const string ScenesDir = "Assets/Scenes";
        private const string SettingsDir = "Assets/Settings";
        private const string StocksDir = "Assets/Data/Stocks";

        private const string MainScenePath = ScenesDir + "/AcrossTheHall.unity";
        private const string PlaygroundScenePath = ScenesDir + "/TestingPlayground.unity";
        private const string PlayerPrefabPath = PrefabsDir + "/Player.prefab";
        private const string WorldPickupPrefabPath = PrefabsDir + "/WorldPickupItem.prefab";
        private const string WorldTextMatPath = MaterialsDir + "/Mat_WorldText.mat";
        private const string VolumeProfilePath = SettingsDir + "/AcrossTheHallVolumeProfile.asset";

        // Hall dimensions: 36m x 28m (x: -18..+18, z: -14..+14, ceiling: 4.5m)
        private const float HallHalfWidth = 18f;
        private const float HallHalfDepth = 14f;
        private const float CeilingHeight = 4.5f;
        private const float WallThickness = 0.25f;
        private const float FloorThickness = 0.20f;
        private const float DoorWidth = 2.2f;
        private const float DoorHeight = 2.7f;

        private static readonly ItemType[] AllTwelveItems =
        {
            ItemType.WireCutters,
            ItemType.FakeEmailUsb,
            ItemType.Lighter,
            ItemType.TempDisguiseBadge,
            ItemType.FireExtinguisher,
            ItemType.CoffeeCup,
            ItemType.TradeReceipt,
            ItemType.BurnerPhone,
            ItemType.Broom,
            ItemType.BonkMallet,
            ItemType.VisitorPass,
            ItemType.CoffeeSpiker
        };

        private static readonly string[] TestingHallCameraNames =
        {
            "NW — Market & Terminals",
            "NE — Sabotage & Coffee",
            "SW — Items & Doors",
            "SE — Dummies & Boardroom"
        };

        private struct PlaygroundPalette
        {
            public Material NeutralFloor;
            public Material NeutralWall;
            public Material Ceiling;
            public Material FirmAAccent;
            public Material FirmBAccent;
            public Material Desk;
            public Material DoorWood;
            public Material DoorMetal;
            public Material Glass;
            public Material Blinds;
            public Material PropDark;
            public Material PropLight;
            public Material EmissiveScreen;
            public Material WorldText;

            // Optional accents from AcrossTheHall graybox palette (with graceful fallbacks)
            public Material NeutralWood;
            public Material PlayerBody;
            public Material PlayerHead;
            public Material EmissiveAmber;
            public Material EmissiveGreen;
            public Material EmissiveRed;
        }

        private struct WiringCounts
        {
            public int Stations;
            public int Doors;
            public int Blinds;
            public int Displays;
            public int DeskTerminals;
            public int Breakers;
            public int BreakroomFires;
            public int CoffeeMachines;
            public int Printers;
            public int SaboteurLockers;
            public int Secretaries;
            public int ServerTerminals;
            public int SecurityMonitors;
            public int SecurityCameras;
            public int BoardroomScreens;
            public int BoardroomSeats;
            public int WorldPickups;
            public int DummySpawnPads;
            public int StockDefinitions;
        }

        [MenuItem("Rival Firms/Build Testing Playground Scene")]
        public static string BuildTestingPlaygroundScene()
        {
            EnsureDirectories();

            PlaygroundPalette palette = LoadPalette();
            GameObject playerPrefab = LoadRequiredAsset<GameObject>(PlayerPrefabPath, "Player prefab");
            GameObject worldPickupPrefab = LoadRequiredAsset<GameObject>(WorldPickupPrefabPath, "WorldPickupItem prefab");
            StockDefinition[] stockDefinitions = LoadStockDefinitions();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            scene.name = "TestingPlayground";

            WiringCounts counts = new WiringCounts
            {
                Stations = 6,
                StockDefinitions = stockDefinitions.Length
            };

            ConfigureEnvironmentAndLighting();

            Transform envRoot = new GameObject("Environment").transform;
            Transform lightsRoot = new GameObject("Lighting").transform;
            Transform stationsRoot = new GameObject("TestingStations").transform;
            Transform spawnsRoot = new GameObject("SpawnPoints").transform;

            BuildHallShell(envRoot, lightsRoot, palette);

            // Station 1 — Doors & Blinds (West Wall, x: -15)
            BuildStation1DoorsAndBlinds(stationsRoot, palette, ref counts);

            // Station 2 — Market & Terminals (North-West, x: -10..+2, z: +10)
            BuildStation2MarketAndTerminals(stationsRoot, palette, ref counts);

            // Station 3 — Sabotage, Coffee & Secretary (North-East, x: +4..+15, z: +10)
            BuildStation3SabotageCoffeeSecretary(stationsRoot, lightsRoot, palette, ref counts);

            // Station 4 — IT, Security & Boardroom (East Wall, x: +15, z: -6..+4)
            BuildStation4ItSecurityBoardroom(
                stationsRoot,
                palette,
                out List<Transform> firmABoardroomSeats,
                out List<Transform> firmBBoardroomSeats,
                ref counts);

            // Station 5 — All 12 Items Rack (South-West, x: -12..+2, z: -10)
            BuildStation5ItemsRack(
                stationsRoot,
                palette,
                worldPickupPrefab,
                out Transform itemRackOrigin,
                ref counts);

            // Station 6 — Test Dummies Arena (Center-South, x: +4..+12, z: -8)
            BuildStation6DummiesArena(
                stationsRoot,
                palette,
                out List<Transform> dummySpawnPoints,
                ref counts);

            // Center Player Spawn Points (Firm A & Firm B)
            CreateCenterSpawnPoints(spawnsRoot, out List<Transform> firmASpawns, out List<Transform> firmBSpawns);

            // Lobby Overview Camera + NetworkManager + VoiceManager + AllSystems
            CreateLobbyOverviewCamera();
            CreateSceneManagers(
                playerPrefab,
                worldPickupPrefab,
                stockDefinitions,
                firmASpawns,
                firmBSpawns,
                firmABoardroomSeats,
                firmBBoardroomSeats,
                dummySpawnPoints,
                itemRackOrigin);

            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene, PlaygroundScenePath);
            if (!saved)
            {
                throw new InvalidOperationException($"Failed to save scene at {PlaygroundScenePath}");
            }

            RegisterBuildSettingsScenes();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            int totalInteractables =
                counts.Doors + counts.Blinds + counts.DeskTerminals + counts.Breakers +
                counts.BreakroomFires + counts.CoffeeMachines + counts.Printers +
                counts.SaboteurLockers + counts.Secretaries + counts.ServerTerminals +
                counts.SecurityMonitors + counts.BoardroomScreens + counts.WorldPickups;

            string summary =
                $"Built Testing Playground at {PlaygroundScenePath} (BuildSettings Scene 1, preserving {MainScenePath} as Scene 0): " +
                $"36m x 28m hall (ceiling {CeilingHeight}m), {counts.Stations} labeled stations, {totalInteractables} interactables " +
                $"({counts.Doors} Doors, {counts.Blinds} BossBlinds, {counts.DeskTerminals} DeskTerminals, {counts.Breakers} Breakers, " +
                $"{counts.BreakroomFires} BreakroomFire, {counts.CoffeeMachines} CoffeeMachines, {counts.Printers} Printers, " +
                $"{counts.SaboteurLockers} SaboteurLocker, {counts.Secretaries} Secretary, {counts.ServerTerminals} ServerTerminal, " +
                $"{counts.SecurityMonitors} SecurityMonitor w/ {counts.SecurityCameras} URP Cameras, " +
                $"{counts.BoardroomScreens} BoardroomScreen w/ {counts.BoardroomSeats} BoardroomSeats, " +
                $"{counts.WorldPickups} WorldPickupItems), {counts.Displays} Live Displays, " +
                $"{counts.DummySpawnPads} DummySpawnPads, {counts.StockDefinitions} StockDefinitions.";

            Debug.Log($"[TestingPlaygroundSceneBuilder] {summary}");
            return summary;
        }

        // --------------------------------------------------------------------
        // Asset Loading & Build Settings
        // --------------------------------------------------------------------

        private static void EnsureDirectories()
        {
            EnsureFolder("Assets", "Scenes");
            EnsureFolder("Assets", "Settings");
            EnsureFolder("Assets", "Materials");
            EnsureFolder("Assets/Materials", "Graybox");
        }

        private static void EnsureFolder(string parent, string child)
        {
            string fullPath = $"{parent}/{child}";
            if (!AssetDatabase.IsValidFolder(fullPath))
            {
                AssetDatabase.CreateFolder(parent, child);
            }
        }

        private static PlaygroundPalette LoadPalette()
        {
            Material propDark = LoadMat("Mat_Prop_Dark");
            Material propLight = LoadMat("Mat_Prop_Light");
            Material desk = LoadMat("Mat_Desk");
            Material emissiveScreen = LoadMat("Mat_Emissive_Screen");

            return new PlaygroundPalette
            {
                NeutralFloor = LoadMat("Mat_Neutral_Floor"),
                NeutralWall = LoadMat("Mat_Neutral_Wall"),
                Ceiling = LoadMat("Mat_Ceiling"),
                FirmAAccent = LoadMat("Mat_FirmA_Accent"),
                FirmBAccent = LoadMat("Mat_FirmB_Accent"),
                Desk = desk,
                DoorWood = LoadMat("Mat_Door_Wood"),
                DoorMetal = LoadMat("Mat_Door_Metal"),
                Glass = LoadMat("Mat_Glass"),
                Blinds = LoadMat("Mat_Blinds"),
                PropDark = propDark,
                PropLight = propLight,
                EmissiveScreen = emissiveScreen,
                WorldText = LoadOrCreateWorldTextMaterial(),

                NeutralWood = LoadMatOptional("Mat_Neutral_Wood") ?? desk,
                PlayerBody = LoadMatOptional("Mat_Player_Body") ?? propLight,
                PlayerHead = LoadMatOptional("Mat_Player_Head") ?? desk,
                EmissiveAmber = LoadMatOptional("Mat_Emissive_Amber") ?? emissiveScreen,
                EmissiveGreen = LoadMatOptional("Mat_Emissive_Green") ?? emissiveScreen,
                EmissiveRed = LoadMatOptional("Mat_Emissive_Red") ?? LoadMat("Mat_FirmB_Accent")
            };
        }

        private static Material LoadMat(string name)
        {
            string path = $"{MaterialsDir}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                Debug.LogWarning($"[TestingPlaygroundSceneBuilder] Expected material not found at {path}");
            }
            return mat;
        }

        private static Material LoadMatOptional(string name)
        {
            return AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/{name}.mat");
        }

        private static Material LoadOrCreateWorldTextMaterial()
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
            mat.SetColor("_Color", Color.white);
            AssetDatabase.CreateAsset(mat, WorldTextMatPath);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static T LoadRequiredAsset<T>(string assetPath, string label) where T : UnityEngine.Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(assetPath);
            if (asset == null)
            {
                throw new InvalidOperationException($"Required {label} not found at {assetPath}");
            }
            return asset;
        }

        private static StockDefinition[] LoadStockDefinitions()
        {
            string[] guids = AssetDatabase.FindAssets("t:StockDefinition", new[] { StocksDir });
            List<StockDefinition> stocks = new List<StockDefinition>(guids.Length);

            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                StockDefinition def = AssetDatabase.LoadAssetAtPath<StockDefinition>(path);
                if (def != null)
                {
                    stocks.Add(def);
                }
            }

            stocks.Sort((a, b) => string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase));

            if (stocks.Count == 0)
            {
                Debug.LogWarning($"[TestingPlaygroundSceneBuilder] No StockDefinition assets found in {StocksDir}.");
            }

            return stocks.ToArray();
        }

        private static void RegisterBuildSettingsScenes()
        {
            List<EditorBuildSettingsScene> result = new List<EditorBuildSettingsScene>();

            // Scene 0: Always preserve AcrossTheHall.unity first
            result.Add(new EditorBuildSettingsScene(MainScenePath, true));

            // Scene 1: TestingPlayground.unity
            result.Add(new EditorBuildSettingsScene(PlaygroundScenePath, true));

            // Preserve any additional user-configured scenes after Scene 1
            EditorBuildSettingsScene[] existing = EditorBuildSettings.scenes;
            for (int i = 0; i < existing.Length; i++)
            {
                string path = existing[i].path;
                if (string.IsNullOrEmpty(path)) continue;
                if (string.Equals(path, MainScenePath, StringComparison.OrdinalIgnoreCase)) continue;
                if (string.Equals(path, PlaygroundScenePath, StringComparison.OrdinalIgnoreCase)) continue;
                result.Add(existing[i]);
            }

            EditorBuildSettings.scenes = result.ToArray();
        }

        // --------------------------------------------------------------------
        // Environment, Lighting & Hall Shell (36m x 28m, Ceiling 4.5m)
        // --------------------------------------------------------------------

        private static void ConfigureEnvironmentAndLighting()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("#A4BCD4");
            RenderSettings.ambientEquatorColor = Hex("#928E88");
            RenderSettings.ambientGroundColor = Hex("#4B453F");
            RenderSettings.fog = false;

            GameObject sunGo = new GameObject("Directional Light");
            sunGo.transform.rotation = Quaternion.Euler(48f, -30f, 0f);
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = Hex("#FFF6E8");
            sun.intensity = 1.25f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.55f;

            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumeProfilePath);

                Tonemapping tonemapping = profile.Add<Tonemapping>(true);
                tonemapping.mode.Override(TonemappingMode.ACES);

                Bloom bloom = profile.Add<Bloom>(true);
                bloom.intensity.Override(0.25f);
                bloom.threshold.Override(1.15f);

                EditorUtility.SetDirty(profile);
            }

            GameObject volGo = new GameObject("Global Volume");
            Volume vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;
        }

        private static void BuildHallShell(Transform envRoot, Transform lightsRoot, PlaygroundPalette palette)
        {
            Transform shell = new GameObject("TestingHall_Shell").transform;
            shell.SetParent(envRoot, false);

            float width = HallHalfWidth * 2f; // 36m
            float depth = HallHalfDepth * 2f; // 28m

            // Floor & Ceiling slabs
            CreateBox("Hall_Floor", shell, new Vector3(0f, -FloorThickness * 0.5f, 0f),
                new Vector3(width, FloorThickness, depth), palette.NeutralFloor, true);
            CreateBox("Hall_Ceiling", shell, new Vector3(0f, CeilingHeight + FloorThickness * 0.5f, 0f),
                new Vector3(width, FloorThickness, depth), palette.Ceiling, true);

            // Perimeter walls (x: -18..+18, z: -14..+14)
            CreateSolidWall("Hall_NorthWall", shell,
                new Vector3(-HallHalfWidth, 0f, HallHalfDepth), new Vector3(HallHalfWidth, 0f, HallHalfDepth),
                CeilingHeight, palette.NeutralWall);
            CreateSolidWall("Hall_SouthWall", shell,
                new Vector3(-HallHalfWidth, 0f, -HallHalfDepth), new Vector3(HallHalfWidth, 0f, -HallHalfDepth),
                CeilingHeight, palette.NeutralWall);
            CreateSolidWall("Hall_WestWall", shell,
                new Vector3(-HallHalfWidth, 0f, -HallHalfDepth), new Vector3(-HallHalfWidth, 0f, HallHalfDepth),
                CeilingHeight, palette.NeutralWall);
            CreateSolidWall("Hall_EastWall", shell,
                new Vector3(HallHalfWidth, 0f, -HallHalfDepth), new Vector3(HallHalfWidth, 0f, HallHalfDepth),
                CeilingHeight, palette.NeutralWall);

            // Center spawn visual guide mat & hall title
            CreateBox("CenterSpawnPad", shell, new Vector3(0f, 0.01f, 0f),
                new Vector3(4.2f, 0.02f, 3.2f), palette.PropLight, false);
            CreateWorldLabel("Label_HallCenter", shell, new Vector3(0f, 3.95f, 0f), 0f,
                "QA TESTING PLAYGROUND — PRESS [F2] FOR SANDBOX PANEL", 0.34f, palette.WorldText);

            // Bright even overhead point lights across the 36m x 28m hall
            Vector3[] hallLightCoords =
            {
                new Vector3(-11f, 4.1f, 7f),
                new Vector3(0f, 4.1f, 7f),
                new Vector3(11f, 4.1f, 7f),
                new Vector3(-11f, 4.1f, -6f),
                new Vector3(0f, 4.1f, -6f),
                new Vector3(11f, 4.1f, -6f)
            };

            for (int i = 0; i < hallLightCoords.Length; i++)
            {
                CreatePointLight($"Light_Hall_{i + 1}", lightsRoot, hallLightCoords[i], Hex("#FFF8EE"), 20f, 20f);
            }
        }

        // --------------------------------------------------------------------
        // Station 1 — DOORS & BLINDS (West Wall, x: -15)
        // --------------------------------------------------------------------

        private static void BuildStation1DoorsAndBlinds(
            Transform stationsRoot,
            PlaygroundPalette palette,
            ref WiringCounts counts)
        {
            Transform root = new GameObject("Station1_DoorsAndBlinds").transform;
            root.SetParent(stationsRoot, false);

            CreateWorldLabel("Label_Station1", root, new Vector3(-17.75f, 3.85f, 0f), -90f,
                "STATION 1 — DOORS & BLINDS", 0.36f, palette.WorldText);

            const float wallX = -15.0f;

            // 1. Standard OfficeDoor (z = +6.0)
            CreateDoorTestFrame("Frame_StandardDoor", root, new Vector3(wallX, 0f, 6.0f), palette.NeutralWall);
            CreateInteractiveDoor(
                "Door_Standard",
                root,
                new Vector3(wallX, 0f, 6.0f),
                90f,
                DoorWidth,
                DoorHeight,
                isLocked: false,
                unlockableFromInside: false,
                requiredKeycardFirm: FirmId.None,
                backdoorAlarmFirm: FirmId.None,
                palette.DoorWood,
                palette.PropDark);
            CreateWorldLabel("Label_StandardDoor", root, new Vector3(wallX + 0.25f, 3.10f, 6.0f), -90f,
                "STANDARD DOOR", 0.22f, palette.WorldText);
            counts.Doors++;

            // 2. ID-Locked Firm B Front Door (z = +2.0)
            CreateDoorTestFrame("Frame_FirmBIdDoor", root, new Vector3(wallX, 0f, 2.0f), palette.FirmBAccent);
            CreateInteractiveDoor(
                "Door_FirmB_ID",
                root,
                new Vector3(wallX, 0f, 2.0f),
                90f,
                DoorWidth,
                DoorHeight,
                isLocked: false,
                unlockableFromInside: false,
                requiredKeycardFirm: FirmId.FirmB,
                backdoorAlarmFirm: FirmId.None,
                palette.DoorWood,
                palette.FirmBAccent);
            CreateWorldLabel("Label_FirmBIdDoor", root, new Vector3(wallX + 0.25f, 3.10f, 2.0f), -90f,
                "FIRM B ID DOOR", 0.22f, palette.WorldText);
            counts.Doors++;

            // 3. Locked Maintenance Backdoor (z = -2.0)
            // yaw = 90° -> local +Z points +X (hall interior side) so players can test unlockableFromInside
            // from the +X side and WireCutters picking / alarm from the -X side.
            CreateDoorTestFrame("Frame_LockedBackdoor", root, new Vector3(wallX, 0f, -2.0f), palette.PropDark);
            CreateInteractiveDoor(
                "Door_LockedBackdoor",
                root,
                new Vector3(wallX, 0f, -2.0f),
                90f,
                DoorWidth,
                DoorHeight,
                isLocked: true,
                unlockableFromInside: true,
                requiredKeycardFirm: FirmId.None,
                backdoorAlarmFirm: FirmId.FirmA,
                palette.DoorMetal,
                palette.EmissiveRed);
            CreateWorldLabel("Label_LockedBackdoor", root, new Vector3(wallX + 0.25f, 3.10f, -2.0f), -90f,
                "LOCKED BACKDOOR (PICK/UNLOCK)", 0.20f, palette.WorldText);
            counts.Doors++;

            // 4. Glass Wall + BossBlinds (z = -6.5, span 3.6m)
            const float glassZ = -6.5f;
            const float glassLen = 3.6f;

            CreateBox("BossGlass_Kickplate", root,
                new Vector3(wallX, 0.45f, glassZ), new Vector3(WallThickness, 0.90f, glassLen), palette.FirmAAccent, true);
            CreateBox("BossGlass_Header", root,
                new Vector3(wallX, 2.95f, glassZ), new Vector3(WallThickness, 0.50f, glassLen), palette.NeutralWall, true);
            CreateBox("BossGlass_PostN", root,
                new Vector3(wallX, 1.60f, glassZ + glassLen * 0.5f + 0.12f), new Vector3(WallThickness, 3.20f, 0.24f), palette.NeutralWall, true);
            CreateBox("BossGlass_PostS", root,
                new Vector3(wallX, 1.60f, glassZ - glassLen * 0.5f - 0.12f), new Vector3(WallThickness, 3.20f, 0.24f), palette.NeutralWall, true);
            CreateBox("BossGlass_Pane", root,
                new Vector3(wallX, 1.80f, glassZ), new Vector3(0.08f, 1.80f, glassLen), palette.Glass, true);

            GameObject blindsGo = new GameObject("Test_BossBlinds");
            blindsGo.transform.SetParent(root, false);
            blindsGo.transform.position = new Vector3(wallX + 0.16f, 1.80f, glassZ);
            blindsGo.AddComponent<NetworkIdentity>();
            BossBlinds blindsComp = blindsGo.AddComponent<BossBlinds>();

            GameObject blindsVisual = new GameObject("BlindsVisual");
            blindsVisual.transform.SetParent(blindsGo.transform, false);
            blindsVisual.transform.localPosition = Vector3.zero;

            GameObject blindPanel = CreateBox("BlindPanel", blindsVisual.transform,
                Vector3.zero, new Vector3(0.06f, 1.78f, glassLen - 0.08f), palette.Blinds, true, false);

            BoxCollider blindsTrigger = blindsGo.AddComponent<BoxCollider>();
            blindsTrigger.isTrigger = true;
            blindsTrigger.center = new Vector3(0.15f, 0f, 0f);
            blindsTrigger.size = new Vector3(0.85f, 1.90f, glassLen);

            SerializedObject blindsSo = new SerializedObject(blindsComp);
            TrySetObjectRef(blindsSo, blindsVisual.transform, "blindsMeshTransform");
            TrySetObjectRefArray(blindsSo, new UnityEngine.Object[] { blindPanel.GetComponent<Renderer>() }, "blindsRenderers");
            blindsSo.ApplyModifiedPropertiesWithoutUndo();

            CreateWorldLabel("Label_BossBlinds", root, new Vector3(wallX + 0.25f, 3.35f, glassZ), -90f,
                "BOSS GLASS BLINDS", 0.22f, palette.WorldText);
            counts.Blinds++;
        }

        // --------------------------------------------------------------------
        // Station 2 — MARKET & TERMINALS (North-West, x: -10..+2, z: +10)
        // --------------------------------------------------------------------

        private static void BuildStation2MarketAndTerminals(
            Transform stationsRoot,
            PlaygroundPalette palette,
            ref WiringCounts counts)
        {
            Transform root = new GameObject("Station2_MarketAndTerminals").transform;
            root.SetParent(stationsRoot, false);

            CreateWorldLabel("Label_Station2", root, new Vector3(-4.0f, 3.90f, 13.75f), 0f,
                "STATION 2 — MARKET & TERMINALS", 0.34f, palette.WorldText);

            // 1. Wall-Mounted StockTickerDisplay (FirmA) on North wall
            CreateBox("StockTicker_Frame", root, new Vector3(-8.0f, 2.55f, 13.80f),
                new Vector3(6.6f, 1.25f, 0.14f), palette.PropDark, false);
            GameObject tickerDisplayGo = CreateBox("StockTicker_Display", root, new Vector3(-8.0f, 2.55f, 13.71f),
                new Vector3(6.2f, 0.95f, 0.05f), palette.EmissiveScreen, false);
            StockTickerDisplay tickerComp = tickerDisplayGo.AddComponent<StockTickerDisplay>();

            GameObject tickerTextGo = new GameObject("StockTicker_TextMesh");
            tickerTextGo.transform.SetParent(root, false);
            tickerTextGo.transform.position = new Vector3(-8.0f, 2.55f, 13.64f);
            tickerTextGo.transform.rotation = Quaternion.identity;
            TextMesh tickerTm = ConfigureWorldTextMesh(tickerTextGo, "LIVE STOCK TICKER (FIRM A)", 32, 0.032f, Hex("#E8FAFF"), palette.WorldText);

            SerializedObject tickerSo = new SerializedObject(tickerComp);
            TrySetEnum(tickerSo, (int)FirmId.FirmA, "ownerFirm");
            TrySetObjectRef(tickerSo, tickerTm, "tickerTextMesh");
            tickerSo.ApplyModifiedPropertiesWithoutUndo();

            CreateWorldLabel("Label_StockTicker", root, new Vector3(-8.0f, 3.35f, 13.72f), 0f,
                "LIVE STOCK TICKER (FIRM A)", 0.22f, palette.WorldText);
            counts.Displays++;

            // 2. Wall-Mounted PerformanceBoardDisplay (FirmA) on North wall
            CreateBox("PerformanceBoard_Frame", root, new Vector3(-1.2f, 2.25f, 13.80f),
                new Vector3(4.2f, 1.85f, 0.14f), palette.FirmAAccent, false);
            GameObject perfBoardGo = CreateBox("PerformanceBoard_Surface", root, new Vector3(-1.2f, 2.25f, 13.71f),
                new Vector3(3.9f, 1.60f, 0.05f), palette.PropLight, false);
            PerformanceBoardDisplay perfComp = perfBoardGo.AddComponent<PerformanceBoardDisplay>();

            GameObject perfTextGo = new GameObject("PerformanceBoard_TextMesh");
            perfTextGo.transform.SetParent(root, false);
            perfTextGo.transform.position = new Vector3(-1.2f, 2.25f, 13.64f);
            perfTextGo.transform.rotation = Quaternion.identity;
            TextMesh perfTm = ConfigureWorldTextMesh(perfTextGo, "PERFORMANCE BOARD (FIRM A)", 28, 0.028f, Hex("#1A1D24"), palette.WorldText);

            SerializedObject perfSo = new SerializedObject(perfComp);
            TrySetEnum(perfSo, (int)FirmId.FirmA, "ownerFirm");
            TrySetObjectRef(perfSo, perfTm, "boardTextMesh");
            perfSo.ApplyModifiedPropertiesWithoutUndo();

            CreateWorldLabel("Label_PerformanceBoard", root, new Vector3(-1.2f, 3.35f, 13.72f), 0f,
                "PERFORMANCE BOARD (FIRM A)", 0.22f, palette.WorldText);
            counts.Displays++;

            // 3. Firm A Analyst Desk PC
            CreateDeskTerminalStation(
                "Desk_FirmA_Analyst",
                root,
                new Vector3(-8.5f, 0f, 10.0f),
                FirmId.FirmA,
                isBossTerminal: false,
                "Firm A Analyst Desk PC",
                "FIRM A ANALYST PC",
                palette.Desk,
                palette.FirmAAccent,
                palette);
            counts.DeskTerminals++;

            // 4. Firm A Boss Main Terminal
            CreateDeskTerminalStation(
                "Desk_FirmA_Boss",
                root,
                new Vector3(-4.0f, 0f, 10.0f),
                FirmId.FirmA,
                isBossTerminal: true,
                "Firm A Boss Main Terminal",
                "FIRM A BOSS MAIN TERMINAL",
                palette.DoorWood,
                palette.FirmAAccent,
                palette);
            counts.DeskTerminals++;

            // 5. Firm B Rival Analyst PC (for Fake-Email USB & disguised bad trades)
            CreateDeskTerminalStation(
                "Desk_FirmB_RivalAnalyst",
                root,
                new Vector3(0.5f, 0f, 10.0f),
                FirmId.FirmB,
                isBossTerminal: false,
                "Firm B Rival Analyst PC",
                "FIRM B RIVAL ANALYST PC",
                palette.Desk,
                palette.FirmBAccent,
                palette);
            counts.DeskTerminals++;
        }

        private static void CreateDeskTerminalStation(
            string name,
            Transform parent,
            Vector3 worldPos,
            FirmId ownerFirm,
            bool isBossTerminal,
            string terminalLabel,
            string worldLabel,
            Material deskMat,
            Material accentMat,
            PlaygroundPalette palette)
        {
            GameObject deskRoot = new GameObject(name);
            deskRoot.transform.SetParent(parent, false);
            deskRoot.transform.position = worldPos;

            deskRoot.AddComponent<NetworkIdentity>();

            BoxCollider triggerCol = deskRoot.AddComponent<BoxCollider>();
            triggerCol.isTrigger = true;
            triggerCol.center = new Vector3(0f, 1.05f, -0.15f);
            triggerCol.size = new Vector3(2.0f, 1.25f, 1.45f);

            DeskTerminalInteractable terminal = deskRoot.AddComponent<DeskTerminalInteractable>();
            SerializedObject so = new SerializedObject(terminal);
            TrySetEnum(so, (int)ownerFirm, "ownerFirm");
            TrySetBool(so, isBossTerminal, "isBossTerminal");
            TrySetString(so, terminalLabel, "terminalLabel");
            so.ApplyModifiedPropertiesWithoutUndo();

            float deskWidth = isBossTerminal ? 2.1f : 1.7f;
            float monitorWidth = isBossTerminal ? 1.15f : 0.78f;

            CreateBox("DeskBody", deskRoot.transform, new Vector3(0f, 0.39f, 0f),
                new Vector3(deskWidth, 0.78f, 0.90f), deskMat, true);
            CreateBox("DeskAccentStrip", deskRoot.transform, new Vector3(0f, 0.79f, -0.42f),
                new Vector3(deskWidth, 0.06f, 0.08f), accentMat, false);
            CreateBox("MonitorStand", deskRoot.transform, new Vector3(0f, 0.88f, 0.12f),
                new Vector3(0.16f, 0.22f, 0.16f), palette.PropDark, false);
            CreateBox("MonitorScreen", deskRoot.transform, new Vector3(0f, 1.14f, 0.12f),
                new Vector3(monitorWidth, 0.48f, 0.07f), palette.EmissiveScreen, false);

            CreateWorldLabel("Label", deskRoot.transform, new Vector3(0f, 1.72f, 0f), 0f,
                worldLabel, 0.19f, palette.WorldText, useLocalPos: true);
        }

        // --------------------------------------------------------------------
        // Station 3 — SABOTAGE, COFFEE & SECRETARY (North-East, x: +4..+15, z: +10)
        // --------------------------------------------------------------------

        private static void BuildStation3SabotageCoffeeSecretary(
            Transform stationsRoot,
            Transform lightsRoot,
            PlaygroundPalette palette,
            ref WiringCounts counts)
        {
            Transform root = new GameObject("Station3_SabotageCoffeeSecretary").transform;
            root.SetParent(stationsRoot, false);

            CreateWorldLabel("Label_Station3", root, new Vector3(10.0f, 3.90f, 13.75f), 0f,
                "STATION 3 — SABOTAGE, COFFEE & SECRETARY", 0.34f, palette.WorldText);

            // 1. Firm A Breaker Panel wired to 2 overhead Firm A test lights
            Light[] firmATestLights =
            {
                CreateBreakerTestLight("Light_Test_FirmA_1", lightsRoot, root, new Vector3(4.3f, 4.10f, 12.2f), Hex("#9BD4FF"), palette.FirmAAccent),
                CreateBreakerTestLight("Light_Test_FirmA_2", lightsRoot, root, new Vector3(5.9f, 4.10f, 12.2f), Hex("#9BD4FF"), palette.FirmAAccent)
            };
            CreateBreakerPanelStation("BreakerPanel_FirmA", root, new Vector3(5.1f, 0f, 13.55f), FirmId.FirmA, firmATestLights,
                "FIRM A BREAKER", palette.FirmAAccent, palette);
            counts.Breakers++;

            // 2. Firm B Breaker Panel wired to 2 overhead Firm B test lights
            Light[] firmBTestLights =
            {
                CreateBreakerTestLight("Light_Test_FirmB_1", lightsRoot, root, new Vector3(7.5f, 4.10f, 12.2f), Hex("#FFB0B0"), palette.FirmBAccent),
                CreateBreakerTestLight("Light_Test_FirmB_2", lightsRoot, root, new Vector3(9.1f, 4.10f, 12.2f), Hex("#FFB0B0"), palette.FirmBAccent)
            };
            CreateBreakerPanelStation("BreakerPanel_FirmB", root, new Vector3(8.3f, 0f, 13.55f), FirmId.FirmB, firmBTestLights,
                "FIRM B BREAKER", palette.FirmBAccent, palette);
            counts.Breakers++;

            // 3. Breakroom Fire (Firm A) on North wall counter
            CreateBreakroomFireStation("BreakroomFire_FirmA", root, new Vector3(11.4f, 0f, 13.20f), FirmId.FirmA, palette);
            counts.BreakroomFires++;

            // 4. Saboteur Kit Locker (Firm A) on North wall
            CreateSaboteurLockerStation("SaboteurLocker_FirmA", root, new Vector3(14.5f, 0f, 13.40f), FirmId.FirmA, palette);
            counts.SaboteurLockers++;

            // 5. Coffee Bar with 3 CoffeeMachineInteractables (Firm A, Firm B, Neutral Café)
            CreateBox("CoffeeBar_Counter", root, new Vector3(6.6f, 0.46f, 10.0f),
                new Vector3(5.4f, 0.92f, 0.95f), palette.NeutralWood, true);
            CreateCoffeeMachineStation("CoffeeMachine_FirmA", root, new Vector3(4.6f, 0.92f, 10.0f), FirmId.FirmA,
                "COFFEE (FIRM A)", palette.FirmAAccent, palette);
            CreateCoffeeMachineStation("CoffeeMachine_FirmB", root, new Vector3(6.6f, 0.92f, 10.0f), FirmId.FirmB,
                "COFFEE (FIRM B)", palette.FirmBAccent, palette);
            CreateCoffeeMachineStation("CoffeeMachine_NeutralCafe", root, new Vector3(8.6f, 0.92f, 10.0f), FirmId.None,
                "COFFEE (NEUTRAL CAFE)", palette.PropLight, palette);
            counts.CoffeeMachines += 3;

            // 6. Firm A & Firm B PrinterInteractables
            CreatePrinterStation("Printer_FirmA", root, new Vector3(11.4f, 0f, 10.0f), FirmId.FirmA,
                "PRINTER (FIRM A)", palette.FirmAAccent, palette);
            CreatePrinterStation("Printer_FirmB", root, new Vector3(13.8f, 0f, 10.0f), FirmId.FirmB,
                "PRINTER (FIRM B)", palette.FirmBAccent, palette);
            counts.Printers += 2;

            // 7. Lobby Secretary NPC + SecretaryInteractable
            CreateSecretaryStation("TestingSecretary", root, new Vector3(15.2f, 0f, 7.2f), palette);
            counts.Secretaries++;
        }

        private static Light CreateBreakerTestLight(
            string name,
            Transform lightsRoot,
            Transform fixtureParent,
            Vector3 pos,
            Color color,
            Material accentMat)
        {
            CreateBox($"{name}_Fixture", fixtureParent, pos + new Vector3(0f, 0.25f, 0f),
                new Vector3(0.55f, 0.14f, 0.55f), accentMat, false);

            GameObject lightGo = new GameObject(name);
            lightGo.transform.SetParent(lightsRoot, false);
            lightGo.transform.position = pos;

            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = 18f;
            light.range = 10f;
            light.shadows = LightShadows.None;
            return light;
        }

        private static void CreateBreakerPanelStation(
            string name,
            Transform parent,
            Vector3 worldPos,
            FirmId ownerFirm,
            Light[] lights,
            string label,
            Material accentMat,
            PlaygroundPalette palette)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;

            go.AddComponent<NetworkIdentity>();

            BoxCollider triggerCol = go.AddComponent<BoxCollider>();
            triggerCol.isTrigger = true;
            triggerCol.center = new Vector3(0f, 1.45f, -0.35f);
            triggerCol.size = new Vector3(1.45f, 1.85f, 1.15f);

            BreakerPanelInteractable breaker = go.AddComponent<BreakerPanelInteractable>();
            SerializedObject so = new SerializedObject(breaker);
            TrySetEnum(so, (int)ownerFirm, "ownerFirm", "firmId");
            UnityEngine.Object[] lightObjs = new UnityEngine.Object[lights.Length];
            for (int i = 0; i < lights.Length; i++) lightObjs[i] = lights[i];
            TrySetObjectRefArray(so, lightObjs, "firmLights", "officeLights", "lights");
            so.ApplyModifiedPropertiesWithoutUndo();

            CreateBox("Cabinet", go.transform, new Vector3(0f, 1.45f, 0f),
                new Vector3(1.05f, 1.35f, 0.28f), palette.DoorMetal, true);
            CreateBox("AccentBar", go.transform, new Vector3(0f, 2.02f, -0.15f),
                new Vector3(0.95f, 0.16f, 0.05f), accentMat, false);
            CreateBox("MainSwitch", go.transform, new Vector3(0f, 1.35f, -0.16f),
                new Vector3(0.22f, 0.30f, 0.08f), palette.EmissiveRed, false);

            CreateWorldLabel("Label", go.transform, new Vector3(0f, 2.45f, -0.12f), 0f,
                label, 0.19f, palette.WorldText, useLocalPos: true);
        }

        private static void CreateBreakroomFireStation(
            string name,
            Transform parent,
            Vector3 worldPos,
            FirmId ownerFirm,
            PlaygroundPalette palette)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;

            go.AddComponent<NetworkIdentity>();

            BoxCollider triggerCol = go.AddComponent<BoxCollider>();
            triggerCol.isTrigger = true;
            triggerCol.center = new Vector3(0f, 1.05f, -0.35f);
            triggerCol.size = new Vector3(2.10f, 1.45f, 1.35f);

            // Counter & Microwave/Toaster visuals
            CreateBox("Counter", go.transform, new Vector3(0f, 0.46f, 0f),
                new Vector3(2.0f, 0.92f, 0.90f), palette.Desk, true);
            CreateBox("Microwave", go.transform, new Vector3(-0.35f, 1.14f, 0f),
                new Vector3(0.68f, 0.44f, 0.48f), palette.PropLight, true);
            CreateBox("Toaster", go.transform, new Vector3(0.45f, 1.05f, 0f),
                new Vector3(0.36f, 0.26f, 0.28f), palette.DoorMetal, true);

            // Fire visual root (disabled by default, toggled by BreakroomFireInteractable)
            GameObject fireVisual = new GameObject("FireVisualRoot");
            fireVisual.transform.SetParent(go.transform, false);
            fireVisual.transform.localPosition = new Vector3(0f, 1.35f, -0.05f);
            CreateBox("FlameCore", fireVisual.transform, Vector3.zero,
                new Vector3(0.85f, 0.65f, 0.45f), palette.EmissiveRed, false, false);
            fireVisual.SetActive(false);

            BreakroomFireInteractable fireComp = go.AddComponent<BreakroomFireInteractable>();
            SerializedObject so = new SerializedObject(fireComp);
            TrySetEnum(so, (int)ownerFirm, "ownerFirm", "firmId");
            TrySetObjectRef(so, fireVisual, "fireVisualRoot");
            so.ApplyModifiedPropertiesWithoutUndo();

            CreateWorldLabel("Label", go.transform, new Vector3(0f, 2.05f, -0.10f), 0f,
                "BREAKROOM FIRE (FIRM A)", 0.18f, palette.WorldText, useLocalPos: true);
        }

        private static void CreateSaboteurLockerStation(
            string name,
            Transform parent,
            Vector3 worldPos,
            FirmId ownerFirm,
            PlaygroundPalette palette)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;

            go.AddComponent<NetworkIdentity>();

            BoxCollider triggerCol = go.AddComponent<BoxCollider>();
            triggerCol.isTrigger = true;
            triggerCol.center = new Vector3(0f, 1.05f, -0.35f);
            triggerCol.size = new Vector3(1.50f, 2.20f, 1.25f);

            SaboteurLockerInteractable locker = go.AddComponent<SaboteurLockerInteractable>();
            SerializedObject so = new SerializedObject(locker);
            TrySetEnum(so, (int)ownerFirm, "ownerFirm", "firmId");
            so.ApplyModifiedPropertiesWithoutUndo();

            CreateBox("LockerBody", go.transform, new Vector3(0f, 1.05f, 0f),
                new Vector3(1.10f, 2.10f, 0.70f), palette.FirmAAccent, true);
            CreateBox("LockerDoor", go.transform, new Vector3(0f, 1.05f, -0.36f),
                new Vector3(0.90f, 1.85f, 0.05f), palette.DoorMetal, false);

            CreateWorldLabel("Label", go.transform, new Vector3(0f, 2.40f, -0.15f), 0f,
                "SABOTEUR LOCKER (FIRM A)", 0.18f, palette.WorldText, useLocalPos: true);
        }

        private static void CreateCoffeeMachineStation(
            string name,
            Transform parent,
            Vector3 worldPos,
            FirmId ownerFirm,
            string label,
            Material accentMat,
            PlaygroundPalette palette)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;

            go.AddComponent<NetworkIdentity>();

            BoxCollider triggerCol = go.AddComponent<BoxCollider>();
            triggerCol.isTrigger = true;
            triggerCol.center = new Vector3(0f, 0.35f, -0.35f);
            triggerCol.size = new Vector3(1.25f, 1.15f, 1.30f);

            CoffeeMachineInteractable coffee = go.AddComponent<CoffeeMachineInteractable>();
            SerializedObject so = new SerializedObject(coffee);
            TrySetEnum(so, (int)ownerFirm, "ownerFirm", "firmId");
            so.ApplyModifiedPropertiesWithoutUndo();

            CreateBox("MachineBody", go.transform, new Vector3(0f, 0.28f, 0f),
                new Vector3(0.50f, 0.56f, 0.48f), palette.PropDark, true);
            CreateBox("MachineAccent", go.transform, new Vector3(0f, 0.46f, -0.25f),
                new Vector3(0.42f, 0.12f, 0.04f), accentMat, false);

            CreateWorldLabel("Label", go.transform, new Vector3(0f, 0.92f, 0f), 0f,
                label, 0.16f, palette.WorldText, useLocalPos: true);
        }

        private static void CreatePrinterStation(
            string name,
            Transform parent,
            Vector3 worldPos,
            FirmId ownerFirm,
            string label,
            Material accentMat,
            PlaygroundPalette palette)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;

            go.AddComponent<NetworkIdentity>();

            BoxCollider triggerCol = go.AddComponent<BoxCollider>();
            triggerCol.isTrigger = true;
            triggerCol.center = new Vector3(0f, 0.75f, -0.25f);
            triggerCol.size = new Vector3(1.55f, 1.50f, 1.65f);

            CreateBox("PrinterBase", go.transform, new Vector3(0f, 0.48f, 0f),
                new Vector3(1.10f, 0.96f, 1.10f), palette.PropLight, true);
            CreateBox("PrinterTop", go.transform, new Vector3(0f, 1.05f, 0f),
                new Vector3(1.04f, 0.18f, 1.02f), palette.PropDark, false);
            CreateBox("FirmStripe", go.transform, new Vector3(0f, 0.88f, -0.56f),
                new Vector3(0.85f, 0.10f, 0.05f), accentMat, false);

            GameObject fireVisual = new GameObject("FireVisualRoot");
            fireVisual.transform.SetParent(go.transform, false);
            fireVisual.transform.localPosition = new Vector3(0f, 1.38f, 0f);
            CreateBox("FlameCore", fireVisual.transform, Vector3.zero,
                new Vector3(0.75f, 0.55f, 0.55f), palette.EmissiveRed, false, false);
            fireVisual.SetActive(false);

            PrinterInteractable printer = go.AddComponent<PrinterInteractable>();
            SerializedObject so = new SerializedObject(printer);
            TrySetEnum(so, (int)ownerFirm, "ownerFirm", "firmId");
            TrySetObjectRef(so, fireVisual, "fireVisualRoot");
            so.ApplyModifiedPropertiesWithoutUndo();

            CreateWorldLabel("Label", go.transform, new Vector3(0f, 1.72f, 0f), 0f,
                label, 0.18f, palette.WorldText, useLocalPos: true);
        }

        private static void CreateSecretaryStation(string name, Transform parent, Vector3 worldPos, PlaygroundPalette palette)
        {
            // Secretary stands behind a compact reception desk facing -X (toward hall center)
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = worldPos;
            root.transform.rotation = Quaternion.Euler(0f, -90f, 0f); // local +Z faces -X

            root.AddComponent<NetworkIdentity>();

            BoxCollider triggerCol = root.AddComponent<BoxCollider>();
            triggerCol.isTrigger = true;
            triggerCol.center = new Vector3(0f, 1.15f, 0.65f);
            triggerCol.size = new Vector3(2.80f, 1.95f, 2.25f);

            root.AddComponent<SecretaryInteractable>();

            // Reception desk in front (+Z local -> -X world)
            CreateBox("ReceptionDesk", root.transform, new Vector3(0f, 0.52f, 1.05f),
                new Vector3(2.40f, 1.04f, 0.85f), palette.NeutralWood, true);
            CreateBox("ReceptionTop", root.transform, new Vector3(0f, 1.06f, 1.05f),
                new Vector3(2.55f, 0.08f, 0.95f), palette.PropLight, false);

            // Stylized Secretary NPC (non-colliding)
            CreatePrimitiveNoCollider("SecretaryBody", PrimitiveType.Capsule, root.transform,
                new Vector3(0f, 0.90f, 0f), new Vector3(0.62f, 0.90f, 0.62f), palette.PlayerBody);
            CreatePrimitiveNoCollider("SecretaryBlazer", PrimitiveType.Cube, root.transform,
                new Vector3(0f, 1.10f, 0f), new Vector3(0.66f, 0.42f, 0.42f), palette.NeutralWood);
            CreatePrimitiveNoCollider("SecretaryHead", PrimitiveType.Sphere, root.transform,
                new Vector3(0f, 1.65f, 0f), new Vector3(0.34f, 0.36f, 0.34f), palette.PlayerHead);
            CreatePrimitiveNoCollider("SecretaryVisor", PrimitiveType.Cube, root.transform,
                new Vector3(0f, 1.67f, 0.15f), new Vector3(0.24f, 0.07f, 0.06f), palette.PropDark);

            // Label facing +Z local (-X world -> local yaw 180°)
            CreateWorldLabel("Label_Secretary", root.transform, new Vector3(0f, 2.30f, 0.80f), 180f,
                "SECRETARY (BRIBE $2K)", 0.20f, palette.WorldText, useLocalPos: true);
        }

        // --------------------------------------------------------------------
        // Station 4 — IT, SECURITY & BOARDROOM (East Wall, x: +15, z: -6..+4)
        // --------------------------------------------------------------------

        private static void BuildStation4ItSecurityBoardroom(
            Transform stationsRoot,
            PlaygroundPalette palette,
            out List<Transform> firmASeats,
            out List<Transform> firmBSeats,
            ref WiringCounts counts)
        {
            Transform root = new GameObject("Station4_ItSecurityBoardroom").transform;
            root.SetParent(stationsRoot, false);

            CreateWorldLabel("Label_Station4", root, new Vector3(17.75f, 3.85f, -1.0f), 90f,
                "STATION 4 — IT, SECURITY & BOARDROOM", 0.34f, palette.WorldText);

            // 1. Firm A ServerTerminalInteractable (x = 15.8, z = +3.2)
            GameObject serverGo = new GameObject("ServerTerminal_FirmA");
            serverGo.transform.SetParent(root, false);
            serverGo.transform.position = new Vector3(15.8f, 0f, 3.2f);
            serverGo.AddComponent<NetworkIdentity>();

            BoxCollider serverCol = serverGo.AddComponent<BoxCollider>();
            serverCol.isTrigger = true;
            serverCol.center = new Vector3(-0.35f, 1.05f, 0f);
            serverCol.size = new Vector3(1.65f, 1.50f, 2.00f);

            ServerTerminalInteractable serverTerm = serverGo.AddComponent<ServerTerminalInteractable>();
            SerializedObject serverSo = new SerializedObject(serverTerm);
            TrySetEnum(serverSo, (int)FirmId.FirmA, "ownerFirm", "firmId");
            serverSo.ApplyModifiedPropertiesWithoutUndo();

            CreateBox("ServerRack", serverGo.transform, new Vector3(1.35f, 1.15f, 0f),
                new Vector3(0.90f, 2.30f, 1.20f), palette.PropDark, true);
            CreateBox("ServerLED", serverGo.transform, new Vector3(0.88f, 1.80f, 0f),
                new Vector3(0.05f, 0.14f, 0.75f), palette.EmissiveGreen, false);
            CreateBox("IT_Desk", serverGo.transform, new Vector3(0f, 0.39f, 0f),
                new Vector3(0.95f, 0.78f, 1.65f), palette.Desk, true);
            CreateBox("IT_Monitor", serverGo.transform, new Vector3(0.12f, 1.06f, 0f),
                new Vector3(0.08f, 0.48f, 0.95f), palette.EmissiveScreen, false);
            CreateWorldLabel("Label_IT", serverGo.transform, new Vector3(-0.10f, 1.75f, 0f), 90f,
                "IT SERVER TERMINAL (FIRM A)", 0.18f, palette.WorldText, useLocalPos: true);
            counts.ServerTerminals++;

            // 2. 4 Live Angled URP Security Cameras overlooking the 4 corners of the Testing Hall
            Transform camsRoot = new GameObject("SecurityCameras").transform;
            camsRoot.SetParent(root, false);

            Camera[] hallCameras =
            {
                CreateSecurityCamera("SecCam_Hall_NW", camsRoot, new Vector3(-16.5f, 4.05f, 12.5f), new Vector3(-4.0f, 1.2f, 9.5f), 70f, palette.PropDark),
                CreateSecurityCamera("SecCam_Hall_NE", camsRoot, new Vector3(16.5f, 4.05f, 12.5f), new Vector3(9.5f, 1.2f, 10.0f), 70f, palette.PropDark),
                CreateSecurityCamera("SecCam_Hall_SW", camsRoot, new Vector3(-16.5f, 4.05f, -12.5f), new Vector3(-6.0f, 1.1f, -9.0f), 70f, palette.PropDark),
                CreateSecurityCamera("SecCam_Hall_SE", camsRoot, new Vector3(16.5f, 4.05f, -12.5f), new Vector3(8.5f, 1.1f, -7.5f), 70f, palette.PropDark)
            };
            counts.SecurityCameras += hallCameras.Length;

            // 3. Firm A SecurityMonitorInteractable wired to the 4 live cameras (x = 15.8, z = +0.2)
            GameObject monitorGo = new GameObject("SecurityMonitor_FirmA");
            monitorGo.transform.SetParent(root, false);
            monitorGo.transform.position = new Vector3(15.8f, 0f, 0.2f);
            monitorGo.AddComponent<NetworkIdentity>();

            BoxCollider monitorCol = monitorGo.AddComponent<BoxCollider>();
            monitorCol.isTrigger = true;
            monitorCol.center = new Vector3(-0.35f, 1.10f, 0f);
            monitorCol.size = new Vector3(1.55f, 1.50f, 1.90f);

            SecurityMonitorInteractable monitorComp = monitorGo.AddComponent<SecurityMonitorInteractable>();
            SerializedObject monitorSo = new SerializedObject(monitorComp);
            TrySetEnum(monitorSo, (int)FirmId.FirmA, "ownerFirm", "firmId");
            UnityEngine.Object[] camObjects = new UnityEngine.Object[hallCameras.Length];
            for (int i = 0; i < hallCameras.Length; i++) camObjects[i] = hallCameras[i];
            TrySetObjectRefArray(monitorSo, camObjects, "securityCameras", "cameras");
            TrySetStringArray(monitorSo, TestingHallCameraNames, "cameraNames", "cameraLabels");
            monitorSo.ApplyModifiedPropertiesWithoutUndo();

            CreateBox("MonitorStand", monitorGo.transform, new Vector3(0f, 0.45f, 0f),
                new Vector3(0.85f, 0.90f, 1.65f), palette.PropDark, true);
            CreateBox("MonitorScreens", monitorGo.transform, new Vector3(0.08f, 1.22f, 0f),
                new Vector3(0.12f, 0.56f, 1.45f), palette.EmissiveScreen, false);
            CreateWorldLabel("Label_SecurityMonitor", monitorGo.transform, new Vector3(-0.10f, 1.85f, 0f), 90f,
                "SECURITY MONITOR (4 CAMS)", 0.18f, palette.WorldText, useLocalPos: true);
            counts.SecurityMonitors++;

            // 4. Firm A BoardroomScreenInteractable on East Wall (x = 17.65, y = 2.05, z = -4.5)
            CreateBox("BoardroomScreen_Frame", root, new Vector3(17.78f, 2.05f, -4.5f),
                new Vector3(0.14f, 2.20f, 4.80f), palette.PropDark, false);

            GameObject screenGo = new GameObject("BoardroomScreen_FirmA");
            screenGo.transform.SetParent(root, false);
            screenGo.transform.position = new Vector3(17.68f, 2.05f, -4.5f);
            screenGo.AddComponent<NetworkIdentity>();

            BoxCollider screenCol = screenGo.AddComponent<BoxCollider>();
            screenCol.isTrigger = true;
            screenCol.center = new Vector3(-0.65f, -0.25f, 0f);
            screenCol.size = new Vector3(1.60f, 2.40f, 4.80f);

            BoardroomScreenInteractable screenComp = screenGo.AddComponent<BoardroomScreenInteractable>();

            CreateBox("ScreenDisplay", screenGo.transform, Vector3.zero,
                new Vector3(0.06f, 1.95f, 4.50f), palette.EmissiveScreen, false, false);

            GameObject screenTextGo = new GameObject("ScreenTextMesh");
            screenTextGo.transform.SetParent(screenGo.transform, false);
            screenTextGo.transform.localPosition = new Vector3(-0.08f, 0.05f, 0f);
            screenTextGo.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            TextMesh screenTm = ConfigureWorldTextMesh(
                screenTextGo,
                "BOARDROOM SCREEN | FIRM A\n[E] Open Boardroom Strategy & Shop Panel",
                30,
                0.028f,
                Hex("#E8FAFF"),
                palette.WorldText);

            SerializedObject screenSo = new SerializedObject(screenComp);
            TrySetEnum(screenSo, (int)FirmId.FirmA, "ownerFirm");
            TrySetObjectRef(screenSo, screenTm, "screenTextMesh");
            screenSo.ApplyModifiedPropertiesWithoutUndo();

            CreateWorldLabel("Label_BoardroomScreen", root, new Vector3(17.60f, 3.35f, -4.5f), 90f,
                "BOARDROOM SCREEN", 0.24f, palette.WorldText);
            counts.BoardroomScreens++;

            // 5. 4 BoardroomSeat_FirmA_1..4 & 4 BoardroomSeat_FirmB_1..4 seats nearby
            Transform seatsRoot = new GameObject("BoardroomSeats").transform;
            seatsRoot.SetParent(root, false);

            firmASeats = new List<Transform>(4);
            firmBSeats = new List<Transform>(4);

            for (int i = 0; i < 4; i++)
            {
                float z = -6.0f + i * 1.0f;

                GameObject seatA = new GameObject($"BoardroomSeat_FirmA_{i + 1}");
                seatA.transform.SetParent(seatsRoot, false);
                seatA.transform.position = new Vector3(15.2f, 0.1f, z);
                seatA.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                CreateBox($"Pad_FirmA_{i + 1}", seatsRoot, new Vector3(15.2f, 0.015f, z),
                    new Vector3(0.70f, 0.03f, 0.70f), palette.FirmAAccent, false);
                firmASeats.Add(seatA.transform);

                GameObject seatB = new GameObject($"BoardroomSeat_FirmB_{i + 1}");
                seatB.transform.SetParent(seatsRoot, false);
                seatB.transform.position = new Vector3(13.6f, 0.1f, z);
                seatB.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                CreateBox($"Pad_FirmB_{i + 1}", seatsRoot, new Vector3(13.6f, 0.015f, z),
                    new Vector3(0.70f, 0.03f, 0.70f), palette.FirmBAccent, false);
                firmBSeats.Add(seatB.transform);
            }

            counts.BoardroomSeats += firmASeats.Count + firmBSeats.Count;
        }

        private static Camera CreateSecurityCamera(
            string name,
            Transform parent,
            Vector3 worldPos,
            Vector3 lookTarget,
            float fieldOfView,
            Material housingMat)
        {
            GameObject camGo = new GameObject(name);
            camGo.transform.SetParent(parent, false);
            camGo.transform.position = worldPos;
            camGo.transform.LookAt(lookTarget, Vector3.up);

            Camera cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = fieldOfView;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 80f;
            cam.depth = -5f;
            cam.enabled = false;

            UniversalAdditionalCameraData camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = false;

            // Never add AudioListener on security cameras
            CreateBox("CCTV_Housing", camGo.transform,
                new Vector3(0f, 0.04f, -0.18f), new Vector3(0.18f, 0.14f, 0.26f), housingMat, false, true);

            return cam;
        }

        // --------------------------------------------------------------------
        // Station 5 — ALL 12 ITEMS RACK (South-West, x: -12..+2, z: -10)
        // --------------------------------------------------------------------

        private static void BuildStation5ItemsRack(
            Transform stationsRoot,
            PlaygroundPalette palette,
            GameObject worldPickupPrefab,
            out Transform itemRackOrigin,
            ref WiringCounts counts)
        {
            Transform root = new GameObject("Station5_All12ItemsRack").transform;
            root.SetParent(stationsRoot, false);

            CreateWorldLabel("Label_Station5", root, new Vector3(-5.0f, 3.85f, -13.75f), 180f,
                "STATION 5 — ALL 12 ITEMS RACK", 0.34f, palette.WorldText);

            // Long display table (x: -11.9..+1.9 -> center -5.0, width 13.8m, z = -10.5, top y = 0.84m)
            CreateBox("ItemsRack_Table", root, new Vector3(-5.0f, 0.42f, -10.5f),
                new Vector3(13.8f, 0.84f, 1.15f), palette.Desk, true);
            CreateBox("ItemsRack_Trim", root, new Vector3(-5.0f, 0.85f, -9.94f),
                new Vector3(13.8f, 0.06f, 0.06f), palette.PropDark, false);

            // ItemRackOrigin transform (start of the 12-item row, wired to TestingSandboxManager.itemRackOrigin)
            const float startX = -11.05f;
            const float spacingX = 1.10f;
            const float itemY = 1.06f;
            const float itemZ = -10.5f;

            GameObject originGo = new GameObject("ItemRackOrigin");
            originGo.transform.SetParent(root, false);
            originGo.transform.position = new Vector3(startX, itemY, itemZ);
            originGo.transform.rotation = Quaternion.identity;
            itemRackOrigin = originGo.transform;

            Transform pickupsGroup = new GameObject("WorldPickupItems").transform;
            pickupsGroup.SetParent(root, false);

            for (int i = 0; i < AllTwelveItems.Length; i++)
            {
                ItemType itemType = AllTwelveItems[i];
                float x = startX + i * spacingX;
                Vector3 pos = new Vector3(x, itemY, itemZ);

                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(worldPickupPrefab, pickupsGroup);
                if (instance == null)
                {
                    throw new InvalidOperationException($"Failed to instantiate WorldPickupItem prefab for {itemType}");
                }

                instance.name = $"Pickup_{itemType}";
                instance.transform.position = pos;
                instance.transform.rotation = Quaternion.identity;

                WorldPickupItem pickupComp = instance.GetComponent<WorldPickupItem>();
                if (pickupComp != null)
                {
                    SerializedObject pickupSo = new SerializedObject(pickupComp);
                    TrySetEnum(pickupSo, (int)itemType, "itemType");
                    pickupSo.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(pickupComp);
                }

                // Individual item label facing +Z (into the hall -> yaw 180°)
                CreateWorldLabel($"Label_{itemType}", root, new Vector3(x, 1.58f, itemZ - 0.15f), 180f,
                    ItemMetadata.GetDisplayName(itemType), 0.13f, palette.WorldText);

                counts.WorldPickups++;
            }
        }

        // --------------------------------------------------------------------
        // Station 6 — TEST DUMMIES ARENA (Center-South, x: +4..+12, z: -8)
        // --------------------------------------------------------------------

        private static void BuildStation6DummiesArena(
            Transform stationsRoot,
            PlaygroundPalette palette,
            out List<Transform> dummySpawnPoints,
            ref WiringCounts counts)
        {
            Transform root = new GameObject("Station6_TestDummiesArena").transform;
            root.SetParent(stationsRoot, false);

            CreateWorldLabel("Label_Station6", root, new Vector3(8.0f, 3.85f, -13.75f), 180f,
                "STATION 6 — TEST DUMMIES ARENA", 0.34f, palette.WorldText);

            // Open padded test floor visual mat (non-colliding so CharacterController walks smoothly on Hall_Floor)
            CreateBox("DummiesArena_FloorMat", root, new Vector3(8.0f, 0.015f, -8.5f),
                new Vector3(8.6f, 0.03f, 5.4f), palette.PropLight, false);

            (string padName, string label, Vector3 pos, Material accentMat)[] pads =
            {
                ("DummySpawn_FirmA_Analyst", "DUMMY: FIRM A ANALYST", new Vector3(5.2f, 0.1f, -8.5f), palette.FirmAAccent),
                ("DummySpawn_FirmB_Rival", "DUMMY: FIRM B RIVAL", new Vector3(8.0f, 0.1f, -8.5f), palette.FirmBAccent),
                ("DummySpawn_FirmB_Intern", "DUMMY: FIRM B INTERN", new Vector3(10.8f, 0.1f, -8.5f), palette.FirmBAccent)
            };

            dummySpawnPoints = new List<Transform>(pads.Length);

            for (int i = 0; i < pads.Length; i++)
            {
                var pad = pads[i];

                GameObject spawnGo = new GameObject(pad.padName);
                spawnGo.transform.SetParent(root, false);
                spawnGo.transform.position = pad.pos;
                spawnGo.transform.rotation = Quaternion.identity; // Faces +Z toward hall center
                dummySpawnPoints.Add(spawnGo.transform);

                CreateBox($"{pad.padName}_Pad", root, new Vector3(pad.pos.x, 0.035f, pad.pos.z),
                    new Vector3(1.50f, 0.03f, 1.50f), pad.accentMat, false);

                CreateWorldLabel($"Label_{pad.padName}", root, new Vector3(pad.pos.x, 2.35f, pad.pos.z), 180f,
                    pad.label, 0.17f, palette.WorldText);

                counts.DummySpawnPads++;
            }
        }

        // --------------------------------------------------------------------
        // Spawn Points, Overview Camera & Scene Managers
        // --------------------------------------------------------------------

        private static void CreateCenterSpawnPoints(
            Transform spawnsRoot,
            out List<Transform> firmASpawns,
            out List<Transform> firmBSpawns)
        {
            firmASpawns = new List<Transform>(2);
            firmBSpawns = new List<Transform>(2);

            Vector3[] firmACoords =
            {
                new Vector3(0.0f, 0.1f, 0.0f),
                new Vector3(-1.4f, 0.1f, 0.0f)
            };
            Vector3[] firmBCoords =
            {
                new Vector3(1.4f, 0.1f, 0.0f),
                new Vector3(0.0f, 0.1f, -1.4f)
            };

            for (int i = 0; i < firmACoords.Length; i++)
            {
                GameObject sp = new GameObject($"Spawn_FirmA_{i + 1}");
                sp.transform.SetParent(spawnsRoot, false);
                sp.transform.position = firmACoords[i];
                sp.transform.rotation = Quaternion.identity;
                firmASpawns.Add(sp.transform);
            }

            for (int i = 0; i < firmBCoords.Length; i++)
            {
                GameObject sp = new GameObject($"Spawn_FirmB_{i + 1}");
                sp.transform.SetParent(spawnsRoot, false);
                sp.transform.position = firmBCoords[i];
                sp.transform.rotation = Quaternion.identity;
                firmBSpawns.Add(sp.transform);
            }
        }

        private static void CreateLobbyOverviewCamera()
        {
            GameObject camGo = new GameObject("LobbyCamera");
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(0f, 3.85f, -12.8f);
            camGo.transform.LookAt(new Vector3(0f, 1.35f, 3.0f));

            Camera cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 66f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 120f;

            UniversalAdditionalCameraData camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;

            camGo.AddComponent<AudioListener>();
        }

        private static void CreateSceneManagers(
            GameObject playerPrefab,
            GameObject worldPickupPrefab,
            StockDefinition[] stockDefinitions,
            List<Transform> firmASpawns,
            List<Transform> firmBSpawns,
            List<Transform> firmABoardroomSeats,
            List<Transform> firmBBoardroomSeats,
            List<Transform> dummySpawnPoints,
            Transform itemRackOrigin)
        {
            // 1. NetworkManager
            GameObject nmGo = new GameObject("NetworkManager");

            KcpTransport kcp = nmGo.AddComponent<KcpTransport>();
#if !DISABLESTEAMWORKS
            FizzySteamworks fizzy = nmGo.AddComponent<FizzySteamworks>();
            fizzy.AllowSteamRelay = true;
            fizzy.UseNextGenSteamNetworking = true;
            fizzy.enabled = false;
#endif
            nmGo.AddComponent<SteamManager>();

            RivalFirmsNetworkManager netMgr = nmGo.AddComponent<RivalFirmsNetworkManager>();
            netMgr.transport = kcp;
            netMgr.playerPrefab = playerPrefab;
            netMgr.maxConnections = 12;
            netMgr.spawnPrefabs = new List<GameObject> { worldPickupPrefab };

            SerializedObject nmSo = new SerializedObject(netMgr);
            TrySetTransformArray(nmSo, firmASpawns, "firmASpawnPoints");
            TrySetTransformArray(nmSo, firmBSpawns, "firmBSpawnPoints");
            TrySetObjectRef(nmSo, kcp, "localTransport");
#if !DISABLESTEAMWORKS
            TrySetObjectRef(nmSo, fizzy, "steamTransport");
#endif
            nmSo.ApplyModifiedPropertiesWithoutUndo();

            nmGo.AddComponent<SteamLobby>();
            nmGo.AddComponent<ConnectionHud>();

            // 2. VoiceManager
            GameObject voiceGo = new GameObject("VoiceManager");
            voiceGo.AddComponent<VivoxProximityVoiceManager>();
            voiceGo.AddComponent<VoiceOcclusionController>();

            // 3. AllSystems (all networked managers + UI controllers + QA sandbox)
            GameObject systemsGo = new GameObject("AllSystems");
            systemsGo.AddComponent<NetworkIdentity>();

            MarketManager marketMgr = systemsGo.AddComponent<MarketManager>();
            SerializedObject marketSo = new SerializedObject(marketMgr);
            UnityEngine.Object[] stockObjs = new UnityEngine.Object[stockDefinitions.Length];
            for (int i = 0; i < stockDefinitions.Length; i++) stockObjs[i] = stockDefinitions[i];
            TrySetObjectRefArray(marketSo, stockObjs, "stockDefinitions");
            marketSo.ApplyModifiedPropertiesWithoutUndo();

            MatchLoopManager matchLoop = systemsGo.AddComponent<MatchLoopManager>();
            SerializedObject matchSo = new SerializedObject(matchLoop);
            TrySetTransformArray(matchSo, firmABoardroomSeats, "firmABoardroomSeats");
            TrySetTransformArray(matchSo, firmBBoardroomSeats, "firmBBoardroomSeats");
            matchSo.ApplyModifiedPropertiesWithoutUndo();

            systemsGo.AddComponent<FirmSystemsManager>();
            systemsGo.AddComponent<SecretRoleManager>();
            systemsGo.AddComponent<DemotionPoachingManager>();

            TestingSandboxManager sandboxMgr = systemsGo.AddComponent<TestingSandboxManager>();
            SerializedObject sandboxSo = new SerializedObject(sandboxMgr);
            TrySetTransformArray(sandboxSo, dummySpawnPoints, "dummySpawnPoints");
            TrySetObjectRef(sandboxSo, itemRackOrigin, "itemRackOrigin");
            sandboxSo.ApplyModifiedPropertiesWithoutUndo();

            // UI Components
            systemsGo.AddComponent<DeskTerminalUI>();
            systemsGo.AddComponent<MatchHud>();
            systemsGo.AddComponent<ITHackerUI>();
            systemsGo.AddComponent<InventoryHud>();
            systemsGo.AddComponent<BurnerPhoneUI>();
            systemsGo.AddComponent<PoachOfferUI>();
            systemsGo.AddComponent<SecurityCameraUI>();
            systemsGo.AddComponent<ControlsCheatSheetUI>();
            systemsGo.AddComponent<TestingSandboxHud>();
        }

        // --------------------------------------------------------------------
        // Reusable Geometry, Door & Label Helpers
        // --------------------------------------------------------------------

        private static void CreateDoorTestFrame(string name, Transform parent, Vector3 center, Material frameMat)
        {
            Transform frame = new GameObject(name).transform;
            frame.SetParent(parent, false);

            float postOffsetZ = DoorWidth * 0.5f + 0.16f;
            CreateBox("Post_N", frame, new Vector3(center.x, 1.55f, center.z + postOffsetZ),
                new Vector3(WallThickness, 3.10f, 0.32f), frameMat, true);
            CreateBox("Post_S", frame, new Vector3(center.x, 1.55f, center.z - postOffsetZ),
                new Vector3(WallThickness, 3.10f, 0.32f), frameMat, true);
            CreateBox("Header", frame, new Vector3(center.x, DoorHeight + 0.20f, center.z),
                new Vector3(WallThickness, 0.40f, DoorWidth + 0.64f), frameMat, true);
        }

        private static void CreateInteractiveDoor(
            string name,
            Transform parent,
            Vector3 openingCenter,
            float yawDegrees,
            float width,
            float height,
            bool isLocked,
            bool unlockableFromInside,
            FirmId requiredKeycardFirm,
            FirmId backdoorAlarmFirm,
            Material leafMat,
            Material handleMat)
        {
            GameObject doorRoot = new GameObject(name);
            doorRoot.transform.SetParent(parent, false);
            doorRoot.transform.position = openingCenter;
            doorRoot.transform.rotation = Quaternion.Euler(0f, yawDegrees, 0f);

            doorRoot.AddComponent<NetworkIdentity>();
            OfficeDoor doorComp = doorRoot.AddComponent<OfficeDoor>();

            GameObject pivot = new GameObject("DoorPivot");
            pivot.transform.SetParent(doorRoot.transform, false);
            pivot.transform.localPosition = new Vector3(-width * 0.5f, 0f, 0f);

            float leafWidth = width - 0.06f;
            float leafHeight = height - 0.04f;
            GameObject leaf = CreateBox("DoorLeaf", pivot.transform,
                new Vector3(width * 0.5f, leafHeight * 0.5f, 0f),
                new Vector3(leafWidth, leafHeight, 0.10f), leafMat, true, false);

            CreateBox("DoorHandle", leaf.transform,
                new Vector3(leafWidth * 0.38f, -0.25f, 0f),
                new Vector3(0.18f, 0.06f, 0.22f), handleMat, false, false);

            SerializedObject doorSo = new SerializedObject(doorComp);
            TrySetBool(doorSo, isLocked, "isLocked");
            TrySetBool(doorSo, unlockableFromInside, "unlockableFromInside");
            TrySetEnum(doorSo, (int)requiredKeycardFirm, "requiredKeycardFirm");
            TrySetEnum(doorSo, (int)backdoorAlarmFirm, "backdoorAlarmFirm");
            TrySetObjectRef(doorSo, pivot.transform, "doorPanel");
            TrySetObjectRef(doorSo, leaf.GetComponent<Collider>(), "blockingCollider");
            doorSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CreateSolidWall(
            string name,
            Transform parent,
            Vector3 start,
            Vector3 end,
            float height,
            Material mat)
        {
            Vector3 mid = (start + end) * 0.5f;
            Vector3 delta = end - start;
            float len = delta.magnitude;

            bool alongX = Mathf.Abs(delta.x) >= Mathf.Abs(delta.z);
            Vector3 size = alongX
                ? new Vector3(len + WallThickness, height, WallThickness)
                : new Vector3(WallThickness, height, len + WallThickness);

            CreateBox(name, parent, new Vector3(mid.x, height * 0.5f, mid.z), size, mat, true);
        }

        private static GameObject CreateBox(
            string name,
            Transform parent,
            Vector3 localPos,
            Vector3 scale,
            Material mat,
            bool keepCollider,
            bool isStatic = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.isStatic = isStatic;

            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null)
            {
                r.sharedMaterial = mat;
            }

            if (!keepCollider)
            {
                Collider col = go.GetComponent<Collider>();
                if (col != null)
                {
                    UnityEngine.Object.DestroyImmediate(col);
                }
            }

            return go;
        }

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

        private static void CreatePointLight(string name, Transform parent, Vector3 pos, Color color, float intensity, float range)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;

            Light light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
        }

        private static TextMesh ConfigureWorldTextMesh(
            GameObject go,
            string text,
            int fontSize,
            float charSize,
            Color color,
            Material worldTextMat)
        {
            TextMesh tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.fontSize = fontSize;
            tm.characterSize = charSize;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null && worldTextMat != null)
            {
                if (tm.font != null && tm.font.material != null && worldTextMat.mainTexture == null)
                {
                    worldTextMat.SetTexture("_MainTex", tm.font.material.mainTexture);
                }
                mr.sharedMaterial = worldTextMat;
            }

            return tm;
        }

        private static void CreateWorldLabel(
            string name,
            Transform parent,
            Vector3 pos,
            float yawDegrees,
            string text,
            float charSize,
            Material worldTextMat,
            bool useLocalPos = false)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            if (useLocalPos)
            {
                go.transform.localPosition = pos;
                go.transform.localRotation = Quaternion.Euler(0f, yawDegrees, 0f);
            }
            else
            {
                go.transform.position = pos;
                go.transform.rotation = Quaternion.Euler(0f, yawDegrees, 0f);
            }

            ConfigureWorldTextMesh(go, text, 36, charSize * 0.28f, Hex("#1A1D24"), worldTextMat);
        }

        // --------------------------------------------------------------------
        // SerializedObject Safe Wiring Helpers
        // --------------------------------------------------------------------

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

        private static void TrySetBool(SerializedObject so, bool value, params string[] fieldNames)
        {
            foreach (string field in fieldNames)
            {
                SerializedProperty prop = so.FindProperty(field);
                if (prop != null && prop.propertyType == SerializedPropertyType.Boolean)
                {
                    prop.boolValue = value;
                    return;
                }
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

        private static void TrySetString(SerializedObject so, string value, params string[] fieldNames)
        {
            foreach (string field in fieldNames)
            {
                SerializedProperty prop = so.FindProperty(field);
                if (prop != null && prop.propertyType == SerializedPropertyType.String)
                {
                    prop.stringValue = value;
                    return;
                }
            }
        }

        private static void TrySetTransformArray(SerializedObject so, List<Transform> transforms, params string[] fieldNames)
        {
            foreach (string field in fieldNames)
            {
                SerializedProperty prop = so.FindProperty(field);
                if (prop != null && prop.isArray)
                {
                    prop.arraySize = transforms.Count;
                    for (int i = 0; i < transforms.Count; i++)
                    {
                        prop.GetArrayElementAtIndex(i).objectReferenceValue = transforms[i];
                    }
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

        private static void TrySetStringArray(SerializedObject so, string[] items, params string[] fieldNames)
        {
            foreach (string field in fieldNames)
            {
                SerializedProperty prop = so.FindProperty(field);
                if (prop != null && prop.isArray)
                {
                    prop.arraySize = items.Length;
                    for (int i = 0; i < items.Length; i++)
                    {
                        prop.GetArrayElementAtIndex(i).stringValue = items[i];
                    }
                    return;
                }
            }
        }

        private static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;
        }
    }
}
