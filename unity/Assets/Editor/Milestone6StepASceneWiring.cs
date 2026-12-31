using System;
using System.Collections.Generic;
using Mirror;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace RivalFirms.Editor
{
    /// <summary>
    /// Idempotent Milestone 6 Step A Editor wiring utility for "Rival Firms".
    /// Builds physical Conference / Boardrooms for Firm A & Firm B (with clean South-wall
    /// archways, conference tables, 6 chairs, BoardroomSeat_FirmA/B_1..6 gather transforms,
    /// and wall-mounted BoardroomStrategyScreen interactables), wires all 3 Coffee Machines
    /// (Firm A Breakroom, Firm B Breakroom, Shared Neutral Skyline Café), creates 8 live
    /// URP Security Cameras (4 per firm) wired to each firm's Boss Security Monitor, and
    /// creates the StepASystems root with SecurityCameraUI.
    /// </summary>
    public static class Milestone6StepASceneWiring
    {
        private const string ScenePath = "Assets/Scenes/AcrossTheHall.unity";
        private const string MaterialsDir = "Assets/Materials/Graybox";
        private const string WorldTextMatPath = MaterialsDir + "/Mat_WorldText.mat";

        private const string ConferenceRoomsRootName = "StepAConferenceRooms";
        private const string SecurityCamerasRootName = "StepASecurityCameras";
        private const string StepASystemsRootName = "StepASystems";

        private const float CeilingHeight = 3.8f;
        private const float WallThickness = 0.25f;
        private const float FloorThickness = 0.20f;
        private const float ArchwayWidth = 2.4f;
        private const float ArchwayHeight = 2.45f;

        private static readonly string[] DefaultCameraNames =
        {
            "Lobby Entrance",
            "Maintenance Backdoor",
            "Breakroom",
            "Printer Corner"
        };

        private struct StepAMaterials
        {
            public Material FirmAFloor;
            public Material FirmAWall;
            public Material FirmAAccent;
            public Material FirmBFloor;
            public Material FirmBWall;
            public Material FirmBAccent;
            public Material Ceiling;
            public Material Desk;
            public Material PropDark;
            public Material EmissiveScreen;
            public Material WorldText;
        }

        [MenuItem("Rival Firms/Wire Step A Conference Rooms & Props")]
        public static string WireStepA()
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

            StepAMaterials mats = LoadMaterials();

            // 2. Idempotently replace Step A roots
            DestroyRootIfExists(scene, ConferenceRoomsRootName);
            DestroyRootIfExists(scene, SecurityCamerasRootName);
            DestroyRootIfExists(scene, StepASystemsRootName);

            // 3. Build Physical Conference / Boardrooms (Firm A & Firm B)
            GameObject conferenceRoot = new GameObject(ConferenceRoomsRootName);
            SceneManager.MoveGameObjectToScene(conferenceRoot, scene);

            List<Transform> firmASeats = BuildFirmConferenceRoom(
                scene,
                conferenceRoot.transform,
                "FirmA",
                "FirmA_Office",
                FirmId.FirmA,
                -1f,
                mats,
                out bool firmAScreenWired);

            List<Transform> firmBSeats = BuildFirmConferenceRoom(
                scene,
                conferenceRoot.transform,
                "FirmB",
                "FirmB_Office",
                FirmId.FirmB,
                +1f,
                mats,
                out bool firmBScreenWired);

            WireMatchLoopBoardroomSeats(scene, firmASeats, firmBSeats);
            EditorUtility.SetDirty(conferenceRoot);

            // 4. Wire Coffee Machines (Firm A Breakroom, Firm B Breakroom, Neutral Skyline Café)
            int coffeeMachinesWired = WireAllCoffeeMachines(scene);

            // 5. Create 8 Live Security Cameras & Wire 2 Boss Security Camera Monitors
            GameObject securityCamsRoot = new GameObject(SecurityCamerasRootName);
            SceneManager.MoveGameObjectToScene(securityCamsRoot, scene);

            Camera[] firmACams = CreateFirmSecurityCameras(securityCamsRoot.transform, "FirmA", -1f, mats.PropDark);
            Camera[] firmBCams = CreateFirmSecurityCameras(securityCamsRoot.transform, "FirmB", +1f, mats.PropDark);
            EditorUtility.SetDirty(securityCamsRoot);

            int securityMonitorsWired = 0;
            if (WireFirmSecurityMonitor(scene, "FirmA_Office", FirmId.FirmA, -1f, firmACams))
            {
                securityMonitorsWired++;
            }

            if (WireFirmSecurityMonitor(scene, "FirmB_Office", FirmId.FirmB, +1f, firmBCams))
            {
                securityMonitorsWired++;
            }

            // 6. Create StepASystems root with SecurityCameraUI
            GameObject stepASystemsRoot = new GameObject(StepASystemsRootName);
            SceneManager.MoveGameObjectToScene(stepASystemsRoot, scene);
            stepASystemsRoot.AddComponent<SecurityCameraUI>();
            EditorUtility.SetDirty(stepASystemsRoot);

            // 7. Save scene & assets
            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
            if (!saved)
            {
                throw new InvalidOperationException($"Failed to save scene at {ScenePath}");
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            int screensWired = (firmAScreenWired ? 1 : 0) + (firmBScreenWired ? 1 : 0);
            int totalSeats = firmASeats.Count + firmBSeats.Count;
            int totalCameras = firmACams.Length + firmBCams.Length;

            string summary =
                $"Step A wired in {ScenePath}: " +
                $"2 Conference Rooms ({totalSeats} BoardroomSeats: {firmASeats.Count} FirmA + {firmBSeats.Count} FirmB, " +
                $"{screensWired} BoardroomScreenInteractables, 2 South-wall 2.4m archways), " +
                $"{coffeeMachinesWired} CoffeeMachineInteractables (FirmA, FirmB, Neutral Café), " +
                $"{totalCameras} URP Security Cameras (4 FirmA + 4 FirmB, disabled by default, no AudioListeners), " +
                $"{securityMonitorsWired} Boss SecurityMonitorInteractables, " +
                $"1 {StepASystemsRootName} root (SecurityCameraUI).";

            Debug.Log($"[Milestone6StepASceneWiring] {summary}");
            return summary;
        }

        // --------------------------------------------------------------------
        // 1. Materials
        // --------------------------------------------------------------------

        private static StepAMaterials LoadMaterials()
        {
            return new StepAMaterials
            {
                FirmAFloor = LoadMat("Mat_FirmA_Floor"),
                FirmAWall = LoadMat("Mat_FirmA_Wall"),
                FirmAAccent = LoadMat("Mat_FirmA_Accent"),
                FirmBFloor = LoadMat("Mat_FirmB_Floor"),
                FirmBWall = LoadMat("Mat_FirmB_Wall"),
                FirmBAccent = LoadMat("Mat_FirmB_Accent"),
                Ceiling = LoadMat("Mat_Ceiling"),
                Desk = LoadMat("Mat_Desk"),
                PropDark = LoadMat("Mat_Prop_Dark"),
                EmissiveScreen = LoadMat("Mat_Emissive_Screen"),
                WorldText = LoadOrCreateWorldTextMaterial()
            };
        }

        private static Material LoadMat(string name)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/{name}.mat");
            if (mat == null)
            {
                Debug.LogWarning($"[Milestone6StepASceneWiring] Material not found: {MaterialsDir}/{name}.mat");
            }

            return mat;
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

        // --------------------------------------------------------------------
        // 2. Physical Conference / Boardrooms (Firm A & Firm B)
        // --------------------------------------------------------------------

        private static List<Transform> BuildFirmConferenceRoom(
            Scene scene,
            Transform conferenceRoot,
            string firmName,
            string firmOfficeName,
            FirmId firmId,
            float side,
            StepAMaterials mats,
            out bool screenWired)
        {
            bool isFirmA = side < 0f;
            Material floorMat = isFirmA ? mats.FirmAFloor : mats.FirmBFloor;
            Material wallMat = isFirmA ? mats.FirmAWall : mats.FirmBWall;
            Material accentMat = isFirmA ? mats.FirmAAccent : mats.FirmBAccent;
            Color lightTint = isFirmA ? Hex("#E8F2FF") : Hex("#FFF0EC");

            Transform roomRoot = new GameObject($"{firmName}_ConferenceRoom").transform;
            roomRoot.SetParent(conferenceRoot, false);

            // 2a. Open a clean 2.4m archway through the existing South/Front wall at z = -10, x = side * 14f
            SplitFirmSouthWallForArchway(scene, firmOfficeName, firmName, side, roomRoot, wallMat, accentMat);

            // 2b. Floor & Ceiling slabs (x: side * 8..20 -> center side * 14, width 12m; z: -18..-10 -> center -14, depth 8m)
            float centerX = side * 14f;
            CreateBox($"{firmName}_Conf_Floor", roomRoot, new Vector3(centerX, -FloorThickness * 0.5f, -14f),
                new Vector3(12f, FloorThickness, 8f), floorMat, true);
            CreateBox($"{firmName}_Conf_Ceiling", roomRoot, new Vector3(centerX, CeilingHeight + FloorThickness * 0.5f, -14f),
                new Vector3(12f, FloorThickness, 8f), mats.Ceiling, true);

            // 2c. Perimeter Walls (South z = -18, Inner x = side * 8, Outer x = side * 20)
            CreateSolidWall($"{firmName}_Conf_SouthWall", roomRoot,
                new Vector3(side * 8f, 0f, -18f), new Vector3(side * 20f, 0f, -18f), CeilingHeight, wallMat);
            CreateSolidWall($"{firmName}_Conf_InnerWall", roomRoot,
                new Vector3(side * 8f, 0f, -18f), new Vector3(side * 8f, 0f, -10f), CeilingHeight, wallMat);
            CreateSolidWall($"{firmName}_Conf_OuterWall", roomRoot,
                new Vector3(side * 20f, 0f, -18f), new Vector3(side * 20f, 0f, -10f), CeilingHeight, wallMat);

            // Subtle firm-colored accent baseboard & header trim along South wall
            CreateBox($"{firmName}_Conf_AccentBaseboard", roomRoot,
                new Vector3(centerX, 0.14f, -17.84f), new Vector3(11.6f, 0.28f, 0.08f), accentMat, false);

            // 2d. Long Conference Table (center x = side * 14, z = -14.2, size 5.2m x 0.80m x 2.0m)
            Transform furnitureRoot = new GameObject("Furniture").transform;
            furnitureRoot.SetParent(roomRoot, false);

            CreateBox("ConferenceTable", furnitureRoot,
                new Vector3(centerX, 0.40f, -14.2f), new Vector3(5.2f, 0.80f, 2.0f), mats.Desk, true);
            CreateBox("ConferenceTable_Inlay", furnitureRoot,
                new Vector3(centerX, 0.805f, -14.2f), new Vector3(4.2f, 0.02f, 0.70f), mats.PropDark, false);

            // 6 Conference Chairs neatly tucked around the table (non-colliding so teleported players never snag)
            Vector3[] chairPositions =
            {
                new Vector3(centerX - 1.85f, 0.46f, -12.88f),
                new Vector3(centerX - 0.62f, 0.46f, -12.88f),
                new Vector3(centerX + 0.62f, 0.46f, -12.88f),
                new Vector3(centerX + 1.85f, 0.46f, -12.88f),
                new Vector3(centerX - 2.95f, 0.46f, -14.20f),
                new Vector3(centerX + 2.95f, 0.46f, -14.20f)
            };
            for (int i = 0; i < chairPositions.Length; i++)
            {
                CreateBox($"ConferenceChair_{i + 1}", furnitureRoot,
                    chairPositions[i], new Vector3(0.55f, 0.92f, 0.55f), mats.PropDark, false);
            }

            // 2e. 6 BoardroomSeat gather transforms (BoardroomSeat_FirmA_1..6 / BoardroomSeat_FirmB_1..6)
            // Spaced cleanly around the table at y = 0.1, clear of all colliders, facing the South Strategy Screen.
            Transform seatsRoot = new GameObject("BoardroomSeats").transform;
            seatsRoot.SetParent(roomRoot, false);

            Vector3 screenFocus = new Vector3(centerX, 0.1f, -17.75f);
            Vector3[] seatCoords =
            {
                new Vector3(centerX - 2.10f, 0.1f, -12.10f),
                new Vector3(centerX - 0.70f, 0.1f, -12.10f),
                new Vector3(centerX + 0.70f, 0.1f, -12.10f),
                new Vector3(centerX + 2.10f, 0.1f, -12.10f),
                new Vector3(centerX - 3.55f, 0.1f, -14.20f),
                new Vector3(centerX + 3.55f, 0.1f, -14.20f)
            };

            List<Transform> seats = new List<Transform>(seatCoords.Length);
            for (int i = 0; i < seatCoords.Length; i++)
            {
                GameObject seatGo = new GameObject($"BoardroomSeat_{firmName}_{i + 1}");
                seatGo.transform.SetParent(seatsRoot, false);
                seatGo.transform.position = seatCoords[i];

                Vector3 lookDir = screenFocus - seatCoords[i];
                lookDir.y = 0f;
                seatGo.transform.rotation = lookDir.sqrMagnitude > 0.001f
                    ? Quaternion.LookRotation(lookDir.normalized, Vector3.up)
                    : Quaternion.Euler(0f, 180f, 0f);

                seats.Add(seatGo.transform);
            }

            // 2f. Wall-mounted Boardroom Strategy Screen on South wall (z = -17.75)
            screenWired = BuildBoardroomStrategyScreen(roomRoot, firmName, firmId, centerX, mats);

            // 2g. Overhead Point Light + "CONFERENCE ROOM" Label
            CreatePointLight($"Light_{firmName}_ConferenceRoom", roomRoot,
                new Vector3(centerX, 3.40f, -14.0f), lightTint, 16f, 15f);

            CreateWorldLabel($"Label_{firmName}_ConferenceRoom", roomRoot,
                new Vector3(centerX, 3.35f, -17.72f), 180f, "CONFERENCE ROOM", 0.30f, mats.WorldText, Hex("#1A1D24"));

            return seats;
        }

        private static void SplitFirmSouthWallForArchway(
            Scene scene,
            string firmOfficeName,
            string firmName,
            float side,
            Transform roomRoot,
            Material wallMat,
            Material accentMat)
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

            // AcrossTheHallSceneBuilder creates FirmA_FrontWall / FirmB_FrontWall at z = -10 (x: side * 7..27)
            Transform southWall = firmRoot.Find($"{firmName}_FrontWall")
                ?? firmRoot.Find($"{firmName}_SouthWall");
            if (southWall != null)
            {
                southWall.gameObject.SetActive(false);
                EditorUtility.SetDirty(southWall.gameObject);
            }
            else
            {
                Debug.LogWarning($"[Milestone6StepASceneWiring] Could not find {firmName}_FrontWall/SouthWall under {firmOfficeName}.");
            }

            // Rebuild z = -10 wall from side * 7 to side * 27 with a clean 2.4m open archway at x = side * 14f
            CreateWallWithOpeningX(
                $"{firmName}_FrontWall_Archway",
                roomRoot,
                -10f,
                side * 7f,
                side * 27f,
                side * 14f,
                ArchwayWidth,
                ArchwayHeight,
                wallMat);

            // Accent doorframe trim (non-colliding) around the archway opening
            float openX = side * 14f;
            float halfW = ArchwayWidth * 0.5f;
            CreateBox($"{firmName}_ArchwayTrim_Left", roomRoot,
                new Vector3(openX - halfW + 0.04f, ArchwayHeight * 0.5f, -10f),
                new Vector3(0.08f, ArchwayHeight, WallThickness + 0.06f), accentMat, false);
            CreateBox($"{firmName}_ArchwayTrim_Right", roomRoot,
                new Vector3(openX + halfW - 0.04f, ArchwayHeight * 0.5f, -10f),
                new Vector3(0.08f, ArchwayHeight, WallThickness + 0.06f), accentMat, false);
            CreateBox($"{firmName}_ArchwayTrim_Top", roomRoot,
                new Vector3(openX, ArchwayHeight - 0.04f, -10f),
                new Vector3(ArchwayWidth, 0.08f, WallThickness + 0.06f), accentMat, false);

            // Idempotently raise the Trading Floor Stock Ticker above the 2.45m archway header
            // so players walking under the archway have a completely unobstructed view.
            Transform tradingFloor = firmRoot.Find("Room_TradingFloor");
            if (tradingFloor != null)
            {
                Transform tickerFrame = tradingFloor.Find("StockTicker_Frame");
                if (tickerFrame != null && tickerFrame.position.y < 2.95f)
                {
                    const float yShift = 0.50f;
                    string[] tickerChildren =
                    {
                        "StockTicker_Frame",
                        "StockTicker_Display",
                        "StockTicker_UpBar",
                        "StockTicker_DownBar",
                        "StockTicker_TextMesh"
                    };

                    for (int i = 0; i < tickerChildren.Length; i++)
                    {
                        Transform child = tradingFloor.Find(tickerChildren[i]);
                        if (child != null)
                        {
                            Vector3 pos = child.position;
                            pos.y += yShift;
                            child.position = pos;
                            EditorUtility.SetDirty(child.gameObject);
                        }
                    }

                    Transform tickerLabel = tradingFloor.Find("Label_StockTicker");
                    if (tickerLabel != null)
                    {
                        Vector3 pos = tickerLabel.position;
                        pos.y = Mathf.Min(pos.y + yShift, 3.68f);
                        tickerLabel.position = pos;
                        EditorUtility.SetDirty(tickerLabel.gameObject);
                    }
                }
            }
        }

        private static bool BuildBoardroomStrategyScreen(
            Transform roomRoot,
            string firmName,
            FirmId firmId,
            float centerX,
            StepAMaterials mats)
        {
            // Backing bezel on South wall
            CreateBox($"BoardroomScreen_Frame_{firmName}", roomRoot,
                new Vector3(centerX, 2.05f, -17.82f), new Vector3(5.4f, 2.20f, 0.14f), mats.PropDark, false);

            // Unscaled interactable root at z = -17.75 so trigger BoxCollider and TextMesh stay 1:1
            GameObject screenRoot = new GameObject($"BoardroomStrategyScreen_{firmName}");
            screenRoot.transform.SetParent(roomRoot, false);
            screenRoot.transform.position = new Vector3(centerX, 2.05f, -17.75f);
            screenRoot.transform.rotation = Quaternion.identity;

            screenRoot.AddComponent<NetworkIdentity>();

            BoxCollider triggerCol = screenRoot.AddComponent<BoxCollider>();
            triggerCol.isTrigger = true;
            triggerCol.center = new Vector3(0f, -0.20f, 0.55f);
            triggerCol.size = new Vector3(5.4f, 2.40f, 1.50f);

            BoardroomScreenInteractable interactable = screenRoot.AddComponent<BoardroomScreenInteractable>();

            // Emissive display surface visual
            CreateBox("ScreenDisplay", screenRoot.transform,
                Vector3.zero, new Vector3(5.10f, 1.95f, 0.06f), mats.EmissiveScreen, false, false);

            // Crisp depth-tested 3D TextMesh facing +Z (into Conference Room -> yaw 180°)
            GameObject textGo = new GameObject("ScreenTextMesh");
            textGo.transform.SetParent(screenRoot.transform, false);
            textGo.transform.localPosition = new Vector3(0f, 0.05f, 0.08f);
            textGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            textGo.transform.localScale = Vector3.one;

            TextMesh tm = textGo.AddComponent<TextMesh>();
            tm.text = $"BOARDROOM STAND-UP | {(firmId == FirmId.FirmA ? "JK MORGAN" : "COLDMAN SNACKS")}\n[E] Open Boardroom Strategy & Shop Panel";
            tm.fontSize = 32;
            tm.characterSize = 0.028f;
            tm.lineSpacing = 1.05f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Left;
            tm.color = Hex("#E8FAFF");

            ApplyWorldTextMaterial(textGo, tm, mats.WorldText);

            SerializedObject so = new SerializedObject(interactable);
            TrySetEnum(so, (int)firmId, "ownerFirm");
            TrySetObjectRef(so, tm, "screenTextMesh");
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(interactable);
            EditorUtility.SetDirty(screenRoot);
            return true;
        }

        private static void WireMatchLoopBoardroomSeats(Scene scene, List<Transform> firmASeats, List<Transform> firmBSeats)
        {
            MatchLoopManager matchLoop = FindComponentInScene<MatchLoopManager>(scene);
            if (matchLoop == null)
            {
                return;
            }

            SerializedObject so = new SerializedObject(matchLoop);
            TrySetTransformArray(so, firmASeats, "firmABoardroomSeats");
            TrySetTransformArray(so, firmBSeats, "firmBBoardroomSeats");
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(matchLoop);
            EditorUtility.SetDirty(matchLoop.gameObject);
        }

        // --------------------------------------------------------------------
        // 3. Coffee Machines (Firm A Breakroom, Firm B Breakroom, Neutral Café)
        // --------------------------------------------------------------------

        private static int WireAllCoffeeMachines(Scene scene)
        {
            Transform envRoot = FindRootTransform(scene, "Environment");
            if (envRoot == null)
            {
                throw new InvalidOperationException("Could not find 'Environment' root in scene.");
            }

            int wired = 0;

            if (WireBreakroomCoffeeMachine(envRoot, "FirmA_Office", FirmId.FirmA))
            {
                wired++;
            }

            if (WireBreakroomCoffeeMachine(envRoot, "FirmB_Office", FirmId.FirmB))
            {
                wired++;
            }

            if (WireNeutralCafeEspressoMachine(envRoot))
            {
                wired++;
            }

            return wired;
        }

        private static bool WireBreakroomCoffeeMachine(Transform envRoot, string firmOfficeName, FirmId firmId)
        {
            Transform firmRoot = envRoot.Find(firmOfficeName);
            if (firmRoot == null)
            {
                Debug.LogWarning($"[Milestone6StepASceneWiring] Missing {firmOfficeName} under Environment.");
                return false;
            }

            Transform breakroom = firmRoot.Find("Room_Breakroom");
            if (breakroom == null)
            {
                Debug.LogWarning($"[Milestone6StepASceneWiring] Missing Room_Breakroom under {firmOfficeName}.");
                return false;
            }

            Transform coffeeTf = breakroom.Find("CoffeeMachine")
                ?? FindChildContaining(breakroom, "Coffee");
            if (coffeeTf == null)
            {
                Debug.LogWarning($"[Milestone6StepASceneWiring] Missing CoffeeMachine under {firmOfficeName}/Room_Breakroom.");
                return false;
            }

            GameObject coffeeGo = coffeeTf.gameObject;
            GetOrAddComponent<NetworkIdentity>(coffeeGo);

            // Preserve solid collider on CoffeeMachine (scale 0.45, 0.52, 0.45 at z = 9.30) and
            // add a generous trigger BoxCollider extending proud of the counter & Microwave trigger toward -Z.
            BoxCollider triggerCol = GetOrAddTriggerBoxCollider(coffeeGo);
            triggerCol.isTrigger = true;
            triggerCol.center = new Vector3(0f, 0.10f, -0.75f);
            triggerCol.size = new Vector3(1.90f, 2.20f, 2.60f);

            CoffeeMachineInteractable coffee = GetOrAddComponent<CoffeeMachineInteractable>(coffeeGo);
            SerializedObject so = new SerializedObject(coffee);
            TrySetEnum(so, (int)firmId, "ownerFirm", "firmId");
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(coffee);
            EditorUtility.SetDirty(coffeeGo);
            return true;
        }

        private static bool WireNeutralCafeEspressoMachine(Transform envRoot)
        {
            Transform neutralZone = envRoot.Find("SharedNeutralZone");
            if (neutralZone == null)
            {
                Debug.LogWarning("[Milestone6StepASceneWiring] Missing SharedNeutralZone under Environment.");
                return false;
            }

            Transform cafe = neutralZone.Find("CoffeeShop_Cafe")
                ?? FindChildContaining(neutralZone, "Cafe");
            if (cafe == null)
            {
                Debug.LogWarning("[Milestone6StepASceneWiring] Missing CoffeeShop_Cafe under SharedNeutralZone.");
                return false;
            }

            // AcrossTheHallSceneBuilder names it CafeEspressoMachine
            Transform espressoTf = cafe.Find("CafeEspressoMachine")
                ?? cafe.Find("EspressoMachine")
                ?? FindChildContaining(cafe, "Espresso");
            if (espressoTf == null)
            {
                Debug.LogWarning($"[Milestone6StepASceneWiring] Missing CafeEspressoMachine under SharedNeutralZone/{cafe.name}.");
                return false;
            }

            GameObject espressoGo = espressoTf.gameObject;
            GetOrAddComponent<NetworkIdentity>(espressoGo);

            // CafeEspressoMachine has localScale (0.9, 0.56, 0.55) at z = 7.75 behind counter front z = 7.05.
            // Generous trigger collider reaches cleanly past the front edge of the café counter.
            BoxCollider triggerCol = GetOrAddTriggerBoxCollider(espressoGo);
            triggerCol.isTrigger = true;
            triggerCol.center = new Vector3(0f, 0.10f, -0.85f);
            triggerCol.size = new Vector3(1.60f, 2.20f, 2.80f);

            CoffeeMachineInteractable coffee = GetOrAddComponent<CoffeeMachineInteractable>(espressoGo);
            SerializedObject so = new SerializedObject(coffee);
            TrySetEnum(so, (int)FirmId.None, "ownerFirm", "firmId");
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(coffee);
            EditorUtility.SetDirty(espressoGo);
            return true;
        }

        // --------------------------------------------------------------------
        // 4. Security Cameras (8) & Boss Security Camera Monitors (2)
        // --------------------------------------------------------------------

        private static Camera[] CreateFirmSecurityCameras(Transform camerasRoot, string firmName, float side, Material housingMat)
        {
            Transform firmCamGroup = new GameObject($"{firmName}_SecurityCameras").transform;
            firmCamGroup.SetParent(camerasRoot, false);

            Camera lobbyCam = CreateSecurityCamera(
                $"SecCam_{firmName}_Lobby",
                firmCamGroup,
                new Vector3(side * 12.2f, 3.35f, 2.2f),
                new Vector3(side * 7.0f, 1.35f, -2.0f),
                68f,
                housingMat);

            Camera backdoorCam = CreateSecurityCamera(
                $"SecCam_{firmName}_Backdoor",
                firmCamGroup,
                new Vector3(side * 21.6f, 3.35f, 4.6f),
                new Vector3(side * 24.4f, 1.30f, 9.5f),
                72f,
                housingMat);

            Camera breakroomCam = CreateSecurityCamera(
                $"SecCam_{firmName}_Breakroom",
                firmCamGroup,
                new Vector3(side * 13.4f, 3.35f, 4.6f),
                new Vector3(side * 10.2f, 1.15f, 8.6f),
                72f,
                housingMat);

            Camera printerCam = CreateSecurityCamera(
                $"SecCam_{firmName}_Printer",
                firmCamGroup,
                new Vector3(side * 19.6f, 3.35f, 3.4f),
                new Vector3(side * 25.2f, 1.05f, 0.8f),
                70f,
                housingMat);

            return new[] { lobbyCam, backdoorCam, breakroomCam, printerCam };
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
            cam.farClipPlane = 60f;
            cam.depth = -5f;
            cam.enabled = false;

            UniversalAdditionalCameraData camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = false;

            // Compact non-colliding CCTV housing prop mounted slightly behind the lens so it never clips the near plane
            CreateBox("CCTV_Housing", camGo.transform,
                new Vector3(0f, 0.04f, -0.18f), new Vector3(0.18f, 0.14f, 0.26f), housingMat, false, true);

            return cam;
        }

        private static bool WireFirmSecurityMonitor(
            Scene scene,
            string firmOfficeName,
            FirmId firmId,
            float side,
            Camera[] firmCameras)
        {
            Transform envRoot = FindRootTransform(scene, "Environment");
            if (envRoot == null)
            {
                throw new InvalidOperationException("Could not find 'Environment' root in scene.");
            }

            Transform firmRoot = envRoot.Find(firmOfficeName);
            if (firmRoot == null)
            {
                Debug.LogWarning($"[Milestone6StepASceneWiring] Missing {firmOfficeName} under Environment.");
                return false;
            }

            Transform bossOffice = firmRoot.Find("Room_BossGlassOffice");
            if (bossOffice == null)
            {
                Debug.LogWarning($"[Milestone6StepASceneWiring] Missing Room_BossGlassOffice under {firmOfficeName}.");
                return false;
            }

            Transform monitorTf = bossOffice.Find("SecurityMonitor_Screens")
                ?? FindChildContaining(bossOffice, "SecurityMonitor");
            if (monitorTf == null)
            {
                Debug.LogWarning($"[Milestone6StepASceneWiring] Missing SecurityMonitor_Screens under {firmOfficeName}/Room_BossGlassOffice.");
                return false;
            }

            GameObject monitorGo = monitorTf.gameObject;
            GetOrAddComponent<NetworkIdentity>(monitorGo);

            // SecurityMonitor_Screens has localScale (0.12, 0.55, 1.4) at x = side * 25.7, z = -3.2.
            // Generous trigger collider projects inward (-side) past SecurityMonitor_Stand for easy raycast interaction.
            BoxCollider triggerCol = GetOrAddTriggerBoxCollider(monitorGo);
            triggerCol.isTrigger = true;
            triggerCol.center = new Vector3(-side * 2.5f, -0.15f, 0f);
            triggerCol.size = new Vector3(11.0f, 2.20f, 1.35f);

            SecurityMonitorInteractable monitor = GetOrAddComponent<SecurityMonitorInteractable>(monitorGo);
            SerializedObject so = new SerializedObject(monitor);
            TrySetEnum(so, (int)firmId, "ownerFirm", "firmId");

            UnityEngine.Object[] camObjects = new UnityEngine.Object[firmCameras.Length];
            for (int i = 0; i < firmCameras.Length; i++)
            {
                camObjects[i] = firmCameras[i];
            }
            TrySetObjectRefArray(so, camObjects, "securityCameras", "cameras");
            TrySetStringArray(so, DefaultCameraNames, "cameraNames", "cameraLabels");
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(monitor);
            EditorUtility.SetDirty(monitorGo);
            return true;
        }

        // --------------------------------------------------------------------
        // Geometry & Scene Helpers
        // --------------------------------------------------------------------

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

        private static GameObject CreateBox(
            string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool keepCollider, bool isStatic = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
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

        private static void CreateWorldLabel(
            string name, Transform parent, Vector3 pos, float yawDegrees, string text, float charSize, Material worldTextMat, Color color)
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
            tm.color = color;

            ApplyWorldTextMaterial(go, tm, worldTextMat);
        }

        private static void ApplyWorldTextMaterial(GameObject textGo, TextMesh tm, Material worldTextMat)
        {
            MeshRenderer mr = textGo.GetComponent<MeshRenderer>();
            if (mr == null || worldTextMat == null)
            {
                return;
            }

            if (tm.font != null && tm.font.material != null && worldTextMat.GetTexture("_MainTex") == null)
            {
                worldTextMat.SetTexture("_MainTex", tm.font.material.mainTexture);
                EditorUtility.SetDirty(worldTextMat);
            }

            mr.sharedMaterial = worldTextMat;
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

        // --------------------------------------------------------------------
        // SerializedObject Safe Wiring Helpers
        // --------------------------------------------------------------------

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
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.white;
        }
    }
}
