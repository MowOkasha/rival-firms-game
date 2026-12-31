using System;
using Mirror;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RivalFirms.Editor
{
    /// <summary>
    /// Idempotent Milestone 7 Editor wiring script:
    /// - Adds PlayerProceduralAnimator & EvidenceCameraController to Player.prefab
    /// - Renames "SKYLINE CAFE" / "SKYLINE CAFÉ" world labels to "STARDOLLARS COFFEE"
    /// - Places 6 animated AmbientOfficeNpc characters in StarDollars Coffee & Main Lobby
    /// - Attaches AmbientOfficeNpc ("Secretary Pam") to the Lobby Secretary NPC
    /// - Attaches WorldPropAnimator to Server Rack LEDs, Printers, Coffee Machines, and Elevators
    /// - Wires GameMusicManager, SplashAndTitleScreenUI, and EvidencePhotoManager (NetworkIdentity)
    ///   onto Milestone7Systems in both AcrossTheHall.unity and TestingPlayground.unity
    /// - Adds an ItemType.SpyCamera pickup onto the TestingPlayground.unity Item Rack
    /// </summary>
    public static class Milestone7PolishWiring
    {
        private const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";
        private const string WorldPickupPrefabPath = "Assets/Prefabs/WorldPickupItem.prefab";
        private const string WorldTextMatPath = "Assets/Materials/Graybox/Mat_WorldText.mat";
        private const string AcrossTheHallScenePath = "Assets/Scenes/AcrossTheHall.unity";
        private const string TestingPlaygroundScenePath = "Assets/Scenes/TestingPlayground.unity";

        private const string AmbientNpcsRootName = "Milestone7AmbientNPCs";
        private const string Milestone7SystemsRootName = "Milestone7Systems";

        private struct NpcSpec
        {
            public string ObjectName;
            public string DisplayName;
            public AmbientOfficeNpc.NpcActivity Activity;
            public Vector3 Position;
            public float YawDegrees;
            public Color OutfitColor;
            public bool IsSeated;
        }

        private static readonly NpcSpec[] AcrossTheHallNpcSpecs =
        {
            new NpcSpec
            {
                ObjectName = "NPC_Chadwick",
                DisplayName = "Chadwick",
                Activity = AmbientOfficeNpc.NpcActivity.ScrollingPhone,
                Position = new Vector3(-4.5f, 0f, -6.45f),
                YawDegrees = 0f,
                OutfitColor = new Color(0.26f, 0.36f, 0.52f, 1f),
                IsSeated = true
            },
            new NpcSpec
            {
                ObjectName = "NPC_KarenFromHR",
                DisplayName = "Karen from HR",
                Activity = AmbientOfficeNpc.NpcActivity.DrinkingCoffee,
                Position = new Vector3(-4.45f, 0f, 4.4f),
                YawDegrees = 90f,
                OutfitColor = new Color(0.54f, 0.20f, 0.34f, 1f),
                IsSeated = true
            },
            new NpcSpec
            {
                ObjectName = "NPC_BaristaGreg",
                DisplayName = "Barista Greg",
                Activity = AmbientOfficeNpc.NpcActivity.ReceptionIdle,
                Position = new Vector3(0.2f, 0f, 8.85f),
                YawDegrees = 180f,
                OutfitColor = new Color(0.12f, 0.44f, 0.26f, 1f),
                IsSeated = false
            },
            new NpcSpec
            {
                ObjectName = "NPC_InternTimmy",
                DisplayName = "Intern Timmy",
                Activity = AmbientOfficeNpc.NpcActivity.ScrollingPhone,
                Position = new Vector3(4.45f, 0f, 4.4f),
                YawDegrees = -90f,
                OutfitColor = new Color(0.62f, 0.48f, 0.22f, 1f),
                IsSeated = true
            },
            new NpcSpec
            {
                ObjectName = "NPC_Brenda",
                DisplayName = "Brenda",
                Activity = AmbientOfficeNpc.NpcActivity.Chatting,
                Position = new Vector3(-4.45f, 0f, 1.6f),
                YawDegrees = 90f,
                OutfitColor = new Color(0.18f, 0.50f, 0.52f, 1f),
                IsSeated = true
            },
            new NpcSpec
            {
                ObjectName = "NPC_FinanceBroKyle",
                DisplayName = "Finance Bro Kyle",
                Activity = AmbientOfficeNpc.NpcActivity.Chatting,
                Position = new Vector3(-2.75f, 0f, 1.6f),
                YawDegrees = -90f,
                OutfitColor = new Color(0.16f, 0.24f, 0.42f, 1f),
                IsSeated = true
            }
        };

        [MenuItem("Rival Firms/Wire Milestone 7 Music, Splash, NPCs & Spy Cam")]
        public static string WireMilestone7()
        {
            string prefabReport = WirePlayerPrefab();
            string playgroundReport = WireTestingPlaygroundScene();
            string acrossReport = WireAcrossTheHallScene();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string summary =
                $"Milestone 7 wired successfully. " +
                $"Player.prefab: [{prefabReport}]. " +
                $"TestingPlayground.unity: [{playgroundReport}]. " +
                $"AcrossTheHall.unity (left open): [{acrossReport}].";

            Debug.Log($"[Milestone7PolishWiring] {summary}");
            return summary;
        }

        // ------------------------------------------------------------------
        // 1. Player.prefab
        // ------------------------------------------------------------------

        private static string WirePlayerPrefab()
        {
            GameObject prefabRoot = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            if (prefabRoot == null)
            {
                throw new InvalidOperationException($"Could not load Player prefab at {PlayerPrefabPath}");
            }

            try
            {
                bool addedAnimator = false;
                if (prefabRoot.GetComponent<PlayerProceduralAnimator>() == null)
                {
                    prefabRoot.AddComponent<PlayerProceduralAnimator>();
                    addedAnimator = true;
                }

                bool addedCamera = false;
                if (prefabRoot.GetComponent<EvidenceCameraController>() == null)
                {
                    prefabRoot.AddComponent<EvidenceCameraController>();
                    addedCamera = true;
                }

                if (addedAnimator || addedCamera)
                {
                    PrefabUtility.SaveAsPrefabAsset(prefabRoot, PlayerPrefabPath);
                }

                return $"PlayerProceduralAnimator={(addedAnimator ? "added" : "ok")}, EvidenceCameraController={(addedCamera ? "added" : "ok")}";
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }
        }

        // ------------------------------------------------------------------
        // 2. AcrossTheHall.unity
        // ------------------------------------------------------------------

        private static string WireAcrossTheHallScene()
        {
            Scene scene = EditorSceneManager.OpenScene(AcrossTheHallScenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                throw new InvalidOperationException($"Could not open scene at {AcrossTheHallScenePath}");
            }

            int renamedLabels = RenameSkylineCafeLabels(scene);
            int ambientNpcsCount = BuildAmbientNpcs(scene);
            int secretaryCount = WireLobbySecretaryNpc(scene);
            int animatedPropsCount = WireWorldPropAnimators(scene);
            string systemsStatus = EnsureMilestone7Systems(scene);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, AcrossTheHallScenePath))
            {
                throw new InvalidOperationException($"Failed to save scene at {AcrossTheHallScenePath}");
            }

            return $"StarDollarsLabels={renamedLabels}, AmbientNPCs={ambientNpcsCount}, SecretaryPam={secretaryCount}, AnimatedProps={animatedPropsCount}, Systems={systemsStatus}";
        }

        // ------------------------------------------------------------------
        // 3. TestingPlayground.unity
        // ------------------------------------------------------------------

        private static string WireTestingPlaygroundScene()
        {
            Scene scene = EditorSceneManager.OpenScene(TestingPlaygroundScenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                throw new InvalidOperationException($"Could not open scene at {TestingPlaygroundScenePath}");
            }

            string systemsStatus = EnsureMilestone7Systems(scene);
            string spyCamRackStatus = EnsureSpyCameraOnTestingRack(scene);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, TestingPlaygroundScenePath))
            {
                throw new InvalidOperationException($"Failed to save scene at {TestingPlaygroundScenePath}");
            }

            return $"Systems={systemsStatus}, SpyCamRack={spyCamRackStatus}";
        }

        // ------------------------------------------------------------------
        // AcrossTheHall Helpers
        // ------------------------------------------------------------------

        private static int RenameSkylineCafeLabels(Scene scene)
        {
            int renamed = 0;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                if (roots[r] == null)
                {
                    continue;
                }

                TextMesh[] meshes = roots[r].GetComponentsInChildren<TextMesh>(true);
                for (int i = 0; i < meshes.Length; i++)
                {
                    TextMesh tm = meshes[i];
                    if (tm == null || string.IsNullOrEmpty(tm.text))
                    {
                        continue;
                    }

                    string upper = tm.text.ToUpperInvariant();
                    if (upper.Contains("SKYLINE CAFE") || upper.Contains("SKYLINE CAFÉ"))
                    {
                        tm.text = "STARDOLLARS COFFEE";
                        EditorUtility.SetDirty(tm);
                        renamed++;
                    }
                }
            }

            return renamed;
        }

        private static int BuildAmbientNpcs(Scene scene)
        {
            // Remove existing container so re-running is strictly idempotent.
            GameObject existingRoot = FindRootByName(scene, AmbientNpcsRootName);
            if (existingRoot != null)
            {
                UnityEngine.Object.DestroyImmediate(existingRoot);
            }

            GameObject container = new GameObject(AmbientNpcsRootName);
            SceneManager.MoveGameObjectToScene(container, scene);

            for (int i = 0; i < AcrossTheHallNpcSpecs.Length; i++)
            {
                NpcSpec spec = AcrossTheHallNpcSpecs[i];
                GameObject npcObj = new GameObject(spec.ObjectName);
                npcObj.transform.SetParent(container.transform, false);
                npcObj.transform.position = spec.Position;
                npcObj.transform.rotation = Quaternion.Euler(0f, spec.YawDegrees, 0f);

                AmbientOfficeNpc npc = npcObj.AddComponent<AmbientOfficeNpc>();
                npc.npcName = spec.DisplayName;
                npc.activity = spec.Activity;
                npc.outfitColor = spec.OutfitColor;
                npc.isSeated = spec.IsSeated;
                EditorUtility.SetDirty(npc);
            }

            EditorUtility.SetDirty(container);
            return AcrossTheHallNpcSpecs.Length;
        }

        private static int WireLobbySecretaryNpc(Scene scene)
        {
            int wired = 0;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                if (roots[r] == null)
                {
                    continue;
                }

                SecretaryInteractable[] secretaries = roots[r].GetComponentsInChildren<SecretaryInteractable>(true);
                for (int i = 0; i < secretaries.Length; i++)
                {
                    SecretaryInteractable sec = secretaries[i];
                    if (sec == null)
                    {
                        continue;
                    }

                    AmbientOfficeNpc npc = sec.GetComponent<AmbientOfficeNpc>();
                    if (npc == null)
                    {
                        npc = sec.gameObject.AddComponent<AmbientOfficeNpc>();
                    }

                    npc.npcName = "Secretary Pam";
                    npc.activity = AmbientOfficeNpc.NpcActivity.ReceptionIdle;
                    npc.outfitColor = new Color(0.68f, 0.30f, 0.38f, 1f);
                    npc.isSeated = false;
                    EditorUtility.SetDirty(npc);
                    wired++;
                }
            }

            return wired;
        }

        private static int WireWorldPropAnimators(Scene scene)
        {
            int count = 0;
            GameObject[] roots = scene.GetRootGameObjects();

            for (int r = 0; r < roots.Length; r++)
            {
                if (roots[r] == null)
                {
                    continue;
                }

                Transform[] allTransforms = roots[r].GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < allTransforms.Length; i++)
                {
                    Transform t = allTransforms[i];
                    if (t == null)
                    {
                        continue;
                    }

                    GameObject go = t.gameObject;
                    string objName = go.name;

                    if (objName.StartsWith("ServerRack_LED_", StringComparison.OrdinalIgnoreCase))
                    {
                        EnsureWorldPropAnimator(go, WorldPropAnimator.PropAnimMode.ServerRackLedPulse);
                        count++;
                    }
                    else if (go.GetComponent<PrinterInteractable>() != null)
                    {
                        EnsureWorldPropAnimator(go, WorldPropAnimator.PropAnimMode.PrinterVibrate);
                        count++;
                    }
                    else if (go.GetComponent<CoffeeMachineInteractable>() != null
                        || string.Equals(objName, "CafeEspressoMachine", StringComparison.OrdinalIgnoreCase))
                    {
                        EnsureWorldPropAnimator(go, WorldPropAnimator.PropAnimMode.CoffeeSteam);
                        count++;
                    }
                    else if (objName.StartsWith("ElevatorIndicator_", StringComparison.OrdinalIgnoreCase))
                    {
                        EnsureWorldPropAnimator(go, WorldPropAnimator.PropAnimMode.ElevatorPulse);
                        count++;
                    }
                }
            }

            return count;
        }

        private static void EnsureWorldPropAnimator(GameObject target, WorldPropAnimator.PropAnimMode animMode)
        {
            WorldPropAnimator animator = target.GetComponent<WorldPropAnimator>();
            if (animator == null)
            {
                animator = target.AddComponent<WorldPropAnimator>();
            }

            animator.mode = animMode;
            EditorUtility.SetDirty(animator);
        }

        // ------------------------------------------------------------------
        // Shared Systems & TestingPlayground Rack Helpers
        // ------------------------------------------------------------------

        private static string EnsureMilestone7Systems(Scene scene)
        {
            GameObject systemsRoot = FindRootByName(scene, Milestone7SystemsRootName);
            bool created = false;
            if (systemsRoot == null)
            {
                systemsRoot = new GameObject(Milestone7SystemsRootName);
                SceneManager.MoveGameObjectToScene(systemsRoot, scene);
                created = true;
            }

            if (systemsRoot.GetComponent<NetworkIdentity>() == null)
            {
                systemsRoot.AddComponent<NetworkIdentity>();
            }

            bool hasMusic = FindComponentInScene<GameMusicManager>(scene) != null;
            if (!hasMusic)
            {
                systemsRoot.AddComponent<GameMusicManager>();
            }

            bool hasSplash = FindComponentInScene<SplashAndTitleScreenUI>(scene) != null;
            if (!hasSplash)
            {
                systemsRoot.AddComponent<SplashAndTitleScreenUI>();
            }

            EvidencePhotoManager existingEvidence = FindComponentInScene<EvidencePhotoManager>(scene);
            if (existingEvidence == null)
            {
                systemsRoot.AddComponent<EvidencePhotoManager>();
            }
            else if (existingEvidence.GetComponent<NetworkIdentity>() == null)
            {
                existingEvidence.gameObject.AddComponent<NetworkIdentity>();
                EditorUtility.SetDirty(existingEvidence.gameObject);
            }

            EditorUtility.SetDirty(systemsRoot);
            return created ? "created Milestone7Systems" : "verified Milestone7Systems";
        }

        private static string EnsureSpyCameraOnTestingRack(Scene scene)
        {
            // Idempotency check: if a SpyCamera pickup already exists in TestingPlayground, keep it.
            GameObject[] roots = scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                if (roots[r] == null)
                {
                    continue;
                }

                WorldPickupItem[] pickups = roots[r].GetComponentsInChildren<WorldPickupItem>(true);
                for (int i = 0; i < pickups.Length; i++)
                {
                    if (pickups[i] != null && pickups[i].itemType == ItemType.SpyCamera)
                    {
                        return "already present";
                    }
                }
            }

            GameObject worldPickupPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(WorldPickupPrefabPath);
            if (worldPickupPrefab == null)
            {
                return "skipped (WorldPickupItem.prefab missing)";
            }

            Transform station5Root = FindTransformByNameInScene(scene, "Station5_All12ItemsRack");
            Transform pickupsGroup = FindTransformByNameInScene(scene, "WorldPickupItems");

            // Place cleanly at the east end of the existing 13.8m Item Rack table (x = 1.78, y = 1.06, z = -10.5).
            Vector3 spyCamPos = new Vector3(1.78f, 1.06f, -10.5f);
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(worldPickupPrefab, pickupsGroup);
            if (instance == null)
            {
                return "failed to instantiate prefab";
            }

            if (pickupsGroup == null)
            {
                SceneManager.MoveGameObjectToScene(instance, scene);
            }

            instance.name = "Pickup_SpyCamera";
            instance.transform.position = spyCamPos;
            instance.transform.rotation = Quaternion.identity;

            WorldPickupItem pickupComp = instance.GetComponent<WorldPickupItem>();
            if (pickupComp != null)
            {
                pickupComp.itemType = ItemType.SpyCamera;
                EditorUtility.SetDirty(pickupComp);
            }

            if (station5Root != null && station5Root.Find("Label_SpyCamera") == null)
            {
                GameObject labelGo = new GameObject("Label_SpyCamera");
                labelGo.transform.SetParent(station5Root, false);
                labelGo.transform.position = new Vector3(spyCamPos.x, 1.58f, spyCamPos.z - 0.15f);
                labelGo.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

                TextMesh tm = labelGo.AddComponent<TextMesh>();
                tm.text = ItemMetadata.GetDisplayName(ItemType.SpyCamera);
                tm.characterSize = 0.13f;
                tm.fontSize = 48;
                tm.anchor = TextAnchor.MiddleCenter;
                tm.alignment = TextAlignment.Center;
                tm.color = Color.white;

                Material worldTextMat = AssetDatabase.LoadAssetAtPath<Material>(WorldTextMatPath);
                if (worldTextMat != null && labelGo.TryGetComponent(out MeshRenderer mr))
                {
                    mr.sharedMaterial = worldTextMat;
                }

                EditorUtility.SetDirty(labelGo);
            }

            EditorUtility.SetDirty(instance);
            return "added Pickup_SpyCamera";
        }

        private static GameObject FindRootByName(Scene scene, string rootName)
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

        private static Transform FindTransformByNameInScene(Scene scene, string targetName)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                if (roots[r] == null)
                {
                    continue;
                }

                Transform[] children = roots[r].GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < children.Length; i++)
                {
                    if (children[i] != null && string.Equals(children[i].name, targetName, StringComparison.Ordinal))
                    {
                        return children[i];
                    }
                }
            }

            return null;
        }

        private static T FindComponentInScene<T>(Scene scene) where T : Component
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] == null)
                {
                    continue;
                }

                T found = roots[i].GetComponentInChildren<T>(true);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
