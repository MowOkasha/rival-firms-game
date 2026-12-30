using System;
using System.Collections.Generic;
using System.IO;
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
    /// Builds the complete Milestone 1 "Across the Hall" office graybox scene,
    /// URP stylized graybox materials, and Mirror-ready Player prefab.
    /// </summary>
    public static class AcrossTheHallSceneBuilder
    {
        private const string MaterialsDir = "Assets/Materials/Graybox";
        private const string PrefabsDir = "Assets/Prefabs";
        private const string ScenesDir = "Assets/Scenes";
        private const string SettingsDir = "Assets/Settings";

        private const string PlayerPrefabPath = PrefabsDir + "/Player.prefab";
        private const string ScenePath = ScenesDir + "/AcrossTheHall.unity";
        private const string VolumeProfilePath = SettingsDir + "/AcrossTheHallVolumeProfile.asset";

        // Core architectural dimensions (meters)
        private const float CeilingHeight = 3.8f;
        private const float WallThickness = 0.25f;
        private const float FloorThickness = 0.20f;
        private const float DoorWidthStandard = 2.2f;
        private const float DoorHeightStandard = 2.7f;
        private const float DoorWidthEntrance = 2.4f;
        private const float DoorHeightEntrance = 2.8f;

        private struct GrayboxPalette
        {
            public Material FirmAFloor;
            public Material FirmAWall;
            public Material FirmAAccent;

            public Material FirmBFloor;
            public Material FirmBWall;
            public Material FirmBAccent;

            public Material NeutralFloor;
            public Material NeutralWall;
            public Material NeutralWood;

            public Material MaintFloor;
            public Material MaintWall;

            public Material Ceiling;
            public Material Glass;
            public Material Blinds;
            public Material DoorWood;
            public Material DoorMetal;
            public Material Desk;
            public Material PropDark;
            public Material PropLight;
            public Material EmissiveScreen;
            public Material EmissiveAmber;
            public Material EmissiveGreen;
            public Material EmissiveRed;
            public Material PlayerBody;
            public Material PlayerHead;
        }

        [MenuItem("Rival Firms/Build Milestone 1 Scene")]
        public static string BuildMilestone1Scene()
        {
            EnsureDirectories();
            EnsureSteamAppIdFile();

            GrayboxPalette palette = CreateOrLoadMaterials();
            GameObject playerPrefab = BuildAndSavePlayerPrefab(palette);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            scene.name = "AcrossTheHall";

            ConfigureEnvironmentAndLighting();

            Transform worldRoot = new GameObject("Environment").transform;
            Transform doorsRoot = new GameObject("InteractiveDoors").transform;
            Transform blindsRoot = new GameObject("InteractiveBlinds").transform;
            Transform lightsRoot = new GameObject("Lighting").transform;
            Transform spawnsRoot = new GameObject("SpawnPoints").transform;

            BuildSharedNeutralZone(worldRoot, palette, lightsRoot);
            BuildFirmOffice("FirmA", -1f, worldRoot, doorsRoot, blindsRoot, lightsRoot, palette);
            BuildFirmOffice("FirmB", +1f, worldRoot, doorsRoot, blindsRoot, lightsRoot, palette);
            BuildMaintenanceCorridor(worldRoot, lightsRoot, palette);

            List<Transform> firmASpawns = CreateFirmSpawnPoints("FirmA", -1f, spawnsRoot);
            List<Transform> firmBSpawns = CreateFirmSpawnPoints("FirmB", +1f, spawnsRoot);

            CreateLobbyOverviewCamera();
            CreateSceneManagers(playerPrefab, firmASpawns, firmBSpawns);

            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
            if (!saved)
            {
                throw new InvalidOperationException($"Failed to save scene at {ScenePath}");
            }

            RegisterSceneInBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string summary =
                $"Built Milestone 1 'Across the Hall' scene at {ScenePath}, " +
                $"Player prefab at {PlayerPrefabPath}, and URP graybox materials in {MaterialsDir}. " +
                $"Footprint: 54m x 24m (x: -27..+27, z: -10..+14, ceiling: {CeilingHeight}m). " +
                $"Spawns: {firmASpawns.Count} Firm A, {firmBSpawns.Count} Firm B.";
            Debug.Log($"[AcrossTheHallSceneBuilder] {summary}");
            return summary;
        }

        private static void EnsureDirectories()
        {
            EnsureFolder("Assets", "Materials");
            EnsureFolder("Assets/Materials", "Graybox");
            EnsureFolder("Assets", "Prefabs");
            EnsureFolder("Assets", "Scenes");
            EnsureFolder("Assets", "Settings");
        }

        private static void EnsureFolder(string parent, string child)
        {
            string fullPath = $"{parent}/{child}";
            if (!AssetDatabase.IsValidFolder(fullPath))
            {
                AssetDatabase.CreateFolder(parent, child);
            }
        }

        private static void EnsureSteamAppIdFile()
        {
            try
            {
                string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
                string appIdPath = Path.Combine(projectRoot, "steam_appid.txt");
                if (!File.Exists(appIdPath))
                {
                    File.WriteAllText(appIdPath, "480\n");
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[AcrossTheHallSceneBuilder] Could not verify steam_appid.txt: {ex.Message}");
            }
        }

        // --------------------------------------------------------------------
        // 1. URP Stylized Graybox Materials
        // --------------------------------------------------------------------

        private static GrayboxPalette CreateOrLoadMaterials()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null)
            {
                throw new InvalidOperationException("Could not find 'Universal Render Pipeline/Lit' shader.");
            }

            GrayboxPalette p = new GrayboxPalette
            {
                // Firm A — Cool Corporate Blue
                FirmAFloor = CreateLitMaterial(urpLit, "Mat_FirmA_Floor", Hex("#2C3E54"), 0.05f, 0.35f),
                FirmAWall = CreateLitMaterial(urpLit, "Mat_FirmA_Wall", Hex("#DCE5F0"), 0.0f, 0.25f),
                FirmAAccent = CreateLitMaterial(urpLit, "Mat_FirmA_Accent", Hex("#2364AA"), 0.1f, 0.45f),

                // Firm B — Rival Crimson / Burgundy
                FirmBFloor = CreateLitMaterial(urpLit, "Mat_FirmB_Floor", Hex("#462D34"), 0.05f, 0.35f),
                FirmBWall = CreateLitMaterial(urpLit, "Mat_FirmB_Wall", Hex("#EFE0E2"), 0.0f, 0.25f),
                FirmBAccent = CreateLitMaterial(urpLit, "Mat_FirmB_Accent", Hex("#A62639"), 0.1f, 0.45f),

                // Shared Neutral Lobby & Café — Warm Cream / Honeyed Wood
                NeutralFloor = CreateLitMaterial(urpLit, "Mat_Neutral_Floor", Hex("#E4D8C4"), 0.05f, 0.42f),
                NeutralWall = CreateLitMaterial(urpLit, "Mat_Neutral_Wall", Hex("#F2E8D5"), 0.0f, 0.22f),
                NeutralWood = CreateLitMaterial(urpLit, "Mat_Neutral_Wood", Hex("#8E6542"), 0.05f, 0.38f),

                // Maintenance Corridor — Industrial Dark Concrete
                MaintFloor = CreateLitMaterial(urpLit, "Mat_Maint_Floor", Hex("#34383D"), 0.05f, 0.25f),
                MaintWall = CreateLitMaterial(urpLit, "Mat_Maint_Wall", Hex("#464B52"), 0.05f, 0.20f),

                // Shared Architectural & Props
                Ceiling = CreateLitMaterial(urpLit, "Mat_Ceiling", Hex("#EAEAE6"), 0.0f, 0.15f),
                Glass = CreateGlassMaterial(urpLit, "Mat_Glass", new Color(0.68f, 0.87f, 0.95f, 0.28f)),
                Blinds = CreateLitMaterial(urpLit, "Mat_Blinds", Hex("#3A424D"), 0.05f, 0.22f),
                DoorWood = CreateLitMaterial(urpLit, "Mat_Door_Wood", Hex("#6F4A2E"), 0.05f, 0.38f),
                DoorMetal = CreateLitMaterial(urpLit, "Mat_Door_Metal", Hex("#6A747E"), 0.45f, 0.50f),
                Desk = CreateLitMaterial(urpLit, "Mat_Desk", Hex("#C8B9A6"), 0.05f, 0.35f),
                PropDark = CreateLitMaterial(urpLit, "Mat_Prop_Dark", Hex("#2A2E35"), 0.20f, 0.40f),
                PropLight = CreateLitMaterial(urpLit, "Mat_Prop_Light", Hex("#D6D9DF"), 0.15f, 0.45f),

                // Emissive Accents
                EmissiveScreen = CreateEmissiveMaterial(urpLit, "Mat_Emissive_Screen", Hex("#1C4E6E"), Hex("#36B8FF") * 1.6f),
                EmissiveAmber = CreateEmissiveMaterial(urpLit, "Mat_Emissive_Amber", Hex("#8C5518"), Hex("#FFB347") * 1.8f),
                EmissiveGreen = CreateEmissiveMaterial(urpLit, "Mat_Emissive_Green", Hex("#1F6B3B"), Hex("#35D461") * 1.5f),
                EmissiveRed = CreateEmissiveMaterial(urpLit, "Mat_Emissive_Red", Hex("#7A1D24"), Hex("#FF3B47") * 1.6f),

                // Player Stylized Graybox
                PlayerBody = CreateLitMaterial(urpLit, "Mat_Player_Body", Hex("#CFD5DF"), 0.05f, 0.30f),
                PlayerHead = CreateLitMaterial(urpLit, "Mat_Player_Head", Hex("#E8D6C3"), 0.0f, 0.25f)
            };

            return p;
        }

        private static Material CreateLitMaterial(Shader shader, string name, Color color, float metallic, float smoothness)
        {
            string assetPath = $"{MaterialsDir}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Surface", 0f);
            mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_EMISSION");
            mat.renderQueue = (int)RenderQueue.Geometry;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateEmissiveMaterial(Shader shader, string name, Color baseColor, Color emissionColor)
        {
            Material mat = CreateLitMaterial(shader, name, baseColor, 0.1f, 0.5f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emissionColor);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateGlassMaterial(Shader shader, string name, Color tint)
        {
            string assetPath = $"{MaterialsDir}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Metallic", 0.05f);
            mat.SetFloat("_Smoothness", 0.90f);
            mat.SetFloat("_Surface", 1f); // Transparent
            mat.SetFloat("_Blend", 0f);   // Alpha
            mat.SetFloat("_AlphaClip", 0f);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // --------------------------------------------------------------------
        // 2. Player Prefab
        // --------------------------------------------------------------------

        private static GameObject BuildAndSavePlayerPrefab(GrayboxPalette palette)
        {
            GameObject root = new GameObject("Player");
            root.tag = "Player";

            CharacterController cc = root.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.stepOffset = 0.35f;
            cc.slopeLimit = 45f;

            root.AddComponent<NetworkIdentity>();

            NetworkTransformReliable netTransform = root.AddComponent<NetworkTransformReliable>();
            netTransform.syncPosition = true;
            netTransform.syncRotation = true;
            netTransform.syncScale = false;

            NetworkedPlayerController controller = root.AddComponent<NetworkedPlayerController>();

            // Body Capsule visual (no collider; CharacterController handles collision)
            GameObject body = CreatePrimitiveNoCollider("Body", PrimitiveType.Capsule, root.transform,
                new Vector3(0f, 0.9f, 0f), new Vector3(0.65f, 0.9f, 0.65f), palette.PlayerBody);

            // Firm-colored torso badge mesh
            GameObject badgeTorso = CreatePrimitiveNoCollider("BadgeTorso", PrimitiveType.Cube, root.transform,
                new Vector3(0f, 1.12f, 0f), new Vector3(0.68f, 0.42f, 0.44f), palette.FirmAAccent);

            // Head pivot at y = 1.65 with Camera + AudioListener disabled by default
            GameObject head = new GameObject("Head");
            head.transform.SetParent(root.transform, false);
            head.transform.localPosition = new Vector3(0f, 1.65f, 0f);

            Camera cam = head.AddComponent<Camera>();
            cam.fieldOfView = 70f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 120f;
            cam.enabled = false;
            UniversalAdditionalCameraData camData = head.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;

            AudioListener listener = head.AddComponent<AudioListener>();
            listener.enabled = false;

            // Visual head & facing visor (visible to remote players)
            CreatePrimitiveNoCollider("HeadVisual", PrimitiveType.Sphere, head.transform,
                Vector3.zero, new Vector3(0.34f, 0.36f, 0.34f), palette.PlayerHead);
            CreatePrimitiveNoCollider("Visor", PrimitiveType.Cube, head.transform,
                new Vector3(0f, 0.02f, 0.15f), new Vector3(0.24f, 0.08f, 0.08f), palette.PropDark);

            // Wire exact SerializedFields on NetworkedPlayerController
            SerializedObject controllerSo = new SerializedObject(controller);
            TrySetObjectRef(controllerSo, cam, "playerCamera");
            TrySetObjectRef(controllerSo, listener, "audioListener");
            TrySetObjectRef(controllerSo, head.transform, "headTransform");
            TrySetObjectRefArray(controllerSo, new UnityEngine.Object[] { badgeTorso.GetComponent<Renderer>() }, "firmVisualRenderers");
            controllerSo.ApplyModifiedPropertiesWithoutUndo();

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            UnityEngine.Object.DestroyImmediate(root);

            if (savedPrefab == null)
            {
                throw new InvalidOperationException($"Failed to save Player prefab at {PlayerPrefabPath}");
            }

            return savedPrefab;
        }

        // --------------------------------------------------------------------
        // 3. Environment, Lighting & Global URP Volume
        // --------------------------------------------------------------------

        private static void ConfigureEnvironmentAndLighting()
        {
            // Gradient ambient lighting so shadows stay alive and warm/cool balanced
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("#8BA4BE");
            RenderSettings.ambientEquatorColor = Hex("#7E7A74");
            RenderSettings.ambientGroundColor = Hex("#3A332D");
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Hex("#2B303A");
            RenderSettings.fogStartDistance = 42f;
            RenderSettings.fogEndDistance = 95f;

            // Warm key directional light
            GameObject sunGo = new GameObject("Directional Light");
            sunGo.transform.rotation = Quaternion.Euler(42f, -32f, 0f);
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = Hex("#FFF2DC");
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.65f;

            // Global URP Volume for crisp stylized tonemapping & subtle emissive bloom
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumeProfilePath);
            }

            if (!profile.TryGet(out Tonemapping tonemapping))
            {
                tonemapping = profile.Add<Tonemapping>(true);
            }
            tonemapping.mode.Override(TonemappingMode.ACES);

            if (!profile.TryGet(out Bloom bloom))
            {
                bloom = profile.Add<Bloom>(true);
            }
            bloom.intensity.Override(0.30f);
            bloom.threshold.Override(1.10f);

            if (!profile.TryGet(out Vignette vignette))
            {
                vignette = profile.Add<Vignette>(true);
            }
            vignette.intensity.Override(0.20f);

            if (!profile.TryGet(out ColorAdjustments colorAdj))
            {
                colorAdj = profile.Add<ColorAdjustments>(true);
            }
            colorAdj.saturation.Override(8f);
            colorAdj.contrast.Override(5f);

            EditorUtility.SetDirty(profile);

            GameObject volGo = new GameObject("Global Volume");
            Volume vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;
        }

        // --------------------------------------------------------------------
        // 4. Shared Neutral Zone (x: -7..+7, z: -10..+10)
        // --------------------------------------------------------------------

        private static void BuildSharedNeutralZone(Transform parent, GrayboxPalette palette, Transform lightsRoot)
        {
            Transform zone = new GameObject("SharedNeutralZone").transform;
            zone.SetParent(parent, false);

            // Floor & Ceiling
            CreateSlab("Neutral_Floor", zone, new Vector3(0f, -FloorThickness * 0.5f, 0f),
                new Vector3(14f, FloorThickness, 20f), palette.NeutralFloor);
            CreateSlab("Neutral_Ceiling", zone, new Vector3(0f, CeilingHeight + FloorThickness * 0.5f, 0f),
                new Vector3(14f, FloorThickness, 20f), palette.Ceiling);

            // Front Wall (z = -10) and Back Wall separating from Maintenance Corridor (z = +10)
            CreateSolidWall("Neutral_FrontWall", zone, new Vector3(-7f, 0f, -10f), new Vector3(7f, 0f, -10f),
                CeilingHeight, palette.NeutralWall);
            CreateSolidWall("Neutral_BackWall", zone, new Vector3(-7f, 0f, 10f), new Vector3(7f, 0f, 10f),
                CeilingHeight, palette.NeutralWall);

            // Warm wood baseboard trim along front & back walls
            CreateBox("Neutral_Trim_Back", zone, new Vector3(0f, 0.12f, 9.84f),
                new Vector3(13.6f, 0.24f, 0.08f), palette.NeutralWood, false);
            CreateBox("Neutral_Trim_Front", zone, new Vector3(0f, 0.12f, -9.84f),
                new Vector3(13.6f, 0.24f, 0.08f), palette.NeutralWood, false);

            // Elevators on Front Wall (z = -9.8)
            Transform elevators = new GameObject("Elevators").transform;
            elevators.SetParent(zone, false);
            float[] elevatorXs = { -3.4f, 0f, 3.4f };
            for (int i = 0; i < elevatorXs.Length; i++)
            {
                float ex = elevatorXs[i];
                CreateBox($"ElevatorFrame_{i + 1}", elevators, new Vector3(ex, 1.4f, -9.82f),
                    new Vector3(2.2f, 2.8f, 0.18f), palette.PropDark, true);
                CreateBox($"ElevatorDoors_{i + 1}", elevators, new Vector3(ex, 1.35f, -9.76f),
                    new Vector3(1.85f, 2.6f, 0.08f), palette.DoorMetal, false);
                CreateBox($"ElevatorIndicator_{i + 1}", elevators, new Vector3(ex, 2.95f, -9.82f),
                    new Vector3(0.55f, 0.16f, 0.08f), palette.EmissiveAmber, false);
            }
            CreateWorldLabel("Label_Elevators", elevators, new Vector3(0f, 3.35f, -9.75f), 180f, "ELEVATORS", 0.34f);

            // Main Lobby Reception & Planters
            Transform lobby = new GameObject("MainLobby").transform;
            lobby.SetParent(zone, false);
            CreateBox("ReceptionDesk", lobby, new Vector3(0f, 0.52f, -5.6f),
                new Vector3(3.4f, 1.04f, 1.0f), palette.NeutralWood, true);
            CreateBox("ReceptionTop", lobby, new Vector3(0f, 1.06f, -5.6f),
                new Vector3(3.55f, 0.08f, 1.15f), palette.PropLight, false);
            CreateBox("ReceptionMonitor", lobby, new Vector3(0f, 1.32f, -5.45f),
                new Vector3(0.65f, 0.42f, 0.06f), palette.EmissiveScreen, false);
            CreateWorldLabel("Label_MainLobby", lobby, new Vector3(0f, 3.35f, -5.6f), 0f, "SHARED NEUTRAL LOBBY", 0.32f);

            // Decorative Lobby Benches
            CreateBox("LobbyBench_W", lobby, new Vector3(-4.5f, 0.25f, -6.5f),
                new Vector3(1.8f, 0.5f, 0.65f), palette.NeutralWood, true);
            CreateBox("LobbyBench_E", lobby, new Vector3(4.5f, 0.25f, -6.5f),
                new Vector3(1.8f, 0.5f, 0.65f), palette.NeutralWood, true);

            // Coffee Shop / Café (z: +1 to +9.5)
            Transform cafe = new GameObject("CoffeeShop_Cafe").transform;
            cafe.SetParent(zone, false);
            CreateBox("CafeCounter", cafe, new Vector3(0f, 0.52f, 7.6f),
                new Vector3(6.2f, 1.04f, 1.1f), palette.NeutralWood, true);
            CreateBox("CafeCounterTop", cafe, new Vector3(0f, 1.06f, 7.6f),
                new Vector3(6.4f, 0.08f, 1.25f), palette.PropLight, false);
            CreateBox("CafeEspressoMachine", cafe, new Vector3(-1.4f, 1.38f, 7.75f),
                new Vector3(0.9f, 0.56f, 0.55f), palette.PropDark, true);
            CreateBox("CafePastryCase", cafe, new Vector3(1.5f, 1.35f, 7.55f),
                new Vector3(1.4f, 0.50f, 0.65f), palette.Glass, false);
            CreateBox("CafeMenuBoard", cafe, new Vector3(0f, 2.35f, 9.80f),
                new Vector3(4.6f, 1.2f, 0.10f), palette.PropDark, false);
            CreateWorldLabel("Label_Cafe", cafe, new Vector3(0f, 2.45f, 9.70f), 0f, "SKYLINE CAFE", 0.34f);

            // 4 Café Tables with Chairs (leaving wide aisles)
            Vector3[] tablePositions =
            {
                new Vector3(-3.6f, 0f, 4.4f),
                new Vector3(3.6f, 0f, 4.4f),
                new Vector3(-3.6f, 0f, 1.6f),
                new Vector3(3.6f, 0f, 1.6f)
            };
            for (int i = 0; i < tablePositions.Length; i++)
            {
                CreateCafeTable($"CafeTable_{i + 1}", cafe, tablePositions[i], palette);
            }

            // Neutral Zone Overhead Lighting
            CreatePointLight("Light_Neutral_Lobby", lightsRoot, new Vector3(0f, 3.4f, -4.5f), Hex("#FFF4E4"), 14f, 14f);
            CreatePointLight("Light_Neutral_Cafe", lightsRoot, new Vector3(0f, 3.4f, 4.8f), Hex("#FFEBD0"), 15f, 14f);
        }

        // --------------------------------------------------------------------
        // 5. Mirrored Firm Office Builder (side = -1 for Firm A West, +1 for Firm B East)
        // --------------------------------------------------------------------

        private static void BuildFirmOffice(
            string firmName,
            float side,
            Transform worldRoot,
            Transform doorsRoot,
            Transform blindsRoot,
            Transform lightsRoot,
            GrayboxPalette palette)
        {
            bool isFirmA = side < 0f;
            Material floorMat = isFirmA ? palette.FirmAFloor : palette.FirmBFloor;
            Material wallMat = isFirmA ? palette.FirmAWall : palette.FirmBWall;
            Material accentMat = isFirmA ? palette.FirmAAccent : palette.FirmBAccent;
            Color lightTint = isFirmA ? Hex("#E8F2FF") : Hex("#FFF0EC");

            Transform firmRoot = new GameObject($"{firmName}_Office").transform;
            firmRoot.SetParent(worldRoot, false);

            // Floor & Ceiling slabs (x: [7..27] * side -> center at 17 * side, size 20 x 20)
            CreateSlab($"{firmName}_Floor", firmRoot, new Vector3(side * 17f, -FloorThickness * 0.5f, 0f),
                new Vector3(20f, FloorThickness, 20f), floorMat);
            CreateSlab($"{firmName}_Ceiling", firmRoot, new Vector3(side * 17f, CeilingHeight + FloorThickness * 0.5f, 0f),
                new Vector3(20f, FloorThickness, 20f), palette.Ceiling);

            // ---- Perimeter Walls ----
            // Front wall (z = -10, x: 7..27)
            CreateSolidWall($"{firmName}_FrontWall", firmRoot,
                new Vector3(side * 7f, 0f, -10f), new Vector3(side * 27f, 0f, -10f), CeilingHeight, wallMat);

            // Outer side wall (x = 27, z: -10..+10)
            CreateSolidWall($"{firmName}_OuterWall", firmRoot,
                new Vector3(side * 27f, 0f, -10f), new Vector3(side * 27f, 0f, 10f), CeilingHeight, wallMat);

            // Neutral Lobby Divider Wall (x = 7, z: -10..+10) with Main Entrance Doorway at z = -2.0
            CreateWallWithOpeningZ($"{firmName}_EntranceWall", firmRoot, side * 7f, -10f, 10f,
                -2.0f, DoorWidthEntrance, DoorHeightEntrance, wallMat);
            CreateInteractiveDoor($"{firmName}_MainEntranceDoor", doorsRoot,
                new Vector3(side * 7f, 0f, -2.0f), 90f, DoorWidthEntrance, DoorHeightEntrance,
                false, palette.DoorWood, palette.PropDark, $"{firmName} Main Entrance");

            // Accent Banner above Main Entrance facing Neutral Lobby
            CreateBox($"{firmName}_EntranceSignBar", firmRoot,
                new Vector3(side * 6.82f, 3.25f, -2.0f), new Vector3(0.12f, 0.55f, 3.6f), accentMat, false);
            CreateWorldLabel($"{firmName}_EntranceLabel", firmRoot,
                new Vector3(side * 6.72f, 3.25f, -2.0f), isFirmA ? -90f : 90f,
                isFirmA ? "FIRM A — APEX CAPITAL" : "FIRM B — CRIMSON PARTNERS", 0.25f);

            // Back Wall to Maintenance Corridor (z = +10, x: 7..27) with Locked Backdoor in Breaker Closet at x = 24
            // yaw = 180° so local +Z points INTO the Breaker Closet (z < 10), allowing unlockableFromInside
            CreateWallWithOpeningX($"{firmName}_BackWall", firmRoot, 10f, side * 7f, side * 27f,
                side * 24f, DoorWidthStandard, DoorHeightStandard, wallMat);
            CreateInteractiveDoor($"{firmName}_MaintenanceBackdoor", doorsRoot,
                new Vector3(side * 24f, 0f, 10f), 180f, DoorWidthStandard, DoorHeightStandard,
                true, palette.DoorMetal, palette.EmissiveRed, $"{firmName} Maintenance Backdoor");

            // ---- Interior Partition Walls for All 6 Rooms ----

            // 1. Boss's Glass Office (x: 19..27, z: -10..-2)
            // North wall of Boss Office (z = -2, x: 19..27) separating from Printer Corner
            CreateSolidWall($"{firmName}_Boss_NorthWall", firmRoot,
                new Vector3(side * 19f, 0f, -2f), new Vector3(side * 27f, 0f, -2f), CeilingHeight, wallMat);

            // Glass wall facing Trading Floor (x = 19, z: -10..-2) with Doorway at z = -4.0
            BuildBossGlassWallAndBlinds(firmName, side, firmRoot, doorsRoot, blindsRoot, palette, wallMat, accentMat);

            // 2. Printer & Records Corner (x: 19..27, z: -2..+4)
            // Semi-open archway to Trading Floor at x = 19, z = +1.0 (3.0m wide)
            CreateWallWithOpeningZ($"{firmName}_Printer_Partition", firmRoot, side * 19f, -2f, 4f,
                1.0f, 3.0f, 2.9f, wallMat);

            // 3. North Room Row Divider Wall (z = +4, x: 7..27) separating Trading Floor & Printer Corner from Breakroom, Server Room, Breaker Closet
            // Breakroom (x: 7..14): open doorway at x = 10.5 (width 2.2m)
            CreateWallWithOpeningX($"{firmName}_Breakroom_SouthWall", firmRoot, 4f, side * 7f, side * 14f,
                side * 10.5f, DoorWidthStandard, DoorHeightStandard, wallMat);

            // Server & Mail Room (x: 14..21): interactive door at x = 17.5
            CreateWallWithOpeningX($"{firmName}_Server_SouthWall", firmRoot, 4f, side * 14f, side * 21f,
                side * 17.5f, DoorWidthStandard, DoorHeightStandard, wallMat);
            CreateInteractiveDoor($"{firmName}_ServerRoomDoor", doorsRoot,
                new Vector3(side * 17.5f, 0f, 4f), 0f, DoorWidthStandard, DoorHeightStandard,
                false, palette.DoorMetal, palette.PropDark, $"{firmName} Server Room");

            // Breaker / Utility Closet (x: 21..27): interactive door at x = 24.0
            CreateWallWithOpeningX($"{firmName}_Breaker_SouthWall", firmRoot, 4f, side * 21f, side * 27f,
                side * 24.0f, DoorWidthStandard, DoorHeightStandard, wallMat);
            CreateInteractiveDoor($"{firmName}_BreakerClosetDoor", doorsRoot,
                new Vector3(side * 24.0f, 0f, 4f), 0f, DoorWidthStandard, DoorHeightStandard,
                false, palette.DoorMetal, palette.PropDark, $"{firmName} Breaker Closet");

            // Divider between Breakroom & Server Room (x = 14, z: 4..10) — solid
            CreateSolidWall($"{firmName}_Breakroom_Server_Wall", firmRoot,
                new Vector3(side * 14f, 0f, 4f), new Vector3(side * 14f, 0f, 10f), CeilingHeight, wallMat);

            // Divider between Server Room & Breaker Closet (x = 21, z: 4..10) with interior service doorway at z = 7.0
            // Allows Saboteurs entering from Maintenance -> Breaker Closet to slip straight into Server Room!
            CreateWallWithOpeningZ($"{firmName}_Server_Breaker_Wall", firmRoot, side * 21f, 4f, 10f,
                7.0f, 2.0f, DoorHeightStandard, wallMat);

            // ---- Room Props & Labels (All 6 Rooms) ----
            PopulateTradingFloor(firmName, side, firmRoot, palette, accentMat);
            PopulateBossOffice(firmName, side, firmRoot, palette, accentMat);
            PopulatePrinterCorner(firmName, side, firmRoot, palette);
            PopulateBreakroom(firmName, side, firmRoot, palette);
            PopulateServerRoom(firmName, side, firmRoot, palette);
            PopulateBreakerCloset(firmName, side, firmRoot, palette);

            // ---- Overhead Indoor Lights ----
            CreatePointLight($"Light_{firmName}_Trading", lightsRoot, new Vector3(side * 13f, 3.4f, -3.0f), lightTint, 18f, 16f);
            CreatePointLight($"Light_{firmName}_Boss", lightsRoot, new Vector3(side * 23f, 3.4f, -6.0f), lightTint, 12f, 11f);
            CreatePointLight($"Light_{firmName}_Printer", lightsRoot, new Vector3(side * 23f, 3.4f, 1.0f), lightTint, 10f, 9f);
            CreatePointLight($"Light_{firmName}_Breakroom", lightsRoot, new Vector3(side * 10.5f, 3.4f, 7.0f), Hex("#FFF2DC"), 11f, 10f);
            CreatePointLight($"Light_{firmName}_Server", lightsRoot, new Vector3(side * 17.5f, 3.4f, 7.0f), Hex("#CFE5FF"), 10f, 9f);
            CreatePointLight($"Light_{firmName}_Breaker", lightsRoot, new Vector3(side * 24f, 3.4f, 7.0f), Hex("#FFE4B8"), 9f, 8f);
        }

        private static void BuildBossGlassWallAndBlinds(
            string firmName,
            float side,
            Transform firmRoot,
            Transform doorsRoot,
            Transform blindsRoot,
            GrayboxPalette palette,
            Material wallMat,
            Material accentMat)
        {
            float wallX = side * 19f;
            float doorZ = -4.0f;
            float halfDoor = DoorWidthStandard * 0.5f;

            // Header beam above entire glass wall (y: 2.7..3.8)
            CreateBox($"{firmName}_BossGlass_Header", firmRoot,
                new Vector3(wallX, (DoorHeightStandard + CeilingHeight) * 0.5f, -6.0f),
                new Vector3(WallThickness, CeilingHeight - DoorHeightStandard, 8.0f), wallMat, true);

            // Solid low kickplate + glass pane South of door (z: -10 to doorZ - halfDoor = -5.1, length 4.9m)
            float southMin = -10f;
            float southMax = doorZ - halfDoor;
            float southCenter = (southMin + southMax) * 0.5f;
            float southLen = southMax - southMin;

            CreateBox($"{firmName}_BossGlass_KickSouth", firmRoot,
                new Vector3(wallX, 0.45f, southCenter), new Vector3(WallThickness, 0.9f, southLen), accentMat, true);
            CreateBox($"{firmName}_BossGlass_PaneSouth", firmRoot,
                new Vector3(wallX, 1.80f, southCenter), new Vector3(0.08f, 1.8f, southLen), palette.Glass, true);

            // Solid low kickplate + glass pane North of door (z: doorZ + halfDoor = -2.9 to -2.0, length 0.9m)
            float northMin = doorZ + halfDoor;
            float northMax = -2.0f;
            float northCenter = (northMin + northMax) * 0.5f;
            float northLen = northMax - northMin;

            CreateBox($"{firmName}_BossGlass_KickNorth", firmRoot,
                new Vector3(wallX, 0.45f, northCenter), new Vector3(WallThickness, 0.9f, northLen), accentMat, true);
            CreateBox($"{firmName}_BossGlass_PaneNorth", firmRoot,
                new Vector3(wallX, 1.80f, northCenter), new Vector3(0.08f, 1.8f, northLen), palette.Glass, true);

            // Boss Office Interactive Door at z = -4.0
            CreateInteractiveDoor($"{firmName}_BossOfficeDoor", doorsRoot,
                new Vector3(wallX, 0f, doorZ), 90f, DoorWidthStandard, DoorHeightStandard,
                false, palette.DoorWood, palette.PropDark, $"{firmName} Boss Office");

            // Interactive BossBlinds covering the glass panes on the interior side of Boss Office
            GameObject blindsGo = new GameObject($"{firmName}_BossBlinds");
            blindsGo.transform.SetParent(blindsRoot, false);
            blindsGo.transform.position = new Vector3(wallX + side * 0.16f, 1.80f, southCenter);
            blindsGo.AddComponent<NetworkIdentity>();
            BossBlinds blindsComp = blindsGo.AddComponent<BossBlinds>();

            GameObject blindsVisual = new GameObject("BlindsVisual");
            blindsVisual.transform.SetParent(blindsGo.transform, false);
            blindsVisual.transform.localPosition = Vector3.zero;

            // Main blind covering South glass pane
            GameObject southBlind = CreateBox("BlindPanel_South", blindsVisual.transform,
                Vector3.zero, new Vector3(0.06f, 1.78f, southLen - 0.06f), palette.Blinds, true, false);
            // Secondary blind covering North glass pane
            GameObject northBlind = CreateBox("BlindPanel_North", blindsVisual.transform,
                new Vector3(0f, 0f, northCenter - southCenter), new Vector3(0.06f, 1.78f, northLen - 0.06f), palette.Blinds, true, false);

            // Interactable switch box collider on the blinds header so players can always toggle blinds when open
            BoxCollider interactCol = blindsGo.AddComponent<BoxCollider>();
            interactCol.isTrigger = true;
            interactCol.center = new Vector3(0f, 0.75f, 0f);
            interactCol.size = new Vector3(0.35f, 0.50f, southLen);

            SerializedObject blindsSo = new SerializedObject(blindsComp);
            TrySetObjectRef(blindsSo, blindsVisual.transform, "blindsMeshTransform");
            TrySetObjectRefArray(blindsSo,
                new UnityEngine.Object[] { southBlind.GetComponent<Renderer>(), northBlind.GetComponent<Renderer>() },
                "blindsRenderers");
            blindsSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void PopulateTradingFloor(string firmName, float side, Transform firmRoot, GrayboxPalette palette, Material accentMat)
        {
            Transform room = new GameObject("Room_TradingFloor").transform;
            room.SetParent(firmRoot, false);

            // 4 Analyst Desks + PC Monitors
            Vector3[] deskCoords =
            {
                new Vector3(side * 11.0f, 0f, -5.5f),
                new Vector3(side * 15.5f, 0f, -5.5f),
                new Vector3(side * 11.0f, 0f, -0.5f),
                new Vector3(side * 15.5f, 0f, -0.5f)
            };
            for (int i = 0; i < deskCoords.Length; i++)
            {
                CreateAnalystDesk($"AnalystDesk_{i + 1}", room, deskCoords[i], side, palette);
            }

            // Giant Wall-Mounted Stock Ticker Board on Front Wall (z = -9.8)
            CreateBox("StockTicker_Frame", room, new Vector3(side * 13.0f, 2.55f, -9.80f),
                new Vector3(7.4f, 1.15f, 0.14f), palette.PropDark, false);
            CreateBox("StockTicker_Display", room, new Vector3(side * 13.0f, 2.55f, -9.71f),
                new Vector3(7.0f, 0.85f, 0.05f), palette.EmissiveScreen, false);
            CreateBox("StockTicker_UpBar", room, new Vector3(side * 11.2f, 2.25f, -9.68f),
                new Vector3(1.6f, 0.10f, 0.04f), palette.EmissiveGreen, false);
            CreateBox("StockTicker_DownBar", room, new Vector3(side * 14.8f, 2.25f, -9.68f),
                new Vector3(1.6f, 0.10f, 0.04f), palette.EmissiveRed, false);
            CreateWorldLabel("Label_StockTicker", room, new Vector3(side * 13.0f, 3.30f, -9.75f), 180f, "LIVE STOCK TICKER", 0.30f);

            // Performance Board on Lobby-Side Wall (x = side * 7.2, z = -6.5)
            CreateBox("PerformanceBoard_Frame", room, new Vector3(side * 7.22f, 2.05f, -6.5f),
                new Vector3(0.12f, 1.65f, 3.2f), accentMat, false);
            CreateBox("PerformanceBoard_Surface", room, new Vector3(side * 7.30f, 2.05f, -6.5f),
                new Vector3(0.05f, 1.45f, 2.95f), palette.PropLight, false);
            CreateWorldLabel("Label_PerformanceBoard", room, new Vector3(side * 7.36f, 2.98f, -6.5f),
                side < 0f ? 90f : -90f, "PERFORMANCE BOARD", 0.24f);
        }

        private static void PopulateBossOffice(string firmName, float side, Transform firmRoot, GrayboxPalette palette, Material accentMat)
        {
            Transform room = new GameObject("Room_BossGlassOffice").transform;
            room.SetParent(firmRoot, false);

            // Executive Main Buy/Sell Terminal Desk
            Vector3 deskPos = new Vector3(side * 23.5f, 0f, -6.2f);
            CreateBox("MainBuySellTerminal_Desk", room, deskPos + new Vector3(0f, 0.39f, 0f),
                new Vector3(1.4f, 0.78f, 2.4f), palette.DoorWood, true);
            CreateBox("MainBuySellTerminal_Screen", room, deskPos + new Vector3(-side * 0.25f, 1.05f, 0f),
                new Vector3(0.10f, 0.52f, 1.25f), palette.EmissiveScreen, false);
            CreateBox("BossChair", room, deskPos + new Vector3(side * 1.15f, 0.55f, 0f),
                new Vector3(0.65f, 1.10f, 0.65f), palette.PropDark, true);
            CreateWorldLabel("Label_BossTerminal", room, deskPos + new Vector3(0f, 1.75f, 0f),
                side < 0f ? -90f : 90f, "MAIN BUY/SELL TERMINAL", 0.20f);

            // Security Camera Monitor Bank
            Vector3 camPos = new Vector3(side * 25.8f, 0f, -3.2f);
            CreateBox("SecurityMonitor_Stand", room, camPos + new Vector3(0f, 0.45f, 0f),
                new Vector3(0.8f, 0.90f, 1.6f), palette.PropDark, true);
            CreateBox("SecurityMonitor_Screens", room, camPos + new Vector3(-side * 0.1f, 1.22f, 0f),
                new Vector3(0.12f, 0.55f, 1.4f), palette.EmissiveScreen, false);
            CreateWorldLabel("Label_SecurityMonitor", room, camPos + new Vector3(-side * 0.25f, 1.80f, 0f),
                side < 0f ? -90f : 90f, "SECURITY CAMERAS", 0.18f);

            // Saboteur Kit Locker
            Vector3 lockerPos = new Vector3(side * 25.4f, 0f, -9.2f);
            CreateBox("SaboteurKitLocker_Body", room, lockerPos + new Vector3(0f, 1.05f, 0f),
                new Vector3(1.1f, 2.10f, 0.7f), accentMat, true);
            CreateBox("SaboteurKitLocker_DoorTrim", room, lockerPos + new Vector3(0f, 1.05f, 0.36f),
                new Vector3(0.9f, 1.85f, 0.05f), palette.DoorMetal, false);
            CreateWorldLabel("Label_SaboteurLocker", room, lockerPos + new Vector3(0f, 2.35f, 0.25f),
                0f, "SABOTEUR KIT LOCKER", 0.18f);

            CreateWorldLabel("Label_BossOffice", room, new Vector3(side * 23.0f, 3.30f, -6.0f),
                side < 0f ? -90f : 90f, "BOSS'S GLASS OFFICE", 0.28f);
        }

        private static void PopulatePrinterCorner(string firmName, float side, Transform firmRoot, GrayboxPalette palette)
        {
            Transform room = new GameObject("Room_PrinterAndRecords").transform;
            room.SetParent(firmRoot, false);

            // Office Printer / Copier Station
            Vector3 printerPos = new Vector3(side * 25.5f, 0f, 1.0f);
            CreateBox("Printer_Base", room, printerPos + new Vector3(0f, 0.48f, 0f),
                new Vector3(1.1f, 0.96f, 1.35f), palette.PropLight, true);
            CreateBox("Printer_ScannerTop", room, printerPos + new Vector3(0f, 1.05f, 0f),
                new Vector3(1.05f, 0.18f, 1.25f), palette.PropDark, false);
            CreateBox("Printer_StatusLED", room, printerPos + new Vector3(-side * 0.56f, 0.92f, 0f),
                new Vector3(0.05f, 0.10f, 0.25f), palette.EmissiveGreen, false);
            CreateWorldLabel("Label_Printer", room, printerPos + new Vector3(-side * 0.2f, 1.65f, 0f),
                side < 0f ? -90f : 90f, "PRINTER STATION", 0.20f);

            // 3 Filing Cabinets
            CreateBox("FilingCabinet_1", room, new Vector3(side * 26.2f, 0.72f, -1.0f),
                new Vector3(0.65f, 1.44f, 0.75f), palette.DoorMetal, true);
            CreateBox("FilingCabinet_2", room, new Vector3(side * 26.2f, 0.72f, 2.7f),
                new Vector3(0.65f, 1.44f, 0.75f), palette.DoorMetal, true);
            CreateBox("FilingCabinet_3", room, new Vector3(side * 22.0f, 0.72f, -1.35f),
                new Vector3(1.4f, 1.44f, 0.65f), palette.DoorMetal, true);

            CreateWorldLabel("Label_PrinterCorner", room, new Vector3(side * 23.0f, 3.30f, 1.0f),
                side < 0f ? -90f : 90f, "PRINTER & RECORDS", 0.26f);
        }

        private static void PopulateBreakroom(string firmName, float side, Transform firmRoot, GrayboxPalette palette)
        {
            Transform room = new GameObject("Room_Breakroom").transform;
            room.SetParent(firmRoot, false);

            // Kitchenette Counter along North wall (z = 9.25)
            CreateBox("Breakroom_Counter", room, new Vector3(side * 10.5f, 0.46f, 9.25f),
                new Vector3(4.8f, 0.92f, 0.90f), palette.Desk, true);

            // Coffee Machine, Microwave, Toaster
            CreateBox("CoffeeMachine", room, new Vector3(side * 9.0f, 1.18f, 9.30f),
                new Vector3(0.45f, 0.52f, 0.45f), palette.PropDark, true);
            CreateBox("Microwave", room, new Vector3(side * 10.5f, 1.14f, 9.30f),
                new Vector3(0.68f, 0.44f, 0.48f), palette.PropLight, true);
            CreateBox("Toaster", room, new Vector3(side * 11.9f, 1.05f, 9.30f),
                new Vector3(0.36f, 0.26f, 0.28f), palette.DoorMetal, true);

            CreateWorldLabel("Label_Appliances", room, new Vector3(side * 10.5f, 1.85f, 9.20f),
                0f, "COFFEE / MICROWAVE / TOASTER", 0.16f);

            // Watercooler
            CreateBox("Watercooler_Base", room, new Vector3(side * 7.75f, 0.50f, 6.8f),
                new Vector3(0.50f, 1.00f, 0.50f), palette.PropLight, true);
            CreateBox("Watercooler_Jug", room, new Vector3(side * 7.75f, 1.24f, 6.8f),
                new Vector3(0.36f, 0.48f, 0.36f), palette.Glass, false);

            // Breakroom Table & Chairs
            CreateCafeTable("Breakroom_Table", room, new Vector3(side * 10.8f, 0f, 6.6f), palette);
            CreateWorldLabel("Label_Breakroom", room, new Vector3(side * 10.5f, 3.30f, 7.0f), 0f, "BREAKROOM", 0.28f);
        }

        private static void PopulateServerRoom(string firmName, float side, Transform firmRoot, GrayboxPalette palette)
        {
            Transform room = new GameObject("Room_ServerAndMail").transform;
            room.SetParent(firmRoot, false);

            // 3 Server Racks along North wall
            float[] rackXs = { 15.5f, 17.5f, 19.5f };
            for (int i = 0; i < rackXs.Length; i++)
            {
                float rx = side * rackXs[i];
                CreateBox($"ServerRack_{i + 1}", room, new Vector3(rx, 1.15f, 9.15f),
                    new Vector3(0.95f, 2.30f, 0.90f), palette.PropDark, true);
                CreateBox($"ServerRack_LED_{i + 1}", room, new Vector3(rx, 1.85f, 8.68f),
                    new Vector3(0.65f, 0.12f, 0.04f), palette.EmissiveGreen, false);
            }

            // IT / Hacker Terminal Desk
            Vector3 itDesk = new Vector3(side * 15.8f, 0f, 6.3f);
            CreateBox("IT_Terminal_Desk", room, itDesk + new Vector3(0f, 0.38f, 0f),
                new Vector3(1.6f, 0.76f, 0.90f), palette.Desk, true);
            CreateBox("IT_Terminal_Monitor", room, itDesk + new Vector3(0f, 1.02f, 0.15f),
                new Vector3(0.95f, 0.48f, 0.08f), palette.EmissiveScreen, false);
            CreateWorldLabel("Label_ITDesk", room, itDesk + new Vector3(0f, 1.65f, 0f), 0f, "IT / HACKER TERMINAL", 0.18f);

            // Mail Sorting Shelf
            CreateBox("MailSortingShelf", room, new Vector3(side * 19.8f, 0.75f, 5.2f),
                new Vector3(1.3f, 1.50f, 0.60f), palette.NeutralWood, true);

            CreateWorldLabel("Label_ServerRoom", room, new Vector3(side * 17.5f, 3.30f, 7.0f), 0f, "SERVER & MAIL ROOM", 0.26f);
        }

        private static void PopulateBreakerCloset(string firmName, float side, Transform firmRoot, GrayboxPalette palette)
        {
            Transform room = new GameObject("Room_BreakerCloset").transform;
            room.SetParent(firmRoot, false);

            // Electrical Breaker Panel on Outer Wall (x = side * 26.75, z = 7.0)
            Vector3 panelPos = new Vector3(side * 26.75f, 1.45f, 7.0f);
            CreateBox("BreakerPanel_Cabinet", room, panelPos,
                new Vector3(0.28f, 1.35f, 1.05f), palette.DoorMetal, true);
            CreateBox("BreakerPanel_WarningLight", room, panelPos + new Vector3(-side * 0.16f, 0.42f, 0f),
                new Vector3(0.05f, 0.16f, 0.50f), palette.EmissiveAmber, false);
            CreateBox("BreakerPanel_MainSwitch", room, panelPos + new Vector3(-side * 0.16f, -0.10f, 0f),
                new Vector3(0.08f, 0.28f, 0.18f), palette.EmissiveRed, false);
            CreateWorldLabel("Label_BreakerPanel", room, panelPos + new Vector3(-side * 0.25f, 0.95f, 0f),
                side < 0f ? -90f : 90f, "ELECTRICAL BREAKER", 0.18f);

            // Utility Shelving tucked cleanly away from doors
            CreateBox("UtilityShelving", room, new Vector3(side * 26.2f, 0.95f, 4.9f),
                new Vector3(0.70f, 1.90f, 1.10f), palette.PropDark, true);

            CreateWorldLabel("Label_BreakerCloset", room, new Vector3(side * 24.0f, 3.30f, 7.0f), 0f, "BREAKER CLOSET", 0.24f);
        }

        // --------------------------------------------------------------------
        // 6. Maintenance / Utility Corridor (x: -27..+27, z: +10..+14)
        // --------------------------------------------------------------------

        private static void BuildMaintenanceCorridor(Transform worldRoot, Transform lightsRoot, GrayboxPalette palette)
        {
            Transform corr = new GameObject("MaintenanceCorridor").transform;
            corr.SetParent(worldRoot, false);

            // Floor & Ceiling (54m x 4m, centered at x = 0, z = 12)
            CreateSlab("Maint_Floor", corr, new Vector3(0f, -FloorThickness * 0.5f, 12f),
                new Vector3(54f, FloorThickness, 4f), palette.MaintFloor);
            CreateSlab("Maint_Ceiling", corr, new Vector3(0f, CeilingHeight + FloorThickness * 0.5f, 12f),
                new Vector3(54f, FloorThickness, 4f), palette.MaintWall);

            // Outer North, West, East Walls
            CreateSolidWall("Maint_NorthWall", corr, new Vector3(-27f, 0f, 14f), new Vector3(27f, 0f, 14f),
                CeilingHeight, palette.MaintWall);
            CreateSolidWall("Maint_WestWall", corr, new Vector3(-27f, 0f, 10f), new Vector3(-27f, 0f, 14f),
                CeilingHeight, palette.MaintWall);
            CreateSolidWall("Maint_EastWall", corr, new Vector3(27f, 0f, 10f), new Vector3(27f, 0f, 14f),
                CeilingHeight, palette.MaintWall);

            // Overhead Utility Pipes along the corridor ceiling
            CreateBox("Maint_Pipe_1", corr, new Vector3(0f, 3.35f, 13.45f),
                new Vector3(53.4f, 0.22f, 0.22f), palette.DoorMetal, false);
            CreateBox("Maint_Pipe_2", corr, new Vector3(0f, 3.05f, 13.55f),
                new Vector3(53.4f, 0.16f, 0.16f), palette.PropDark, false);

            // Dim warm/amber industrial point lights + ceiling fixtures
            float[] lightXs = { -22f, -13f, -4f, 4f, 13f, 22f };
            for (int i = 0; i < lightXs.Length; i++)
            {
                float lx = lightXs[i];
                CreateBox($"Maint_Fixture_{i + 1}", corr, new Vector3(lx, 3.68f, 12f),
                    new Vector3(0.60f, 0.12f, 0.22f), palette.EmissiveAmber, false);
                CreatePointLight($"Light_Maint_{i + 1}", lightsRoot, new Vector3(lx, 3.25f, 12f),
                    Hex("#FFAA44"), 5.5f, 11f);
            }

            CreateWorldLabel("Label_Maintenance", corr, new Vector3(0f, 2.85f, 13.80f), 0f, "MAINTENANCE CORRIDOR", 0.30f);
        }

        // --------------------------------------------------------------------
        // 7. Spawn Points, Overview Camera & Scene Managers
        // --------------------------------------------------------------------

        private static List<Transform> CreateFirmSpawnPoints(string firmName, float side, Transform spawnsRoot)
        {
            Transform group = new GameObject($"{firmName}_Spawns").transform;
            group.SetParent(spawnsRoot, false);

            // 6 clean Trading Floor walkway positions (y = 0.1), clear of all 4 desks
            Vector3[] offsets =
            {
                new Vector3(side * 9.0f, 0.1f, -2.8f),
                new Vector3(side * 9.0f, 0.1f, 1.5f),
                new Vector3(side * 13.2f, 0.1f, -3.0f),
                new Vector3(side * 13.2f, 0.1f, 2.0f),
                new Vector3(side * 17.4f, 0.1f, -3.0f),
                new Vector3(side * 17.4f, 0.1f, 1.8f)
            };

            List<Transform> result = new List<Transform>(offsets.Length);
            float facingYaw = side < 0f ? 90f : -90f; // Face toward Lobby / Center

            for (int i = 0; i < offsets.Length; i++)
            {
                GameObject sp = new GameObject($"Spawn_{firmName}_{i + 1}");
                sp.transform.SetParent(group, false);
                sp.transform.position = offsets[i];
                sp.transform.rotation = Quaternion.Euler(0f, facingYaw, 0f);
                result.Add(sp.transform);
            }

            return result;
        }

        private static void CreateLobbyOverviewCamera()
        {
            GameObject camGo = new GameObject("LobbyCamera");
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(0f, 3.1f, -8.8f);
            camGo.transform.LookAt(new Vector3(0f, 1.25f, 1.5f));

            Camera cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 62f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 120f;
            UniversalAdditionalCameraData camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;

            camGo.AddComponent<AudioListener>();
        }

        private static void CreateSceneManagers(
            GameObject playerPrefab,
            List<Transform> firmASpawns,
            List<Transform> firmBSpawns)
        {
            // NetworkManager GameObject
            GameObject nmGo = new GameObject("NetworkManager");

            KcpTransport kcp = nmGo.AddComponent<KcpTransport>();
#if !DISABLESTEAMWORKS
            FizzySteamworks fizzy = nmGo.AddComponent<FizzySteamworks>();
            fizzy.AllowSteamRelay = true;
            fizzy.UseNextGenSteamNetworking = true;
            fizzy.enabled = false; // Enabled automatically by UseSteamTransport() when Steam is running
#endif
            nmGo.AddComponent<SteamManager>();

            RivalFirmsNetworkManager netMgr = nmGo.AddComponent<RivalFirmsNetworkManager>();
            netMgr.transport = kcp; // KcpTransport active default for fast local testing
            netMgr.playerPrefab = playerPrefab;
            netMgr.maxConnections = 12;

            // Wire spawn point arrays and transports via SerializedObject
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

            // VoiceManager GameObject
            GameObject voiceGo = new GameObject("VoiceManager");
            voiceGo.AddComponent<VivoxProximityVoiceManager>();
            voiceGo.AddComponent<VoiceOcclusionController>();
        }

        private static void RegisterSceneInBuildSettings(string scenePath)
        {
            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(scenePath, true)
            };

            foreach (EditorBuildSettingsScene existing in EditorBuildSettings.scenes)
            {
                if (!string.Equals(existing.path, scenePath, StringComparison.OrdinalIgnoreCase))
                {
                    scenes.Add(existing);
                }
            }

            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // --------------------------------------------------------------------
        // Reusable Geometry & Component Helpers
        // --------------------------------------------------------------------

        private static void CreateAnalystDesk(string name, Transform parent, Vector3 pos, float side, GrayboxPalette palette)
        {
            Transform desk = new GameObject(name).transform;
            desk.SetParent(parent, false);
            desk.position = pos;

            CreateBox("DeskTop", desk, new Vector3(0f, 0.38f, 0f), new Vector3(1.55f, 0.76f, 0.85f), palette.Desk, true);
            CreateBox("MonitorStand", desk, new Vector3(0f, 0.86f, -0.18f), new Vector3(0.14f, 0.22f, 0.14f), palette.PropDark, false);
            CreateBox("MonitorScreen", desk, new Vector3(0f, 1.08f, -0.18f), new Vector3(0.72f, 0.42f, 0.06f), palette.EmissiveScreen, false);
            CreateBox("Chair", desk, new Vector3(0f, 0.46f, 0.72f), new Vector3(0.55f, 0.92f, 0.55f), palette.PropDark, true);
        }

        private static void CreateCafeTable(string name, Transform parent, Vector3 pos, GrayboxPalette palette)
        {
            Transform table = new GameObject(name).transform;
            table.SetParent(parent, false);
            table.position = pos;

            CreateBox("TableTop", table, new Vector3(0f, 0.74f, 0f), new Vector3(1.15f, 0.08f, 1.15f), palette.NeutralWood, true);
            CreateBox("TablePedestal", table, new Vector3(0f, 0.36f, 0f), new Vector3(0.18f, 0.72f, 0.18f), palette.PropDark, true);
            CreateBox("Chair_A", table, new Vector3(-0.82f, 0.40f, 0f), new Vector3(0.45f, 0.80f, 0.45f), palette.PropDark, true);
            CreateBox("Chair_B", table, new Vector3(0.82f, 0.40f, 0f), new Vector3(0.45f, 0.80f, 0.45f), palette.PropDark, true);
        }

        private static void CreateInteractiveDoor(
            string name,
            Transform parent,
            Vector3 openingCenter,
            float yawDegrees,
            float width,
            float height,
            bool isLocked,
            Material leafMat,
            Material handleMat,
            string displayName)
        {
            GameObject doorRoot = new GameObject(name);
            doorRoot.transform.SetParent(parent, false);
            doorRoot.transform.position = openingCenter;
            doorRoot.transform.rotation = Quaternion.Euler(0f, yawDegrees, 0f);

            doorRoot.AddComponent<NetworkIdentity>();
            OfficeDoor doorComp = doorRoot.AddComponent<OfficeDoor>();

            // Hinge pivot at left edge of doorway so rotating Y swings the door open cleanly
            GameObject pivot = new GameObject("DoorPivot");
            pivot.transform.SetParent(doorRoot.transform, false);
            pivot.transform.localPosition = new Vector3(-width * 0.5f, 0f, 0f);

            float leafWidth = width - 0.06f;
            float leafHeight = height - 0.04f;
            GameObject leaf = CreateBox("DoorLeaf", pivot.transform,
                new Vector3(width * 0.5f, leafHeight * 0.5f, 0f),
                new Vector3(leafWidth, leafHeight, 0.10f), leafMat, true, false);

            // Handle on both sides
            CreateBox("DoorHandle", leaf.transform,
                new Vector3(leafWidth * 0.38f, -0.25f, 0f),
                new Vector3(0.18f, 0.06f, 0.22f), handleMat, false, false);

            // Wire exact OfficeDoor SerializedFields
            SerializedObject doorSo = new SerializedObject(doorComp);
            TrySetBool(doorSo, isLocked, "isLocked");
            TrySetObjectRef(doorSo, pivot.transform, "doorPanel");
            TrySetObjectRef(doorSo, leaf.GetComponent<Collider>(), "blockingCollider");
            TrySetBool(doorSo, isLocked, "unlockableFromInside");
            doorSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CreateSolidWall(string name, Transform parent, Vector3 start, Vector3 end, float height, Material mat)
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

        /// <summary>Creates a wall running along the X axis at constant Z, with one doorway opening centered at openX.</summary>
        private static void CreateWallWithOpeningX(
            string name, Transform parent, float z, float xA, float xB,
            float openX, float openWidth, float openHeight, Material mat)
        {
            float minX = Mathf.Min(xA, xB);
            float maxX = Mathf.Max(xA, xB);
            float gapMin = openX - openWidth * 0.5f;
            float gapMax = openX + openWidth * 0.5f;

            if (gapMin > minX + 0.05f)
            {
                float len = gapMin - minX;
                CreateBox($"{name}_SegA", parent, new Vector3(minX + len * 0.5f, CeilingHeight * 0.5f, z),
                    new Vector3(len, CeilingHeight, WallThickness), mat, true);
            }

            if (maxX > gapMax + 0.05f)
            {
                float len = maxX - gapMax;
                CreateBox($"{name}_SegB", parent, new Vector3(gapMax + len * 0.5f, CeilingHeight * 0.5f, z),
                    new Vector3(len, CeilingHeight, WallThickness), mat, true);
            }

            float headerH = CeilingHeight - openHeight;
            if (headerH > 0.05f)
            {
                CreateBox($"{name}_Header", parent, new Vector3(openX, openHeight + headerH * 0.5f, z),
                    new Vector3(openWidth, headerH, WallThickness), mat, true);
            }
        }

        /// <summary>Creates a wall running along the Z axis at constant X, with one doorway opening centered at openZ.</summary>
        private static void CreateWallWithOpeningZ(
            string name, Transform parent, float x, float zA, float zB,
            float openZ, float openWidth, float openHeight, Material mat)
        {
            float minZ = Mathf.Min(zA, zB);
            float maxZ = Mathf.Max(zA, zB);
            float gapMin = openZ - openWidth * 0.5f;
            float gapMax = openZ + openWidth * 0.5f;

            if (gapMin > minZ + 0.05f)
            {
                float len = gapMin - minZ;
                CreateBox($"{name}_SegA", parent, new Vector3(x, CeilingHeight * 0.5f, minZ + len * 0.5f),
                    new Vector3(WallThickness, CeilingHeight, len), mat, true);
            }

            if (maxZ > gapMax + 0.05f)
            {
                float len = maxZ - gapMax;
                CreateBox($"{name}_SegB", parent, new Vector3(x, CeilingHeight * 0.5f, gapMax + len * 0.5f),
                    new Vector3(WallThickness, CeilingHeight, len), mat, true);
            }

            float headerH = CeilingHeight - openHeight;
            if (headerH > 0.05f)
            {
                CreateBox($"{name}_Header", parent, new Vector3(x, openHeight + headerH * 0.5f, openZ),
                    new Vector3(WallThickness, headerH, openWidth), mat, true);
            }
        }

        private static GameObject CreateSlab(string name, Transform parent, Vector3 center, Vector3 size, Material mat)
        {
            return CreateBox(name, parent, center, size, mat, true);
        }

        private static GameObject CreateBox(
            string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool keepCollider, bool isStatic = true)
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
            string name, PrimitiveType type, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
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

        private static Material _worldTextMaterial;

        private static Material GetOrCreateWorldTextMaterial(Font font)
        {
            if (_worldTextMaterial != null) return _worldTextMaterial;

            const string matPath = "Assets/Materials/Graybox/Mat_WorldText.mat";
            Shader shader = Shader.Find("RivalFirms/WorldTextDepthTested");
            if (shader == null)
            {
                shader = Shader.Find("GUI/3D Text Shader");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (shader != null)
            {
                mat.shader = shader;
            }

            if (font != null && font.material != null)
            {
                mat.SetTexture("_MainTex", font.material.mainTexture);
            }
            mat.SetColor("_Color", Color.white);
            EditorUtility.SetDirty(mat);
            _worldTextMaterial = mat;
            return mat;
        }

        private static void CreateWorldLabel(string name, Transform parent, Vector3 pos, float yawDegrees, string text, float charSize)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yawDegrees, 0f);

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
                mr.sharedMaterial = GetOrCreateWorldTextMaterial(tm.font);
            }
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

        private static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;
        }
    }
}
