#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace RivalFirms.Editor
{
    /// <summary>
    /// Makes the building look used. JK Morgan: worn maroon carpet, stained ceiling tiles and decades of paper. Coldman
    /// Snacks: a loft with wooden boards, open ducts and toys. A granite lobby with a proper cafe, a plant room full of
    /// pipes, and a street behind the fire escape. Models come from tools/blender/lived_in, textures from tools/textures.
    /// </summary>
    public static partial class StylePassBuilder
    {
        private static readonly StringBuilder Clashes = new StringBuilder();

        /// <summary>A tinted texture measured in metres, for the shapes that know their own size.</summary>
        private static Material Surface(string name, string texture, int rgb, float smoothness, float repeatsPerMetre)
        {
            Material material = Mat(name, rgb, smoothness);
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Textures/LivedIn/{texture}.png"));
            material.SetTextureScale("_BaseMap", Vector2.one * repeatsPerMetre);
            EditorUtility.SetDirty(material);
            return material;
        }

        // ------------------------------------------------------------------
        // Ceilings
        // ------------------------------------------------------------------

        private static void BuildStyledCeiling(Zone zone)
        {
            Transform holder = Child(_root, "Ceiling_" + zone.Name);
            Shape tiles = new Shape();
            Shape beams = new Shape();
            Shape lights = new Shape();
            Rect area = zone.Area;
            Vector2 mid = area.center;
            Material glow = Mat("STY_CeilingLight", 0xFFF6E2, 0.05f, 0xFFEFD0, 1.55f);
            if (zone.Name == "FirmB")
            {
                // No ceiling at all: dark concrete, steel beams and strips of light.
                for (float x = 9f; x < 41f; x += 4f)
                {
                    beams.Box(new Vector3(x, 3.68f, mid.y), new Vector3(0.16f, 0.24f, area.height));
                    beams.Box(new Vector3(x, 3.56f, mid.y), new Vector3(0.28f, 0.03f, area.height));
                }

                foreach (float z in new[] { -8.3f, -4.1f, 2.9f, 7.2f })
                {
                    for (float x = 11f; x < 40f; x += 4f)
                    {
                        lights.Box(new Vector3(x, 3.38f, z), new Vector3(2.5f, 0.05f, 0.09f));
                        beams.Box(new Vector3(x, 3.43f, z), new Vector3(2.56f, 0.05f, 0.13f));
                        beams.Box(new Vector3(x - 1f, 3.62f, z), new Vector3(0.012f, 0.36f, 0.012f));
                        beams.Box(new Vector3(x + 1f, 3.62f, z), new Vector3(0.012f, 0.36f, 0.012f));
                    }
                }

                beams.Create(holder, "Beams", Mat("STY_LoftBeam", 0x26282C, 0.25f));
                lights.Create(holder, "LightPanels", glow);
                return;
            }

            if (zone.Name == "Lobby")
            {
                // Two metre coffers between bronze beams, with a small light in every other one.
                tiles.DownQuad(new Vector3(mid.x, zone.Y, mid.y), area.width, area.height);
                for (float x = area.xMin; x <= area.xMax + 0.01f; x += 2f)
                {
                    beams.Box(new Vector3(x, zone.Y - 0.05f, mid.y), new Vector3(0.16f, 0.12f, area.height));
                }

                for (float z = area.yMin; z <= area.yMax + 0.01f; z += 2f)
                {
                    beams.Box(new Vector3(mid.x, zone.Y - 0.05f, z), new Vector3(area.width, 0.12f, 0.16f));
                }

                for (int c = 0; c < 7; c++)
                {
                    for (int r = 0; r < 10; r++)
                    {
                        if ((c + r) % 2 == 0)
                        {
                            lights.DownQuad(new Vector3(area.xMin + c * 2f + 1f, zone.Y - 0.008f, area.yMin + r * 2f + 1f), 0.72f, 0.72f);
                        }
                    }
                }

                tiles.Create(holder, "Tiles", Mat("STY_LobbyCeiling", 0xD8CBB2, 0.04f));
                beams.Create(holder, "Beams", StylePalette.Get("MAT_LIV_CageBronze"));
                lights.Create(holder, "LightPanels", glow);
                return;
            }

            bool jk = mid.x < 0f;
            for (int c = 0; c < Mathf.RoundToInt(area.width); c++)
            {
                for (int r = 0; r < Mathf.RoundToInt(area.height); r++)
                {
                    Vector3 centre = new Vector3(area.xMin + c + 0.5f, zone.Y, area.yMin + r + 0.5f);
                    if (IsHatchTile(centre.x, centre.z))
                    {
                        continue; // These lift out. See BuildHatch.
                    }

                    // Long fluorescent panels in rows, two tiles each.
                    bool light = r % 3 == 1 && (c + r / 3 % 2 * 2) % 4 is 1 or 2 && r % 3 == 1;
                    if (light)
                    {
                        lights.DownQuad(centre + Vector3.up * 0.012f, 0.97f, 0.97f);
                    }
                    else
                    {
                        tiles.DownQuad(centre, 0.985f, 0.985f);
                    }
                }
            }

            for (float x = area.xMin; x <= area.xMax + 0.01f; x += 1f)
            {
                beams.Box(new Vector3(x, zone.Y - 0.006f, mid.y), new Vector3(0.035f, 0.022f, area.height));
            }

            for (float z = area.yMin; z <= area.yMax + 0.01f; z += 1f)
            {
                bool cut = zone.Name == "FirmA" && z > HatchZ0 + 0.1f && z < HatchZ1 - 0.1f;
                foreach ((float x0, float x1) in cut ? new[] { (area.xMin, -HatchX1), (-HatchX0, area.xMax) } : new[] { (area.xMin, area.xMax) })
                {
                    beams.Box(new Vector3((x0 + x1) * 0.5f, zone.Y - 0.006f, z), new Vector3(x1 - x0, 0.022f, 0.035f));
                }
            }

            tiles.Create(holder, "Tiles", jk ? Surface("STY_TileJK", "CeilingTiles", 0xCFC4AC, 0.02f, 0.125f) : Mat("STY_TileColdman", 0xDDDBD5, 0.04f));
            beams.Create(holder, "Beams", jk ? Mat("STY_GridJK", 0xA79B82, 0.10f) : Mat("STY_LoftBeam", 0x26282C, 0.25f));
            lights.Create(holder, "LightPanels", glow);
        }

        // ------------------------------------------------------------------
        // Props
        // ------------------------------------------------------------------

        private static Transform Prop(Transform holder, string model, float x, float y, float z, float yaw, float scale = 1f, bool solid = false)
        {
            string path = $"Assets/Models/LivedIn/{model}.fbx";
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (source == null)
            {
                Debug.LogError($"[LivedIn] No model at {path}. Run tools/blender/lived_in first.");
                return holder;
            }

            Transform prop = ((GameObject)PrefabUtility.InstantiatePrefab(source, holder)).transform;
            prop.SetPositionAndRotation(new Vector3(x, y, z), Quaternion.Euler(0f, yaw, 0f));
            prop.localScale = Vector3.one * scale;
            if (solid)
            {
                // Nobody needs to bump into the leaves of a plant.
                float slim = model.Contains("Plant") || model.Contains("Monstera") ? 0.45f : 1f;
                Bounds b = prop.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, c) => { a.Encapsulate(c); return a; });
                b.extents = new Vector3(b.extents.x * slim, b.extents.y, b.extents.z * slim);
                Physics.SyncTransforms();
                foreach (Collider hit in Physics.OverlapBox(b.center + Vector3.up * 0.06f, Vector3.Max(b.extents - new Vector3(0.05f, 0.08f, 0.05f), Vector3.one * 0.02f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                {
                    Clashes.Append($"{prop.name} ({x:0.0}, {z:0.0}) hits {hit.name}; ");
                }

                BoxCollider box = Child(holder, "PropCollider").gameObject.AddComponent<BoxCollider>();
                float top = Mathf.Min(b.max.y, y + 2.2f);
                box.transform.position = new Vector3(b.center.x, (b.min.y + top) * 0.5f, b.center.z);
                box.size = new Vector3(b.size.x, top - b.min.y, b.size.z);
            }

            return prop;
        }

        private static void Words(Transform holder, string text, Vector3 at, float facing, float width, float height, int ink)
        {
            Text(holder, text, at, Quaternion.Euler(0f, facing + 180f, 0f), width, height, StylePalette.Rgb(ink));
        }

        /// <summary>A framed poster with a big line and a small one.</summary>
        private static void Poster(Transform holder, string title, string small, float x, float y, float z, float facing, int paper, int ink)
        {
            Transform frame = Child(holder, "Poster");
            frame.SetPositionAndRotation(new Vector3(x, y, z), Quaternion.Euler(0f, facing, 0f));
            Cube(frame, "Frame", new Vector3(0f, 0f, 0.012f), new Vector3(0.66f, 0.90f, 0.024f), StylePalette.Get("MAT_STA_Trim"));
            Cube(frame, "Paper", new Vector3(0f, 0f, 0.025f), new Vector3(0.60f, 0.84f, 0.006f), Mat($"STY_Poster{paper:X6}", paper, 0.10f));
            Text(frame, title, new Vector3(0f, 0.12f, 0.031f), Quaternion.Euler(0f, 180f, 0f), 0.52f, 0.42f, StylePalette.Rgb(ink));
            Text(frame, small, new Vector3(0f, -0.27f, 0.031f), Quaternion.Euler(0f, 180f, 0f), 0.50f, 0.15f, StylePalette.Rgb(ink));
        }

        private static void Hide(string name)
        {
            foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include).Where(r => r.name == name && !r.transform.IsChildOf(_root)))
            {
                r.enabled = false;
                EditorUtility.SetDirty(r);
            }
        }

        private static void HideAll(Transform root, params string[] except)
        {
            foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!except.Any(e => r.transform.name.Contains(e) || (r.transform.parent != null && r.transform.parent.name.Contains(e))))
                {
                    r.enabled = false;
                    EditorUtility.SetDirty(r);
                }
            }
        }

        private static void BuildLivedIn()
        {
            Clashes.Clear();
            Transform holder = Child(_root, "LivedIn");
            BuildFloors(Child(holder, "Floors"));
            FurnishJKMorgan(Child(holder, "JKMorgan"));
            FurnishColdman(Child(holder, "Coldman"), Child(holder, "Pendants"));
            BuildCafe(Child(holder, "Cafe"));
            FurnishLobby(Child(holder, "Lobby"));
            FurnishPlantRoom(Child(holder, "PlantRoom"));
            FurnishCorridor(Child(holder, "Corridor"));
            foreach (Transform t in holder.GetComponentsInChildren<Transform>())
            {
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
            }

            BuildStreet(Child(_root, "Street"));
            if (Clashes.Length > 0)
            {
                Debug.LogWarning("[LivedIn] Things standing in each other: " + Clashes);
            }
        }

        // ------------------------------------------------------------------
        // Floors
        // ------------------------------------------------------------------

        private static void BuildFloors(Transform holder)
        {
            foreach (string old in new[] { "FirmA_Floor", "FirmB_Floor", "Neutral_Floor", "FirmA_Conf_Floor", "FirmB_Conf_Floor", "Maint_Floor" })
            {
                Hide(old);
            }

            foreach (MeshRenderer r in _root.GetComponentsInChildren<MeshRenderer>().Where(r => r.name == "Inner_Floor" || r.name == "Power_Floor"))
            {
                r.enabled = false;
            }

            void Lay(string name, Material material, params Rect[] parts)
            {
                Shape shape = new Shape();
                foreach (Rect part in parts)
                {
                    shape.UpQuad(new Vector3(part.center.x, 0f, part.center.y), part.width, part.height);
                }

                shape.Create(holder, name, material);
            }

            static Rect Area(float x0, float x1, float z0, float z1) => Rect.MinMaxRect(Mathf.Min(x0, x1), z0, Mathf.Max(x0, x1), z1);

            Lay("Carpet", Surface("STY_CarpetJK", "Carpet", 0x8A5547, 0.02f, 0.5f), Area(-7f, -33f, -10f, 4f), Area(-33f, -41f, -2f, 4f), Area(-21f, -41f, 4f, 10f), Area(-20f, -8f, -18f, -10f));
            Lay("Parquet", Surface("STY_ParquetJK", "Planks", 0x8A5A38, 0.30f, 0.62f), Area(-33f, -41f, -10f, -2f));
            Lay("Vinyl", Surface("STY_VinylJK", "Checker", 0xD9D2BC, 0.35f, 1f), Area(-7f, -14f, 4f, 10f));
            Lay("ServerTiles", Surface("STY_ServerTiles", "Granite", 0x8B9094, 0.25f, 0.8f), Area(-14f, -21f, 4f, 10f), Area(14f, 21f, 4f, 10f));
            Lay("Boards", Surface("STY_BoardsColdman", "Planks", 0xC79A6B, 0.34f, 0.42f), Area(7f, 33f, -10f, 4f), Area(33f, 41f, -2f, 4f), Area(21f, 41f, 4f, 10f), Area(8f, 20f, -18f, -10f));
            Lay("PolishedConcrete", Surface("STY_ConcreteColdman", "Concrete", 0xA9ABAC, 0.42f, 0.33f), Area(33f, 41f, -10f, -2f), Area(7f, 14f, 4f, 10f));
            Lay("Granite", Surface("STY_GraniteLobby", "Granite", 0x6A625A, 0.38f, 0.5f), Area(-7f, 7f, -10f, 10f));
            Lay("CorridorFloor", Surface("STY_CorridorFloor", "Concrete", 0x77797A, 0.12f, 0.33f), Area(-27f, 27f, 10f, 14f));
            Lay("Epoxy", Surface("STY_EpoxyPlant", "Epoxy", 0x9A9B9A, 0.40f, 0.8f), Area(-5f, 5f, 14f, 20f));

            // A brass line let into the lobby floor, and a lighter path from door to door.
            Material brass = StylePalette.Get("MAT_SHD_Brass");
            Shape inlay = new Shape();
            foreach (float e in new[] { -1f, 1f })
            {
                inlay.Box(new Vector3(e * 5.9f, 0.001f, 1.2f), new Vector3(0.05f, 0.006f, 11.6f));
                inlay.Box(new Vector3(0f, 0.001f, 1.2f + e * 5.8f), new Vector3(11.85f, 0.006f, 0.05f));
            }

            inlay.Create(holder, "BrassInlay", brass);

            void Rug(float x, float z, float w, float d, int edge, int middle)
            {
                Cube(holder, "RugEdge", new Vector3(x, 0.006f, z), new Vector3(w, 0.012f, d), Mat($"STY_Rug{edge:X6}", edge, 0.02f));
                Cube(holder, "Rug", new Vector3(x, 0.009f, z), new Vector3(w - 0.3f, 0.012f, d - 0.3f), Mat($"STY_Rug{middle:X6}", middle, 0.02f));
            }

            Rug(-37.4f, -6.2f, 4.2f, 3.6f, 0xB08A4A, 0x6E1F28);
            Rug(37.4f, -6.2f, 4.2f, 3.6f, 0x2A2C30, 0xD8D4CA);
            Rug(-29.6f, 7.5f, 3.4f, 2.2f, 0x3A2E2A, 0x7A5A3A);
            Rug(30f, 7.2f, 3.6f, 2.6f, 0x1F6F78, 0xD9C9A4);

            // Coldman's concrete overhead is painted nearly black.
            Material black = Mat("STY_LoftSlab", 0x1F2124, 0.05f);
            foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>().Where(r => (r.name == "FirmB_Ceiling" || r.name == "Inner_Slab") && r.bounds.center.x > 7f))
            {
                r.sharedMaterial = black;
                EditorUtility.SetDirty(r);
            }
        }

        // ------------------------------------------------------------------
        // JK Morgan
        // ------------------------------------------------------------------

        private static void FurnishJKMorgan(Transform h)
        {
            void Put(string model, float x, float z, float yaw, float y = 0f, bool solid = false, float scale = 1f) => Prop(h, "Office/LIV_" + model, -x, y, z, yaw, scale, solid);

            // Every desk: paper, mugs, and one thing that stopped working.
            foreach ((float x, float z, int extra) in new[] { (11f, -5.5f, 0), (11f, -0.5f, 1), (22.2f, -7.2f, 2), (22.2f, -1.6f, 3) })
            {
                Put("DeskJunk", x + 0.62f, z + 0.22f, 20f, 0.82f);
                Put("PaperStack", x - 0.66f, z - 0.24f, 8f, 0.82f);
                if (extra % 2 == 0)
                {
                    Put("DeskLamp", x + 0.68f, z - 0.28f, 15f, 0.82f);
                }

                Put("PaperMess", x + (extra % 2 == 0 ? 1.3f : -1.2f), z + 1.1f, extra * 70f);
            }

            // Trading floor
            Put("LongBookcase", 18.72f, -2.2f, 90f, 0f, true);
            Put("BigCopier", 16.18f, -5.9f, 270f, 0f, true);
            Put("BankersBoxes", 16.12f, -2.1f, 275f, 0f, true);
            Put("PaperMess", 17.2f, -5.2f, 130f);
            Put("CorkBoard", 9.80f, -2.0f, 270f, 1.72f);
            Put("CorkBoard", 15.83f, -4.2f, 270f, 1.72f);
            Put("DeskPrinter", 18.70f, -1.35f, 90f, 1.255f);
            Put("StandFan", 15.4f, -7.75f, 20f, 0f, true);
            Put("DeadPlant", 9.1f, 3.5f, 200f, 0f, true);
            Put("BankersBoxes", 16.9f, -9.45f, 2f, 0f, true);

            // Dave's desk. Nobody has dared to clear it.
            Place(h, "JKMorgan/JMK_CubicleDesk", new Vector3(-10.7f, 0f, -9.38f), 0f);
            BoxCollider desk = Child(h, "PropCollider").gameObject.AddComponent<BoxCollider>();
            desk.transform.position = new Vector3(-10.7f, 0.41f, -9.38f);
            desk.size = new Vector3(1.73f, 0.82f, 0.92f);
            Put("PaperStack", 11.3f, -9.5f, 30f, 0.82f);
            Put("PaperStack", 11.05f, -9.3f, 5f, 0.82f);
            Put("DeadPlant", 9.98f, -9.5f, 0f, 0.82f);
            Put("PizzaBoxes", 10.45f, -9.35f, 12f, 0.82f);
            Sign(h, "DAVE. BACK IN 5 MINUTES. (1998)", new Vector3(-10.7f, 1.45f, -9.855f), 0f, 1.1f, 0.15f, Mat("STY_PriceTag", 0xF4E9C4, 0.02f), StylePalette.Rgb(0x2A2620));

            // Research and Accounts
            Put("BankersBoxes", 20.35f, -3.42f, 180f, 0f, true);
            Put("StandFan", 24.45f, -5.6f, 60f, 0f, true);
            Put("CorkBoard", 21.6f, -3.12f, 180f, 1.72f);
            Put("PaperMess", 20.8f, -5.3f, 40f);
            Put("PaperStack", 19.5f, -1.5f, 90f, 1.52f);
            Put("DeskPrinter", 19.5f, -0.35f, 270f, 1.52f);
            Put("PaperMess", 23.4f, 0.6f, 75f);
            Put("Blinds", 24.88f, -5.9f, 90f, 1.75f);
            Put("Blinds", 18.88f, 0.5f, 90f, 1.80f, false, 0.9f);

            // Hallways
            Put("CorkBoard", 23.4f, 1.92f, 0f, 1.70f, false, 0.85f);
            Put("BankersBoxes", 26.55f, -2.6f, 90f, 0f, true, 0.9f);
            Put("PaperMess", 26.1f, -3.9f, 10f);

            // Archive, Storage, Lounge, Files
            Put("BankersBoxes", 27.6f, -2.62f, 0f, 0f, true);
            Put("PaperMess", 28.8f, 2.2f, 200f);
            Put("BankersBoxes", 30.45f, -6.0f, 90f, 0f, true);
            Put("MagazineTable", 29.5f, 8.05f, 0f, 0f, true);
            Put("CoatRack", 33.5f, 7.9f, 0f, 0f, true);
            Put("StandFan", 27.55f, 6.3f, 250f, 0f, true);
            Put("BankersBoxes", 34.6f, 4.42f, 180f, 0f, true, 0.9f);
            Put("PaperMess", 38.6f, 6.4f, 15f);

            // Boss
            Put("LongBookcase", 39.0f, -9.72f, 0f, 0f, true, 0.9f);
            Put("DeskLamp", 37.5f, -7.1f, 280f, 0.80f);
            Put("PaperStack", 37.55f, -5.25f, 80f, 0.80f);
            Put("CoatRack", 33.6f, -9.45f, 0f, 0f, true);

            // Printer room: where paper goes to die
            Put("PaperMess", 38.4f, 0.6f, 60f);
            Put("PaperMess", 37.5f, 1.7f, 160f);
            Put("BankersBoxes", 33.65f, 3.45f, 0f, 0f, true);
            Put("BankersBoxes", 34.65f, 3.55f, 4f, 0f, true);

            // Breakroom, servers, back room
            Put("PizzaBoxes", 10.6f, 6.6f, 25f, 0.75f);
            Put("StandFan", 13.55f, 4.65f, 120f, 0f, true);
            Put("CorkBoard", 13.86f, 6.9f, 90f, 1.70f);
            Put("PaperStack", 15.3f, 6.1f, 15f, 0.82f);
            Put("BankersBoxes", 20.45f, 4.65f, 180f, 0f, true, 0.85f);
            Put("PaperMess", 16.9f, 6.9f, 100f);

            Poster(h, "TEAMWORK", "BLAME IS LIGHTER\nWHEN WE ALL CARRY IT", -12.05f, 1.75f, 3.865f, 180f, 0x1D2F5E, 0xF2EAD6);
            Poster(h, "DAYS SINCE\nLAST AUDIT", "0", -18.86f, 1.75f, 1.2f, 90f, 0xE9E1CE, 0x8E2F2C);
            Poster(h, "EMPLOYEE OF\nTHE MONTH", "VACANT SINCE 1997", -26.86f, 1.75f, -0.6f, 90f, 0xE9E1CE, 0x1D2F5E);
            Poster(h, "THINK INSIDE\nTHE CUBICLE", "MANAGEMENT", -25.14f, 1.75f, -4.9f, 270f, 0x33563D, 0xF2EAD6);
            Poster(h, "Y2K\nREADINESS", "40% AND CLIMBING", -14.14f, 1.75f, 5.2f, 270f, 0xF2D84B, 0x2A2620);
            Poster(h, "YOUR FRIDGE\nIS NOT YOUR\nFRIDGE", "LABEL EVERYTHING", -7.14f, 1.75f, 6.2f, 270f, 0xE9E1CE, 0x2A2620);
            Poster(h, "SMILE", "IT CONFUSES\nTHE REGULATOR", -32.3f, 1.75f, 9.88f, 180f, 0x6E1F28, 0xF2EAD6);
        }

        // ------------------------------------------------------------------
        // Coldman Snacks
        // ------------------------------------------------------------------

        private static void FurnishColdman(Transform h, Transform pendants)
        {
            void Put(string model, float x, float z, float yaw, float y = 0f, bool solid = false, float scale = 1f) => Prop(h, "Loft/LIV_" + model, x, y, z, yaw, scale, solid);
            void Office(string model, float x, float z, float yaw, float y = 0f, bool solid = false) => Prop(h, "Office/LIV_" + model, x, y, z, yaw, 1f, solid);

            // Overhead: two long ducts, pipes, and lamps over everything people look at.
            Material pipe = StylePalette.Get("MAT_LIV_DuctDark");
            foreach ((float z, float x0, float x1) in new[] { (-6.3f, 8.1f, 40.5f), (0.9f, 8.1f, 32.5f), (5.6f, 8.1f, 40.5f) })
            {
                for (float x = x0 + 1f; x < x1; x += 2f)
                {
                    Put("DuctStraight", x, z, 0f, 3.34f, false, 0.82f);
                    Cube(h, "DuctJoin", new Vector3(x + 1f, 3.34f, z), new Vector3(0.40f, 0.44f, 0.44f), pipe);
                }

                for (float x = x0 + 3.4f; x < x1; x += 7f)
                {
                    Put("DuctVent", x, z, 0f, 3.34f, false, 0.82f);
                }
            }

            foreach ((float z, int rgb) in new[] { (-9.2f, 0xA8322C), (-2.2f, 0x5A5F65), (-1.95f, 0xC9CDD0), (3.5f, 0xA8322C), (9.0f, 0x5A5F65) })
            {
                GameObject tube = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Object.DestroyImmediate(tube.GetComponent<Collider>());
                tube.name = "CeilingPipe";
                tube.transform.SetParent(h, false);
                tube.transform.SetPositionAndRotation(new Vector3(24f, 3.5f, z), Quaternion.Euler(0f, 0f, 90f));
                tube.transform.localScale = new Vector3(0.07f, 16.9f, 0.07f);
                tube.GetComponent<Renderer>().sharedMaterial = Mat($"STY_Pipe{rgb:X6}", rgb, 0.35f);
            }

            foreach ((float x, float z) in new[] { (10.2f, -4.9f), (11.9f, -4.9f), (10.2f, 0.1f), (11.9f, 0.1f), (17.4f, -3.2f), (17.4f, 0.3f), (14.4f, -8.4f), (21.5f, -6.6f), (23.0f, -6.6f), (22.2f, -1f), (26f, -7f), (26f, 0.8f),
                (29f, 7.2f), (31.2f, 7.2f), (37.5f, -7.1f), (37.5f, -5.3f), (37f, 1f), (10.8f, 6.6f), (36.3f, 9f) })
            {
                Prop(pendants, "Loft/LIV_PendantLamp", x, 3.78f, z, 0f, 0.95f);
            }

            // Trading floor
            Put("PingPong", 17.35f, -0.35f, 90f, 0f, true, 0.95f);
            Put("WireShelf", 18.64f, -2.75f, 270f, 0f, true, 0.95f);
            Put("PlanterBox", 16.03f, -4.3f, 90f, 0f, true);
            Put("TallPlant", 16.1f, -9.4f, 0f, 0f, true);
            Put("Monstera", 9.2f, -9.35f, 40f, 0f, true);
            Put("TallPlant", 8.4f, 3.4f, 90f, 0f, true, 0.9f);
            Put("Beanbag", 14.6f, 3.25f, 200f, 0f, true);
            Put("Beanbag", 13.4f, 3.35f, 160f, 0f, true);
            Put("Scooter", 15.3f, -7.9f, 75f);
            Put("Skateboard", 18.8f, -4.45f, 270f);

            // Research, Accounts, hallways
            Put("Monstera", 20.1f, -3.55f, 10f, 0f, true);
            Put("TallPlant", 24.5f, -5.4f, 0f, 0f, true, 0.9f);
            Put("Monstera", 26.55f, -3.1f, 120f, 0f, true, 0.85f);
            Put("Skateboard", 24.8f, 0.9f, 270f);
            Office("PizzaBoxes", 21.45f, -1.55f, 20f, 0.81f);

            // Archive, Storage, Lounge, Files: even minimalists keep receipts
            Office("BankersBoxes", 27.6f, -2.62f, 0f, 0f, true);
            Office("BankersBoxes", 30.45f, -6.0f, 270f, 0f, true);
            Put("Beanbag", 28.1f, 6.35f, 120f, 0f, true);
            Put("Beanbag", 28.0f, 5.0f, 60f, 0f, true);
            Put("TallPlant", 33.45f, 7.9f, 0f, 0f, true);
            Put("Scooter", 27.5f, 9.3f, 20f);
            Office("BankersBoxes", 34.6f, 4.42f, 180f, 0f, true);

            // Boss
            Put("TallPlant", 33.6f, -9.4f, 0f, 0f, true);
            Put("Monstera", 40.4f, -8.3f, 0f, 0f, true);
            Put("Beanbag", 35.2f, -9.1f, 10f, 0f, true, 1.1f);
            Put("WireShelf", 39.2f, -9.66f, 0f, 0f, true, 0.9f);

            // Printer room, breakroom, servers
            Put("TallPlant", 33.6f, 3.4f, 0f, 0f, true, 0.9f);
            Office("PaperMess", 38.3f, 0.5f, 60f);
            Put("KombuchaBar", 13.5f, 6.2f, 270f, 0f, true);
            Put("Monstera", 7.6f, 4.6f, 0f, 0f, true, 0.85f);
            Office("PizzaBoxes", 10.6f, 6.6f, 25f, 0.75f);
            Put("Skateboard", 20.75f, 4.45f, 270f);

            // Brick behind the company name, and slogans in lights.
            Shape brick = new Shape();
            brick.Box(new Vector3(9.68f, 1.97f, -2f), new Vector3(0.215f, 3.62f, 5.61f));
            brick.Box(new Vector3(18.878f, 1.97f, -0.7f), new Vector3(0.02f, 3.62f, 5.2f));
            brick.Create(h, "FeatureBrick", Surface("STY_BrickLoft", "Brick", 0xB5705A, 0.04f, 0.67f));
            Neon(h, "HUSTLE", "(UNPAID)", new Vector3(9.80f, 2.05f, -2f), 90f, 1.9f, 0xFF5A7A);
            Neon(h, "WE ARE A FAMILY*", "*LEGALLY, WE ARE NOT", new Vector3(18.86f, 2.45f, 0.2f), 270f, 2.3f, 0x53E0FF);
            Neon(h, "FAIL UPWARDS", "", new Vector3(13.86f, 2.45f, 6.2f), 270f, 1.9f, 0xFFC04A);
            Words(h, "BUY HIGH.\nSELL FEELINGS.", new Vector3(15.825f, 2.45f, -4.3f), 90f, 2.6f, 0.95f, 0x1C1D20);
            Words(h, "OUR MISSION STATEMENT COST $400,000", new Vector3(15.825f, 1.62f, -4.3f), 90f, 2.2f, 0.10f, 0x5A5F65);
            Poster(h, "MOVE MONEY\nBREAK THINGS", "THEN INVOICE", 12.6f, 1.75f, 3.865f, 180f, 0x17181A, 0xF4F1EA);
            Poster(h, "SLEEP IS A\nSUBSCRIPTION", "CANCEL ANY TIME", 26.86f, 1.75f, -0.6f, 270f, 0xD1683A, 0x17181A);
            Poster(h, "DISRUPT\nLUNCH", "TUESDAYS 12:04", 25.14f, 1.75f, -4.9f, 90f, 0x1F6F78, 0xF4F1EA);
            Poster(h, "THERE ARE NO\nBAD IDEAS", "ONLY BAD INTERNS", 32.3f, 1.75f, 9.88f, 180f, 0xF2D84B, 0x17181A);
            Poster(h, "FEEDBACK IS\nA GIFT", "NO RECEIPT. NO RETURNS.", 7.14f, 1.75f, 6.6f, 90f, 0xF4F1EA, 0x17181A);
        }

        private static void Neon(Transform h, string big, string small, Vector3 at, float facing, float width, int rgb)
        {
            Vector3 back = Quaternion.Euler(0f, facing, 0f) * Vector3.back * 0.012f;
            Transform board = Child(h, "NeonBoard");
            board.SetPositionAndRotation(at + back + Vector3.down * (small.Length > 0 ? 0.10f : 0f), Quaternion.Euler(0f, facing, 0f));
            Cube(board, "Board", Vector3.zero, new Vector3(width + 0.25f, small.Length > 0 ? 0.86f : 0.56f, 0.014f), Mat("STY_Chalkboard", 0x17191A, 0.10f));
            Words(h, big, at, facing, width, 0.42f, rgb);
            if (small.Length > 0)
            {
                Words(h, small, at + Vector3.down * 0.36f, facing, width * 0.62f, 0.14f, rgb);
            }
        }

        // ------------------------------------------------------------------
        // Liquid Assets
        // ------------------------------------------------------------------

        private static void BuildCafe(Transform h)
        {
            Transform old = GameObject.Find("OverhaulStarDollars").transform;
            HideAll(old.Find("BaristaBar_LShape"));
            HideAll(old.Find("BaristaProps"), "POS_Register");
            HideAll(old.Find("StarDollars_MenuBoard"));

            // Marble where you order, dark wood where they work.
            Shape marble = new Shape();
            marble.Box(new Vector3(0f, 0.49f, 7.80f), new Vector3(8.44f, 0.98f, 0.80f));
            marble.Box(new Vector3(0f, 1.01f, 7.80f), new Vector3(8.60f, 0.08f, 0.94f));
            marble.Box(new Vector3(3.85f, 0.49f, 8.60f), new Vector3(0.72f, 0.98f, 1.62f));
            marble.Box(new Vector3(3.85f, 1.009f, 8.60f), new Vector3(0.84f, 0.08f, 1.72f));
            marble.Create(h, "MarbleCounter", Surface("STY_CafeMarble", "Marble", 0xF3F0EA, 0.60f, 0.42f));
            Cube(h, "Kick", new Vector3(0f, 0.05f, 7.385f), new Vector3(8.40f, 0.10f, 0.02f), StylePalette.Get("MAT_LIV_CageBronze"));
            Cube(h, "BackBar", new Vector3(-0.10f, 0.46f, 9.42f), new Vector3(7.02f, 0.92f, 0.73f), StylePalette.Get("MAT_SHD_DarkWood"));
            Cube(h, "BackBarTop", new Vector3(-0.10f, 0.95f, 9.42f), new Vector3(7.12f, 0.06f, 0.79f), StylePalette.Get("MAT_SHD_WarmWood"));

            void Put(string model, float x, float y, float z, float yaw, float scale = 1f, bool solid = false) => Prop(h, "Cafe/LIV_" + model, x, y, z, yaw, scale, solid);
            Put("EspressoMachine", -2.05f, 1.05f, 7.82f, 0f);
            Put("PastryCase", 1.55f, 1.05f, 7.76f, 180f);
            Put("CounterClutter", -3.45f, 1.05f, 7.80f, 180f);
            Put("CounterClutter", -2.3f, 0.98f, 9.40f, 180f);
            Put("CupBasket", 3.35f, 1.05f, 7.82f, 180f, 0.85f);
            Prop(h, "Loft/LIV_Monstera", 2.9f, 0.98f, 9.45f, 0f, 0.55f);

            // The black wall behind the bar.
            Material black = Mat("STY_Chalkboard", 0x17191A, 0.10f);
            Cube(h, "Chalkboard", new Vector3(0f, 1.98f, 9.845f), new Vector3(8.2f, 1.80f, 0.05f), black);
            foreach (float e in new[] { -1f, 1f })
            {
                Cube(h, "ChalkFrame", new Vector3(e * 4.13f, 1.98f, 9.83f), new Vector3(0.08f, 1.88f, 0.09f), StylePalette.Get("MAT_LIV_CageBronze"));
            }

            Words(h, "LIQUID ASSETS", new Vector3(0f, 2.67f, 9.81f), 180f, 3.4f, 0.27f, 0xF6EFDD);
            Words(h, "COFFEE. WITH A 2% MANAGEMENT FEE.", new Vector3(0f, 2.46f, 9.81f), 180f, 2.9f, 0.095f, 0xE0B03A);

            void Line(float x, float y, string what, string price)
            {
                TextMesh Left(string value, float at, TextAnchor anchor, int ink)
                {
                    Words(h, value, new Vector3(at, y, 9.81f), 180f, 2.2f, 0.118f, ink);
                    TextMesh mesh = h.GetChild(h.childCount - 1).GetComponent<TextMesh>();
                    mesh.anchor = anchor;
                    return mesh;
                }

                // Seen from the lobby, left is the smaller x.
                Left(what, x, TextAnchor.MiddleLeft, 0xF6EFDD);
                Left(price, x + 2.42f, TextAnchor.MiddleRight, 0xE0B03A);
            }

            (string what, string price)[] menu =
            {
                ("LEVERAGED LATTE", "14.00"), ("SHORT ESPRESSO", "9.00, FALLING"), ("FLAT WHITE, FLAT MARKET", "11.00"), ("BEAR CLAW (ENDANGERED)", "16.00"),
                ("MATCHA DERIVATIVE", "18.00"), ("DECAF", "WE DON'T NEGOTIATE"), ("OAT MILK HEDGE", "+ 3.00"), ("TAP WATER, SERIES B", "11.00"),
                ("HOT CHOCOLATE", "INTERNS: UNPAID"), ("GOLDEN PARACHUTE MUFFIN", "BOSSES ONLY"), ("YESTERDAY'S CROISSANT", "AT A LOSS"), ("OFFICE STAFF", "ON THE HOUSE*")
            };
            for (int i = 0; i < menu.Length; i++)
            {
                Line(-3.92f + i / 4 * 2.72f, 2.28f - i % 4 * 0.18f, menu[i].what, menu[i].price);
            }

            Words(h, "*WE KNOW WHERE YOU SIT. PAST COFFEE IS NO GUARANTEE OF FUTURE COFFEE.", new Vector3(0f, 1.57f, 9.81f), 180f, 5.2f, 0.075f, 0x9A958A);

            void Board(float x, string title, string text)
            {
                Put("LetterBoard", x, 0.53f, 7.395f, 180f, 0.74f);
                Words(h, title, new Vector3(x, 0.835f, 7.365f), 180f, 0.52f, 0.095f, 0xF6EFDD);
                Words(h, text, new Vector3(x, 0.45f, 7.365f), 180f, 0.52f, 0.36f, 0xF6EFDD);
            }

            Board(-0.75f, "WELCOME TO\nLIQUID ASSETS", "BEANS SOURCED\nFROM A GUY\n\nFRIDAYS\nDRINKS AND\nLAYOFFS");
            Board(0.45f, "TODAY'S\nSPECIAL", "YESTERDAY'S\nSPECIAL\n\nREFUNDS IN\nSTORE CREDIT\nSTORE CLOSED");
            Words(h, "TIPS: NOT THE\nINSIDER KIND", new Vector3(-4.05f, 1.34f, 7.50f), 180f, 0.30f, 0.07f, 0x2A2620);

            // Cage lamps over the tables, as in the picture.
            foreach ((float x, float z) in new[] { (-3.6f, 4.4f), (3.6f, 4.4f), (-3.6f, 1.6f), (3.6f, 1.6f) })
            {
                Put("BirdcageLamp", x, CeilingY - 0.01f, z, 0f, 0.72f);
            }

            foreach (float e in new[] { -1f, 1f })
            {
                Put("Banquette", e * 6.55f, 0f, 3.55f, -e * 90f, 0.95f, true);
            }
        }

        private static void FurnishLobby(Transform h)
        {
            void Put(string model, float x, float z, float yaw, bool solid = false, float scale = 1f) => Prop(h, "Cafe/LIV_" + model, x, 0f, z, yaw, scale, solid);
            foreach (float e in new[] { -1f, 1f })
            {
                Put("StoneColumn", e * 3.3f, -0.55f, 0f, true, 0.99f);
                Put("NewspaperRack", e * 6.65f, 1.45f, -e * 90f, true, 0.9f);
                Prop(h, "Loft/LIV_TallPlant", e * 6.45f, 0f, -8.55f, 0f, 0.95f, true);
            }

            Put("RopePosts", 0f, -7.9f, 0f, true);

            // An island of seats in the middle, back to back around the greenery.
            Cube(h, "IslandRugEdge", new Vector3(0f, 0.005f, -4.6f), new Vector3(4.6f, 0.010f, 3.4f), Mat("STY_Rug4A3626", 0x4A3626, 0.02f));
            Cube(h, "IslandRug", new Vector3(0f, 0.008f, -4.6f), new Vector3(4.3f, 0.010f, 3.1f), Mat("STY_Rug8A7A58", 0x8A7A58, 0.02f));
            Prop(h, "Loft/LIV_PlanterBox", 0f, 0f, -4.6f, 0f, 1.05f, true);
            Put("Banquette", 0f, -4.08f, 0f, true, 0.9f);
            Put("Banquette", 0f, -5.12f, 180f, true, 0.9f);
            foreach (float e in new[] { -1f, 1f })
            {
                // Two more small tables between the cafe and the doors.
                Place(h, "Shared/SHD_CoffeeMug", new Vector3(e * 3.45f, 0.755f, 4.3f), 30f);
                Place(h, "Shared/SHD_CoffeeMug", new Vector3(e * 3.75f, 0.755f, 1.7f), 200f);
            }
            Prop(h, "Loft/LIV_PlanterBox", 0f, 0f, -9.55f, 0f, 1f, true);
            Put("Luggage", 3.1f, -8.9f, 20f, true);
            Put("CupBasket", -3.75f, -9.5f, 0f, true, 0.9f);
            Sign(h, "EXECUTIVE QUEUE. EVERYBODY ELSE: SAME QUEUE.", new Vector3(0f, 1.55f, -9.86f), 0f, 1.5f, 0.15f, Mat("STY_SignPlate", 0x2E3136, 0.25f), StylePalette.Rgb(0xF2EAD6));
            Poster(h, "MIND THE GAP", "BETWEEN YOUR PAY\nAND HIS", -4.1f, 1.75f, -9.865f, 0f, 0x1D2F5E, 0xF2EAD6);
            Poster(h, "LOST\nAND FOUND", "ONE CONSCIENCE\nHARDLY USED", 4.1f, 1.75f, -9.865f, 0f, 0xE9E1CE, 0x6E1F28);
        }

        // ------------------------------------------------------------------
        // Plant room and corridor
        // ------------------------------------------------------------------

        private static void FurnishPlantRoom(Transform h)
        {
            void Put(string model, float x, float z, float yaw, float y = 0f, bool solid = true, float scale = 1f) => Prop(h, "Plant/LIV_" + model, x, y, z, yaw, scale, solid);
            Put("Boiler", -4.35f, 19.45f, 180f);
            Put("GreenTank", -3.2f, 19.5f, 180f);
            Put("PipeManifold", -1.15f, 19.87f, 180f);
            Put("WaterHeater", 0.95f, 19.42f, 180f);
            Put("WaterHeater", 1.95f, 19.42f, 180f);
            Put("AirHandler", 4.3f, 14.65f, 0f);
            Put("UtilitySink", -4.3f, 14.5f, 0f);
            Put("ControlBoxes", -4.87f, 18.35f, 90f, 1.6f, false);
            Put("MopBucket", -3.35f, 14.55f, 70f);
            Put("StepLadder", 2.9f, 14.6f, 90f);

            // A tidy ceiling, because somebody down here cares.
            Shape tiles = new Shape();
            Shape grid = new Shape();
            Shape lights = new Shape();
            for (int c = 0; c < 10; c++)
            {
                for (int r = 0; r < 6; r++)
                {
                    bool lit = (c is 2 or 7) && (r is 1 or 4);
                    (lit ? lights : tiles).DownQuad(new Vector3(-4.5f + c, 3.02f, 14.5f + r), 0.98f, 0.98f);
                }
            }

            for (int c = 0; c <= 10; c++)
            {
                grid.Box(new Vector3(-5f + c, 3.014f, 17f), new Vector3(0.035f, 0.02f, 6f));
            }

            for (int r = 0; r <= 6; r++)
            {
                grid.Box(new Vector3(0f, 3.014f, 14f + r), new Vector3(10f, 0.02f, 0.035f));
            }

            tiles.Create(h, "Tiles", Mat("STY_PlantCeiling", 0xC9C9C6, 0.05f));
            grid.Create(h, "Grid", Mat("STY_PlantGrid", 0x9DA0A2, 0.20f));
            lights.Create(h, "Lights", Mat("STY_CeilingLight", 0xFFF6E2, 0.05f, 0xFFEFD0, 1.55f));
            Shape base_ = new Shape();
            foreach (float e in new[] { -1f, 1f })
            {
                base_.Box(new Vector3(e * 4.86f, 0.10f, 17f), new Vector3(0.03f, 0.20f, 5.8f));
            }

            base_.Box(new Vector3(0f, 0.10f, 19.86f), new Vector3(9.7f, 0.20f, 0.03f));
            base_.Create(h, "Skirting", Mat("STY_PlantTrim", 0x34383D, 0.20f));
            Sign(h, "IF IT HISSES, IT IS NORMAL", new Vector3(-3.3f, 2.3f, 19.86f), 180f, 1.3f, 0.17f, Mat("STY_SignYellow", 0xD9A62A, 0.20f), StylePalette.Rgb(0x2A2620));
            Sign(h, "IF IT STOPS HISSING, RUN", new Vector3(1.9f, 2.62f, 19.20f), 180f, 1.3f, 0.17f, Mat("STY_SignYellow", 0xD9A62A, 0.20f), StylePalette.Rgb(0x2A2620));
        }

        private static void FurnishCorridor(Transform h)
        {
            void Put(string model, float x, float z, float yaw, float y = 0f, bool solid = true, float scale = 1f) => Prop(h, "Plant/LIV_" + model, x, y, z, yaw, scale, solid);
            foreach (float e in new[] { -1f, 1f })
            {
                Put("FireHose", e * 9f, 13.87f, 180f, 1.35f, false);
                Put("TrashBags", e * 25.9f, 13.1f, e * 20f);
                Put("CableReel", e * 19.2f, 13.45f, 70f);
                Put("HandTruck", e * 21.0f, 13.5f, 180f);
                Put("MopBucket", e * 11.2f, 13.5f, 200f);
                Put("StepLadder", e * 7.4f, 13.5f, 90f);
                Prop(h, "Office/LIV_BankersBoxes", e * 17.2f, 0f, 13.6f, 180f, 1f, true);
            }

            // Painted to shoulder height, and scuffed since.
            Shape paint = new Shape();
            foreach (float e in new[] { -1f, 1f })
            {
                paint.Box(new Vector3(e * 14.05f, 0.6f, 13.868f), new Vector3(25.8f, 1.2f, 0.012f));
            }

            paint.Create(h, "CorridorPaint", Mat("STY_CorridorPaint", 0x4E6B62, 0.18f));
            Sign(h, "THIS CORRIDOR DOES NOT EXIST. HR", new Vector3(-12.8f, 1.9f, 13.86f), 180f, 1.7f, 0.18f, Mat("STY_PriceTag", 0xF4E9C4, 0.02f), StylePalette.Rgb(0x2A2620));
            Sign(h, "SMILE, YOU'RE ON MY LUNCH BREAK. SECURITY", new Vector3(12.8f, 1.9f, 13.86f), 180f, 1.9f, 0.18f, Mat("STY_PriceTag", 0xF4E9C4, 0.02f), StylePalette.Rgb(0x2A2620));
        }

        // ------------------------------------------------------------------
        // The street
        // ------------------------------------------------------------------

        private const float StreetY = -39.4f;

        private static void BuildStreet(Transform street)
        {
            // Things to see from every window stay on: the ground far below, and feet for the towers.
            Transform far = Child(street, "City");
            Shape land = new Shape();
            land.UpQuad(new Vector3(0f, StreetY - 0.15f, 0f), 640f, 640f);
            land.Create(far, "Land", Mat("STY_CityGround", 0x77716A, 0.02f));
            Shape feet = new Shape();
            Transform sky = Object.FindObjectsByType<Transform>().First(t => t.name == "NYCSkylineBackdrop");
            foreach (Transform tower in sky)
            {
                Renderer[] parts = tower.GetComponentsInChildren<Renderer>();
                if (parts.Length == 0)
                {
                    continue;
                }

                Renderer low = parts.OrderBy(r => r.bounds.min.y).First();
                Bounds b = low.bounds;
                if (b.min.y > StreetY + 1f && b.size.x > 2f)
                {
                    feet.Box(new Vector3(b.center.x, (b.min.y + 1f + StreetY) * 0.5f, b.center.z), new Vector3(b.size.x + 1.2f, b.min.y + 1f - StreetY, b.size.z + 1.2f));
                }
            }

            feet.Create(far, "TowerFeet", Mat("STY_TowerFeet", 0x8D867C, 0.05f));

            GameObject view = new GameObject("BackStreet");
            view.transform.SetParent(street, false);
            Transform v = view.transform;
            Transform Out(string model, float x, float y, float z, float yaw, float scale = 1f) => Prop(v, "Street/OUT_" + model, x, y, z, yaw, scale);

            // Our own back wall, all the way down.
            foreach (float e in new[] { -1f, 1f })
            {
                Out("BrickBlock", e * 34.1f, StreetY, 10.04f, 0f);
                foreach (float x in new[] { 6.72f, 20.16f })
                {
                    Transform block = Out("BrickBlock", e * x, StreetY, 14.05f, 0f);
                    block.localScale = new Vector3(0.96f, 1f, 1f);
                }
            }

            Shape brick = new Shape();
            foreach (float e in new[] { -1f, 1f })
            {
                brick.Box(new Vector3(e * 16f, 1.95f, 14.16f), new Vector3(22.2f, 4.5f, 0.04f));
                brick.Box(new Vector3(e * 5.16f, 1.95f, 17.1f), new Vector3(0.04f, 4.5f, 6.1f));
                brick.Box(new Vector3(e * 17.4f, 5.6f, -1.78f), new Vector3(35f, 3.6f, 0.04f));
                brick.Box(new Vector3(e * 34.78f, 5.6f, 4.1f), new Vector3(0.04f, 3.6f, 12f));
            }

            brick.Box(new Vector3(0f, 1.95f, 20.16f), new Vector3(10.4f, 4.5f, 0.04f));
            brick.Create(v, "OuterBrick", Surface("STY_BrickOutside", "Brick", 0xA5604A, 0.03f, 0.67f));
            Shape coping = new Shape();
            coping.Box(new Vector3(0f, 4.12f, 14.1f), new Vector3(54.4f, 0.30f, 0.34f));
            coping.Box(new Vector3(0f, 4.12f, 20.1f), new Vector3(10.7f, 0.30f, 0.34f));
            coping.Box(new Vector3(0f, 7.3f, -1.85f), new Vector3(70f, 0.30f, 0.40f));
            coping.Create(v, "Coping", StylePalette.Get("MAT_LIV_Limestone"));
            Shape roof = new Shape();
            roof.UpQuad(new Vector3(0f, 4.03f, 4.1f), 69.6f, 12f);
            roof.UpQuad(new Vector3(0f, 4.03f, 12.1f), 54.2f, 4f);
            roof.UpQuad(new Vector3(0f, 4.03f, 17f), 10.2f, 6.2f);
            roof.Create(v, "RoofGravel", Surface("STY_RoofGravel", "Epoxy", 0x8C877E, 0.02f, 0.5f));
            foreach (float e in new[] { -1f, 1f })
            {
                Out("WaterTower", e * 25f, 4.03f, 4f, 15f, 0.9f);
                Out("RoofStuff", e * 15f, 4.03f, 5f, 180f);
            }

            // The road.
            Shape road = new Shape();
            road.UpQuad(new Vector3(0f, StreetY + 0.02f, 25f), 230f, 11f);
            road.Create(v, "Road", Surface("STY_Road", "Asphalt", 0x5C5C5E, 0.06f, 0.25f));
            Shape walk = new Shape();
            walk.Box(new Vector3(0f, StreetY + 0.08f, 16.7f), new Vector3(230f, 0.2f, 5.6f));
            walk.Box(new Vector3(0f, StreetY + 0.08f, 32.6f), new Vector3(230f, 0.2f, 4.2f));
            walk.Create(v, "Sidewalks", Surface("STY_Sidewalk", "Concrete", 0xB9B4A9, 0.05f, 0.5f));
            Shape lines = new Shape();
            for (float x = -110f; x < 110f; x += 5f)
            {
                lines.UpQuad(new Vector3(x, StreetY + 0.04f, 25f), 2.6f, 0.18f);
            }

            for (int i = 0; i < 8; i++)
            {
                lines.UpQuad(new Vector3(-3.5f + i, StreetY + 0.04f, 20.9f + 4.1f), 0.5f, 9.4f);
            }

            lines.Create(v, "RoadLines", StylePalette.Get("MAT_STA_White"));

            // Across the street, and a taller row behind it. Low roofs right opposite the fire escapes leave room for the sky.
            float at = -88f;
            (string model, float wide, float tall)[] row =
            {
                ("GreyBlock", 16f, 48.6f), ("BrownBlock", 11f, 35.8f), ("TanBlock", 12f, 29.4f), ("BrickBlock", 14f, 39f), ("TanBlock", 12f, 29.4f), ("BrownBlock", 11f, 35.8f), ("GreyBlock", 16f, 48.6f),
                ("BrickBlock", 14f, 39f), ("BrownBlock", 11f, 35.8f), ("TanBlock", 12f, 29.4f), ("BrickBlock", 14f, 39f), ("TanBlock", 12f, 29.4f), ("GreyBlock", 16f, 48.6f)
            };
            for (int i = 0; i < row.Length; i++)
            {
                float x = at + row[i].wide * 0.5f;
                at += row[i].wide + 0.25f + (i == 6 ? 7f : 0f);
                Out(row[i].model, x, StreetY, 34.7f, 180f);
                float top = StreetY + row[i].tall;
                Out(i % 2 == 0 ? "RoofStuff" : "WaterTower", x + (i % 3 - 1) * 2f, top, 40f, i * 40f);
                if (i % 2 == 1)
                {
                    Out("RoofStuff", x - 1f, top, 41.5f, 90f, 0.7f);
                }
            }

            at = -104f;
            (string model, float wide, float scale)[] back =
            {
                ("GlassBlock", 20f, 0.95f), ("BrownBlock", 15f, 1.35f), ("GreyBlock", 20f, 1.2f), ("BrickBlock", 19f, 1.3f), ("GlassBlock", 22f, 1.1f), ("TanBlock", 17f, 1.35f), ("GreyBlock", 20f, 1.25f),
                ("GlassBlock", 20f, 1.0f), ("BrickBlock", 19f, 1.3f), ("GreyBlock", 21f, 1.3f), ("BrownBlock", 16f, 1.45f)
            };
            foreach ((string model, float wide, float scale) in back)
            {
                Out(model, at + wide * 0.5f, StreetY, 62f, 180f, scale);
                at += wide + 0.8f;
            }

            // Somebody paid for these.
            void Advert(float x, float y, float z, string big, string small, int paper, int ink)
            {
                Out("Billboard", x, y, z, 180f);
                Cube(v, "Advert", new Vector3(x, y + 4.4f, z - 0.15f), new Vector3(8.9f, 3.9f, 0.01f), Mat($"STY_Poster{paper:X6}", paper, 0.10f));
                Words(v, big, new Vector3(x, y + 5.05f, z - 0.17f), 180f, 8.0f, 1.5f, ink);
                Words(v, small, new Vector3(x, y + 3.35f, z - 0.17f), 180f, 7.4f, 0.55f, ink);
            }

            Advert(-37.4f, StreetY + 29.4f, 36.6f, "FEELING POOR?", "JUST HAVE MORE MONEY. CALL 555-0100", 0xE0B03A, 0x1D2F5E);
            Advert(40.4f, StreetY + 39f, 36.6f, "LIQUID ASSETS", "NOW WITH 40% MORE CUP", 0x17191A, 0xF6EFDD);
            Advert(2.6f, StreetY + 48.6f, 36.8f, "SUED? SUE BACK.", "BARRY & SONS & EX-SONS, ATTORNEYS", 0x8E2F2C, 0xF6EFDD);

            // Down on the pavement.
            for (float x = -96f; x < 100f; x += 12f)
            {
                Out("StreetTree", x, StreetY + 0.15f, 31.6f, x * 7f, 1.1f);
                Out("StreetTree", x + 6f, StreetY + 0.15f, 18.3f, x * 3f, 1.0f);
                Out("StreetLamp", x + 3f, StreetY + 0.15f, 18.9f, 180f);
            }

            foreach (float e in new[] { -1f, 1f })
            {
                Out("Dumpster", e * 31f, StreetY + 0.15f, 15.6f, 0f);
                Out("Dumpster", e * 44f, StreetY + 0.15f, 15.8f, 8f);
                Out("Clothesline", e * 37f, -13f, 24.5f, 82f, 1.9f);
            }

            string[] parked = { "CarBlue", "Taxi", "CarGrey", "Van", "CarGrey", "CarBlue" };
            for (int i = 0; i < 26; i++)
            {
                if (i % 5 != 3)
                {
                    Out(parked[i % parked.Length], -92f + i * 7.3f, StreetY + 0.03f, i % 2 == 0 ? 20.6f : 29.4f, i % 2 == 0 ? 90f : 270f);
                }
            }

            foreach (Transform t in v.GetComponentsInChildren<Transform>())
            {
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
            }

            // Everything that moves.
            StreetLife life = street.gameObject.AddComponent<StreetLife>();
            life.view = view;
            List<Transform> cars = new List<Transform>();
            List<float> speeds = new List<float>();
            string[] driving = { "Taxi", "CarGrey", "Taxi", "Van", "CarBlue", "Taxi", "CarGrey", "Van" };
            for (int i = 0; i < driving.Length; i++)
            {
                bool east = i % 2 == 0;
                cars.Add(Out(driving[i], -90f + i * 24f, StreetY + 0.03f, east ? 23.3f : 26.7f, east ? 90f : 270f));
                speeds.Add((east ? 1f : -1f) * (east ? 7.5f : 6.2f));
            }

            List<Transform> clouds = new List<Transform>();
            foreach ((float x, float y, float z, float size) in new[] { (-70f, 44f, 105f, 1.3f), (-20f, 52f, 118f, 1.0f), (35f, 46f, 108f, 1.5f), (80f, 56f, 120f, 1.1f) })
            {
                clouds.Add(Out("Cloud", x, y, z, 0f, size));
            }

            List<Transform> pigeons = new List<Transform>();
            foreach (float e in new[] { -1f, 1f })
            {
                foreach ((float x, float y, float z, float yaw) in new[] { (28.2f, 1.08f, 13.16f, 200f), (28.55f, 1.08f, 13.16f, 160f), (39.9f, 5.08f, 13.16f, 190f), (40.2f, 0.01f, 12.6f, 300f), (28.9f, 0.01f, 12.3f, 70f), (38.0f, 5.08f, 13.16f, 20f) })
                {
                    pigeons.Add(Out("Pigeon", e * x, y, z, yaw));
                }
            }

            life.cars = cars.ToArray();
            life.speeds = speeds.ToArray();
            life.clouds = clouds.ToArray();
            life.pigeons = pigeons.ToArray();
            foreach (Renderer r in street.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
            }

            // Where people come out to not work.
            Transform smoke = Child(street, "SmokersCorner");
            foreach (float e in new[] { -1f, 1f })
            {
                Prop(smoke, "Cafe/LIV_FoldingChair", e * 40.5f, 0f, 12.75f, e * -130f);
                Prop(smoke, "Office/LIV_DeadPlant", e * 40.85f, 0f, 11.5f, 0f);
                Prop(smoke, "Plant/LIV_TrashBags", e * 29.2f, 0f, 12.85f, 30f, 0.8f);
                Prop(smoke, "Loft/LIV_TallPlant", e * 36.9f, UpY, 12.8f, 0f, 0.6f);
                Sign(smoke, "NO SMOKING. NO JUMPING. NO PIGEONS.", new Vector3(e * 33.5f, 1.75f, 10.14f), 0f, 1.7f, 0.20f, Mat("STY_SignYellow", 0xD9A62A, 0.20f), StylePalette.Rgb(0x2A2620));
            }
        }
    }
}
#endif
