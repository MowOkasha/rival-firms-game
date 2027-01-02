#if UNITY_EDITOR
using System.Linq;
using Mirror;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RivalFirms.Editor
{
    /// <summary>Meeting rooms (table, chairs, podium, TV), the desk chairs that were missing, and loose wrenches.</summary>
    public static partial class StylePassBuilder
    {
        private const float MeetingTvHeight = 1.98f;

        private static void BuildMeetingRooms()
        {
            Transform holder = Child(_root, "MeetingRooms");
            foreach (FirmId firm in new[] { FirmId.FirmA, FirmId.FirmB })
            {
                bool jk = firm == FirmId.FirmA;
                float x = jk ? -14f : 14f;
                Transform room = Child(holder, "Meeting_" + firm);
                Transform old = FindRootChild("StepAConferenceRooms", $"{firm}_ConferenceRoom");
                HideOldFurniture(old);

                // The table runs away from the TV, with three chairs down each side.
                Vector3 table = new Vector3(x, 0f, -13.35f);
                PlaceUpright(room, jk ? "Meeting/MTG_TableJkMorgan" : "Meeting/MTG_TableColdman", table, 0f);
                BoxCollider top = Child(room, "TableCollider").gameObject.AddComponent<BoxCollider>();
                top.transform.position = table + Vector3.up * 0.39f;
                top.size = new Vector3(1.42f, 0.78f, 3.9f);

                Transform seats = old.Find("BoardroomSeats");
                for (int i = 0; i < 6; i++)
                {
                    float side = i % 2 == 0 ? -1f : 1f;
                    float z = table.z - 1.2f + i / 2 * 1.2f;
                    // Turned slightly towards the TV.
                    float yaw = side < 0f ? 138f : 222f;
                    PlaceUpright(room, jk ? "JKMorgan/JMK_SwivelChair" : "ColdmanSnacks/CSN_ErgonomicChair", new Vector3(x + side * 1.18f, 0f, z), yaw);
                    Transform seat = seats.Find($"BoardroomSeat_{firm}_{i + 1}");
                    MakeSeat(seat.gameObject, firm);
                    seat.SetPositionAndRotation(new Vector3(x + side * 1.16f, 0.1f, z), Quaternion.Euler(0f, yaw + (side < 0f ? 18f : -18f), 0f));
                }

                // Podium beside the TV, facing the table.
                Vector3 podium = new Vector3(x - 2.75f, 0f, -16.55f);
                const float facing = 28f;
                PlaceUpright(room, jk ? "Meeting/MTG_PodiumJkMorgan" : "Meeting/MTG_PodiumColdman", podium, facing);
                BoxCollider stand = Child(room, "PodiumCollider").gameObject.AddComponent<BoxCollider>();
                stand.transform.SetPositionAndRotation(podium + Vector3.up * 0.55f, Quaternion.Euler(0f, facing, 0f));
                stand.size = new Vector3(0.6f, 1.1f, 0.46f);
                Transform spot = Child(room, "PodiumSpot_" + firm);
                spot.SetPositionAndRotation(podium + Quaternion.Euler(0f, facing, 0f) * new Vector3(0f, 0.1f, -0.72f), Quaternion.Euler(0f, facing, 0f));

                BuildMeetingTv(room, firm, x);
                BuildShop(room, firm, x);
                Place(room, "Shared/STA_WaterCooler", new Vector3(x + 5.45f, 0f, -10.55f), 180f);
                PlaceUpright(room, "JKMorgan/JMK_PottedPlant", new Vector3(x + 5.35f, 0f, -17.2f), 0f);
                Place(room, "Shared/STA_WallClock", new Vector3(x - 3.2f, 2.45f, -10.13f), 180f);
                Place(room, "Shared/STA_Poster", new Vector3(x + 3.4f, 1.65f, -10.13f), 180f);
            }

            BuildMissingChairs();
            BuildWrenches();
            EnsureMeetingManager();
        }

        /// <summary>Something to look at and press E on. The box never blocks anybody.</summary>
        private static void MakeSeat(GameObject seat, FirmId firm)
        {
            T Get<T>() where T : Component => seat.TryGetComponent(out T found) ? found : seat.AddComponent<T>();
            Get<NetworkIdentity>();
            BoxCollider box = Get<BoxCollider>();
            box.isTrigger = true;
            box.center = new Vector3(0f, 0.42f, 0f);
            box.size = new Vector3(0.66f, 0.94f, 0.66f);
            Get<MeetingSeat>().ownerFirm = firm;
        }

        private static void BuildMeetingTv(Transform room, FirmId firm, float x)
        {
            Vector3 centre = new Vector3(x, MeetingTvHeight, -17.87f);
            PlaceUpright(room, "Meeting/MTG_WallTv", centre, 0f);
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "TvGlass";
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(room, false);
            quad.transform.SetPositionAndRotation(centre + new Vector3(0f, 0f, 0.098f), Quaternion.Euler(0f, 180f, 0f));
            quad.transform.localScale = new Vector3(3.72f, 2.09f, 1f);
            Renderer glass = quad.GetComponent<Renderer>();
            glass.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Overhaul/MAT_OH_LiveMonitorScreen.mat");
            glass.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            MeetingTv tv = quad.AddComponent<MeetingTv>();
            tv.ownerFirm = firm;
            tv.glass = glass;

            // The old screen behind the TV. Nothing opens from it any more, and a hidden one would come back when a game starts.
            Transform panel = FindRootChild("StepAConferenceRooms", $"{firm}_ConferenceRoom").Find("BoardroomStrategyScreen_" + firm);
            if (panel != null)
            {
                Object.DestroyImmediate(panel.gameObject);
            }

            // A little light from the picture.
            Light glow = Child(room, "TvGlow").gameObject.AddComponent<Light>();
            glow.transform.position = centre + new Vector3(0f, 0f, 1.1f);
            glow.type = LightType.Point;
            glow.range = 4.5f;
            glow.intensity = 0.9f;
            glow.color = firm == FirmId.FirmA ? StylePalette.Rgb(0xA9BEFF) : StylePalette.Rgb(0xF2F6FF);
        }

        private static void HideOldFurniture(Transform room)
        {
            foreach (Transform t in room.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Furniture" || t.name == "ScreenDisplay" || t.name == "ScreenTextMesh" || t.name.StartsWith("BoardroomScreen_Frame", System.StringComparison.Ordinal))
                {
                    t.gameObject.SetActive(false);
                }
            }
        }

        private static void BuildMissingChairs()
        {
            Transform holder = Child(_root, "DeskChairs");
            foreach (Transform seat in Object.FindObjectsByType<Transform>().Where(t => t.name == "Seat_IT_Terminal_Monitor" || t.name == "Seat_SecurityMonitor_Screens").ToArray())
            {
                bool jk = seat.position.x < 0f;
                // Left at a slight angle, as if someone just got up.
                PlaceUpright(holder, jk ? "JKMorgan/JMK_SwivelChair" : "ColdmanSnacks/CSN_ErgonomicChair", new Vector3(seat.position.x, 0f, seat.position.z), seat.eulerAngles.y + (jk ? 9f : -11f));
            }
        }

        private static void BuildWrenches()
        {
            GameObject pickups = SceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(g => g.name == "Milestone3Pickups");
            if (pickups == null || pickups.transform.childCount == 0)
            {
                return;
            }

            GameObject prefab = PrefabUtility.GetCorrespondingObjectFromOriginalSource(pickups.transform.GetChild(0).gameObject);
            foreach ((string name, Vector3 position) in new[]
            {
                ("Wrench_FirmA_Server", new Vector3(-20.2f, 0.06f, 8.6f)), ("Wrench_FirmA_Breaker", new Vector3(-25.6f, 0.06f, 5.4f)),
                ("Wrench_FirmB_Server", new Vector3(20.2f, 0.06f, 8.6f)), ("Wrench_FirmB_Breaker", new Vector3(25.6f, 0.06f, 5.4f)),
                ("Wrench_Maintenance", new Vector3(0f, 0.06f, 12f))
            })
            {
                if (pickups.transform.Find(name) != null)
                {
                    continue;
                }

                GameObject wrench = (GameObject)PrefabUtility.InstantiatePrefab(prefab, pickups.transform);
                wrench.name = name;
                wrench.transform.position = position;
                wrench.GetComponent<WorldPickupItem>().itemType = ItemType.Wrench;
                PrefabUtility.RecordPrefabInstancePropertyModifications(wrench.transform);
                PrefabUtility.RecordPrefabInstancePropertyModifications(wrench.GetComponent<WorldPickupItem>());
            }
        }

        private static void EnsureMeetingManager()
        {
            MatchLoopManager match = Object.FindAnyObjectByType<MatchLoopManager>(FindObjectsInactive.Include);
            if (match != null && match.GetComponent<MeetingManager>() == null)
            {
                match.gameObject.AddComponent<MeetingManager>();
                EditorUtility.SetDirty(match.gameObject);
            }

            if (match != null && match.GetComponent<DayEventManager>() == null)
            {
                match.gameObject.AddComponent<DayEventManager>();
                EditorUtility.SetDirty(match.gameObject);
            }
        }

        /// <summary>For scenes that don't get the full style pass.</summary>
        [MenuItem("Rival Firms/Add Meeting Manager To This Scene")]
        public static void AddMeetingManagerToScene()
        {
            EnsureMeetingManager();
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        }

        private static Transform FindRootChild(string root, string child)
        {
            return SceneManager.GetActiveScene().GetRootGameObjects().First(g => g.name == root).transform.Find(child);
        }

        /// <summary>Places a model and keeps the upright rotation some of the older ones carry.</summary>
        private static void PlaceUpright(Transform holder, string model, Vector3 position, float yaw)
        {
            Place(holder, model, position, yaw);
            Transform placed = holder.GetChild(holder.childCount - 1);
            placed.rotation = Quaternion.Euler(0f, yaw, 0f) * AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Models/{model}.fbx").transform.rotation;
        }
    }
}
#endif
