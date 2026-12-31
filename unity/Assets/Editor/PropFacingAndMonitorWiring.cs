#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using Mirror;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RivalFirms.Editor
{
    /// <summary>
    /// Sets the exact facing of every directional office prop and fits live screens onto the computer monitors.
    /// Every Blender model follows docs/ART_BIBLE.md: at yaw 0 its front faces +Z. The yaw below is therefore
    /// simply "which way should the front point", so this can be run any number of times.
    /// </summary>
    public static class PropFacingAndMonitorWiring
    {
        private const float North = 0f;    // +Z
        private const float East = 90f;    // +X
        private const float South = 180f;  // -Z
        private const float West = 270f;   // -X

        private const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";
        private const string ScreenMaterialPath = "Assets/Materials/Overhaul/MAT_OH_LiveMonitorScreen.mat";
        private const string ScreenPrefix = "LiveScreen_";

        // Names ending in "_" match every numbered copy.
        private static readonly (string name, float yaw)[] FacingTable =
        {
            // JK Morgan
            ("JMK_CRT_", North), ("JMK_Chair_", South), ("JMK_BossChair", East), ("JMK_BossExecDesk", West),
            ("JMK_BossSecRig", East), ("JMK_BossSecDesk", East), ("JMK_BossCouch", North), ("JMK_ITCRT", South),
            ("JMK_ITDesk", South), ("JMK_Printer", East), ("JMK_Filing_1", East), ("JMK_Filing_2", East),
            ("JMK_Filing_3", North), ("JMK_UtilityCabinet", East), ("JMK_ServerRack_", South), ("JMK_BreakroomSet", South),
            ("JMK_Bookshelf_1", West), ("JMK_Bookshelf_2", South), ("JMK_MailShelf", North), ("JMK_Whiteboard", South),
            ("JMK_BreakerPanel", East),

            // Coldman Snacks
            ("CSN_QuadRig_", North), ("CSN_BossChair", West), ("CSN_BossExecDesk", West), ("CSN_SecRig", West),
            ("CSN_SecDesk", West), ("CSN_ITRig", South), ("CSN_ITDesk", South), ("CSN_Printer", West),
            ("CSN_SaboteurLocker", North), ("CSN_StorageCabinet_1", West), ("CSN_UtilityLocker", West),
            ("CSN_MailLocker", North), ("CSN_ServerRack_", South), ("CSN_EspressoBreakBar", South),
            ("CSN_BreakerPanel", West),
            // Slightly turned so the chairs look used
            ("CSN_ErgoChair_1", South - 12f), ("CSN_ErgoChair_2", South + 14f),
            ("CSN_ErgoChair_3", South - 6f), ("CSN_ErgoChair_4", South + 8f),

            // Reception: counters face visitors, the secretary sits behind
            ("JKMorgan_Reception_DeskVisual", East), ("ColdmanSnacks_Reception_DeskVisual", West)
        };

        /// <summary>One pane of glass in model space (yaw 0, unscaled). Faces along normal.</summary>
        private readonly struct Glass
        {
            public readonly Vector3 Center;
            public readonly Vector3 Normal;
            public readonly Vector2 Size;

            public Glass(Vector3 center, Vector3 normal, Vector2 size)
            {
                Center = center;
                Normal = normal.normalized;
                Size = size;
            }
        }

        private sealed class MonitorModel
        {
            public Glass Main;
            public Glass[] Sides = Array.Empty<Glass>();
            public float SeatDistance;
            public bool UserBehindFront;
        }

        private static readonly Dictionary<string, MonitorModel> MonitorModels = new Dictionary<string, MonitorModel>
        {
            ["JMK_CRTWorkstation"] = new MonitorModel
            {
                Main = new Glass(new Vector3(0.066f, 0.392f, 0.106f), Vector3.forward, new Vector2(0.300f, 0.230f)),
                SeatDistance = 0.80f
            },
            ["CSN_QuadMonitorRig"] = new MonitorModel
            {
                // Upper left: desk clutter hides the lower screens.
                Main = new Glass(new Vector3(0.362f, 0.671f, -0.056f), new Vector3(-0.173f, 0.050f, 0.984f), new Vector2(0.622f, 0.318f)),
                Sides = new[]
                {
                    new Glass(new Vector3(-0.362f, 0.280f, -0.056f), new Vector3(0.174f, -0.020f, 0.985f), new Vector2(0.622f, 0.318f)),
                    new Glass(new Vector3(0.362f, 0.280f, -0.056f), new Vector3(-0.174f, -0.020f, 0.985f), new Vector2(0.622f, 0.318f)),
                    new Glass(new Vector3(-0.362f, 0.671f, -0.056f), new Vector3(0.173f, 0.050f, 0.984f), new Vector2(0.622f, 0.318f))
                },
                SeatDistance = 0.86f
            },
            ["JMK_ExecDesk"] = new MonitorModel
            {
                // Includes the turn towards the chair made by BossDeskMonitorFix.
                Main = new Glass(new Vector3(-0.624f, 1.020f, 0.006f), new Vector3(0.469f, 0f, 0.883f), new Vector2(0.300f, 0.230f)),
                SeatDistance = 1.05f
            },
            ["CSN_ModernExecDesk"] = new MonitorModel
            {
                Main = new Glass(new Vector3(-0.256f, 1.070f, 0.199f), new Vector3(0.225f, 0f, -0.974f), new Vector2(0.740f, 0.300f)),
                Sides = new[]
                {
                    new Glass(new Vector3(0.556f, 1.070f, 0.199f), new Vector3(-0.225f, 0f, -0.974f), new Vector2(0.740f, 0.300f))
                },
                SeatDistance = 1.05f,
                UserBehindFront = true
            }
        };

        [MenuItem("Rival Firms/Fix Prop Facing & Live Monitors")]
        public static void RunOnActiveScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            string report = Apply(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[PropFacingAndMonitorWiring] {scene.name}: {report}");
        }

        public static string Apply(Scene scene)
        {
            int turned = ApplyFacing(scene);
            int raised = RaiseSunkenProps(scene);
            FixLayout(scene);
            int screens = WireMonitors(scene);
            EnsurePlayerPrefab();
            return $"{turned} props turned, {raised} raised out of the floor, {screens} computers given live screens.";
        }

        // ------------------------------------------------------------------
        // Facing
        // ------------------------------------------------------------------

        public static int ApplyFacing(Scene scene)
        {
            int turned = 0;
            foreach (Transform t in AllTransforms(scene))
            {
                if (!TryGetYaw(t.name, out float yaw))
                {
                    continue;
                }

                Quaternion target = Quaternion.Euler(270f, yaw, 0f);
                if (Quaternion.Angle(t.rotation, target) > 0.5f)
                {
                    t.rotation = target;
                    EditorUtility.SetDirty(t);
                    turned++;
                }
            }

            return turned;
        }

        private static bool TryGetYaw(string propName, out float yaw)
        {
            foreach ((string name, float value) in FacingTable)
            {
                if (propName == name || (name.EndsWith("_", StringComparison.Ordinal) && propName.StartsWith(name, StringComparison.Ordinal)))
                {
                    yaw = value;
                    return true;
                }
            }

            yaw = 0f;
            return false;
        }

        // These models have their origin at mid-height or on top instead of on the floor.
        private static readonly HashSet<string> FloorModelsWithRaisedOrigin = new HashSet<string>
        {
            "SHD_CafeTableSet", "SHD_LobbyBench", "SHD_ReceptionDesk", "SHD_TrashBin"
        };

        private static int RaiseSunkenProps(Scene scene)
        {
            int raised = 0;
            foreach (Transform t in AllTransforms(scene))
            {
                if (!t.TryGetComponent(out MeshFilter filter)
                    || filter.sharedMesh == null
                    || !FloorModelsWithRaisedOrigin.Contains(filter.sharedMesh.name)
                    || !t.TryGetComponent(out Renderer renderer)
                    || renderer.bounds.min.y > -0.02f)
                {
                    continue;
                }

                t.position += Vector3.up * -renderer.bounds.min.y;
                EditorUtility.SetDirty(t);
                raised++;
            }

            return raised;
        }

        /// <summary>Things that only made sense while the props around them were backwards.</summary>
        private static void FixLayout(Scene scene)
        {
            foreach (Transform t in AllTransforms(scene))
            {
                switch (t.name)
                {
                    // Was standing in the server room doorway.
                    case "JMK_Bookshelf_2" when Mathf.Abs(t.position.x + 17.8f) < 0.05f:
                        t.position = new Vector3(-15.6f, t.position.y, t.position.z);
                        break;

                    // JK Morgan's coffee pot and toaster swap sides now the counter faces the room.
                    case "CoffeeMachine" when Mathf.Abs(t.position.x + 9f) < 0.05f:
                        t.position = new Vector3(-12f, t.position.y, t.position.z);
                        break;
                    case "Toaster" when Mathf.Abs(t.position.x + 11.9f) < 0.05f:
                        t.position = new Vector3(-9.1f, t.position.y, t.position.z);
                        break;

                    // Coldman Snacks' IT desk stood in the way of the server room door.
                    case "CSN_ITDesk":
                    case "CSN_ITRig":
                    case "IT_Terminal_Desk" when t.position.x > 0f:
                    case "IT_Terminal_Monitor" when t.position.x > 0f:
                        t.position = new Vector3(15.3f, t.position.y, t.position.z);
                        break;

                    // Text is one-sided, and this one faced the wall.
                    case "Label_SaboteurLocker":
                        t.rotation = Quaternion.Euler(0f, South, 0f);
                        t.position = new Vector3(t.position.x, t.position.y, -8.72f);
                        break;

                    // Invisible leftovers people bumped into. The visible cooler is part of the counter.
                    case "Watercooler_Base":
                    case "Watercooler_Jug":
                        t.gameObject.SetActive(false);
                        break;

                    // The CCTV cameras were mounted above the drop ceiling and filmed nothing but the gap.
                    case var cam when cam.StartsWith("SecCam_", StringComparison.Ordinal) && t.position.y > 2.9f:
                        t.position = new Vector3(t.position.x, 2.72f, t.position.z);
                        break;

                    // Both extinguishers had lost their saved positions and sat in the middle of the lobby.
                    case "Milestone3Pickups":
                        PlaceExtinguishers(t);
                        break;
                }
            }
        }

        private static void PlaceExtinguishers(Transform root)
        {
            for (int i = 0; i < root.childCount && i < 2; i++)
            {
                Transform pickup = root.GetChild(i);
                if (pickup.position.sqrMagnitude > 0.01f)
                {
                    continue;
                }

                pickup.name = i == 0 ? "FireExtinguisher_FirmA" : "FireExtinguisher_FirmB";
                pickup.position = new Vector3(i == 0 ? -10.8f : 10.8f, 0.94f, 6.6f);
                if (pickup.TryGetComponent(out WorldPickupItem item))
                {
                    item.itemType = ItemType.FireExtinguisher;
                    EditorUtility.SetDirty(item);
                }

                PrefabUtility.RecordPrefabInstancePropertyModifications(pickup);
                if (item != null)
                {
                    PrefabUtility.RecordPrefabInstancePropertyModifications(item);
                }
            }
        }

        // ------------------------------------------------------------------
        // Live monitors
        // ------------------------------------------------------------------

        public static int WireMonitors(Scene scene)
        {
            Material material = LoadOrCreateScreenMaterial();
            List<MeshFilter> models = new List<MeshFilter>();
            foreach (Transform t in AllTransforms(scene))
            {
                if (t.gameObject.activeInHierarchy
                    && t.TryGetComponent(out MeshFilter filter)
                    && filter.sharedMesh != null
                    && MonitorModels.ContainsKey(filter.sharedMesh.name))
                {
                    models.Add(filter);
                }
            }

            int count = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (DeskTerminalInteractable desk in root.GetComponentsInChildren<DeskTerminalInteractable>(true))
                {
                    MonitorScreen screen = Fit(desk.transform, models, material, desk.ownerFirm,
                        desk.isBossTerminal ? MonitorKind.BossDesk : MonitorKind.Desk, out Transform seat);
                    if (screen != null)
                    {
                        desk.monitorScreen = screen;
                        desk.seatPoint = seat;
                        desk.monitorLookTarget = screen.mainScreen.transform;
                        EditorUtility.SetDirty(desk);
                        count++;
                    }
                }

                foreach (ServerTerminalInteractable server in root.GetComponentsInChildren<ServerTerminalInteractable>(true))
                {
                    MonitorScreen screen = Fit(server.transform, models, material, server.ownerFirm, MonitorKind.ITTerminal, out Transform seat);
                    if (screen != null)
                    {
                        server.monitorScreen = screen;
                        server.seatPoint = seat;
                        server.monitorLookTarget = screen.mainScreen.transform;
                        EditorUtility.SetDirty(server);
                        count++;
                    }
                }

                foreach (SecurityMonitorInteractable security in root.GetComponentsInChildren<SecurityMonitorInteractable>(true))
                {
                    MonitorScreen screen = Fit(security.transform, models, material, security.ownerFirm, MonitorKind.SecurityCameras, out Transform seat);
                    if (screen != null)
                    {
                        security.monitorScreen = screen;
                        security.seatPoint = seat;
                        EditorUtility.SetDirty(security);
                        count++;
                    }
                }
            }

            return count;
        }

        private static MonitorScreen Fit(
            Transform terminal,
            List<MeshFilter> models,
            Material material,
            FirmId firm,
            MonitorKind kind,
            out Transform seat)
        {
            seat = null;
            MeshFilter best = null;
            float bestDistance = 1.4f;
            foreach (MeshFilter candidate in models)
            {
                Vector3 offset = candidate.transform.position - terminal.position;
                offset.y = 0f;
                if (offset.magnitude < bestDistance)
                {
                    bestDistance = offset.magnitude;
                    best = candidate;
                }
            }

            if (best == null)
            {
                Debug.LogWarning($"[PropFacingAndMonitorWiring] No monitor model near {terminal.name}; it keeps the pop-up window.", terminal);
                return null;
            }

            MonitorModel spec = MonitorModels[best.sharedMesh.name];
            Transform model = best.transform;

            // Holder sits upright with the model's yaw, so model-space numbers can be used directly.
            // It lives next to the terminal, not under it: some terminals are stretched placeholder cubes.
            Transform holder = FindOrCreate(terminal.parent, ScreenPrefix + terminal.name);
            holder.rotation = model.rotation * Quaternion.Inverse(Quaternion.Euler(270f, 0f, 0f));
            holder.position = model.position;
            holder.localScale = Vector3.one * model.lossyScale.x;

            MonitorScreen screen = holder.GetComponent<MonitorScreen>();
            if (screen == null)
            {
                screen = holder.gameObject.AddComponent<MonitorScreen>();
            }

            screen.ownerFirm = firm;
            screen.kind = kind;
            screen.mainScreen = CreateGlass(holder, "Main", spec.Main, material);
            screen.sideScreens = new Renderer[spec.Sides.Length];
            for (int i = 0; i < spec.Sides.Length; i++)
            {
                screen.sideScreens[i] = CreateGlass(holder, $"Side{i + 1}", spec.Sides[i], material);
            }

            seat = FindOrCreate(terminal.parent, "Seat_" + terminal.name);
            Vector3 towardUser = holder.forward * (spec.UserBehindFront ? -1f : 1f);
            seat.position = new Vector3(model.position.x, 0f, model.position.z) + towardUser * spec.SeatDistance;
            seat.rotation = Quaternion.LookRotation(-towardUser, Vector3.up);
            EditorUtility.SetDirty(screen);
            return screen;
        }

        private static Renderer CreateGlass(Transform holder, string suffix, Glass glass, Material material)
        {
            string name = ScreenPrefix + suffix;
            Transform existing = holder.Find(name);
            GameObject quad = existing != null ? existing.gameObject : GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            if (quad.TryGetComponent(out Collider collider))
            {
                UnityEngine.Object.DestroyImmediate(collider);
            }

            quad.transform.SetParent(holder, false);
            // Sit just proud of the raised chart strips modelled into the glass.
            quad.transform.localPosition = glass.Center + glass.Normal * 0.009f;
            quad.transform.localRotation = Quaternion.LookRotation(-glass.Normal, Vector3.up);
            quad.transform.localScale = new Vector3(glass.Size.x, glass.Size.y, 1f);

            Renderer renderer = quad.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        private static Transform FindOrCreate(Transform parent, string name)
        {
            Transform found = parent.Find(name);
            if (found == null)
            {
                found = new GameObject(name).transform;
                found.SetParent(parent, false);
            }

            return found;
        }

        private static Material LoadOrCreateScreenMaterial()
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(ScreenMaterialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("RivalFirms/LiveMonitorScreen"));
                AssetDatabase.CreateAsset(material, ScreenMaterialPath);
            }

            Shader glassShader = Shader.Find("RivalFirms/LiveMonitorScreen");
            if (glassShader != null && material.shader != glassShader)
            {
                material.shader = glassShader;
                EditorUtility.SetDirty(material);
            }

            // What the glass looks like in the Scene view, before the game draws on it.
            if (material.GetTexture("_BaseMap") == null)
            {
                Texture2D standby = new Texture2D(4, 4, TextureFormat.RGBA32, false) { name = "MonitorStandby" };
                Color[] pixels = new Color[16];
                Array.Fill(pixels, new Color(0.03f, 0.10f, 0.12f, 1f));
                standby.SetPixels(pixels);
                standby.Apply();
                AssetDatabase.AddObjectToAsset(standby, material);
                material.SetTexture("_BaseMap", standby);
                EditorUtility.SetDirty(material);
                AssetDatabase.SaveAssets();
            }

            return material;
        }

        private static void EnsurePlayerPrefab()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            if (prefab == null)
            {
                return;
            }

            bool hasHack = prefab.GetComponent<HackSessionController>() != null;
            bool ownerMoves = prefab.TryGetComponent(out NetworkTransformBase current) && current.syncDirection == SyncDirection.ClientToServer;
            if (hasHack && ownerMoves)
            {
                return;
            }

            GameObject contents = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            if (!hasHack)
            {
                contents.AddComponent<HackSessionController>();
            }

            // Players walk on their own machine, so their position has to travel from them to the host.
            // The other way round, joined players look frozen at spawn and every distance check fails.
            if (contents.TryGetComponent(out NetworkTransformBase networkTransform))
            {
                networkTransform.syncDirection = SyncDirection.ClientToServer;
            }

            PrefabUtility.SaveAsPrefabAsset(contents, PlayerPrefabPath);
            PrefabUtility.UnloadPrefabContents(contents);
        }

        private static IEnumerable<Transform> AllTransforms(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    yield return t;
                }
            }
        }
    }
}
#endif
