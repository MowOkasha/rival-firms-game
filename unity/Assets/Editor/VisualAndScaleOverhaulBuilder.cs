using System;
using System.Collections.Generic;
using Mirror;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace RivalFirms.Editor
{
    /// <summary>
    /// Comprehensive idempotent Editor overhaul for "Rival Firms" (Unity 6.7 URP):
    /// 1. Fixes Player.prefab character scale (1.12x), forward facing (+Z), eye height (1.62m),
    ///    and CharacterController height (1.92m).
    /// 2. Fixes all interactive door hinges &amp; SHD_DoorVisual local placement/scale under DoorPivot.
    /// 3. Fixes Blender -Z flipped FBX orientations and applies chunky human scale (1.08x-1.12x)
    ///    across Environment/__ArtDirectionVisuals.
    /// 4. Replaces old centered lobby reception &amp; 3 elevators with 2 recessed stainless-steel
    ///    elevator doors (OverhaulElevators) and 2 firm-specific Secretaries (OverhaulSecretaries:
    ///    Secretary Pam for JK Morgan, Secretary Linda for Coldman Snacks).
    /// 5. Upgrades STARDOLLARS COFFEE with an L-shaped barista bar, Barista Greg, 2 glass-front
    ///    drink fridges, glass pastry display case, chalkboard menu board, and 4 neatly seated NPCs
    ///    directly on café chairs (OverhaulStarDollars).
    /// 6. Builds a Dale &amp; Dawson acoustic drop ceiling (y = 2.95m) with warm-cream emissive light
    ///    panels (OverhaulDropCeiling) and tunes cozy grounded lighting, carpet/wall materials,
    ///    Trilight ambient, golden-hour sun, and URP ACES VolumeProfile.
    /// </summary>
    public static class VisualAndScaleOverhaulBuilder
    {
        private const string ScenePath = "Assets/Scenes/AcrossTheHall.unity";
        private const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";
        private const string VolumeProfilePath = "Assets/Settings/AcrossTheHallVolumeProfile.asset";

        private const string ArtMaterialsDir = "Assets/Materials/ArtDirection";
        private const string OverhaulMaterialsDir = "Assets/Materials/Overhaul";
        private const string GrayboxMaterialsDir = "Assets/Materials/Graybox";
        private const string ShdModelsDir = "Assets/Models/Shared";

        private const string DropCeilingRootName = "OverhaulDropCeiling";
        private const string StarDollarsRootName = "OverhaulStarDollars";
        private const string ElevatorsRootName = "OverhaulElevators";
        private const string SecretariesRootName = "OverhaulSecretaries";

        private const string FlippedMarkerName = "__OverhaulFlipped180";
        private const float DropCeilingY = 2.95f;
        private const float CafeTableTargetScale = 1.06f;

        private struct OverhaulMaterials
        {
            public Material CeilingGrid;
            public Material CeilingTBar;
            public Material CeilingLightPanel;
            public Material BaseboardDark;

            public Material ElevatorFrameDark;
            public Material ElevatorSteel;
            public Material ElevatorRecess;
            public Material EmissiveGreen;
            public Material EmissiveAmber;

            public Material CafeWalnut;
            public Material CafeQuartz;
            public Material CafeChrome;
            public Material CafeDarkMetal;
            public Material CafeGlass;
            public Material CafeChalkboard;
            public Material CafeWhiteCup;
            public Material CafeGreenAccent;
            public Material CafeFridgeBackGlow;
            public Material PastryGold;
            public Material PastryPink;
            public Material PastryChoc;
            public Material DrinkBlue;
            public Material DrinkGreen;
            public Material DrinkOrange;
            public Material DrinkRed;
            public Material DrinkClear;

            public Material PlaqueCream;
            public Material PlaqueNavy;
            public Material PlaqueTeal;
        }

        [MenuItem("Rival Firms/Apply Visual, Scale & Layout Overhaul")]
        public static string ApplyOverhaul()
        {
            EnsureFolders();
            OverhaulMaterials mats = CreateOrUpdateMaterials();

            // 1. Fix Player.prefab scale, forward facing, eye height & CharacterController
            string playerReport = UpgradePlayerPrefab();

            // 2. Open AcrossTheHall.unity
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                throw new InvalidOperationException($"Could not open scene at {ScenePath}");
            }

            // Idempotently clear prior overhaul roots
            DestroyRootIfExists(scene, DropCeilingRootName);
            DestroyRootIfExists(scene, StarDollarsRootName);
            DestroyRootIfExists(scene, ElevatorsRootName);
            DestroyRootIfExists(scene, SecretariesRootName);

            // A. Fix ALL Interactive Door Hinges & SHD_DoorVisual placement
            int doorsFixed = FixInteractiveDoorVisuals(scene);

            // B. Fix Flipped FBX Assets & Cozy Human Scale in __ArtDirectionVisuals
            (int propsFlipped, int propsScaled) = FixFlippedAndScaledArtDirectionProps(scene);

            // C. Two Recessed Elevator Doors on South Lobby Wall (z = -9.82)
            int elevatorsBuilt = BuildRecessedElevators(scene, mats);

            // D. Two Firm-Specific Secretaries (Pam for JK Morgan, Linda for Coldman Snacks)
            int secretariesBuilt = BuildFirmSecretaries(scene, mats);

            // E. Realistic STARDOLLARS COFFEE Shop + 4 Neatly Seated (npc)s + Barista Greg
            string cafeReport = BuildStarDollarsCoffeeShop(scene, mats);

            // F. Dale & Dawson Drop Ceiling (y = 2.95m) & Reference Screenshot Lighting Match
            (int ceilingPanels, int lightsTuned) = BuildDropCeilingAndLighting(scene, mats);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                throw new InvalidOperationException($"Failed to save scene at {ScenePath}");
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string summary =
                $"Visual, Scale & Layout Overhaul applied to {ScenePath}: " +
                $"Player.prefab [{playerReport}]; " +
                $"Doors fixed={doorsFixed}; " +
                $"ArtDirection FBXs flipped={propsFlipped}, scaled={propsScaled}; " +
                $"Elevators={elevatorsBuilt} recessed stainless doors; " +
                $"Secretaries={secretariesBuilt} (Pam=FirmA, Linda=FirmB); " +
                $"StarDollars [{cafeReport}]; " +
                $"DropCeiling y={DropCeilingY:F2}m ({ceilingPanels} warm emissive panels), " +
                $"Lighting={lightsTuned} point lights tuned + Trilight ambient + Sun 0.85 + URP ACES Volume.";

            Debug.Log($"[VisualAndScaleOverhaulBuilder] {summary}");
            return summary;
        }

        // ====================================================================
        // 1. Player.prefab Scale, Forward Axis & Eye Height
        // ====================================================================

        private static string UpgradePlayerPrefab()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            if (root == null)
            {
                throw new InvalidOperationException($"Could not load Player prefab at {PlayerPrefabPath}");
            }

            try
            {
                int charModelsUpdated = 0;

                Transform charContainer = root.transform.Find("CharacterVisuals_ArtDirection");
                if (charContainer != null)
                {
                    charContainer.localPosition = Vector3.zero;
                    charContainer.localRotation = Quaternion.identity;
                    charContainer.localScale = Vector3.one;

                    string[] charNames = { "JMK_CharacterSuited", "CSN_CharacterQuant" };
                    for (int i = 0; i < charNames.Length; i++)
                    {
                        Transform charTf = charContainer.Find(charNames[i]);
                        if (charTf == null) continue;

                        charTf.localPosition = Vector3.zero;
                        // Blender characters face -Y and export with axis_forward='-Z',
                        // so +180 deg Y aligns them with Unity's +Z forward axis.
                        charTf.localRotation = Quaternion.Euler(0f, 180f, 0f);
                        charTf.localScale = new Vector3(1.12f, 1.12f, 1.12f);
                        charModelsUpdated++;
                    }
                }

                Transform head = root.transform.Find("Head");
                if (head != null)
                {
                    head.localPosition = new Vector3(0f, 1.62f, 0f);
                }

                CharacterController cc = root.GetComponent<CharacterController>();
                if (cc != null)
                {
                    cc.height = 1.92f;
                    cc.center = new Vector3(0f, 0.96f, 0f);
                }

                // Keep NetworkedPlayerController's standing height & head Y aligned so crouch lerp doesn't revert them
                NetworkedPlayerController controller = root.GetComponent<NetworkedPlayerController>();
                if (controller != null)
                {
                    SerializedObject so = new SerializedObject(controller);
                    TrySetFloat(so, 1.92f, "standingHeight");
                    TrySetFloat(so, 1.62f, "standingHeadY");
                    so.ApplyModifiedPropertiesWithoutUndo();
                }

                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
                return $"models={charModelsUpdated} @ 1.12x (+Z), HeadY=1.62m, CC.height=1.92m";
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // ====================================================================
        // 2A. Fix ALL Interactive Door Hinges & SHD_DoorVisual Placement
        // ====================================================================

        private static int FixInteractiveDoorVisuals(Scene scene)
        {
            GameObject doorsGo = FindRoot(scene, "InteractiveDoors");
            if (doorsGo == null)
            {
                Debug.LogWarning("[VisualAndScaleOverhaulBuilder] InteractiveDoors root not found.");
                return 0;
            }

            GameObject doorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ShdModelsDir}/SHD_DoorStandard.fbx");
            int fixedCount = 0;

            foreach (Transform doorRoot in doorsGo.transform)
            {
                if (doorRoot.GetComponent<OfficeDoor>() == null) continue;

                Transform pivot = doorRoot.Find("DoorPivot");
                if (pivot == null) continue;

                Transform leaf = pivot.Find("DoorLeaf");
                if (leaf == null) continue;

                // Measure DoorLeaf's local center & scale (exact doorway leaf dimensions)
                Vector3 leafLocalCenter = leaf.localPosition;
                float leafWidth = Mathf.Max(0.5f, leaf.localScale.x);
                float leafHeight = Mathf.Max(1.5f, leaf.localScale.y);
                float halfWidth = leafLocalCenter.x > 0.05f ? leafLocalCenter.x : leafWidth * 0.5f;

                // Hide graybox leaf & handle visuals while preserving DoorLeaf's blocking BoxCollider
                DisablePrimitiveRenderer(leaf);
                DisablePrimitiveRenderer(leaf.Find("DoorHandle"));

                Transform existingVis = pivot.Find("SHD_DoorVisual");
                GameObject doorVis;
                if (existingVis != null)
                {
                    doorVis = existingVis.gameObject;
                }
                else if (doorPrefab != null)
                {
                    doorVis = (GameObject)PrefabUtility.InstantiatePrefab(doorPrefab, pivot);
                    doorVis.name = "SHD_DoorVisual";
                    StripColliders(doorVis);
                }
                else
                {
                    Debug.LogWarning($"[VisualAndScaleOverhaulBuilder] Missing {ShdModelsDir}/SHD_DoorStandard.fbx for {doorRoot.name}");
                    continue;
                }

                // Parent under DoorPivot, align rotation & scale to exact doorway leaf width/height
                doorVis.transform.SetParent(pivot, false);
                doorVis.transform.localPosition = new Vector3(halfWidth, leafHeight * 0.5f, 0f);
                doorVis.transform.localRotation = Quaternion.identity;
                doorVis.transform.localScale = new Vector3(leafWidth / 2.14f, leafHeight / 2.66f, 1f);
                StripColliders(doorVis);

                // Verify local mesh bounds relative to DoorPivot so the visual lands 100% flush with DoorLeaf
                // regardless of whether SHD_DoorStandard.fbx pivot is at center or hinge-left.
                if (TryComputeLocalBounds(doorVis.transform, pivot, out Bounds localBounds))
                {
                    Vector3 targetCenter = new Vector3(halfWidth, leafHeight * 0.5f, 0f);
                    Vector3 offset = targetCenter - localBounds.center;
                    if (offset.sqrMagnitude > 0.0004f)
                    {
                        doorVis.transform.localPosition += offset;
                    }
                }

                EditorUtility.SetDirty(doorVis);
                fixedCount++;
            }

            return fixedCount;
        }

        // ====================================================================
        // 2B. Fix Flipped FBX Assets & Cozy Human Scale in __ArtDirectionVisuals
        // ====================================================================

        private static (int flipped, int scaled) FixFlippedAndScaledArtDirectionProps(Scene scene)
        {
            GameObject envGo = FindRoot(scene, "Environment");
            if (envGo == null) return (0, 0);

            Transform artRoot = envGo.transform.Find("__ArtDirectionVisuals");
            if (artRoot == null) return (0, 0);

            int flipped = 0;
            int scaled = 0;

            // Hide superseded ceiling grids and lobby/café FBXs that are replaced by Overhaul roots
            DisableIfExists(artRoot.Find("Art_JKMorgan_FirmA/JMK_DropCeilingGrid"));
            DisableIfExists(artRoot.Find("Art_ColdmanSnacks_FirmB/CSN_LinearCeilingGrid"));

            Transform shdArt = artRoot.Find("Art_SharedNeutralZone");
            if (shdArt != null)
            {
                DisableIfExists(shdArt.Find("SHD_Elevator_1"));
                DisableIfExists(shdArt.Find("SHD_Elevator_2"));
                DisableIfExists(shdArt.Find("SHD_Elevator_3"));
                DisableIfExists(shdArt.Find("SHD_ReceptionDesk"));
                DisableIfExists(shdArt.Find("SHD_CafeCounter"));

                // Reposition Lobby Benches slightly south so they flank the 2 elevators cleanly
                // without crowding the new side Reception Desks at (+-5.2, 0, -5.0)
                RepositionTransform(shdArt.Find("SHD_LobbyBench_W"), new Vector3(-4.6f, 0f, -7.8f));
                RepositionTransform(shdArt.Find("SHD_LobbyBench_E"), new Vector3(4.6f, 0f, -7.8f));
            }

            // Also move the graybox bench collider objects to match
            Transform lobby = envGo.transform.Find("SharedNeutralZone/MainLobby");
            if (lobby != null)
            {
                RepositionTransform(lobby.Find("LobbyBench_W"), new Vector3(-4.6f, 0.25f, -7.8f));
                RepositionTransform(lobby.Find("LobbyBench_E"), new Vector3(4.6f, 0.25f, -7.8f));
            }

            Transform[] wingRoots =
            {
                artRoot.Find("Art_JKMorgan_FirmA"),
                artRoot.Find("Art_ColdmanSnacks_FirmB"),
                artRoot.Find("Art_SharedNeutralZone")
            };

            for (int w = 0; w < wingRoots.Length; w++)
            {
                Transform wing = wingRoots[w];
                if (wing == null) continue;

                foreach (Transform prop in wing)
                {
                    if (!prop.gameObject.activeSelf) continue;

                    string n = prop.name;

                    // 1. Idempotent +180 deg Y flip for Blender -Y-forward assets that were facing backwards
                    if (ShouldFlip180(n) && prop.Find(FlippedMarkerName) == null)
                    {
                        prop.localRotation = prop.localRotation * Quaternion.Euler(0f, 180f, 0f);
                        GameObject marker = new GameObject(FlippedMarkerName);
                        marker.transform.SetParent(prop, false);
                        marker.hideFlags = HideFlags.HideInHierarchy;
                        EditorUtility.SetDirty(prop);
                        flipped++;
                    }

                    // 2. Idempotent cozy human-scale sizing (1.06x-1.12x)
                    float targetScale = GetTargetFurnitureScale(n);
                    if (targetScale > 0f)
                    {
                        prop.localScale = new Vector3(targetScale, targetScale, targetScale);

                        // Raise desktop monitors slightly to sit cleanly on 1.08x scaled desks
                        if (n.StartsWith("JMK_CRT_", StringComparison.Ordinal)
                            || n == "JMK_BossSecRig"
                            || n == "JMK_ITCRT")
                        {
                            Vector3 p = prop.localPosition;
                            p.y = 0.76f * 1.08f;
                            prop.localPosition = p;
                        }
                        else if (n.StartsWith("CSN_QuadRig_", StringComparison.Ordinal)
                            || n == "CSN_SecRig"
                            || n == "CSN_ITRig")
                        {
                            Vector3 p = prop.localPosition;
                            p.y = 0.75f * 1.08f;
                            prop.localPosition = p;
                        }
                        else if (n.StartsWith("CSN_Clutter_", StringComparison.Ordinal))
                        {
                            Vector3 p = prop.localPosition;
                            p.y = 0.75f * 1.08f;
                            prop.localPosition = p;
                        }

                        EditorUtility.SetDirty(prop);
                        scaled++;
                    }
                }
            }

            return (flipped, scaled);
        }

        private static bool ShouldFlip180(string propName)
        {
            // Monitors & workstations -> face the chair
            if (propName.StartsWith("JMK_CRT_", StringComparison.Ordinal)
                || propName == "JMK_BossSecRig"
                || propName == "JMK_ITCRT"
                || propName.StartsWith("CSN_QuadRig_", StringComparison.Ordinal)
                || propName == "CSN_SecRig"
                || propName == "CSN_ITRig")
                return true;

            // Office chairs -> face the desk
            if (propName.StartsWith("JMK_Chair_", StringComparison.Ordinal)
                || propName == "JMK_BossChair"
                || propName.StartsWith("CSN_ErgoChair_", StringComparison.Ordinal)
                || propName == "CSN_BossChair")
                return true;

            // Printers -> face the Trading Floor
            if (propName == "JMK_Printer" || propName == "CSN_Printer")
                return true;

            // Breaker panels -> face into the Breaker Closet
            if (propName == "JMK_BreakerPanel" || propName == "CSN_BreakerPanel")
                return true;

            // Saboteur & storage lockers -> face into Boss Office / room interior
            if (propName == "CSN_SaboteurLocker"
                || propName.StartsWith("CSN_StorageCabinet_", StringComparison.Ordinal)
                || propName == "CSN_MailLocker"
                || propName == "CSN_UtilityLocker")
                return true;

            // Wall-mounted / wall-backed furniture that faced into walls under Blender -Z export
            if (propName.StartsWith("JMK_Filing_", StringComparison.Ordinal)
                || propName == "JMK_UtilityCabinet"
                || propName.StartsWith("JMK_ServerRack_", StringComparison.Ordinal)
                || propName.StartsWith("CSN_ServerRack_", StringComparison.Ordinal)
                || propName == "JMK_BreakroomSet"
                || propName == "CSN_EspressoBreakBar"
                || propName == "JMK_BossCouch"
                || propName.StartsWith("JMK_Bookshelf_", StringComparison.Ordinal)
                || propName == "JMK_MailShelf"
                || propName == "JMK_Whiteboard")
                return true;

            return false;
        }

        private static float GetTargetFurnitureScale(string propName)
        {
            // Chairs slightly chunkier so seated/standing silhouette feels grounded
            if (propName.Contains("Chair"))
                return 1.12f;

            // Desks, workstations, counters, tables
            if (propName.Contains("Desk")
                || propName.Contains("CRT")
                || propName.Contains("QuadRig")
                || propName.Contains("SecRig")
                || propName.Contains("ITRig")
                || propName.Contains("RecordsBench"))
                return 1.08f;

            // Café tables scaled slightly so chair positions stay crisp and easy to calculate
            if (propName.StartsWith("SHD_CafeTable_", StringComparison.Ordinal)
                || propName.Contains("BreakroomTable"))
                return CafeTableTargetScale;

            // Appliances, printers, lockers, cabinets, shelves, couches, plants, benches
            if (propName.Contains("Printer")
                || propName.Contains("Filing")
                || propName.Contains("Locker")
                || propName.Contains("Cabinet")
                || propName.Contains("Bookshelf")
                || propName.Contains("MailShelf")
                || propName.Contains("Couch")
                || propName.Contains("BreakroomSet")
                || propName.Contains("EspressoBreakBar")
                || propName.Contains("Plant")
                || propName.Contains("Trash")
                || propName.Contains("LobbyBench")
                || propName.Contains("Divider")
                || propName.Contains("ServerRack")
                || propName.Contains("BreakerPanel")
                || propName.Contains("Clutter"))
                return 1.10f;

            return -1f; // Leave architectural columns, mezzanine, glass partitions untouched
        }

        // ====================================================================
        // 2C. Two Recessed Elevator Doors on South Lobby Wall (z = -9.82)
        // ====================================================================

        private static int BuildRecessedElevators(Scene scene, OverhaulMaterials mats)
        {
            // Remove old shared Milestone5Secretary root
            DestroyRootIfExists(scene, "Milestone5Secretary");

            // Disable old centered ReceptionDesk, ReceptionTop, ReceptionMonitor & old 3-elevator graybox
            GameObject envGo = FindRoot(scene, "Environment");
            if (envGo != null)
            {
                Transform neutral = envGo.transform.Find("SharedNeutralZone");
                if (neutral != null)
                {
                    DisableObjectCompletely(neutral.Find("Elevators"));
                    Transform lobby = neutral.Find("MainLobby");
                    if (lobby != null)
                    {
                        DisableObjectCompletely(lobby.Find("ReceptionDesk"));
                        DisableObjectCompletely(lobby.Find("ReceptionTop"));
                        DisableObjectCompletely(lobby.Find("ReceptionMonitor"));
                    }
                }
            }

            GameObject rootGo = new GameObject(ElevatorsRootName);
            SceneManager.MoveGameObjectToScene(rootGo, scene);
            Transform root = rootGo.transform;

            float[] elevatorXs = { -2.2f, 2.2f };
            const float wallZ = -9.82f;

            for (int i = 0; i < elevatorXs.Length; i++)
            {
                float ex = elevatorXs[i];
                Transform bay = new GameObject($"RecessedElevator_{i + 1}").transform;
                bay.SetParent(root, false);
                bay.position = new Vector3(ex, 0f, wallZ);

                // Dark recessed alcove backing
                CreateBox("RecessBack", bay, new Vector3(0f, 1.25f, -0.04f),
                    new Vector3(2.04f, 2.50f, 0.04f), mats.ElevatorRecess, false);

                // Heavy dark brushed-metal surround jambs & lintel (protruding slightly into lobby for recessed depth)
                CreateBox("Frame_Left", bay, new Vector3(-1.08f, 1.28f, 0.08f),
                    new Vector3(0.20f, 2.56f, 0.24f), mats.ElevatorFrameDark, true);
                CreateBox("Frame_Right", bay, new Vector3(1.08f, 1.28f, 0.08f),
                    new Vector3(0.20f, 2.56f, 0.24f), mats.ElevatorFrameDark, true);
                CreateBox("Frame_Top", bay, new Vector3(0f, 2.50f, 0.08f),
                    new Vector3(2.36f, 0.20f, 0.24f), mats.ElevatorFrameDark, true);
                CreateBox("Frame_Threshold", bay, new Vector3(0f, 0.015f, 0.08f),
                    new Vector3(2.16f, 0.03f, 0.24f), mats.ElevatorSteel, false);

                // Split stainless-steel double doors (set slightly recessed behind frame front)
                CreateBox("DoorLeaf_Left", bay, new Vector3(-0.485f, 1.20f, 0.02f),
                    new Vector3(0.95f, 2.38f, 0.06f), mats.ElevatorSteel, true);
                CreateBox("DoorLeaf_Right", bay, new Vector3(0.485f, 1.20f, 0.02f),
                    new Vector3(0.95f, 2.38f, 0.06f), mats.ElevatorSteel, true);

                // Vertical rubber bumper strip along the center split seam
                CreateBox("DoorCenterSeam", bay, new Vector3(0f, 1.20f, 0.052f),
                    new Vector3(0.025f, 2.38f, 0.012f), mats.ElevatorFrameDark, false);

                // Floor indicator header panel ("FL 40")
                CreateBox("FloorIndicator_Housing", bay, new Vector3(0f, 2.68f, 0.14f),
                    new Vector3(0.72f, 0.22f, 0.08f), mats.ElevatorFrameDark, false);
                GameObject indGlow = CreateBox($"ElevatorIndicator_{i + 1}", bay, new Vector3(0f, 2.68f, 0.185f),
                    new Vector3(0.58f, 0.14f, 0.015f), mats.EmissiveAmber, false);
                WorldPropAnimator anim = indGlow.AddComponent<WorldPropAnimator>();
                anim.mode = WorldPropAnimator.PropAnimMode.ElevatorPulse;

                CreateWorldLabel("FloorIndicator_Text", bay, new Vector3(0f, 2.68f, 0.205f),
                    180f, "FL 40", 0.16f, Hex("#1A1208"));

                // Illuminated Up (green) & Down (amber) call button plate on the inner jamb side
                float callX = i == 0 ? 1.32f : -1.32f;
                CreateBox("CallPlate", bay, new Vector3(callX, 1.18f, 0.12f),
                    new Vector3(0.16f, 0.34f, 0.04f), mats.ElevatorFrameDark, false);
                CreateBox("CallButton_Up", bay, new Vector3(callX, 1.24f, 0.148f),
                    new Vector3(0.065f, 0.065f, 0.02f), mats.EmissiveGreen, false);
                CreateBox("CallButton_Down", bay, new Vector3(callX, 1.12f, 0.148f),
                    new Vector3(0.065f, 0.065f, 0.02f), mats.EmissiveAmber, false);
            }

            // Centered "ELEVATORS" header sign cleanly under the 2.95m drop ceiling
            CreateBox("Elevators_SignBack", root, new Vector3(0f, 2.68f, wallZ + 0.13f),
                new Vector3(2.10f, 0.32f, 0.06f), mats.ElevatorFrameDark, false);
            CreateWorldLabel("Label_Elevators", root, new Vector3(0f, 2.68f, wallZ + 0.175f),
                180f, "ELEVATORS", 0.24f, Hex("#F4E7CE"));

            EditorUtility.SetDirty(rootGo);
            return elevatorXs.Length;
        }

        // ====================================================================
        // 2D. Two Firm-Specific Secretaries (JK Morgan Pam & Coldman Snacks Linda)
        // ====================================================================

        private static int BuildFirmSecretaries(Scene scene, OverhaulMaterials mats)
        {
            GameObject rootGo = new GameObject(SecretariesRootName);
            SceneManager.MoveGameObjectToScene(rootGo, scene);
            Transform root = rootGo.transform;

            GameObject deskPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ShdModelsDir}/SHD_ReceptionDesk.fbx");

            // JK Morgan Reception Desk & Secretary Pam (West side of Lobby, facing +X into Lobby)
            BuildSingleSecretaryStation(
                root,
                deskPrefab,
                "JKMorgan_Reception",
                "SecretaryPam_JKMorgan",
                "Secretary Pam",
                "JK MORGAN RECEPTION",
                FirmId.FirmA,
                new Vector3(-5.2f, 0f, -5.0f),
                new Vector3(-6.05f, 0f, -5.0f),
                deskYawDegrees: -90f, // SHD_ReceptionDesk FrontSlats are at -Z; -90 deg Y faces +X into Lobby
                npcYawDegrees: 90f,   // AmbientOfficeNpc faces +Z; +90 deg Y faces +X into Lobby
                outfitColor: Hex("#243A6E"),
                plaqueMat: mats.PlaqueNavy,
                mats);

            // Coldman Snacks Reception Desk & Secretary Linda (East side of Lobby, facing -X into Lobby)
            BuildSingleSecretaryStation(
                root,
                deskPrefab,
                "ColdmanSnacks_Reception",
                "SecretaryLinda_ColdmanSnacks",
                "Secretary Linda",
                "COLDMAN SNACKS RECEPTION",
                FirmId.FirmB,
                new Vector3(5.2f, 0f, -5.0f),
                new Vector3(6.05f, 0f, -5.0f),
                deskYawDegrees: 90f,  // SHD_ReceptionDesk FrontSlats (-Z) rotated +90 deg Y face -X into Lobby
                npcYawDegrees: -90f,  // AmbientOfficeNpc (+Z) rotated -90 deg Y faces -X into Lobby
                outfitColor: Hex("#1E585E"),
                plaqueMat: mats.PlaqueTeal,
                mats);

            EditorUtility.SetDirty(rootGo);
            return 2;
        }

        private static void BuildSingleSecretaryStation(
            Transform parent,
            GameObject deskPrefab,
            string stationName,
            string npcObjectName,
            string npcDisplayName,
            string nameplateText,
            FirmId guardedFirm,
            Vector3 deskPos,
            Vector3 npcPos,
            float deskYawDegrees,
            float npcYawDegrees,
            Color outfitColor,
            Material plaqueMat,
            OverhaulMaterials mats)
        {
            Transform station = new GameObject(stationName).transform;
            station.SetParent(parent, false);

            // Reception desk visual (SHD_ReceptionDesk.fbx scaled 0.78x) + solid collider
            if (deskPrefab != null)
            {
                GameObject deskVis = (GameObject)PrefabUtility.InstantiatePrefab(deskPrefab, station);
                deskVis.name = $"{stationName}_DeskVisual";
                deskVis.transform.position = deskPos;
                deskVis.transform.rotation = Quaternion.Euler(0f, deskYawDegrees, 0f);
                deskVis.transform.localScale = new Vector3(0.78f, 0.78f, 0.78f);
                StripColliders(deskVis);
            }
            else
            {
                CreateBox($"{stationName}_DeskFallback", station, deskPos + new Vector3(0f, 0.48f, 0f),
                    new Vector3(0.82f, 0.96f, 2.65f), mats.CafeWalnut, false);
            }

            // Solid desk collider so players stop cleanly in front of the counter
            GameObject deskColGo = new GameObject($"{stationName}_DeskCollider");
            deskColGo.transform.SetParent(station, false);
            deskColGo.transform.position = deskPos + new Vector3(0f, 0.48f, 0f);
            deskColGo.transform.rotation = Quaternion.Euler(0f, deskYawDegrees, 0f);
            BoxCollider solidCol = deskColGo.AddComponent<BoxCollider>();
            solidCol.size = new Vector3(2.68f, 0.96f, 0.84f);

            // Firm-colored nameplate plaque on lobby-facing front of the reception counter
            float lobbySign = deskPos.x < 0f ? 1f : -1f;
            Vector3 plaquePos = deskPos + new Vector3(lobbySign * 0.44f, 0.96f, 0f);
            CreateBox($"{stationName}_NameplatePlaque", station, plaquePos,
                new Vector3(0.05f, 0.24f, 1.85f), plaqueMat, false);

            CreateWorldLabel(
                $"{stationName}_NameplateText",
                station,
                plaquePos + new Vector3(lobbySign * 0.035f, 0f, 0f),
                deskPos.x < 0f ? -90f : 90f,
                nameplateText,
                0.15f,
                Hex("#F7F3EA"));

            // Secretary NPC root with NetworkIdentity, Trigger BoxCollider, SecretaryInteractable, and AmbientOfficeNpc
            GameObject npcGo = new GameObject(npcObjectName);
            npcGo.transform.SetParent(station, false);
            npcGo.transform.position = npcPos;
            npcGo.transform.rotation = Quaternion.Euler(0f, npcYawDegrees, 0f);

            npcGo.AddComponent<NetworkIdentity>();

            // Generous trigger collider reaching across the front of the reception desk (+Z in NPC local space)
            BoxCollider triggerCol = npcGo.AddComponent<BoxCollider>();
            triggerCol.isTrigger = true;
            triggerCol.center = new Vector3(0f, 1.15f, 0.90f);
            triggerCol.size = new Vector3(2.70f, 1.95f, 2.20f);

            SecretaryInteractable secretary = npcGo.AddComponent<SecretaryInteractable>();
            SerializedObject secSo = new SerializedObject(secretary);
            TrySetEnum(secSo, (int)guardedFirm, "guardedFirm", "firmId", "targetFirm");
            secSo.ApplyModifiedPropertiesWithoutUndo();

            AmbientOfficeNpc ambient = npcGo.AddComponent<AmbientOfficeNpc>();
            ambient.npcName = npcDisplayName;
            ambient.activity = AmbientOfficeNpc.NpcActivity.ReceptionIdle;
            ambient.outfitColor = outfitColor;
            ambient.isSeated = false;

            EditorUtility.SetDirty(secretary);
            EditorUtility.SetDirty(ambient);
            EditorUtility.SetDirty(npcGo);
        }

        // ====================================================================
        // 2E. Realistic STARDOLLARS COFFEE Shop + 4 Neatly Seated (npc)s
        // ====================================================================

        private static string BuildStarDollarsCoffeeShop(Scene scene, OverhaulMaterials mats)
        {
            // Remove old scattered Milestone7AmbientNPCs
            DestroyRootIfExists(scene, "Milestone7AmbientNPCs");

            // Hide old graybox Café counter/appliances/menu while preserving the 4 café tables
            GameObject envGo = FindRoot(scene, "Environment");
            if (envGo != null)
            {
                Transform cafe = envGo.transform.Find("SharedNeutralZone/CoffeeShop_Cafe");
                if (cafe != null)
                {
                    DisableObjectCompletely(cafe.Find("CafeCounter"));
                    DisableObjectCompletely(cafe.Find("CafeCounterTop"));
                    DisableObjectCompletely(cafe.Find("CafeEspressoMachine"));
                    DisableObjectCompletely(cafe.Find("CafePastryCase"));
                    DisableObjectCompletely(cafe.Find("CafeMenuBoard"));
                    DisableObjectCompletely(cafe.Find("Label_Cafe"));
                }
            }

            GameObject rootGo = new GameObject(StarDollarsRootName);
            SceneManager.MoveGameObjectToScene(rootGo, scene);
            Transform root = rootGo.transform;

            // --- 1. L-Shaped Barista Bar (z = +7.8..+9.4, x = -4.2..+4.2) ---
            Transform bar = new GameObject("BaristaBar_LShape").transform;
            bar.SetParent(root, false);

            // Front main bar counter (x: -4.2..+4.2, z = 7.8)
            CreateBox("FrontCounter_Body", bar, new Vector3(0f, 0.49f, 7.80f),
                new Vector3(8.40f, 0.98f, 0.78f), mats.CafeWalnut, true);
            CreateBox("FrontCounter_Slats", bar, new Vector3(0f, 0.50f, 7.39f),
                new Vector3(8.15f, 0.80f, 0.04f), mats.CafeGreenAccent, false);
            CreateBox("FrontCounter_Top", bar, new Vector3(0f, 1.01f, 7.80f),
                new Vector3(8.56f, 0.08f, 0.92f), mats.CafeQuartz, true);

            // East L-return wing (x = +3.85, z: 7.8..9.4)
            CreateBox("ReturnWing_Body", bar, new Vector3(3.85f, 0.49f, 8.60f),
                new Vector3(0.70f, 0.98f, 1.60f), mats.CafeWalnut, true);
            CreateBox("ReturnWing_Top", bar, new Vector3(3.85f, 1.01f, 8.60f),
                new Vector3(0.82f, 0.08f, 1.70f), mats.CafeQuartz, true);

            // Back barista prep counter along North wall (x: -3.6..+3.4, z = 9.40)
            CreateBox("BackPrep_Body", bar, new Vector3(-0.10f, 0.46f, 9.42f),
                new Vector3(7.00f, 0.92f, 0.72f), mats.CafeWalnut, true);
            CreateBox("BackPrep_Top", bar, new Vector3(-0.10f, 0.95f, 9.42f),
                new Vector3(7.10f, 0.06f, 0.78f), mats.CafeQuartz, false);

            // --- 2. Espresso Machine, POS Register, Stacked Cups & Syrup Bottles ---
            Transform barProps = new GameObject("BaristaProps").transform;
            barProps.SetParent(root, false);

            // Commercial Espresso Machine on front-west counter (-2.2, 1.05, 7.82)
            Transform espresso = new GameObject("EspressoMachine").transform;
            espresso.SetParent(barProps, false);
            espresso.position = new Vector3(-2.20f, 1.05f, 7.82f);
            CreateBox("Espresso_Chassis", espresso, new Vector3(0f, 0.25f, 0f),
                new Vector3(0.92f, 0.50f, 0.54f), mats.CafeDarkMetal, false);
            CreateBox("Espresso_ChromeTrim", espresso, new Vector3(0f, 0.40f, -0.27f),
                new Vector3(0.86f, 0.16f, 0.04f), mats.CafeChrome, false);
            CreateBox("Espresso_DripTray", espresso, new Vector3(0f, 0.03f, -0.24f),
                new Vector3(0.82f, 0.06f, 0.16f), mats.CafeChrome, false);
            CreateCylinder("Espresso_GroupHead1", espresso, new Vector3(-0.22f, 0.26f, -0.28f),
                new Vector3(0.09f, 0.05f, 0.09f), mats.CafeChrome);
            CreateCylinder("Espresso_GroupHead2", espresso, new Vector3(0.22f, 0.26f, -0.28f),
                new Vector3(0.09f, 0.05f, 0.09f), mats.CafeChrome);
            CreateBox("Espresso_StatusLED", espresso, new Vector3(0.36f, 0.42f, -0.295f),
                new Vector3(0.06f, 0.03f, 0.01f), mats.EmissiveGreen, false);
            WorldPropAnimator steamAnim = espresso.gameObject.AddComponent<WorldPropAnimator>();
            steamAnim.mode = WorldPropAnimator.PropAnimMode.CoffeeSteam;

            // POS Register at center-west (-0.55, 1.05, 7.76)
            Transform posReg = new GameObject("POS_Register").transform;
            posReg.SetParent(barProps, false);
            posReg.position = new Vector3(-0.55f, 1.05f, 7.76f);
            CreateBox("POS_CashDrawer", posReg, new Vector3(0f, 0.05f, 0f),
                new Vector3(0.46f, 0.10f, 0.40f), mats.CafeDarkMetal, false);
            CreateBox("POS_Stand", posReg, new Vector3(0f, 0.19f, 0.04f),
                new Vector3(0.10f, 0.20f, 0.10f), mats.CafeDarkMetal, false);
            GameObject posScreen = CreateBox("POS_Screen", posReg, new Vector3(0f, 0.32f, 0.02f),
                new Vector3(0.38f, 0.24f, 0.04f), mats.CafeDarkMetal, false);
            posScreen.transform.localRotation = Quaternion.Euler(22f, 0f, 0f);
            GameObject posGlow = CreateBox("POS_ScreenGlow", posScreen.transform, new Vector3(0f, 0f, 0.55f),
                new Vector3(0.88f, 0.82f, 0.15f), mats.EmissiveGreen, false);
            posGlow.transform.localRotation = Quaternion.identity;

            // Stacked Paper Cups near Espresso Machine (-3.15, 1.05, 7.82)
            for (int stack = 0; stack < 3; stack++)
            {
                float sx = -3.35f + stack * 0.18f;
                float h = 0.24f + stack * 0.06f;
                CreateCylinder($"CupStack_{stack + 1}", barProps,
                    new Vector3(sx, 1.05f + h * 0.5f, 7.82f),
                    new Vector3(0.095f, h * 0.5f, 0.095f), mats.CafeWhiteCup);
                CreateCylinder($"CupSleeve_{stack + 1}", barProps,
                    new Vector3(sx, 1.05f + h * 0.45f, 7.82f),
                    new Vector3(0.10f, 0.04f, 0.10f), mats.CafeGreenAccent);
            }

            // Syrup Bottles on back prep counter (-2.4..-1.3, 0.98, 9.32)
            Material[] syrupMats = { mats.DrinkOrange, mats.PastryGold, mats.DrinkGreen, mats.DrinkRed, mats.DrinkBlue };
            for (int b = 0; b < syrupMats.Length; b++)
            {
                float bx = -2.40f + b * 0.22f;
                CreateCylinder($"SyrupBottle_{b + 1}", barProps,
                    new Vector3(bx, 1.13f, 9.32f), new Vector3(0.075f, 0.15f, 0.075f), syrupMats[b]);
                CreateCylinder($"SyrupPump_{b + 1}", barProps,
                    new Vector3(bx, 1.31f, 9.32f), new Vector3(0.025f, 0.04f, 0.025f), mats.CafeWhiteCup);
            }

            // --- 3. Glass Pastry Display Case stocked with low-poly pastries/donuts ---
            Transform pastryCase = new GameObject("GlassPastryDisplayCase").transform;
            pastryCase.SetParent(barProps, false);
            pastryCase.position = new Vector3(1.55f, 1.05f, 7.75f);

            CreateBox("Case_Base", pastryCase, new Vector3(0f, 0.04f, 0f),
                new Vector3(1.55f, 0.08f, 0.66f), mats.CafeDarkMetal, false);
            CreateBox("Case_ShelfLow", pastryCase, new Vector3(0f, 0.12f, 0f),
                new Vector3(1.44f, 0.025f, 0.56f), mats.CafeChrome, false);
            CreateBox("Case_ShelfMid", pastryCase, new Vector3(0f, 0.34f, 0f),
                new Vector3(1.44f, 0.025f, 0.52f), mats.CafeChrome, false);
            CreateBox("Case_GlassEnclosure", pastryCase, new Vector3(0f, 0.32f, 0f),
                new Vector3(1.50f, 0.50f, 0.62f), mats.CafeGlass, false);

            // Populate pastries/donuts on both shelves
            Material[] pastryMats = { mats.PastryGold, mats.PastryPink, mats.PastryChoc };
            for (int row = 0; row < 2; row++)
            {
                float py = row == 0 ? 0.17f : 0.39f;
                for (int col = 0; col < 5; col++)
                {
                    float px = -0.52f + col * 0.26f;
                    Material pm = pastryMats[(row + col) % pastryMats.Length];
                    if ((row + col) % 2 == 0)
                    {
                        CreateCylinder($"Donut_{row}_{col}", pastryCase,
                            new Vector3(px, py, -0.06f), new Vector3(0.11f, 0.035f, 0.11f), pm);
                    }
                    else
                    {
                        CreateBox($"Croissant_{row}_{col}", pastryCase,
                            new Vector3(px, py, 0.04f), new Vector3(0.15f, 0.07f, 0.10f), pm, false);
                    }
                }
            }

            // --- 4. Two Glass-Front Drink Fridges against back wall (x = -4.8 and +4.8, z = +9.3) ---
            BuildDrinkFridge(root, "DrinkFridge_West", new Vector3(-4.8f, 0f, 9.30f), mats);
            BuildDrinkFridge(root, "DrinkFridge_East", new Vector3(4.8f, 0f, 9.30f), mats);

            // --- 5. Dark Chalkboard Menu Board on back wall (z = +9.78, y = 2.02) ---
            Transform menu = new GameObject("StarDollars_MenuBoard").transform;
            menu.SetParent(root, false);
            menu.position = new Vector3(0f, 2.02f, 9.78f);

            CreateBox("MenuFrame", menu, Vector3.zero, new Vector3(4.90f, 1.18f, 0.10f), mats.CafeWalnut, false);
            CreateBox("MenuSlate", menu, new Vector3(0f, 0f, -0.045f), new Vector3(4.68f, 1.00f, 0.03f), mats.CafeChalkboard, false);
            CreateBox("MenuGreenStripe", menu, new Vector3(0f, 0.34f, -0.062f), new Vector3(4.56f, 0.04f, 0.01f), mats.CafeGreenAccent, false);

            CreateWorldLabel("MenuTitle", menu, new Vector3(0f, 0.28f, -0.075f), 0f,
                "STARDOLLARS COFFEE", 0.26f, Hex("#E8F5E9"));
            CreateWorldLabel("MenuItems", menu, new Vector3(0f, -0.14f, -0.075f), 0f,
                "LATTE $14   |   ESPRESSO $9\nMATCHA $16   |   WATER $11", 0.16f, Hex("#F5EFE0"));

            // --- 6. Barista Greg standing cleanly behind counter ---
            GameObject gregGo = new GameObject("NPC_BaristaGreg");
            gregGo.transform.SetParent(root, false);
            gregGo.transform.position = new Vector3(0.0f, 0f, 8.65f);
            gregGo.transform.rotation = Quaternion.Euler(0f, 180f, 0f); // Faces -Z toward customers
            AmbientOfficeNpc gregNpc = gregGo.AddComponent<AmbientOfficeNpc>();
            gregNpc.npcName = "Barista Greg";
            gregNpc.activity = AmbientOfficeNpc.NpcActivity.ReceptionIdle;
            gregNpc.outfitColor = Hex("#1C633B");
            gregNpc.isSeated = false;
            EditorUtility.SetDirty(gregNpc);

            // --- 7. Four Neatly Seated (npc)s directly on Café Chairs ---
            // Chair seat center in SHD_CafeTableSet is +-0.82m along X * table scale
            float chairOffset = 0.82f * CafeTableTargetScale;

            Vector3 table1 = new Vector3(-3.6f, 0f, 4.4f); // West-North table
            Vector3 table2 = new Vector3(3.6f, 0f, 4.4f);  // East-North table
            Vector3 table3 = new Vector3(-3.6f, 0f, 1.6f); // West-South table

            CreateSeatedCafeNpc(root, "NPC_KarenFromHR", "Karen from HR",
                AmbientOfficeNpc.NpcActivity.DrinkingCoffee,
                new Vector3(table1.x - chairOffset, 0f, table1.z), 90f,
                Hex("#8A3357"));

            CreateSeatedCafeNpc(root, "NPC_Brenda", "Brenda",
                AmbientOfficeNpc.NpcActivity.Chatting,
                new Vector3(table2.x - chairOffset, 0f, table2.z), 90f,
                Hex("#2E7D82"));

            CreateSeatedCafeNpc(root, "NPC_FinanceBroKyle", "Finance Bro Kyle",
                AmbientOfficeNpc.NpcActivity.Chatting,
                new Vector3(table2.x + chairOffset, 0f, table2.z), -90f,
                Hex("#283D6B"));

            CreateSeatedCafeNpc(root, "NPC_InternTimmy", "Intern Timmy",
                AmbientOfficeNpc.NpcActivity.ScrollingPhone,
                new Vector3(table3.x - chairOffset, 0f, table3.z), 90f,
                Hex("#9E7A38"));

            EditorUtility.SetDirty(rootGo);
            return "L-shaped bar + Espresso/POS/Cups/Syrups + Pastry Case + 2 Drink Fridges + Menu Board + Barista Greg + 4 seated NPCs";
        }

        private static void BuildDrinkFridge(Transform parent, string name, Vector3 pos, OverhaulMaterials mats)
        {
            Transform fridge = new GameObject(name).transform;
            fridge.SetParent(parent, false);
            fridge.position = pos;

            // Main dark cabinet (1.15W x 2.05H x 0.72D) with solid collider
            CreateBox("Fridge_Body", fridge, new Vector3(0f, 1.025f, 0f),
                new Vector3(1.15f, 2.05f, 0.72f), mats.CafeDarkMetal, true);

            // Illuminated cool-white interior cavity panel
            CreateBox("Fridge_InteriorGlow", fridge, new Vector3(0f, 1.08f, -0.32f),
                new Vector3(0.98f, 1.66f, 0.04f), mats.CafeFridgeBackGlow, false);

            // 3 shelves stocked with colorful low-poly cold drinks & bottled water
            Material[] drinkMats = { mats.DrinkBlue, mats.DrinkGreen, mats.DrinkOrange, mats.DrinkRed, mats.DrinkClear };
            float[] shelfYs = { 0.48f, 0.96f, 1.44f };

            for (int s = 0; s < shelfYs.Length; s++)
            {
                float sy = shelfYs[s];
                CreateBox($"Shelf_{s + 1}", fridge, new Vector3(0f, sy, -0.20f),
                    new Vector3(0.98f, 0.03f, 0.36f), mats.CafeChrome, false);

                for (int c = 0; c < 6; c++)
                {
                    float cx = -0.38f + c * 0.152f;
                    Material dm = drinkMats[(s * 2 + c) % drinkMats.Length];
                    CreateCylinder($"Drink_{s}_{c}", fridge,
                        new Vector3(cx, sy + 0.115f, -0.24f),
                        new Vector3(0.065f, 0.10f, 0.065f), dm);
                }
            }

            // Glass front door & chrome handle
            CreateBox("Fridge_GlassDoor", fridge, new Vector3(0f, 1.08f, -0.365f),
                new Vector3(1.02f, 1.72f, 0.03f), mats.CafeGlass, false);
            CreateBox("Fridge_Handle", fridge, new Vector3(0.45f, 1.08f, -0.395f),
                new Vector3(0.04f, 0.42f, 0.04f), mats.CafeChrome, false);
        }

        private static void CreateSeatedCafeNpc(
            Transform parent,
            string objectName,
            string displayName,
            AmbientOfficeNpc.NpcActivity activity,
            Vector3 position,
            float yawDegrees,
            Color outfitColor)
        {
            GameObject npcGo = new GameObject(objectName);
            npcGo.transform.SetParent(parent, false);
            npcGo.transform.position = position;
            npcGo.transform.rotation = Quaternion.Euler(0f, yawDegrees, 0f);

            AmbientOfficeNpc npc = npcGo.AddComponent<AmbientOfficeNpc>();
            npc.npcName = displayName;
            npc.activity = activity;
            npc.outfitColor = outfitColor;
            npc.isSeated = true;
            EditorUtility.SetDirty(npc);
        }

        // ====================================================================
        // 2F. Dale & Dawson Drop Ceiling (y = 2.95m) & Reference Lighting Match
        // ====================================================================

        private static (int ceilingPanels, int lightsTuned) BuildDropCeilingAndLighting(Scene scene, OverhaulMaterials mats)
        {
            GameObject rootGo = new GameObject(DropCeilingRootName);
            SceneManager.MoveGameObjectToScene(rootGo, scene);
            Transform root = rootGo.transform;

            // Acoustic dark ceiling plane across JK Morgan, Coldman Snacks & Shared Lobby (x: -26.85..+26.85, z: -9.85..+9.85)
            GameObject slab = CreateBox("AcousticCeilingSlab", root,
                new Vector3(0f, DropCeilingY + 0.03f, 0f),
                new Vector3(53.70f, 0.06f, 19.70f), mats.CeilingGrid, false);
            DisableShadowCasting(slab);

            // Crisp T-bar acoustic grid mullions along X and Z every 2.0m
            Transform tbars = new GameObject("CeilingTBarGrid").transform;
            tbars.SetParent(root, false);

            for (float z = -8f; z <= 8f; z += 2.0f)
            {
                GameObject bar = CreateBox($"TBar_X_{z:F0}", tbars,
                    new Vector3(0f, DropCeilingY - 0.005f, z),
                    new Vector3(53.60f, 0.025f, 0.055f), mats.CeilingTBar, false);
                DisableShadowCasting(bar);
            }

            for (float x = -26f; x <= 26f; x += 2.0f)
            {
                GameObject bar = CreateBox($"TBar_Z_{x:F0}", tbars,
                    new Vector3(x, DropCeilingY - 0.005f, 0f),
                    new Vector3(0.055f, 0.025f, 19.60f), mats.CeilingTBar, false);
                DisableShadowCasting(bar);
            }

            // Recessed warm-cream emissive fluorescent ceiling light panels in a crisp Dale & Dawson grid
            Transform panels = new GameObject("EmissiveLightPanels").transform;
            panels.SetParent(root, false);
            int panelCount = 0;

            float[] lightPanelXs = { -24f, -20f, -16f, -12f, -8.5f, -3.5f, 0f, 3.5f, 8.5f, 12f, 16f, 20f, 24f };
            float[] lightPanelZs = { -7f, -3f, 1f, 6f };

            for (int ix = 0; ix < lightPanelXs.Length; ix++)
            {
                for (int iz = 0; iz < lightPanelZs.Length; iz++)
                {
                    float px = lightPanelXs[ix];
                    float pz = lightPanelZs[iz];

                    // Skip panels that would sit right on top of the x = +-7 lobby divider wall
                    if (Mathf.Abs(Mathf.Abs(px) - 7f) < 0.8f) continue;

                    GameObject panel = CreateBox($"LightPanel_{ix}_{iz}", panels,
                        new Vector3(px, DropCeilingY - 0.012f, pz),
                        new Vector3(1.45f, 0.02f, 0.72f), mats.CeilingLightPanel, false);
                    DisableShadowCasting(panel);
                    panelCount++;
                }
            }

            // Dark architectural baseboards along key interior walls for grounded Dale & Dawson framing
            Transform baseboards = new GameObject("DarkBaseboards").transform;
            baseboards.SetParent(root, false);
            CreateBox("Baseboard_Lobby_South", baseboards, new Vector3(0f, 0.09f, -9.85f), new Vector3(13.7f, 0.18f, 0.06f), mats.BaseboardDark, false);
            CreateBox("Baseboard_Lobby_North", baseboards, new Vector3(0f, 0.09f, 9.85f), new Vector3(13.7f, 0.18f, 0.06f), mats.BaseboardDark, false);
            CreateBox("Baseboard_JMK_North", baseboards, new Vector3(-17f, 0.09f, 9.85f), new Vector3(19.6f, 0.18f, 0.06f), mats.BaseboardDark, false);
            CreateBox("Baseboard_CSN_North", baseboards, new Vector3(17f, 0.09f, 9.85f), new Vector3(19.6f, 0.18f, 0.06f), mats.BaseboardDark, false);

            // Lower LobbyCamera and any office/lobby signs above 2.82m so nothing is hidden above the 2.95m drop ceiling
            AdjustCamerasAndLabelsUnderDropCeiling(scene);

            // Darken office carpet & warm muted wall materials to match grounded Dale & Dawson reference
            TuneOfficeSurfaceMaterials();

            // Tune Trilight ambient, golden-hour directional sun, indoor point lights & URP VolumeProfile
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("#4B525E");
            RenderSettings.ambientEquatorColor = Hex("#3C3A36");
            RenderSettings.ambientGroundColor = Hex("#1B1A19");

            int lightsTuned = TuneSceneLights(scene);
            UpdateUrpVolumeProfile(scene);

            EditorUtility.SetDirty(rootGo);
            return (panelCount, lightsTuned);
        }

        private static void AdjustCamerasAndLabelsUnderDropCeiling(Scene scene)
        {
            GameObject lobbyCam = FindRoot(scene, "LobbyCamera");
            if (lobbyCam != null)
            {
                Vector3 pos = lobbyCam.transform.position;
                if (pos.y > 2.65f)
                {
                    lobbyCam.transform.position = new Vector3(pos.x, 2.55f, Mathf.Max(pos.z, -8.4f));
                    lobbyCam.transform.LookAt(new Vector3(0f, 1.35f, 1.5f));
                    EditorUtility.SetDirty(lobbyCam);
                }
            }

            // Clamp office/lobby entrance sign bars & room TextMesh labels below 2.95m ceiling
            GameObject envGo = FindRoot(scene, "Environment");
            if (envGo == null) return;

            string[] signBars =
            {
                "FirmA_Office/FirmA_EntranceSignBar",
                "FirmB_Office/FirmB_EntranceSignBar"
            };
            for (int i = 0; i < signBars.Length; i++)
            {
                Transform bar = envGo.transform.Find(signBars[i]);
                if (bar != null && bar.position.y > 2.82f)
                {
                    Vector3 p = bar.position;
                    p.y = 2.84f;
                    bar.position = p;
                    Vector3 s = bar.localScale;
                    s.y = Mathf.Min(s.y, 0.22f);
                    bar.localScale = s;
                    EditorUtility.SetDirty(bar);
                }
            }

            TextMesh[] labels = envGo.GetComponentsInChildren<TextMesh>(true);
            for (int i = 0; i < labels.Length; i++)
            {
                Transform t = labels[i].transform;
                // Only adjust office/lobby labels within z: -10..+10 (leave Maintenance Corridor untouched)
                if (t.position.z < 10.1f && t.position.y > 2.82f)
                {
                    Vector3 p = t.position;
                    p.y = t.name.Contains("EntranceLabel") ? 2.84f : 2.72f;
                    t.position = p;
                    EditorUtility.SetDirty(t);
                }
            }
        }

        private static void TuneOfficeSurfaceMaterials()
        {
            UpdateMaterialColorIfExists($"{ArtMaterialsDir}/MAT_Env_JMK_Carpet.mat", Hex("#26292E"), 0f, 0.06f);
            UpdateMaterialColorIfExists($"{ArtMaterialsDir}/MAT_Env_CSN_Carpet.mat", Hex("#2C3238"), 0f, 0.08f);
            UpdateMaterialColorIfExists($"{ArtMaterialsDir}/MAT_Env_JMK_WallTaupe.mat", Hex("#8E8475"), 0f, 0.14f);
            UpdateMaterialColorIfExists($"{ArtMaterialsDir}/MAT_Env_CSN_WallWhite.mat", Hex("#DFE3E8"), 0f, 0.22f);
            UpdateMaterialColorIfExists($"{ArtMaterialsDir}/MAT_Env_SHD_NeutralWall.mat", Hex("#DDD2BE"), 0f, 0.18f);
            UpdateMaterialColorIfExists($"{ArtMaterialsDir}/MAT_Env_SHD_NeutralFloor.mat", Hex("#C8BCAA"), 0f, 0.28f);
        }

        private static int TuneSceneLights(Scene scene)
        {
            int pointLightsTuned = 0;
            GameObject[] roots = scene.GetRootGameObjects();

            for (int r = 0; r < roots.Length; r++)
            {
                Light[] lights = roots[r].GetComponentsInChildren<Light>(true);
                for (int i = 0; i < lights.Length; i++)
                {
                    Light l = lights[i];
                    if (l.type == LightType.Directional)
                    {
                        l.color = Hex("#FFE0B2");
                        l.intensity = 0.85f;
                        l.shadows = LightShadows.Soft;
                        l.shadowStrength = 0.65f;
                        RenderSettings.sun = l;
                        EditorUtility.SetDirty(l);
                        continue;
                    }

                    if (l.type != LightType.Point) continue;

                    string name = l.name;
                    if (name.IndexOf("Maint", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        l.color = Hex("#FF9E3D");
                        l.intensity = 4.2f;
                        l.range = 9.5f;
                    }
                    else
                    {
                        // Position cleanly below the 2.95m drop ceiling for warm cozy pools
                        Vector3 pos = l.transform.position;
                        if (pos.z < 10.1f && pos.y > 2.70f)
                        {
                            pos.y = 2.68f;
                            l.transform.position = pos;
                        }

                        l.color = Hex("#FFE6BC");
                        l.range = 9.5f;
                        l.shadows = LightShadows.None;

                        if (name.IndexOf("Trading", StringComparison.OrdinalIgnoreCase) >= 0
                            || name.IndexOf("Neutral", StringComparison.OrdinalIgnoreCase) >= 0
                            || name.IndexOf("Cafe", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            l.intensity = 5.6f;
                        }
                        else if (name.IndexOf("Boss", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            l.intensity = 5.0f;
                        }
                        else
                        {
                            l.intensity = 4.6f;
                        }
                    }

                    EditorUtility.SetDirty(l);
                    pointLightsTuned++;
                }
            }

            return pointLightsTuned;
        }

        private static void UpdateUrpVolumeProfile(Scene scene)
        {
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumeProfilePath);
            }

            if (!profile.TryGet(out Tonemapping tonemapping))
                tonemapping = profile.Add<Tonemapping>(true);
            tonemapping.active = true;
            tonemapping.mode.Override(TonemappingMode.ACES);

            if (!profile.TryGet(out Bloom bloom))
                bloom = profile.Add<Bloom>(true);
            bloom.active = true;
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(0.30f);

            if (!profile.TryGet(out Vignette vignette))
                vignette = profile.Add<Vignette>(true);
            vignette.active = true;
            vignette.intensity.Override(0.25f);

            EditorUtility.SetDirty(profile);

            // Ensure Global Volume references this profile
            GameObject[] roots = scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                Volume vol = roots[r].GetComponentInChildren<Volume>(true);
                if (vol != null && vol.isGlobal)
                {
                    vol.sharedProfile = profile;
                    EditorUtility.SetDirty(vol);
                }
            }
        }

        // ====================================================================
        // Materials & Asset Helpers
        // ====================================================================

        private static void EnsureFolders()
        {
            EnsureFolder("Assets", "Materials");
            EnsureFolder("Assets/Materials", "Overhaul");
            EnsureFolder("Assets/Materials", "ArtDirection");
            EnsureFolder("Assets", "Settings");
        }

        private static void EnsureFolder(string parent, string child)
        {
            string full = $"{parent}/{child}";
            if (!AssetDatabase.IsValidFolder(full))
            {
                AssetDatabase.CreateFolder(parent, child);
            }
        }

        private static OverhaulMaterials CreateOrUpdateMaterials()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null)
            {
                throw new InvalidOperationException("Could not find 'Universal Render Pipeline/Lit' shader.");
            }

            return new OverhaulMaterials
            {
                CeilingGrid = CreateLitMat(urpLit, "MAT_OH_CeilingGrid", Hex("#22252A"), 0.0f, 0.12f),
                CeilingTBar = CreateLitMat(urpLit, "MAT_OH_CeilingTBar", Hex("#181B20"), 0.25f, 0.28f),
                CeilingLightPanel = CreateEmissiveMat(urpLit, "MAT_OH_CeilingLightPanel", Hex("#FFF0C8"), Hex("#FFF0C8") * 1.4f),
                BaseboardDark = CreateLitMat(urpLit, "MAT_OH_BaseboardDark", Hex("#1E2126"), 0.05f, 0.25f),

                ElevatorFrameDark = CreateLitMat(urpLit, "MAT_OH_ElevatorFrameDark", Hex("#1A1E24"), 0.55f, 0.45f),
                ElevatorSteel = CreateLitMat(urpLit, "MAT_OH_ElevatorSteel", Hex("#A6B0BC"), 0.78f, 0.62f),
                ElevatorRecess = CreateLitMat(urpLit, "MAT_OH_ElevatorRecess", Hex("#101216"), 0.10f, 0.15f),
                EmissiveGreen = CreateEmissiveMat(urpLit, "MAT_OH_EmissiveGreen", Hex("#1B6E3A"), Hex("#3BE87A") * 1.8f),
                EmissiveAmber = CreateEmissiveMat(urpLit, "MAT_OH_EmissiveAmber", Hex("#9A5B14"), Hex("#FFBA42") * 1.7f),

                CafeWalnut = CreateLitMat(urpLit, "MAT_OH_CafeWalnut", Hex("#4E3422"), 0.05f, 0.30f),
                CafeQuartz = CreateLitMat(urpLit, "MAT_OH_CafeQuartz", Hex("#E8E0D2"), 0.05f, 0.52f),
                CafeChrome = CreateLitMat(urpLit, "MAT_OH_CafeChrome", Hex("#BCC4CC"), 0.80f, 0.72f),
                CafeDarkMetal = CreateLitMat(urpLit, "MAT_OH_CafeDarkMetal", Hex("#22262C"), 0.35f, 0.42f),
                CafeGlass = CreateGlassMat(urpLit, "MAT_OH_CafeGlass", new Color(0.84f, 0.93f, 0.97f, 0.24f)),
                CafeChalkboard = CreateLitMat(urpLit, "MAT_OH_CafeChalkboard", Hex("#1C2124"), 0.0f, 0.08f),
                CafeWhiteCup = CreateLitMat(urpLit, "MAT_OH_CafeWhiteCup", Hex("#F2EFEA"), 0.0f, 0.24f),
                CafeGreenAccent = CreateLitMat(urpLit, "MAT_OH_CafeGreenAccent", Hex("#1B633A"), 0.05f, 0.32f),
                CafeFridgeBackGlow = CreateEmissiveMat(urpLit, "MAT_OH_CafeFridgeGlow", Hex("#D8ECF8"), Hex("#D8ECF8") * 0.95f),

                PastryGold = CreateLitMat(urpLit, "MAT_OH_PastryGold", Hex("#C98A3E"), 0.0f, 0.25f),
                PastryPink = CreateLitMat(urpLit, "MAT_OH_PastryPink", Hex("#D97A96"), 0.0f, 0.40f),
                PastryChoc = CreateLitMat(urpLit, "MAT_OH_PastryChoc", Hex("#4B2B1C"), 0.0f, 0.35f),

                DrinkBlue = CreateLitMat(urpLit, "MAT_OH_DrinkBlue", Hex("#3482C4"), 0.05f, 0.65f),
                DrinkGreen = CreateLitMat(urpLit, "MAT_OH_DrinkGreen", Hex("#4CA654"), 0.05f, 0.62f),
                DrinkOrange = CreateLitMat(urpLit, "MAT_OH_DrinkOrange", Hex("#DF7E26"), 0.05f, 0.62f),
                DrinkRed = CreateLitMat(urpLit, "MAT_OH_DrinkRed", Hex("#C63842"), 0.05f, 0.62f),
                DrinkClear = CreateLitMat(urpLit, "MAT_OH_DrinkClear", Hex("#B8DCE8"), 0.05f, 0.75f),

                PlaqueCream = CreateLitMat(urpLit, "MAT_OH_PlaqueCream", Hex("#E8DFCF"), 0.05f, 0.35f),
                PlaqueNavy = CreateLitMat(urpLit, "MAT_OH_PlaqueNavy", Hex("#1E305C"), 0.10f, 0.38f),
                PlaqueTeal = CreateLitMat(urpLit, "MAT_OH_PlaqueTeal", Hex("#1B4D54"), 0.10f, 0.38f)
            };
        }

        private static Material CreateLitMat(Shader shader, string name, Color color, float metallic, float smoothness)
        {
            string path = $"{OverhaulMaterialsDir}/{name}.mat";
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
            mat.SetFloat("_Surface", 0f);
            mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_EMISSION");
            mat.renderQueue = (int)RenderQueue.Geometry;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateEmissiveMat(Shader shader, string name, Color baseColor, Color emissionColor)
        {
            Material mat = CreateLitMat(shader, name, baseColor, 0.05f, 0.35f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emissionColor);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateGlassMat(Shader shader, string name, Color tint)
        {
            string path = $"{OverhaulMaterialsDir}/{name}.mat";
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
            mat.SetFloat("_Smoothness", 0.90f);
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

        private static void UpdateMaterialColorIfExists(string assetPath, Color color, float metallic, float smoothness)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null) return;
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
        }

        // ====================================================================
        // Geometry, Bounds & Scene Utility Helpers
        // ====================================================================

        private static bool TryComputeLocalBounds(Transform target, Transform referenceSpace, out Bounds result)
        {
            result = new Bounds();
            bool hasBounds = false;

            MeshFilter[] filters = target.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filters.Length; i++)
            {
                Mesh mesh = filters[i].sharedMesh;
                if (mesh == null) continue;

                Matrix4x4 toRef = referenceSpace.worldToLocalMatrix * filters[i].transform.localToWorldMatrix;
                Bounds mb = mesh.bounds;
                Vector3 min = mb.min;
                Vector3 max = mb.max;

                for (int x = 0; x <= 1; x++)
                {
                    for (int y = 0; y <= 1; y++)
                    {
                        for (int z = 0; z <= 1; z++)
                        {
                            Vector3 corner = new Vector3(
                                x == 0 ? min.x : max.x,
                                y == 0 ? min.y : max.y,
                                z == 0 ? min.z : max.z);
                            Vector3 p = toRef.MultiplyPoint3x4(corner);
                            if (!hasBounds)
                            {
                                result = new Bounds(p, Vector3.zero);
                                hasBounds = true;
                            }
                            else
                            {
                                result.Encapsulate(p);
                            }
                        }
                    }
                }
            }

            return hasBounds;
        }

        private static GameObject CreateBox(
            string name,
            Transform parent,
            Vector3 localPos,
            Vector3 localScale,
            Material mat,
            bool keepCollider)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = localScale;

            if (go.TryGetComponent(out Renderer r) && mat != null)
            {
                r.sharedMaterial = mat;
            }

            if (!keepCollider && go.TryGetComponent(out Collider col))
            {
                UnityEngine.Object.DestroyImmediate(col);
            }

            return go;
        }

        private static GameObject CreateCylinder(
            string name,
            Transform parent,
            Vector3 localPos,
            Vector3 localScale,
            Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = localScale;

            if (go.TryGetComponent(out Renderer r) && mat != null)
            {
                r.sharedMaterial = mat;
            }

            if (go.TryGetComponent(out Collider col))
            {
                UnityEngine.Object.DestroyImmediate(col);
            }

            return go;
        }

        private static void CreateWorldLabel(
            string name,
            Transform parent,
            Vector3 localPos,
            float localYawDegrees,
            string text,
            float charSize,
            Color color)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, localYawDegrees, 0f);

            TextMesh tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.fontSize = 42;
            tm.characterSize = charSize * 0.25f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;

            Font displayFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/Resources/Fonts/BebasNeue-Regular.ttf");
            if (displayFont != null)
            {
                tm.font = displayFont;
            }

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                Material textMat =
                    AssetDatabase.LoadAssetAtPath<Material>($"{ArtMaterialsDir}/Mat_WorldText_Display.mat")
                    ?? AssetDatabase.LoadAssetAtPath<Material>($"{GrayboxMaterialsDir}/Mat_WorldText.mat");

                if (textMat != null && (displayFont == null || textMat.name.Contains("Display")))
                {
                    mr.sharedMaterial = textMat;
                }
            }
        }

        private static void DisableShadowCasting(GameObject go)
        {
            if (go != null && go.TryGetComponent(out Renderer r))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private static void StripColliders(GameObject go)
        {
            Collider[] cols = go.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                UnityEngine.Object.DestroyImmediate(cols[i]);
            }
        }

        private static void DisablePrimitiveRenderer(Transform t)
        {
            if (t == null) return;
            if (t.TryGetComponent(out MeshRenderer mr))
            {
                mr.enabled = false;
                EditorUtility.SetDirty(mr);
            }
        }

        private static void DisableIfExists(Transform t)
        {
            if (t == null) return;
            t.gameObject.SetActive(false);
            EditorUtility.SetDirty(t.gameObject);
        }

        private static void DisableObjectCompletely(Transform t)
        {
            if (t == null) return;
            t.gameObject.SetActive(false);
            EditorUtility.SetDirty(t.gameObject);
        }

        private static void RepositionTransform(Transform t, Vector3 worldPos)
        {
            if (t == null) return;
            t.position = worldPos;
            EditorUtility.SetDirty(t);
        }

        private static void DestroyRootIfExists(Scene scene, string rootName)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] != null && string.Equals(roots[i].name, rootName, StringComparison.Ordinal))
                {
                    UnityEngine.Object.DestroyImmediate(roots[i]);
                }
            }
        }

        private static GameObject FindRoot(Scene scene, string rootName)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] != null && string.Equals(roots[i].name, rootName, StringComparison.Ordinal))
                {
                    return roots[i];
                }
            }
            return null;
        }

        private static void TrySetFloat(SerializedObject so, float value, params string[] fieldNames)
        {
            for (int i = 0; i < fieldNames.Length; i++)
            {
                SerializedProperty prop = so.FindProperty(fieldNames[i]);
                if (prop != null && prop.propertyType == SerializedPropertyType.Float)
                {
                    prop.floatValue = value;
                    return;
                }
            }
        }

        private static void TrySetEnum(SerializedObject so, int enumIntValue, params string[] fieldNames)
        {
            for (int i = 0; i < fieldNames.Length; i++)
            {
                SerializedProperty prop = so.FindProperty(fieldNames[i]);
                if (prop != null && prop.propertyType == SerializedPropertyType.Enum)
                {
                    prop.intValue = enumIntValue;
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
