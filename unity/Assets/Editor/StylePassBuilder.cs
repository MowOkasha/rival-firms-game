#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace RivalFirms.Editor
{
    /// <summary>
    /// The look of the game: warm glowing ceilings, tan walls with dark trim, mounted signs, wall decor,
    /// post-processing and the character and item prefabs. Everything it adds sits under one "StylePass" object
    /// that is rebuilt from scratch, so it can be run again after any change.
    /// </summary>
    public static partial class StylePassBuilder
    {
        private const string RootName = "StylePass";
        private const string MeshPath = "Assets/Models/Generated/StylePassMeshes.asset";
        private const string MaterialFolder = "Assets/Materials/StylePass";
        private const string ProfilePath = "Assets/Settings/AcrossTheHallVolumeProfile.asset";
        private const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";
        private const float CeilingY = 2.95f;
        private const float ConferenceCeilingY = 3.55f;

        private static Transform _root;
        private static readonly List<Mesh> Meshes = new List<Mesh>();

        [MenuItem("Rival Firms/Apply Style Pass (Look, Signs, Characters)")]
        public static void Run()
        {
            string palette = StylePalette.Apply();
            BuildCharacterPrefab();
            BuildItemPrefabs();
            BuildCigarettesPrefab();
            BuildGadgetPrefabs();
            BuildEffectMaterials();
            UpdatePlayerPrefab();

            Scene scene = SceneManager.GetActiveScene();
            foreach (GameObject old in scene.GetRootGameObjects())
            {
                if (old.name == RootName)
                {
                    UnityEngine.Object.DestroyImmediate(old);
                }
            }

            _root = new GameObject(RootName).transform;
            _root.gameObject.AddComponent<OfficePowerMood>();
            Meshes.Clear();
            GrowOffices();
            BuildCeilings();
            BuildLayout();
            BuildBigOffice();
            BuildBreakIns();
            BuildChattyNpcs();
            SetPace();
            FitDoors();
            TurnCounterScreens();
            BuildTrims();
            BuildBossGlassFrames();
            BuildSigns();
            BuildDecor();
            BuildMeetingRooms();
            BuildProps();
            BuildLivedIn();
            TuneLights();
            SoftenGlass();
            DrawFloorPlan();
            BuildMenuStage();
            BuildVictoryStage();
            TunePostProcessing();
            SaveMeshes();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[StylePassBuilder] {palette}; {_root.GetComponentsInChildren<Renderer>().Length} style objects.");
        }

        // ------------------------------------------------------------------
        // Ceilings
        // ------------------------------------------------------------------

        private readonly struct Zone
        {
            public readonly string Name;
            public readonly Rect Area;
            public readonly float Y;

            public Zone(string name, float x0, float x1, float z0, float z1, float y)
            {
                Name = name;
                Area = Rect.MinMaxRect(x0, z0, x1, z1);
                Y = y;
            }
        }

        private static readonly Zone[] Zones =
        {
            new Zone("FirmA", -41f, -7f, -10f, 10f, CeilingY), new Zone("Lobby", -7f, 7f, -10f, 10f, CeilingY), new Zone("FirmB", 7f, 41f, -10f, 10f, CeilingY),
            new Zone("ConferenceA", -20f, -8f, -18f, -10f, ConferenceCeilingY), new Zone("ConferenceB", 8f, 20f, -18f, -10f, ConferenceCeilingY)
        };

        private static void BuildCeilings()
        {
            SetActive("OverhaulDropCeiling", false);
            Material tile = Mat("STY_CeilingTile", 0x8C8577, 0.02f);
            Material tileDark = Mat("STY_CeilingTileDark", 0x6F695D, 0.02f);
            Material beam = Mat("STY_CeilingBeam", 0x262320, 0.10f);
            Material light = Mat("STY_CeilingLight", 0xFFF6E2, 0.05f, 0xFFEFD0, 1.55f);

            foreach (Zone zone in Zones)
            {
                if (zone.Name == "FirmA" || zone.Name == "FirmB" || zone.Name == "Lobby" || zone.Name.StartsWith("Conference", StringComparison.Ordinal))
                {
                    BuildStyledCeiling(zone);
                    continue;
                }

                Shape tiles = new Shape();
                Shape darkTiles = new Shape();
                Shape lights = new Shape();
                Shape beams = new Shape();
                int columns = Mathf.RoundToInt(zone.Area.width);
                int rows = Mathf.RoundToInt(zone.Area.height);
                for (int c = 0; c < columns; c++)
                {
                    for (int r = 0; r < rows; r++)
                    {
                        if (IsHatchTile(zone.Area.xMin + c + 0.5f, zone.Area.yMin + r + 0.5f))
                        {
                            continue; // These lift out. See BuildHatch.
                        }

                        // Lights sit in pairs, two tiles wide, with a checker offset between rows.
                        int band = r / 3;
                        bool isLight = r % 3 == 1 && (c + band % 2 * 2) % 4 is 1 or 2 && r % 3 == 1;
                        Shape target = isLight ? lights : (c * 7 + r * 13) % 5 < 2 ? darkTiles : tiles;
                        Vector3 centre = new Vector3(zone.Area.xMin + c + 0.5f, zone.Y + (isLight ? 0.012f : 0f), zone.Area.yMin + r + 0.5f);
                        target.DownQuad(centre, 0.96f, 0.96f);
                        if (isLight)
                        {
                            // Thin divider across each lit tile, like a real fluorescent diffuser.
                            beams.Box(centre + Vector3.down * 0.016f, new Vector3(0.96f, 0.014f, 0.025f));
                        }
                    }
                }

                for (int c = 0; c <= columns; c++)
                {
                    beams.Box(new Vector3(zone.Area.xMin + c, zone.Y - 0.018f, zone.Area.center.y), new Vector3(0.055f, 0.045f, zone.Area.height));
                }

                for (int r = 0; r <= rows; r++)
                {
                    float z = zone.Area.yMin + r;
                    if (Mathf.Abs(zone.Area.center.x) > 20f && z > HatchZ0 + 0.1f && z < HatchZ1 - 0.1f)
                    {
                        // The frame stops where the loose panels are.
                        float sign = Mathf.Sign(zone.Area.center.x);
                        float near = Mathf.Abs(sign > 0f ? zone.Area.xMin : zone.Area.xMax);
                        float far = Mathf.Abs(sign > 0f ? zone.Area.xMax : zone.Area.xMin);
                        beams.Box(new Vector3(sign * (near + HatchX0) * 0.5f, zone.Y - 0.018f, z), new Vector3(HatchX0 - near, 0.045f, 0.055f));
                        beams.Box(new Vector3(sign * (far + HatchX1) * 0.5f, zone.Y - 0.018f, z), new Vector3(far - HatchX1, 0.045f, 0.055f));
                        continue;
                    }

                    beams.Box(new Vector3(zone.Area.center.x, zone.Y - 0.018f, z), new Vector3(zone.Area.width, 0.045f, 0.055f));
                }

                Transform holder = Child(_root, "Ceiling_" + zone.Name);
                tiles.Create(holder, "Tiles", tile);
                darkTiles.Create(holder, "TilesDark", tileDark);
                beams.Create(holder, "Beams", beam);
                lights.Create(holder, "LightPanels", light);
            }
        }

        // ------------------------------------------------------------------
        // Skirting, cornices, posts and door frames
        // ------------------------------------------------------------------

        private static void BuildTrims()
        {
            SetActive("OverhaulDropCeiling", false);
            Material trim = StylePalette.Get("MAT_STA_Trim");
            Shape dark = new Shape();
            Shape seams = new Shape();
            Shape wood = new Shape();
            Shape bronze = new Shape();
            Shape brass = new Shape();
            foreach (MeshRenderer wall in UnityEngine.Object.FindObjectsByType<MeshRenderer>())
            {
                string n = wall.name;
                Bounds b = wall.bounds;
                bool isWall = b.size.y > 3.5f && (n.Contains("Wall") || n.Contains("Partition")) && !n.StartsWith("Maint_", StringComparison.Ordinal);
                bool isHeader = n.Contains("Header") && b.size.y < 1.6f && b.size.y > 0.7f;
                if (!wall.enabled || (!isWall && !isHeader) || (wall.transform.IsChildOf(_root) && n != EntryWallName && !n.StartsWith("Inner_", StringComparison.Ordinal)))
                {
                    continue;
                }

                bool alongX = b.size.x > b.size.z;
                float length = alongX ? b.size.x : b.size.z;
                float thick = (alongX ? b.size.z : b.size.x) * 0.5f;
                bool conference = b.center.z < -10.2f || n.Contains("Conf");
                // Coldman has no ceiling to hide behind, so its walls go all the way up.
                float top = conference ? ConferenceCeilingY : b.center.x > 7.2f && b.center.z < 10.05f ? 3.79f : CeilingY;
                foreach (int side in new[] { -1, 1 })
                {
                    Vector3 Face(float along, float y, float outwards)
                    {
                        float offset = side * (thick + outwards);
                        return alongX ? new Vector3(b.center.x + along, y, b.center.z + offset) : new Vector3(b.center.x + offset, y, b.center.z + along);
                    }

                    Vector3 Size(float along, float height, float depth)
                    {
                        return alongX ? new Vector3(along, height, depth) : new Vector3(depth, height, along);
                    }

                    dark.Box(Face(0f, top - 0.075f, 0.022f), Size(length, 0.15f, 0.045f));
                    if (!isWall)
                    {
                        continue;
                    }

                    dark.Box(Face(0f, 0.07f, 0.018f), Size(length, 0.14f, 0.036f));
                    Vector3 front = Face(0f, 1f, 0f);
                    if (front.z < 9.95f && front.x < -7.05f)
                    {
                        // JK Morgan has wood up to the elbows.
                        wood.Box(Face(0f, 0.53f, 0.012f), Size(length, 0.78f, 0.024f));
                        dark.Box(Face(0f, 0.94f, 0.022f), Size(length, 0.05f, 0.044f));
                    }
                    else if (Mathf.Abs(front.x) < 7.05f && Mathf.Abs(front.z) < 9.95f)
                    {
                        bronze.Box(Face(0f, 0.56f, 0.012f), Size(length, 0.84f, 0.024f));
                        brass.Box(Face(0f, 1.00f, 0.018f), Size(length, 0.035f, 0.036f));
                    }

                    int panels = Mathf.Max(1, Mathf.RoundToInt(length / 1.5f));
                    for (int i = 1; i < panels; i++)
                    {
                        seams.Box(Face(-length * 0.5f + length * i / panels, top * 0.5f, 0.001f), Size(0.014f, top - 0.3f, 0.004f));
                    }
                }
            }

            foreach (OfficeDoor door in UnityEngine.Object.FindObjectsByType<OfficeDoor>())
            {
                Transform visual = door.transform.Find("DoorPivot/SHD_DoorVisual");
                if (visual == null || !visual.TryGetComponent(out Renderer leaf))
                {
                    continue;
                }

                Bounds b = leaf.bounds;
                bool alongX = b.size.x > b.size.z;
                float width = alongX ? b.size.x : b.size.z;
                Vector3 across = alongX ? Vector3.right : Vector3.forward;
                Vector3 frame = alongX ? new Vector3(0.10f, 0f, 0.34f) : new Vector3(0.34f, 0f, 0.10f);
                foreach (int s in new[] { -1, 1 })
                {
                    dark.Box(new Vector3(b.center.x, b.max.y * 0.5f, b.center.z) + across * (s * (width * 0.5f + 0.045f)), frame + Vector3.up * b.max.y);
                }

                Vector3 lintel = alongX ? new Vector3(width + 0.19f, 0.09f, 0.34f) : new Vector3(0.34f, 0.09f, width + 0.19f);
                dark.Box(new Vector3(b.center.x, b.max.y + 0.04f, b.center.z), lintel);
            }

            Transform holder = Child(_root, "Trims");
            dark.Create(holder, "DarkTrim", trim);
            wood.Create(holder, "WoodPanels", Mat("STY_WoodPanel", 0x7E5230, 0.22f));
            bronze.Create(holder, "BronzePanels", StylePalette.Get("MAT_LIV_CageBronze"));
            brass.Create(holder, "BrassRail", StylePalette.Get("MAT_SHD_Brass"));
            seams.Create(holder, "WallSeams", Mat("STY_WallSeam", 0x7A705C, 0.02f));
        }

        /// <summary>
        /// Dark frame around the Boss's glass, resting on the solid panel below it. Replaces two full-height
        /// partition models whose grid ran down over that panel.
        /// </summary>
        private static void BuildBossGlassFrames()
        {
            const float bar = 0.06f;
            const float depth = 0.12f;
            Shape frame = new Shape();
            foreach (MeshRenderer pane in UnityEngine.Object.FindObjectsByType<MeshRenderer>())
            {
                if (!pane.name.Contains("_BossGlass_Pane"))
                {
                    continue;
                }

                Bounds b = pane.bounds;
                foreach (float y in new[] { b.min.y + bar * 0.5f, b.max.y - bar * 0.5f })
                {
                    frame.Box(new Vector3(b.center.x, y, b.center.z), new Vector3(depth, bar, b.size.z));
                }

                int sections = Mathf.Max(1, Mathf.RoundToInt(b.size.z / 1.25f));
                for (int i = 0; i <= sections; i++)
                {
                    float z = Mathf.Lerp(b.min.z + bar * 0.5f, b.max.z - bar * 0.5f, i / (float)sections);
                    frame.Box(new Vector3(b.center.x, b.center.y, z), new Vector3(depth, b.size.y, bar));
                }
            }

            frame.Create(Child(_root, "BossGlassFrames"), "Frame", StylePalette.Get("MAT_STA_Trim"));
            foreach (Transform t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            {
                switch (t.name)
                {
                    case "CSN_BossGlassMullion_1":
                    case "CSN_BossGlassMullion_2":
                    case "CSN_LimeAccent_1": // hung across the outside window
                    case "CSN_Mezzanine_1": // a balcony cut off by the ceiling, covering the room signs
                    case "CSN_Mezzanine_2":
                    case "CSN_Mezzanine_3":
                        t.gameObject.SetActive(false);
                        break;
                    case "CSN_LimeAccent_2": // stuck out through the ceiling
                        t.position = new Vector3(23.1f + Grow, 0.16f, t.position.z);
                        break;
                }
            }
        }

        // ------------------------------------------------------------------
        // Signs
        // ------------------------------------------------------------------

        private static readonly string[] FloatingLabels =
        {
            "Label_MainLobby", "Label_BossOffice", "Label_BossTerminal", "Label_SecurityMonitor", "Label_Printer", "Label_PrinterCorner",
            "Label_Appliances", "Label_Breakroom", "Label_ITDesk", "Label_ServerRoom", "Label_BreakerPanel", "Label_BreakerCloset",
            "Label_PerformanceBoard", "Label_StockTicker", "Label_SaboteurLocker", "Label_Maintenance", "Label_FirmA_ConferenceRoom",
            "Label_FirmB_ConferenceRoom", "Label_Elevators", "FirmA_EntranceLabel", "FirmB_EntranceLabel", "FirmA_EntranceSignBar", "FirmB_EntranceSignBar",
            "Elevators_SignBack"
        };

        private static void BuildSigns()
        {
            HashSet<string> hide = new HashSet<string>(FloatingLabels);
            foreach (Transform t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            {
                if (hide.Contains(t.name))
                {
                    t.gameObject.SetActive(false);
                }
            }

            Material plate = Mat("STY_SignPlate", 0x2E3136, 0.25f);
            Material navy = Mat("STY_SignNavy", 0x1D2F5E, 0.25f);
            Material wine = Mat("STY_SignWine", 0x6E1F28, 0.25f);
            Material yellow = Mat("STY_SignYellow", 0xD9A62A, 0.20f);
            Color cream = StylePalette.Rgb(0xF2EAD6);
            Transform holder = Child(_root, "Signs");

            foreach (int s in new[] { -1, 1 })
            {
                bool jk = s < 0;
                Material brand = jk ? navy : wine;
                float inward = jk ? 90f : 270f; // from the lobby wall towards that office's outer wall

                // Firm name over the entrance, facing the lobby. Yaw is the direction the sign faces.
                Sign(holder, jk ? "JK MORGAN" : "COLDMAN SNACKS", new Vector3(s * 6.80f, 2.80f, -2f), inward, 2.6f, 0.24f, brand, cream);

                // And on the wall you meet when you step in, clear of the open door's edge.
                Sign(holder, jk ? "JK MORGAN" : "COLDMAN SNACKS", new Vector3(s * 9.58f, 1.85f, -2f), jk ? 90f : 270f, 2.0f, 0.34f, brand, cream);

                // Room signs above the doorways, facing the room you come from.
                Sign(holder, "BREAKROOM", new Vector3(s * 10.5f, 2.80f, 3.84f), 180f, 1.35f, 0.19f, plate, cream);
                Sign(holder, "SERVER ROOM", new Vector3(s * 17.5f, 2.80f, 3.84f), 180f, 1.5f, 0.19f, plate, cream);
                Sign(holder, "BACK ROOM", new Vector3(s * 24f, 2.80f, 3.84f), 180f, 1.3f, 0.19f, plate, cream);
                Sign(holder, "MANAGER", new Vector3(s * (18.82f + Grow), 2.80f, -4f), inward, 1.2f, 0.19f, brand, cream);
                Sign(holder, "PRINTER & RECORDS", new Vector3(s * (18.87f + Grow), 2.80f, 1f), inward, 1.9f, 0.19f, plate, cream);
                Sign(holder, "CONFERENCE ROOM", new Vector3(s * 14f + 1.9f, 1.72f, -9.84f), 0f, 1.1f, 0.17f, plate, cream);
                Sign(holder, "PERFORMANCE BOARD", new Vector3(s * 7.28f, 2.72f, -6.5f), jk ? 270f : 90f, 1.9f, 0.17f, brand, cream);
                Sign(holder, "MAINTENANCE ONLY", new Vector3(s * 24f, 2.80f, 9.84f), 180f, 1.7f, 0.17f, yellow, StylePalette.Rgb(0x2A2620));
            }

            foreach (int s in new[] { -1, 1 })
            {
                float inward = s < 0 ? 90f : 270f;
                void Door(string name, float x, float z, float facing, float width) => Sign(holder, name, new Vector3(s * x, 2.80f, z), facing, width, 0.19f, plate, cream);
                Door("RESEARCH", 18.86f, -6.1f, inward, 1.2f);
                Door("OFFICES", 18.86f, 2.9f, inward, 1.2f);
                Door("ACCOUNTS", 21f, 1.94f, 0f, 1.2f);
                Door("ARCHIVE", 26.86f, 2.8f, inward, 1.2f);
                Door("STORAGE", 26.86f, -5.3f, inward, 1.2f);
                Door("LOUNGE", 32f, 3.86f, 180f, 1.2f);
                Door("FILES", 33.86f, 5.8f, inward, 1.0f);
                Door("FILES", 38.4f, 3.86f, 180f, 1.0f);
            }

            Sign(holder, "MAINTENANCE CORRIDOR", new Vector3(5f, 2.45f, 13.84f), 180f, 2.4f, 0.24f, yellow, StylePalette.Rgb(0x2A2620));
            Sign(holder, "POWER ROOM", new Vector3(0f, 2.92f, 13.84f), 180f, 1.9f, 0.28f, yellow, StylePalette.Rgb(0x2A2620));
            Sign(holder, "ELEVATORS", new Vector3(0f, 2.68f, -9.80f), 0f, 1.4f, 0.22f, plate, cream);

            // Directions hanging in the lobby, readable from both sides.
            Hanging(holder, "◄ JK MORGAN     COLDMAN SNACKS ►", "◄ COLDMAN SNACKS     JK MORGAN ►", new Vector3(0f, 2.58f, -2f), 3.5f, 0.26f, plate, cream);

            FixWallDisplays(holder);
        }

        private static void Sign(Transform holder, string text, Vector3 position, float facing, float width, float height, Material board, Color ink)
        {
            Transform sign = Child(holder, "Sign_" + text);
            sign.SetPositionAndRotation(position, Quaternion.Euler(0f, facing, 0f));
            Cube(sign, "Rim", new Vector3(0f, 0f, 0.030f), new Vector3(width + 0.04f, height + 0.04f, 0.060f), StylePalette.Get("MAT_STA_Trim"));
            Cube(sign, "Board", new Vector3(0f, 0f, 0.058f), new Vector3(width, height, 0.020f), board);
            // Text reads along its own -Z, so turn it to face the same way as the sign.
            Text(sign, text, new Vector3(0f, 0f, 0.071f), Quaternion.Euler(0f, 180f, 0f), width * 0.90f, height * 0.74f, ink);
        }

        private static void Hanging(Transform holder, string front, string back, Vector3 position, float width, float height, Material board, Color ink)
        {
            Transform sign = Child(holder, "Sign_LobbyDirections");
            sign.position = position;
            Cube(sign, "Rim", Vector3.zero, new Vector3(width + 0.05f, height + 0.05f, 0.03f), StylePalette.Get("MAT_STA_Trim"));
            Cube(sign, "Board", Vector3.zero, new Vector3(width, height, 0.05f), board);
            foreach (float x in new[] { -width * 0.4f, width * 0.4f })
            {
                Cube(sign, "Rod", new Vector3(x, height * 0.5f + 0.12f, 0f), new Vector3(0.018f, 0.26f, 0.018f), StylePalette.Get("MAT_STA_Trim"));
            }

            Text(sign, front, new Vector3(0f, 0f, -0.028f), Quaternion.identity, width * 0.90f, height * 0.58f, ink);
            Text(sign, back, new Vector3(0f, 0f, 0.028f), Quaternion.Euler(0f, 180f, 0f), width * 0.90f, height * 0.58f, ink);
        }

        private static void Text(Transform parent, string value, Vector3 position, Quaternion rotation, float maxWidth, float maxHeight, Color ink)
        {
            Font font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Resources/Fonts/BebasNeue-Regular.ttf");
            GameObject go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(position, rotation);
            TextMesh text = go.AddComponent<TextMesh>();
            text.font = font;
            text.fontSize = 90;
            text.characterSize = 0.02f;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = ink;
            text.text = value;
            MeshRenderer renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = TextMaterial("STY_SignText", font);
            renderer.shadowCastingMode = ShadowCastingMode.Off;

            // Scale the lettering to fit its board. Capitals fill about 70% of the measured height.
            Bounds local = renderer.localBounds;
            float scale = Mathf.Min(maxWidth / Mathf.Max(0.001f, local.size.x), maxHeight / Mathf.Max(0.001f, local.size.y * 0.7f));
            go.transform.localScale = Vector3.one * scale;
        }

        private static Material TextMaterial(string name, Font font)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Directory.CreateDirectory(MaterialFolder);
                material = new Material(Shader.Find("RivalFirms/WorldTextDepthTested"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.mainTexture = font.material.mainTexture;
            material.color = Color.white;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>The big ticker was half hidden by the ceiling, and the boards had tiny text.</summary>
        private static void FixWallDisplays(Transform holder)
        {
            Font mono = AssetDatabase.LoadAssetAtPath<Font>("Assets/Resources/Fonts/IBMPlexMono-Medium.ttf");
            Material ledBoard = Mat("STY_TickerBoard", 0x121314, 0.30f);
            foreach (StockTickerDisplay ticker in UnityEngine.Object.FindObjectsByType<StockTickerDisplay>())
            {
                Transform parent = ticker.transform.parent;
                Transform frame = parent.Find("StockTicker_Frame");
                Vector3 centre = new Vector3(ticker.transform.position.x, 2.66f, -9.80f);
                frame.position = centre;
                frame.localScale = new Vector3(8.2f, 0.42f, 0.14f);
                frame.GetComponent<Renderer>().sharedMaterial = StylePalette.Get("MAT_STA_Trim");
                ticker.transform.position = centre + Vector3.forward * 0.06f;
                ticker.transform.localScale = new Vector3(8.05f, 0.32f, 0.05f);
                ticker.GetComponent<Renderer>().sharedMaterial = ledBoard;
                foreach (string bar in new[] { "StockTicker_UpBar", "StockTicker_DownBar" })
                {
                    parent.Find(bar)?.gameObject.SetActive(false);
                }

                TextMesh text = ticker.tickerTextMesh;
                text.font = mono;
                text.fontSize = 80;
                text.characterSize = 0.02f;
                text.richText = true;
                text.anchor = TextAnchor.MiddleCenter;
                text.alignment = TextAlignment.Center;
                text.color = StylePalette.Rgb(0xFFC65A);
                text.text = new string('0', 44);
                text.transform.SetPositionAndRotation(centre + Vector3.forward * 0.095f, Quaternion.Euler(0f, 180f, 0f));
                MeshRenderer renderer = text.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = TextMaterial("STY_MonoText", mono);
                text.transform.localScale = Vector3.one;
                text.transform.localScale = Vector3.one * (7.8f / renderer.localBounds.size.x);
                EditorUtility.SetDirty(text);
            }

            foreach (PerformanceBoardDisplay board in UnityEngine.Object.FindObjectsByType<PerformanceBoardDisplay>())
            {
                SetUpBoardText(board.boardTextMesh, mono, 0.0155f, 0x23262B);
                bool jk = board.ownerFirm == FirmId.FirmA;
                board.boardTextMesh.transform.position = new Vector3(jk ? -7.34f : 7.34f, 2.56f, jk ? -5.17f : -7.84f);
            }
        }

        private static void SetUpBoardText(TextMesh text, Font font, float characterSize, int rgb)
        {
            text.font = font;
            text.fontSize = 80;
            text.characterSize = characterSize;
            text.lineSpacing = 1.25f;
            text.anchor = TextAnchor.UpperLeft;
            text.alignment = TextAlignment.Left;
            text.color = StylePalette.Rgb(rgb);
            text.transform.localScale = Vector3.one;
            text.GetComponent<MeshRenderer>().sharedMaterial = TextMaterial("STY_MonoText", font);
            EditorUtility.SetDirty(text);
        }

        // ------------------------------------------------------------------
        // Decor
        // ------------------------------------------------------------------

        private static void BuildDecor()
        {
            Transform holder = Child(_root, "Decor");
            foreach (int s in new[] { -1, 1 })
            {
                bool jk = s < 0;
                // Lobby-side corner of each trading floor: plant, bin and cooler, as in the reference.
                Place(holder, "Shared/STA_WaterCooler", new Vector3(s * 7.42f, 0f, 2.9f), jk ? 270f : 90f);

                // Desks
                foreach (Vector2 desk in new[] { new Vector2(11f, -5.5f), new Vector2(11f, -0.5f), new Vector2(22.2f, -7.2f), new Vector2(22.2f, -1.6f) })
                {
                    {
                        float x = desk.x;
                        float z = desk.y;
                        Place(holder, "Shared/STA_LetterTrays", new Vector3(s * x + 0.62f, 0.82f, z - 0.12f), 8f);
                        if (jk)
                        {
                            Place(holder, "Shared/STA_DeskPhone", new Vector3(s * x - 0.58f, 0.82f, z + 0.10f), -14f);
                        }
                    }
                }

                // Walls. The wall behind each group faces the yaw given.
                Place(holder, "Shared/STA_WallClock", new Vector3(s * 7.13f, 2.25f, 1.2f), jk ? 270f : 90f);
                Place(holder, "Shared/STA_Poster", new Vector3(s * 7.13f, 1.65f, 5.4f), jk ? 270f : 90f);
                Place(holder, "Shared/STA_Certificate", new Vector3(s * (21.2f + Grow), 1.72f, -9.87f), 0f);
                Place(holder, "Shared/STA_Certificate", new Vector3(s * (20.5f + Grow), 1.72f, -9.87f), 0f);
                Place(holder, "Shared/STA_Poster", new Vector3(s * (21.6f + Grow), 1.65f, -1.87f), 0f);
                Place(holder, "Shared/STA_Poster", new Vector3(s * 5.6f, 1.65f, -9.87f), 0f);
                Place(holder, "Shared/STA_WallClock", new Vector3(s * 6.87f, 2.25f, 2.6f), jk ? 90f : 270f);

                foreach (Vector2 p in new[] { new Vector2(13.5f, -3f), new Vector2(37f, -5f), new Vector2(22f, -6f), new Vector2(29f, 0f), new Vector2(10.5f, 7f), new Vector2(17.5f, 7f), new Vector2(3f, 1f) })
                {
                    Place(holder, "Shared/STA_SmokeDetector", new Vector3(s * p.x, (s < 0 || p.x < 7f ? CeilingY : 3.8f) - 0.002f, p.y), 0f);
                }
            }
        }

        private static void Place(Transform holder, string model, Vector3 position, float yaw)
        {
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Models/{model}.fbx");
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(source, holder);
            instance.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        }

        // ------------------------------------------------------------------
        // Lighting
        // ------------------------------------------------------------------

        private static void TuneLights()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = StylePalette.Rgb(0xA39C8E);
            RenderSettings.ambientEquatorColor = StylePalette.Rgb(0x9A9180);
            RenderSettings.ambientGroundColor = StylePalette.Rgb(0x7C7362);
            RenderSettings.fogColor = StylePalette.Rgb(0xC6B9A6);
            RenderSettings.fogStartDistance = 45f;
            RenderSettings.fogEndDistance = 170f;
            if (RenderSettings.skybox != null && RenderSettings.skybox.HasProperty("_AtmosphereThickness"))
            {
                // Late afternoon, with haze where the sky meets the city.
                RenderSettings.skybox.SetFloat("_AtmosphereThickness", 0.95f);
                RenderSettings.skybox.SetFloat("_Exposure", 1.12f);
                RenderSettings.skybox.SetColor("_SkyTint", StylePalette.Rgb(0x8C8F98));
                RenderSettings.skybox.SetColor("_GroundColor", StylePalette.Rgb(0xB3A898));
                EditorUtility.SetDirty(RenderSettings.skybox);
            }


            foreach (Light light in UnityEngine.Object.FindObjectsByType<Light>())
            {
                if (light.type == LightType.Directional)
                {
                    light.intensity = 0.55f;
                    continue;
                }

                if (light.name.StartsWith("Light_Maint", StringComparison.Ordinal) || light.type != LightType.Point)
                {
                    continue;
                }

                // Lower than the ceiling so it lights the room and not a hot spot on the tiles.
                Vector3 p = light.transform.position;
                light.transform.position = new Vector3(p.x, 2.15f, p.z);
                light.color = StylePalette.Rgb(0xFFF0DA);
                light.intensity = 3.4f;
                light.range = 10f;
            }

            Transform holder = Child(_root, "FillLights");
            foreach (int s in new[] { -1, 1 })
            {
                List<Light> added = new List<Light>();
                foreach (Vector2 p in new[] { new Vector2(9.5f, -7f), new Vector2(16.5f, -7f), new Vector2(9.5f, 1.2f), new Vector2(16.5f, 1.2f), new Vector2(8.3f, -2f),
                    new Vector2(22f, -6.2f), new Vector2(22.4f, -0.4f), new Vector2(21.5f, 2.9f), new Vector2(26f, -6f), new Vector2(26f, 1.5f), new Vector2(29f, 2.2f), new Vector2(29.4f, -2f),
                    new Vector2(29f, -5.3f), new Vector2(29.4f, -8.6f), new Vector2(32f, -6f), new Vector2(32f, 1.5f), new Vector2(30.5f, 7.2f), new Vector2(35.3f, 7f), new Vector2(38.5f, 7f) })
                {
                    Light light = Child(holder, $"Fill_{(s < 0 ? "FirmA" : "FirmB")}_{added.Count}").gameObject.AddComponent<Light>();
                    light.transform.position = new Vector3(s * p.x, 2.15f, p.y);
                    light.type = LightType.Point;
                    light.color = StylePalette.Rgb(0xFFF0DA);
                    light.intensity = 2.4f;
                    light.range = 8f;
                    added.Add(light);
                }

                FirmId firm = s < 0 ? FirmId.FirmA : FirmId.FirmB;
                List<Light> all = new List<Light>(added);
                foreach (Light light in UnityEngine.Object.FindObjectsByType<Light>())
                {
                    if (light.name.StartsWith("Light_" + firm, StringComparison.Ordinal))
                    {
                        all.Add(light);
                    }
                }

                foreach (BreakerPanelInteractable breaker in UnityEngine.Object.FindObjectsByType<BreakerPanelInteractable>())
                {
                    if (breaker.ownerFirm != firm)
                    {
                        continue;
                    }

                    SerializedObject data = new SerializedObject(breaker);
                    SerializedProperty lights = data.FindProperty("firmLights");
                    lights.arraySize = all.Count;
                    for (int i = 0; i < all.Count; i++)
                    {
                        lights.GetArrayElementAtIndex(i).objectReferenceValue = all[i];
                    }

                    data.ApplyModifiedPropertiesWithoutUndo();
                    List<Renderer> panels = new List<Renderer>
                    {
                        _root.Find($"Ceiling_{firm}/LightPanels").GetComponent<Renderer>(),
                        _root.Find($"Ceiling_Conference{(s < 0 ? "A" : "B")}/LightPanels").GetComponent<Renderer>()
                    };
                    if (s > 0)
                    {
                        panels.AddRange(_root.Find("LivedIn/Pendants").GetComponentsInChildren<Renderer>());
                    }

                    breaker.firmLightPanels = panels.ToArray();
                    EditorUtility.SetDirty(breaker);
                }
            }
        }

        /// <summary>Point lights leave a hard white dot on every pane and screen. Glass looks cleaner without it.</summary>
        private static void SoftenGlass()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/Materials" }))
            {
                Material material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                bool shiny = material.name.Contains("Glass") || material.name.Contains("Screen") || material.name.Contains("Window");
                if (shiny && material.HasProperty("_SpecularHighlights"))
                {
                    material.SetFloat("_SpecularHighlights", 0f);
                    material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                    EditorUtility.SetDirty(material);
                }
            }
        }

        private static void TunePostProcessing()
        {
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            // The old effects were never saved into the profile, leaving empty slots.
            profile.components.RemoveAll(c => c == null);

            Bloom bloom = Effect<Bloom>(profile);
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(0.32f);
            bloom.scatter.Override(0.62f);

            Tonemapping tone = Effect<Tonemapping>(profile);
            tone.mode.Override(TonemappingMode.Neutral);

            ColorAdjustments color = Effect<ColorAdjustments>(profile);
            color.postExposure.Override(0.45f);
            color.contrast.Override(14f);
            color.saturation.Override(-4f);
            color.colorFilter.Override(StylePalette.Rgb(0xFFF6E6));

            Vignette vignette = Effect<Vignette>(profile);
            vignette.intensity.Override(0.30f);
            vignette.smoothness.Override(0.45f);

            FilmGrain grain = Effect<FilmGrain>(profile);
            grain.type.Override(FilmGrainLookup.Thin1);
            grain.intensity.Override(0.14f);

            ChromaticAberration fringe = Effect<ChromaticAberration>(profile);
            fringe.intensity.Override(0.03f);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
        }

        private static T Effect<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (!profile.TryGet(out T effect))
            {
                effect = profile.Add<T>(true);
                effect.name = typeof(T).Name;
                AssetDatabase.AddObjectToAsset(effect, profile);
            }

            effect.active = true;
            EditorUtility.SetDirty(effect);
            return effect;
        }

        // ------------------------------------------------------------------
        // Prefabs
        // ------------------------------------------------------------------

        private static void BuildCharacterPrefab()
        {
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Characters/CHR_OfficeWorker.fbx");
            GameObject root = UnityEngine.Object.Instantiate(source);
            root.name = "OfficeWorker";
            Transform Part(string name) => root.transform.Find(name);
            Dictionary<string, Transform> parts = new Dictionary<string, Transform>();
            foreach (Transform child in root.transform)
            {
                parts[child.name] = child;
            }

            void Attach(string child, string parent) => parts[child].SetParent(parts[parent], true);
            foreach (string name in new[] { "Tie", "Jacket", "Vest", "Head" })
            {
                Attach(name, "Torso");
            }

            foreach (string name in new[] { "Hair_Bowl", "Hair_Swept", "Hair_Bob", "Face_Neutral", "Face_Happy", "Face_Sad" })
            {
                Attach(name, "Head");
            }

            foreach (string side in new[] { "_L", "_R" })
            {
                Attach("Hand" + side, "ArmLower" + side);
                Attach("PointHand" + side, "ArmLower" + side);
                Attach("ArmLower" + side, "ArmUpper" + side);
                Attach("ArmUpper" + side, "Torso");
                Attach("LegLower" + side, "LegUpper" + side);
            }

            CharacterVisual visual = root.AddComponent<CharacterVisual>();
            visual.torso = parts["Torso"];
            visual.head = parts["Head"];
            visual.armUpperL = parts["ArmUpper_L"];
            visual.armUpperR = parts["ArmUpper_R"];
            visual.armLowerL = parts["ArmLower_L"];
            visual.armLowerR = parts["ArmLower_R"];
            visual.handL = parts["Hand_L"];
            visual.handR = parts["Hand_R"];
            visual.pointHandL = parts["PointHand_L"];
            visual.pointHandR = parts["PointHand_R"];
            visual.legUpperL = parts["LegUpper_L"];
            visual.legUpperR = parts["LegUpper_R"];
            visual.legLowerL = parts["LegLower_L"];
            visual.legLowerR = parts["LegLower_R"];
            visual.tie = parts["Tie"].gameObject;
            visual.jacket = parts["Jacket"].gameObject;
            visual.vest = parts["Vest"].gameObject;
            visual.hairBowl = parts["Hair_Bowl"].gameObject;
            visual.hairSwept = parts["Hair_Swept"].gameObject;
            visual.hairBob = parts["Hair_Bob"].gameObject;
            visual.faceNeutral = parts["Face_Neutral"].gameObject;
            visual.faceHappy = parts["Face_Happy"].gameObject;
            visual.faceSad = parts["Face_Sad"].gameObject;
            visual.SetMood(Mood.Neutral);

            Directory.CreateDirectory("Assets/Resources/Characters");
            PrefabUtility.SaveAsPrefabAsset(root, "Assets/Resources/Characters/OfficeWorker.prefab");
            UnityEngine.Object.DestroyImmediate(root);
        }

        private static void BuildItemPrefabs()
        {
            Directory.CreateDirectory("Assets/Resources/Items");
            foreach (ItemType item in Enum.GetValues(typeof(ItemType)))
            {
                string path = item == ItemType.CoffeeCup ? "Assets/Models/Shared/SHD_CoffeeMug.fbx" : $"Assets/Models/Items/ITM_{item}.fbx";
                GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (item == ItemType.None || source == null)
                {
                    continue;
                }

                GameObject root = new GameObject(item.ToString());
                GameObject model = UnityEngine.Object.Instantiate(source, root.transform);
                model.name = "Model";
                PrefabUtility.SaveAsPrefabAsset(root, $"Assets/Resources/Items/{item}.prefab");
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void UpdatePlayerPrefab()
        {
            GameObject player = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            Transform visuals = player.transform.Find("CharacterVisuals_ArtDirection");
            for (int i = visuals.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.DestroyImmediate(visuals.GetChild(i).gameObject);
            }

            Transform oldPlate = player.transform.Find("Nameplate");
            if (oldPlate != null)
            {
                UnityEngine.Object.DestroyImmediate(oldPlate.gameObject);
            }

            // Boxes from the first prototype. The visor showed up as a grey bar across every face.
            foreach (string leftover in new[] { "Head/HeadVisual", "Head/Visor" })
            {
                Transform part = player.transform.Find(leftover);
                if (part != null)
                {
                    UnityEngine.Object.DestroyImmediate(part.gameObject);
                }
            }

            GameObject body = (GameObject)PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Characters/OfficeWorker.prefab"), visuals);

            SerializedObject animator = new SerializedObject(player.GetComponent<PlayerProceduralAnimator>());
            animator.FindProperty("body").objectReferenceValue = body.GetComponent<CharacterVisual>();
            animator.FindProperty("handAnchor").objectReferenceValue = player.transform.Find("Head/HandAnchor");
            animator.ApplyModifiedPropertiesWithoutUndo();

            foreach (System.Type part in new[] { typeof(ThrowController), typeof(PlayerTasks), typeof(PlayerSpeech), typeof(PlayerGadgets), typeof(KeyPuzzle), typeof(LineRider), typeof(TaserController) })
            {
                if (player.GetComponent(part) == null)
                {
                    player.AddComponent(part);
                }
            }

            // Nobody else is ever sent a player's task list: it would give Double Agents away.
            player.GetComponent<PlayerTasks>().syncMode = Mirror.SyncMode.Owner;

            // Both firms now share one body that changes clothes.
            SerializedObject controller = new SerializedObject(player.GetComponent<NetworkedPlayerController>());
            controller.FindProperty("firmAVisualRoot").objectReferenceValue = visuals.gameObject;
            controller.FindProperty("firmBVisualRoot").objectReferenceValue = null;
            controller.FindProperty("careerEarnings").intValue = MarketManager.StartingPay;
            controller.FindProperty("remoteSeatedVisualDropY").floatValue = 0f;
            controller.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(player, PlayerPrefabPath);
            PrefabUtility.UnloadPrefabContents(player);
        }

        // ------------------------------------------------------------------
        // Helpers
        // ------------------------------------------------------------------

        private static Material Mat(string name, int rgb, float smoothness, int glow = 0, float glowStrength = 0f)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Directory.CreateDirectory(MaterialFolder);
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", StylePalette.Rgb(rgb));
            material.SetFloat("_Smoothness", smoothness);
            StylePalette.SetGlow(material, StylePalette.Rgb(glow) * glowStrength);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Transform Child(Transform parent, string name)
        {
            Transform t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        private static void Cube(Transform parent, string name, Vector3 position, Vector3 size, Material material)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            UnityEngine.Object.DestroyImmediate(cube.GetComponent<Collider>());
            cube.transform.SetParent(parent, false);
            cube.transform.localPosition = position;
            cube.transform.localScale = size;
            cube.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static void SetActive(string rootName, bool active)
        {
            foreach (GameObject go in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (go.name == rootName)
                {
                    go.SetActive(active);
                }
            }
        }

        private static void SaveMeshes()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(MeshPath));
            AssetDatabase.DeleteAsset(MeshPath);
            for (int i = 0; i < Meshes.Count; i++)
            {
                if (i == 0)
                {
                    AssetDatabase.CreateAsset(Meshes[i], MeshPath);
                }
                else
                {
                    AssetDatabase.AddObjectToAsset(Meshes[i], MeshPath);
                }
            }

            AssetDatabase.SaveAssets();
        }

        /// <summary>Collects many simple shapes into one mesh, so a whole ceiling is a handful of draw calls.</summary>
        private sealed class Shape
        {
            private readonly List<Vector3> _vertices = new List<Vector3>();
            private readonly List<Vector3> _normals = new List<Vector3>();
            private readonly List<int> _triangles = new List<int>();
            private readonly List<Vector2> _uvs = new List<Vector2>();

            public void UpQuad(Vector3 centre, float width, float depth)
            {
                Quad(centre, Vector3.right * width * 0.5f, Vector3.forward * depth * 0.5f, Vector3.up);
            }

            public void DownQuad(Vector3 centre, float width, float depth)
            {
                Quad(centre, Vector3.right * width * 0.5f, Vector3.forward * depth * 0.5f, Vector3.down);
            }

            public void Box(Vector3 centre, Vector3 size)
            {
                Vector3 h = size * 0.5f;
                Quad(centre + Vector3.up * h.y, Vector3.right * h.x, Vector3.forward * h.z, Vector3.up);
                Quad(centre + Vector3.down * h.y, Vector3.right * h.x, Vector3.forward * h.z, Vector3.down);
                Quad(centre + Vector3.right * h.x, Vector3.up * h.y, Vector3.forward * h.z, Vector3.right);
                Quad(centre + Vector3.left * h.x, Vector3.up * h.y, Vector3.forward * h.z, Vector3.left);
                Quad(centre + Vector3.forward * h.z, Vector3.right * h.x, Vector3.up * h.y, Vector3.forward);
                Quad(centre + Vector3.back * h.z, Vector3.right * h.x, Vector3.up * h.y, Vector3.back);
            }

            private void Quad(Vector3 centre, Vector3 a, Vector3 b, Vector3 normal)
            {
                int start = _vertices.Count;
                _vertices.AddRange(new[] { centre - a - b, centre - a + b, centre + a + b, centre + a - b });
                _normals.AddRange(new[] { normal, normal, normal, normal });

                // Textures are laid out in metres, so they carry on from one piece to the next.
                for (int i = start; i < start + 4; i++)
                {
                    Vector3 v = _vertices[i];
                    _uvs.Add(Mathf.Abs(normal.y) > 0.5f ? new Vector2(v.x, v.z) : Mathf.Abs(normal.x) > 0.5f ? new Vector2(v.z, v.y) : new Vector2(v.x, v.y));
                }

                bool flip = Vector3.Dot(Vector3.Cross(b, a), normal) < 0f;
                _triangles.AddRange(flip
                    ? new[] { start, start + 2, start + 1, start, start + 3, start + 2 }
                    : new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
            }

            public void Create(Transform parent, string name, Material material)
            {
                if (_vertices.Count == 0)
                {
                    return;
                }

                Mesh mesh = new Mesh { name = parent.name + "_" + name, indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(_vertices);
                mesh.SetNormals(_normals);
                mesh.SetUVs(0, _uvs);
                mesh.SetTriangles(_triangles, 0);
                mesh.RecalculateBounds();
                Meshes.Add(mesh);

                GameObject go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
        }
    }
}
#endif
