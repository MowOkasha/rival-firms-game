#if UNITY_EDITOR
using System.Linq;
using Mirror;
using UnityEditor;
using UnityEngine;

namespace RivalFirms.Editor
{
    /// <summary>
    /// The far half of each office. The Boss and the printer sit at the end of a warren of small rooms, and the breakers
    /// of both firms share one room off the maintenance corridor. Everything is written for Coldman's side (x above 0)
    /// and mirrored for JK Morgan.
    /// </summary>
    public static partial class StylePassBuilder
    {
        private const float OldOuterX = 27f;
        private const float OuterX = 41f;
        private const float Grow = OuterX - OldOuterX;
        private const float WallHeight = 3.8f;
        private const string InnerWall = "Inner_Wall";
        private const float PowerRoomHalf = 5f;
        private const float PowerRoomFar = 20f;

        /// <summary>Moves the scene's own rooms out to make space. Does nothing if that has been done already.</summary>
        private static void GrowOffices()
        {
            Transform[] all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include);
            Transform Named(string name) => all.FirstOrDefault(t => t != null && t.name == name && !t.IsChildOf(_root));
            if (Mathf.Abs(Named("FirmB_BossOfficeDoor").position.x) > 25f)
            {
                return;
            }

            foreach (int s in new[] { -1, 1 })
            {
                string firm = s < 0 ? "FirmA" : "FirmB";
                Vector3 outwards = new Vector3(s * Grow, 0f, 0f);
                void Shift(Transform t, Vector3 by)
                {
                    t.position += by;
                    EditorUtility.SetDirty(t);
                }

                Transform office = Named(firm + "_Office");
                foreach (Transform part in office)
                {
                    string n = part.name;
                    if (n.Contains("_BossGlass") || n.Contains("_Boss_NorthWall") || n.Contains("_Printer_Partition"))
                    {
                        Shift(part, outwards);
                    }
                    else if (n == "Room_BossGlassOffice" || n == "Room_PrinterAndRecords")
                    {
                        foreach (Transform thing in part)
                        {
                            Shift(thing, outwards);
                        }
                    }
                }

                Transform art = Named(s < 0 ? "Art_JKMorgan_FirmA" : "Art_ColdmanSnacks_FirmB");
                foreach (Transform thing in art)
                {
                    if (Mathf.Abs(thing.position.x) > 18.7f && thing.position.z < 3.9f && thing.childCount < 20)
                    {
                        Shift(thing, outwards);
                    }
                }

                foreach (string name in new[] { firm + "_BossOfficeDoor", firm + "_BossBlinds", $"SecCam_{firm}_Printer", $"Light_{firm}_Boss", $"Light_{firm}_Printer", firm + "_OuterPanoramicWall" })
                {
                    Shift(Named(name), outwards);
                }

                // Two of the four desks get a room of their own.
                Transform floor = office.Find("Room_TradingFloor");
                foreach (Transform thing in floor.Cast<Transform>().Concat(art.Cast<Transform>()).ToArray())
                {
                    bool desk = new[] { "Desk", "Seat_", "Screen", "CRT", "Chair", "Divider", "Trash", "QuadRig", "Clutter" }.Any(thing.name.Contains);
                    if (desk && thing.name.EndsWith("_2", System.StringComparison.Ordinal))
                    {
                        Shift(thing, new Vector3(s * 6.7f, 0f, -1.7f));
                    }
                    else if (desk && thing.name.EndsWith("_4", System.StringComparison.Ordinal))
                    {
                        Shift(thing, new Vector3(s * 6.7f, 0f, -1.1f));
                    }
                }

                Vector3 toPowerRoom = new Vector3(s * (PowerRoomHalf - OldOuterX), 0f, 10f);
                foreach (Transform part in office.Find("Room_BreakerCloset").Cast<Transform>().Concat(art.Cast<Transform>()).Where(t => t.name.Contains("BreakerPanel")).ToArray())
                {
                    Shift(part, toPowerRoom);
                }

                foreach (Transform tower in Named("NYCSkylineBackdrop").Cast<Transform>().Where(t => t.name.Contains(s < 0 ? "NYC_West" : "NYC_East")).ToArray())
                {
                    Shift(tower, outwards);
                }
            }

            Named("Maint_NorthWall").gameObject.SetActive(false);
        }

        private static Material FirmWall(int s) => Object.FindObjectsByType<MeshRenderer>().First(r => r.name == (s < 0 ? "FirmA" : "FirmB") + "_EntranceWall_SegA").sharedMaterial;

        /// <summary>A wall with openings in it. Along x if <paramref name="alongX"/>, otherwise along z.</summary>
        private static void WallWithGaps(Transform holder, Material material, bool alongX, float at, float from, float to, int s, params Vector2[] gaps)
        {
            void Piece(string name, float a, float b, float y0, float y1)
            {
                float middle = (a + b) * 0.5f;
                Vector3 centre = alongX ? new Vector3(s * middle, (y0 + y1) * 0.5f, at) : new Vector3(s * at, (y0 + y1) * 0.5f, middle);
                Solid(holder, name, centre, alongX ? new Vector3(b - a, y1 - y0, 0.22f) : new Vector3(0.22f, y1 - y0, b - a), material);
            }

            Material trim = StylePalette.Get("MAT_STA_Trim");
            float start = from;
            foreach (Vector2 gap in gaps.OrderBy(g => g.x))
            {
                if (gap.x - start > 0.05f)
                {
                    Piece(InnerWall, start, gap.x, 0f, WallHeight);
                }

                Piece("Inner_Header", gap.x, gap.y, 2.7f, WallHeight);
                foreach (float edge in new[] { gap.x + 0.03f, gap.y - 0.03f })
                {
                    Cube(holder, "Jamb", alongX ? new Vector3(s * edge, 1.35f, at) : new Vector3(s * at, 1.35f, edge), alongX ? new Vector3(0.09f, 2.7f, 0.30f) : new Vector3(0.30f, 2.7f, 0.09f), trim);
                }

                start = gap.y;
            }

            if (to - start > 0.05f)
            {
                Piece(InnerWall, start, to, 0f, WallHeight);
            }
        }

        private static void BuildBigOffice()
        {
            Transform holder = Child(_root, "BigOffice");
            foreach (int s in new[] { -1, 1 })
            {
                string firm = s < 0 ? "FirmA" : "FirmB";
                Material wall = FirmWall(s);
                Renderer floor = Object.FindObjectsByType<MeshRenderer>().First(r => r.name == firm + "_Floor");
                Renderer ceiling = Object.FindObjectsByType<MeshRenderer>().First(r => r.name == firm + "_Ceiling");
                float middle = s * (OldOuterX + OuterX) * 0.5f;
                Solid(holder, "Inner_Floor", new Vector3(middle, -0.1f, 0f), new Vector3(Grow, 0.2f, 20f), floor.sharedMaterial);
                Solid(holder, "Inner_Slab", new Vector3(middle, 3.9f, 0f), new Vector3(Grow, 0.2f, 20f), ceiling.sharedMaterial);

                void X(float z, float from, float to, params Vector2[] gaps) => WallWithGaps(holder, wall, true, z, from, to, s, gaps);
                void Z(float x, float from, float to, params Vector2[] gaps) => WallWithGaps(holder, wall, false, x, from, to, s, gaps);

                // Outside
                X(-10f, OldOuterX, OuterX);
                X(10f, OldOuterX, OuterX);

                // The trading floor ends here now, with a wall across it to walk round.
                Z(19f, -10f, 4f, new Vector2(-7f, -5.2f), new Vector2(1.95f, 3.85f));
                Z(15.7f, -7.4f, -1.2f);

                // Research and Accounts on one side of the hallway, Archive and Storage on the other. No two openings line up.
                X(-3f, 19f, 25f);
                X(1.8f, 19f, 25f, new Vector2(20.1f, 21.9f));
                Z(25f, -10f, 1.91f, new Vector2(-9.6f, -7.8f), new Vector2(-1.6f, 0.2f));
                Z(27f, -10f, 4f, new Vector2(-6.2f, -4.4f), new Vector2(1.9f, 3.7f));
                X(-3f, 27f, 31f);
                Z(31f, -10f, 4f, new Vector2(-9.6f, -7.8f), new Vector2(-2.6f, -0.8f));

                // Lounge and Files behind them, which also lead to the back door.
                X(4f, 27f, OuterX, new Vector2(31.15f, 32.85f), new Vector2(37.5f, 39.3f));
                Z(27f, 4f, 10f, new Vector2(7.2f, 9f));
                Z(34f, 4f, 10f, new Vector2(4.9f, 6.7f));

                FurnishBigOffice(holder, s);
            }

            BuildPowerRoom(holder);
        }

        private static void FurnishBigOffice(Transform holder, int s)
        {
            bool jk = s < 0;
            float Yaw(float yaw) => jk ? -yaw : yaw;
            void Put(string model, float x, float z, float yaw, bool solid = true)
            {
                int before = holder.childCount;
                PlaceUpright(holder, model, new Vector3(s * x, 0f, z), Yaw(yaw));
                Bounds b = holder.GetChild(before).GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, c) => { a.Encapsulate(c); return a; });
                Vector3 lift = Vector3.down * b.min.y;
                holder.GetChild(before).position += lift;
                b.center += lift;
                if (solid)
                {
                    BoxCollider box = Child(holder, "FurnitureCollider").gameObject.AddComponent<BoxCollider>();
                    box.transform.position = b.center;
                    box.size = b.size;
                }
            }

            string shelf = "JKMorgan/JMK_WoodBookshelf";
            string cabinet = "JKMorgan/JMK_FilingCabinet";

            // Research
            Put(shelf, 20.6f, -9.66f, 0f);
            Put(shelf, 22.3f, -9.66f, 0f);
            Put("JKMorgan/JMK_PottedPlant", 24.3f, -3.7f, 0f);

            // Accounts
            foreach (float z in new[] { -1.5f, -0.75f, 0f })
            {
                Put(cabinet, 19.48f, z, 90f);
            }

            // Archive: two rows of shelves you have to snake round.
            Rack(holder, s, new Vector3(28.4f, 0f, 0.9f), 2.55f, true);
            Rack(holder, s, new Vector3(29.6f, 0f, -1.0f), 2.55f, true);

            // Storage
            Rack(holder, s, new Vector3(29.6f, 0f, -7.0f), 2.55f, true);
            Rack(holder, s, new Vector3(29.2f, 0f, -3.45f), 3.3f, true);

            // Lounge
            Put(jk ? "JKMorgan/JMK_LeatherCouch" : "Shared/SHD_LobbyBench", 29.4f, 9.4f, 180f);
            Put("Shared/SHD_CafeTableSet", 30.2f, 6.6f, 0f);
            Put("Shared/STA_WaterCooler", 33.55f, 9.3f, 270f);

            // Files
            Rack(holder, s, new Vector3(36.5f, 0f, 6.1f), 3.9f, false);
            Rack(holder, s, new Vector3(40.5f, 0f, 7.2f), 4.2f, false);

            // Hallways
            Put("JKMorgan/JMK_PottedPlant", 32.35f, -9.35f, 0f);
            Put("Shared/STA_WaterCooler", 26.6f, -9.6f, 0f);
            Put("JKMorgan/JMK_PottedPlant", 18.35f, -4.3f, 0f);
        }

        /// <summary>A tall metal shelf full of boxes and files. Nobody sees through it.</summary>
        private static void Rack(Transform holder, int s, Vector3 at, float length, bool alongX)
        {
            Transform rack = Child(holder, "StorageRack");
            rack.SetPositionAndRotation(new Vector3(s * at.x, 0f, at.z), Quaternion.Euler(0f, alongX ? 0f : 90f, 0f));
            Material metal = Mat("STY_RackMetal", 0x4A5056, 0.35f);
            Material back = Mat("STY_RackBack", 0x33373B, 0.10f);
            Material[] boxes = { Mat("STY_BoxCard", 0xA9855A, 0.03f), Mat("STY_BoxDark", 0x86663F, 0.03f), Mat("STY_BinderBlue", 0x34507E, 0.10f), Mat("STY_BinderRed", 0x8C2F33, 0.10f), Mat("STY_BinderCream", 0xD8CCAE, 0.05f) };
            const float height = 2.12f;
            const float depth = 0.46f;
            Cube(rack, "Back", new Vector3(0f, height * 0.5f, 0f), new Vector3(length, height, 0.03f), back);
            foreach (float y in new[] { 0.10f, 0.77f, 1.44f, height })
            {
                Cube(rack, "Board", new Vector3(0f, y, 0f), new Vector3(length, 0.04f, depth), metal);
            }

            foreach (float x in new[] { -length * 0.5f + 0.03f, length * 0.5f - 0.03f })
            {
                Cube(rack, "Post", new Vector3(x, height * 0.5f, 0f), new Vector3(0.06f, height, depth), metal);
            }

            System.Random random = new System.Random(Mathf.RoundToInt(at.x * 31f + at.z * 97f));
            foreach (float side in new[] { -1f, 1f })
            {
                foreach (float y in new[] { 0.12f, 0.79f, 1.46f })
                {
                    float x = -length * 0.5f + 0.1f;
                    while (x < length * 0.5f - 0.3f)
                    {
                        float wide = 0.12f + (float)random.NextDouble() * 0.34f;
                        float tall = 0.28f + (float)random.NextDouble() * 0.28f;
                        wide = Mathf.Min(wide, length * 0.5f - 0.08f - x);
                        Cube(rack, "Box", new Vector3(x + wide * 0.5f, y + tall * 0.5f, side * 0.115f), new Vector3(wide - 0.015f, tall, 0.19f), boxes[random.Next(boxes.Length)]);
                        x += wide + (random.NextDouble() < 0.15 ? 0.14f : 0f);
                    }
                }
            }

            BoxCollider box = rack.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, height * 0.5f, 0f);
            box.size = new Vector3(length, height, depth);
        }

        /// <summary>Both firms' breakers, face to face. To fix your lights you have to come here, and so does whoever cut them.</summary>
        private static void BuildPowerRoom(Transform holder)
        {
            // This pipe would run across the sign over the door.
            foreach (Transform pipe in Object.FindObjectsByType<Transform>().Where(t => t.name == "SHD_Pipes_0").ToArray())
            {
                pipe.gameObject.SetActive(false);
            }

            Transform room = Child(holder, "PowerRoom");
            Material wall = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include).First(r => r.name == "Maint_NorthWall").sharedMaterial;
            Material floor = Object.FindObjectsByType<MeshRenderer>().First(r => r.name == "Maint_Floor").sharedMaterial;
            Material yellow = Mat("STY_SignYellow", 0xD9A62A, 0.20f);
            Material black = Mat("STY_HazardBlack", 0x1B1B1B, 0.10f);
            Material metal = Mat("STY_Transformer", 0x56625C, 0.35f);
            Material dark = Mat("STY_RackBack", 0x33373B, 0.10f);
            const float half = PowerRoomHalf;
            const float middle = (14f + PowerRoomFar) * 0.5f;
            const float deep = PowerRoomFar - 14f;

            // The corridor's north wall, now with a way through.
            const float door = 1.1f;
            foreach (int s in new[] { -1, 1 })
            {
                Solid(room, "Power_Side", new Vector3(s * (door + 27f) * 0.5f, 1.9f, 14f), new Vector3(27f - door, 3.8f, 0.25f), wall);
                Solid(room, "Power_Side", new Vector3(s * half, 1.9f, middle), new Vector3(0.25f, 3.8f, deep), wall);
                Cube(room, "Jamb", new Vector3(s * (door - 0.04f), 1.35f, 14f), new Vector3(0.1f, 2.7f, 0.33f), yellow);
            }

            Solid(room, "Power_Lintel", new Vector3(0f, 3.25f, 14f), new Vector3(door * 2f, 1.1f, 0.25f), wall);
            Solid(room, "Power_Side", new Vector3(0f, 1.9f, PowerRoomFar), new Vector3(half * 2f + 0.25f, 3.8f, 0.25f), wall);
            Solid(room, "Power_Floor", new Vector3(0f, -0.1f, middle), new Vector3(half * 2f, 0.2f, deep), floor);
            Solid(room, "Power_Ceiling", new Vector3(0f, 3.9f, middle), new Vector3(half * 2f, 0.2f, deep), wall);

            // Two transformers in the middle, so you never quite see who is on the other side.
            foreach (float z in new[] { 15.9f, 18.3f })
            {
                Transform box = Child(room, "Transformer");
                box.position = new Vector3(0f, 0f, z);
                Solid(box, "Body", new Vector3(0f, 1.05f, 0f), new Vector3(1.5f, 2.1f, 1.1f), metal);
                for (int i = 0; i < 6; i++)
                {
                    foreach (float side in new[] { -1f, 1f })
                    {
                        Cube(box, "Fin", new Vector3(side * 0.80f, 1.05f, -0.42f + i * 0.168f), new Vector3(0.12f, 1.7f, 0.05f), dark);
                    }
                }

                Cube(box, "Warning", new Vector3(0f, 1.5f, -0.556f), new Vector3(0.5f, 0.34f, 0.01f), yellow);
                Text(box, "ZAP HAZARD", new Vector3(0f, 1.5f, -0.565f), Quaternion.identity, 0.44f, 0.12f, StylePalette.Rgb(0x1B1B1B));
                Cube(box, "Cable", new Vector3(0f, 2.9f, 0f), new Vector3(0.16f, 1.7f, 0.16f), black);
            }

            // Cables along the ceiling from the transformers to each breaker, and stripes on the floor in front of it.
            foreach (int s in new[] { -1, 1 })
            {
                Cube(room, "CableTray", new Vector3(s * half * 0.5f, 3.55f, 17f), new Vector3(half, 0.10f, 0.36f), dark);
                Cube(room, "CableDrop", new Vector3(s * (half - 0.2f), 2.95f, 17f), new Vector3(0.10f, 1.3f, 0.3f), dark);
                for (int i = 0; i < 8; i++)
                {
                    Cube(room, "Stripe", new Vector3(s * (half - 0.75f), 0.006f, 16.16f + i * 0.24f), new Vector3(1.1f, 0.012f, 0.12f), i % 2 == 0 ? yellow : black);
                }

                Sign(room, s < 0 ? "JK MORGAN" : "COLDMAN SNACKS", new Vector3(s * (half - 0.32f), 3.14f, 17f), s < 0 ? 90f : 270f, 1.7f, 0.24f, Mat(s < 0 ? "STY_SignNavy" : "STY_SignWine", s < 0 ? 0x1D2F5E : 0x6E1F28, 0.25f), StylePalette.Rgb(0xF2EAD6));
                Light light = Child(room, "PowerLight").gameObject.AddComponent<Light>();
                light.transform.position = new Vector3(s * 3.1f, 2.7f, 17f);
                light.type = LightType.Point;
                light.color = StylePalette.Rgb(0xFFC98A);
                light.intensity = 3.2f;
                light.range = 7f;
            }

            BuildCupboard(room, FirmId.None, new Vector3(3.4f, 0f, 19.45f), 180f);
        }

        /// <summary>Everybody in the lobby who isn't a receptionist can be talked to.</summary>
        private static void BuildChattyNpcs()
        {
            foreach (AmbientOfficeNpc npc in Object.FindObjectsByType<AmbientOfficeNpc>())
            {
                if (npc.GetComponent<SecretaryInteractable>() != null)
                {
                    continue;
                }

                if (!npc.TryGetComponent(out CapsuleCollider body))
                {
                    body = npc.gameObject.AddComponent<CapsuleCollider>();
                }

                body.isTrigger = true;
                body.radius = 0.42f;
                body.height = npc.isSeated ? 1.55f : 1.9f;
                body.center = Vector3.up * body.height * 0.5f;
                if (npc.GetComponent<NetworkIdentity>() == null)
                {
                    npc.gameObject.AddComponent<NetworkIdentity>();
                }

                if (npc.GetComponent<LobbyNpc>() == null)
                {
                    npc.gameObject.AddComponent<LobbyNpc>();
                }

                LobbyNpc talker = npc.GetComponent<LobbyNpc>();
                talker.job = npc.npcName.Contains("Greg") ? LobbyNpc.Job.Barista
                    : npc.npcName.Contains("Karen") ? LobbyNpc.Job.Snitch
                    : npc.npcName.Contains("Brenda") ? LobbyNpc.Job.Gossip
                    : npc.npcName.Contains("Timmy") ? LobbyNpc.Job.Dealer
                    : LobbyNpc.Job.FinanceBro;
                EditorUtility.SetDirty(npc.gameObject);
            }
        }
    }
}
#endif
