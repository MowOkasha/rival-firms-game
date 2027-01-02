#if UNITY_EDITOR
using System.Linq;
using Mirror;
using UnityEditor;
using UnityEngine;

namespace RivalFirms.Editor
{
    /// <summary>Things people use: the Boss's tool closet, the lobby vending machines, bins that burn and the podium screens.</summary>
    public static partial class StylePassBuilder
    {
        private static readonly (ItemType item, int price)[] ClosetStock =
        {
            (ItemType.SpyCamera, 1500), (ItemType.FakeEmailUsb, 1500), (ItemType.CoffeeSpiker, 500),
            (ItemType.NightVision, 1200), (ItemType.WireCutters, 2000), (ItemType.BonkMallet, 2500), (ItemType.Lighter, 300), (ItemType.Flashlight, 200), (ItemType.Taser, 1500)
        };

        private static readonly (ItemType item, int price)[] VendingStock =
        {
            (ItemType.Cigarettes, 250), (ItemType.Lighter, 300), (ItemType.Wrench, 500),
            (ItemType.CoffeeSpiker, 1000), (ItemType.TempDisguiseBadge, 1500), (ItemType.WireCutters, 2000)
        };

        private static void BuildProps()
        {
            Transform holder = Child(_root, "Props");
            foreach (Transform old in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).Where(t => t.name.StartsWith("SaboteurKitLocker", System.StringComparison.Ordinal) || t.name == "Label_SaboteurLocker" || t.name == "CSN_SaboteurLocker" || t.name == "JMK_SaboteurLocker").ToArray())
            {
                // Deleted, not hidden: a game that starts switches every networked object back on.
                Object.DestroyImmediate(old.gameObject);
            }

            foreach (int s in new[] { -1, 1 })
            {
                FirmId firm = s < 0 ? FirmId.FirmA : FirmId.FirmB;
                BuildCloset(Child(holder, "ToolCloset_" + firm), firm, new Vector3(s * (22.3f + Grow), 0f, -2.14f));
                BuildVending(Child(holder, "Vending_" + firm), new Vector3(s * 6.46f, 0f, 6.1f), s < 0 ? 90f : 270f);
                // Only ever in the corner of a room: trading floor twice, Research, Accounts, breakroom, Archive, Lounge, Boss, printer.
                foreach (Vector3 at in new[]
                {
                    new Vector3(7.40f, 0f, -9.60f), new Vector3(18.60f, 0f, -9.60f), new Vector3(19.40f, 0f, -3.40f), new Vector3(24.60f, 0f, 1.40f), new Vector3(13.60f, 0f, 9.60f),
                    new Vector3(30.60f, 0f, 3.60f), new Vector3(27.40f, 0f, 9.60f), new Vector3(40.60f, 0f, -9.60f), new Vector3(40.60f, 0f, 3.60f)
                })
                {
                    BuildBin(holder, firm, new Vector3(at.x * s, 0f, at.z));
                }

                BuildPodiumScreen(holder, firm, s * 14f);
                BuildCupboard(holder, firm, new Vector3(s * 22.3f, 0f, 9.45f), 180f);
                BuildCupboard(holder, firm, new Vector3(s * 23.9f, 0f, -2.45f), 0f);
                BuildCupboard(holder, firm, new Vector3(s * 14.5f, 0f, 13.45f), 180f);
                BuildCupboard(holder, firm, new Vector3(s * 35f, 0f, 9.45f), 180f);
            }

            foreach (Vector3 at in new[] { new Vector3(6.60f, 0f, -9.60f), new Vector3(-6.60f, 0f, -9.60f), new Vector3(6.60f, 0f, 9.60f) })
            {
                BuildBin(holder, FirmId.None, at);
            }
        }

        /// <summary>A tall open closet against the back wall of the Boss's office. Faces south.</summary>
        private static void BuildCloset(Transform closet, FirmId firm, Vector3 at)
        {
            const float width = 3.3f;
            const float depth = 0.52f;
            const float height = 2.16f;
            closet.SetPositionAndRotation(at, Quaternion.Euler(0f, 180f, 0f));
            bool jk = firm == FirmId.FirmA;
            Material wood = Mat(jk ? "STY_ClosetWood" : "STY_ClosetWhite", jk ? 0x7A4A28 : 0xD9DBDD, 0.15f);
            Material inside = Mat("STY_ClosetInside", 0x2A2620, 0.05f);
            Material trim = StylePalette.Get("MAT_STA_Trim");

            // Local +Z points into the room.
            Solid(closet, "Back", new Vector3(0f, height * 0.5f, 0.03f), new Vector3(width, height, 0.05f), inside);
            Solid(closet, "Base", new Vector3(0f, 0.34f, depth * 0.5f), new Vector3(width, 0.68f, depth), wood);
            Solid(closet, "Top", new Vector3(0f, height, depth * 0.5f), new Vector3(width + 0.08f, 0.08f, depth + 0.04f), wood);
            foreach (float x in new[] { -width * 0.5f, width * 0.5f })
            {
                Solid(closet, "Side", new Vector3(x, height * 0.5f, depth * 0.5f), new Vector3(0.07f, height, depth), wood);
            }

            Cube(closet, "Shelf", new Vector3(0f, 1.36f, depth * 0.5f), new Vector3(width, 0.05f, depth - 0.06f), wood);
            int columns = (ClosetStock.Length + 1) / 2;
            float wide = width / columns;
            for (float x = -width * 0.5f + wide; x < width * 0.5f - 0.1f; x += wide)
            {
                Cube(closet, "Divider", new Vector3(x, 1.40f, depth * 0.45f), new Vector3(0.035f, 1.44f, depth - 0.14f), wood);
                Cube(closet, "DoorGap", new Vector3(x, 0.34f, depth + 0.002f), new Vector3(0.02f, 0.58f, 0.01f), trim);
            }

            for (int i = 0; i < ClosetStock.Length; i++)
            {
                // Left to right as you look at it.
                float x = width * 0.5f - wide * (i % columns + 0.5f);
                float floor = i < columns ? 1.385f : 0.68f;
                Shelf(closet, firm, ClosetStock[i].item, ClosetStock[i].price, 1, new Vector3(x, floor, depth * 0.52f), new Vector3(wide - 0.08f, 0.62f, depth * 0.75f), 2.3f, new Vector3(0f, -0.005f, depth * 0.5f));
            }

            Sign(closet.parent, "TOOL CLOSET", new Vector3(at.x, 2.46f, at.z - 0.02f), 180f, 1.3f, 0.19f, Mat(jk ? "STY_SignNavy" : "STY_SignWine", jk ? 0x1D2F5E : 0x6E1F28, 0.25f), StylePalette.Rgb(0xF2EAD6));
        }

        private static void BuildVending(Transform machine, Vector3 at, float yaw)
        {
            machine.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            Material body = Mat("STY_VendingBody", 0xB3262C, 0.35f);
            Material dark = Mat("STY_VendingInside", 0x17181B, 0.10f);
            Material glow = Mat("STY_VendingGlow", 0xFFF3D6, 0.1f, 0xFFE9BE, 1.2f);
            Solid(machine, "Body", new Vector3(0f, 0.97f, 0f), new Vector3(1.24f, 1.94f, 0.66f), body);
            Cube(machine, "Window", new Vector3(0f, 1.14f, 0.325f), new Vector3(1.10f, 1.24f, 0.03f), dark);
            Cube(machine, "Header", new Vector3(0f, 1.845f, 0.335f), new Vector3(1.10f, 0.14f, 0.02f), glow);
            Text(machine, "YOUR MONEY. YOUR PROBLEM.", new Vector3(0f, 1.845f, 0.348f), Quaternion.Euler(0f, 180f, 0f), 1.0f, 0.085f, StylePalette.Rgb(0x8A1F2B));
            Cube(machine, "Slot", new Vector3(0f, 0.30f, 0.335f), new Vector3(0.72f, 0.18f, 0.02f), dark);
            for (int i = 0; i < VendingStock.Length; i++)
            {
                float x = (i % 2 == 0 ? 1f : -1f) * 0.27f;
                float y = 1.40f - i / 2 * 0.40f;
                Cube(machine, "Ledge", new Vector3(x, y - 0.015f, 0.39f), new Vector3(0.50f, 0.02f, 0.12f), body);
                Shelf(machine, FirmId.None, VendingStock[i].item, VendingStock[i].price, 2, new Vector3(x, y, 0.40f), new Vector3(0.50f, 0.36f, 0.14f), 1.6f, new Vector3(0f, -0.05f, 0.06f));
            }
        }

        private static void Shelf(Transform parent, FirmId firm, ItemType item, int price, int stock, Vector3 floor, Vector3 cell, float scale, Vector3 tag)
        {
            Transform spot = Child(parent, $"Shelf_{item}");
            spot.localPosition = floor;
            BoxCollider box = spot.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, cell.y * 0.5f, 0f);
            box.size = cell;
            spot.gameObject.AddComponent<NetworkIdentity>();
            ToolShelfItem shelf = spot.gameObject.AddComponent<ToolShelfItem>();
            shelf.ownerFirm = firm;
            shelf.item = item;
            shelf.price = price;
            shelf.stockPerDay = stock;
            shelf.left = stock;

            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Resources/Items/{item}.prefab"), spot);
            model.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            model.transform.localScale = Vector3.one * scale;
            Bounds size = model.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
            float fit = Mathf.Min(1f, (cell.x - 0.06f) / Mathf.Max(0.01f, Mathf.Max(size.size.x, size.size.z)), (cell.y - 0.06f) / Mathf.Max(0.01f, size.size.y));
            model.transform.localScale *= fit;
            size = model.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
            model.transform.position += spot.position - new Vector3(size.center.x, size.min.y, size.center.z);
            shelf.display = model;

            Transform label = Child(spot, "PriceTag");
            label.localPosition = tag;
            Cube(label, "Card", Vector3.zero, new Vector3(Mathf.Min(0.44f, cell.x), 0.085f, 0.012f), Mat("STY_PriceTag", 0xF4E9C4, 0.02f));
            Text(label, $"${price:N0}", new Vector3(0f, 0f, 0.008f), Quaternion.Euler(0f, 180f, 0f), 0.4f, 0.06f, StylePalette.Rgb(0x2A2620));
        }

        private static void BuildBin(Transform holder, FirmId firm, Vector3 at)
        {
            Transform bin = Child(holder, "Bin_" + firm);
            bin.position = at;
            Place(bin, "Shared/STA_OfficeBin", at, 0f);
            BoxCollider box = bin.gameObject.AddComponent<BoxCollider>();
            box.center = Vector3.up * 0.22f;
            box.size = new Vector3(0.36f, 0.44f, 0.36f);
            bin.gameObject.AddComponent<NetworkIdentity>();
            bin.gameObject.AddComponent<BinInteractable>().ownerFirm = firm;
        }

        /// <summary>A two-door supply cupboard. Local +Z is the front.</summary>
        private static void BuildCupboard(Transform holder, FirmId firm, Vector3 at, float yaw)
        {
            Transform cupboard = Child(holder, "SupplyCupboard_" + firm);
            cupboard.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            Material body = Mat("STY_CupboardBody", 0x5F6B66, 0.25f);
            Material door = Mat("STY_CupboardDoor", 0x74827B, 0.30f);
            Material trim = StylePalette.Get("MAT_STA_Trim");
            Cube(cupboard, "Body", new Vector3(0f, 1.03f, -0.02f), new Vector3(1.10f, 2.06f, 0.74f), body);
            foreach (float side in new[] { -1f, 1f })
            {
                Cube(cupboard, "Door", new Vector3(side * 0.265f, 1.03f, 0.362f), new Vector3(0.50f, 1.92f, 0.03f), door);
                Cube(cupboard, "Handle", new Vector3(side * 0.06f, 1.05f, 0.395f), new Vector3(0.025f, 0.24f, 0.03f), trim);
                for (int i = 0; i < 4; i++)
                {
                    Cube(cupboard, "Vent", new Vector3(side * 0.265f, 1.72f - i * 0.055f, 0.379f), new Vector3(0.30f, 0.018f, 0.006f), trim);
                }
            }

            Sign(cupboard.parent, "SUPPLIES", at + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 2.22f, -0.28f), yaw, 0.9f, 0.16f, Mat("STY_SignPlate", 0x2E3136, 0.25f), StylePalette.Rgb(0xF2EAD6));
            BoxCollider box = cupboard.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 1.03f, 0f);
            box.size = new Vector3(1.12f, 2.06f, 0.78f);
            cupboard.gameObject.AddComponent<NetworkIdentity>();
            cupboard.gameObject.AddComponent<HidingSpot>().ownerFirm = firm;
        }

        /// <summary>The presenter has the big TV behind them, so the podium gets its own small one.</summary>
        private static void BuildPodiumScreen(Transform holder, FirmId firm, float roomX)
        {
            Transform screen = Child(holder, "PodiumScreen_" + firm);
            Quaternion facing = Quaternion.Euler(0f, 28f, 0f);
            screen.SetPositionAndRotation(new Vector3(roomX - 2.75f, 0f, -16.55f) + facing * new Vector3(0f, 1.27f, -0.13f), facing * Quaternion.Euler(28f, 0f, 0f));
            Cube(screen, "Frame", new Vector3(0f, 0f, 0.022f), new Vector3(0.70f, 0.42f, 0.03f), StylePalette.Get("MAT_STA_Trim"));
            GameObject glass = GameObject.CreatePrimitive(PrimitiveType.Quad);
            glass.name = "PodiumGlass";
            Object.DestroyImmediate(glass.GetComponent<Collider>());
            glass.transform.SetParent(screen, false);
            glass.transform.localScale = new Vector3(0.66f, 0.371f, 1f);
            Renderer renderer = glass.GetComponent<Renderer>();
            renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Overhaul/MAT_OH_LiveMonitorScreen.mat");
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            MeetingTv tv = glass.AddComponent<MeetingTv>();
            tv.ownerFirm = firm;
            tv.glass = renderer;
        }

        private static void SaveItem(GameObject root, ItemType item)
        {
            PrefabUtility.SaveAsPrefabAsset(root, $"Assets/Resources/Items/{item}.prefab");
            Object.DestroyImmediate(root);
        }

        private static GameObject Tube(Transform parent, string name, Vector3 at, float radius, float length, Material material)
        {
            GameObject tube = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            tube.name = name;
            Object.DestroyImmediate(tube.GetComponent<Collider>());
            tube.transform.SetParent(parent, false);
            tube.transform.localPosition = at;
            tube.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            tube.transform.localScale = new Vector3(radius * 2f, length * 0.5f, radius * 2f);
            tube.GetComponent<Renderer>().sharedMaterial = material;
            return tube;
        }

        /// <summary>Goggles and a flashlight. Both point along +Z.</summary>
        private static void BuildGadgetPrefabs()
        {
            Material black = Mat("STY_GadgetBlack", 0x1F2226, 0.35f);
            Material grey = Mat("STY_GadgetGrey", 0x4B5157, 0.30f);
            Material strap = Mat("STY_GadgetStrap", 0x56603A, 0.05f);
            Material green = Mat("STY_GadgetGreen", 0x6BE07A, 0.60f, 0x46F060, 1.6f);
            Material glass = Mat("STY_GadgetGlass", 0xFFF1C2, 0.60f, 0xFFE9A8, 0.9f);

            GameObject goggles = new GameObject("NightVision");
            Transform g = Child(goggles.transform, "Model");
            Cube(g, "Bridge", new Vector3(0f, 0f, 0f), new Vector3(0.155f, 0.055f, 0.045f), black);
            Cube(g, "Battery", new Vector3(0f, 0.042f, -0.002f), new Vector3(0.060f, 0.034f, 0.040f), grey);
            foreach (float side in new[] { -1f, 1f })
            {
                Tube(g, "Barrel", new Vector3(side * 0.043f, -0.004f, 0.050f), 0.031f, 0.085f, grey);
                Tube(g, "Ring", new Vector3(side * 0.043f, -0.004f, 0.088f), 0.035f, 0.014f, black);
                Tube(g, "Lens", new Vector3(side * 0.043f, -0.004f, 0.096f), 0.026f, 0.006f, green);
                Cube(g, "Strap", new Vector3(side * 0.088f, 0.004f, -0.020f), new Vector3(0.022f, 0.030f, 0.070f), strap);
            }

            SaveItem(goggles, ItemType.NightVision);

            GameObject torch = new GameObject("Flashlight");
            Transform t = Child(torch.transform, "Model");
            Tube(t, "Body", new Vector3(0f, 0f, -0.020f), 0.019f, 0.150f, black);
            Tube(t, "Grip", new Vector3(0f, 0f, -0.045f), 0.021f, 0.060f, grey);
            Tube(t, "Head", new Vector3(0f, 0f, 0.075f), 0.030f, 0.050f, black);
            Tube(t, "Glass", new Vector3(0f, 0f, 0.101f), 0.026f, 0.004f, glass);
            Cube(t, "Button", new Vector3(0f, 0.022f, 0.015f), new Vector3(0.012f, 0.008f, 0.022f), Mat("STY_CigPack", 0xB3262C, 0.15f));
            SaveItem(torch, ItemType.Flashlight);

            Material warn = Mat("STY_TaserYellow", 0xF2C318, 0.30f);
            Material spark = Mat("STY_TaserSpark", 0x9FE4FF, 0.50f, 0x6FD0FF, 1.8f);
            GameObject taser = new GameObject("Taser");
            Transform z = Child(taser.transform, "Model");
            Cube(z, "Body", new Vector3(0f, 0.012f, 0.030f), new Vector3(0.042f, 0.050f, 0.150f), warn);
            Cube(z, "Nose", new Vector3(0f, 0.012f, 0.110f), new Vector3(0.050f, 0.060f, 0.030f), black);
            Cube(z, "Grip", new Vector3(0f, -0.050f, -0.030f), new Vector3(0.036f, 0.090f, 0.046f), black);
            Cube(z, "Trigger", new Vector3(0f, -0.022f, 0.012f), new Vector3(0.012f, 0.028f, 0.012f), grey);
            Cube(z, "Stripe", new Vector3(0f, 0.039f, 0.020f), new Vector3(0.020f, 0.006f, 0.110f), black);
            foreach (float side in new[] { -1f, 1f })
            {
                Cube(z, "Prong", new Vector3(side * 0.014f, 0.012f, 0.130f), new Vector3(0.007f, 0.007f, 0.018f), spark);
            }

            SaveItem(taser, ItemType.Taser);

            foreach (ItemType money in new[] { ItemType.CashJKMorgan, ItemType.CashColdman })
            {
                GameObject bag = new GameObject(money.ToString());
                Transform b = Child(bag.transform, "Model");
                b.localScale = Vector3.one * 0.68f;
                Material canvas = Mat("STY_BagCanvas", 0x5B6B3C, 0.04f);
                Material band = Mat(money == ItemType.CashJKMorgan ? "STY_SignNavy" : "STY_SignWine", money == ItemType.CashJKMorgan ? 0x1D2F5E : 0x6E1F28, 0.25f);
                Material notes = Mat("STY_BankNotes", 0x6FA86B, 0.05f);
                Cube(b, "Bag", new Vector3(0f, 0f, 0f), new Vector3(0.20f, 0.17f, 0.34f), canvas);
                Cube(b, "Band", new Vector3(0f, 0f, 0.07f), new Vector3(0.206f, 0.176f, 0.045f), band);
                Cube(b, "Band", new Vector3(0f, 0f, -0.07f), new Vector3(0.206f, 0.176f, 0.045f), band);
                Cube(b, "Handle", new Vector3(0f, 0.125f, 0f), new Vector3(0.020f, 0.020f, 0.15f), black);
                foreach (float side in new[] { -1f, 1f })
                {
                    Cube(b, "HandleEnd", new Vector3(0f, 0.105f, side * 0.07f), new Vector3(0.020f, 0.045f, 0.020f), black);
                }

                for (int i = 0; i < 4; i++)
                {
                    Cube(b, "Notes", new Vector3(-0.055f + i * 0.036f, 0.096f, (i % 2 == 0 ? 1f : -1f) * 0.115f), new Vector3(0.030f, 0.05f, 0.070f), notes);
                }

                SaveItem(bag, money);
            }
        }

        /// <summary>See-through materials for smoke and water, kept in Resources so a build doesn't leave them out.</summary>
        private static void BuildEffectMaterials()
        {
            const string folder = "Assets/Resources/FX";
            System.IO.Directory.CreateDirectory(folder);
            const string picture = folder + "/Puff.png";
            if (!System.IO.File.Exists(picture))
            {
                const int size = 128;
                Texture2D puff = new Texture2D(size, size, TextureFormat.RGBA32, false);
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x - 63.5f) / 63.5f;
                        float dy = (y - 63.5f) / 63.5f;
                        float lumps = Mathf.PerlinNoise(x * 0.055f + 3f, y * 0.055f + 9f) * 0.6f + Mathf.PerlinNoise(x * 0.13f, y * 0.13f) * 0.4f;
                        float alpha = Mathf.Clamp01(1.15f - Mathf.Sqrt(dx * dx + dy * dy) * (1.55f - lumps * 0.7f));
                        float shade = 0.80f + 0.20f * Mathf.Clamp01(lumps + dy * 0.35f);
                        puff.SetPixel(x, y, new Color(shade, shade, shade, alpha * alpha * (3f - 2f * alpha)));
                    }
                }

                System.IO.File.WriteAllBytes(picture, puff.EncodeToPNG());
                Object.DestroyImmediate(puff);
                AssetDatabase.ImportAsset(picture);
                TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(picture);
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }

            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(picture);
            SeeThrough(folder + "/Smoke.mat", "Universal Render Pipeline/Particles/Simple Lit", texture);
            SeeThrough(folder + "/Water.mat", "Universal Render Pipeline/Particles/Unlit", null);
        }

        private static void SeeThrough(string path, string shader, Texture2D texture)
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = Shader.Find(shader);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", 5f);
            material.SetFloat("_DstBlend", 10f);
            material.SetFloat("_SrcBlendAlpha", 1f);
            material.SetFloat("_DstBlendAlpha", 10f);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_Cull", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = 3000;
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(material);
        }

        private static void BuildCigarettesPrefab()
        {
            GameObject root = new GameObject("Cigarettes");
            Transform model = Child(root.transform, "Model");
            Material white = Mat("STY_CigPaper", 0xF1EEE6, 0.05f);
            Cube(model, "Pack", new Vector3(0f, 0.055f, 0f), new Vector3(0.072f, 0.11f, 0.030f), Mat("STY_CigPack", 0xB3262C, 0.15f));
            Cube(model, "Band", new Vector3(0f, 0.045f, 0f), new Vector3(0.074f, 0.035f, 0.032f), white);
            Cube(model, "Stick1", new Vector3(-0.015f, 0.122f, 0f), new Vector3(0.011f, 0.035f, 0.011f), white);
            Cube(model, "Stick2", new Vector3(0.004f, 0.130f, 0f), new Vector3(0.011f, 0.050f, 0.011f), white);
            PrefabUtility.SaveAsPrefabAsset(root, "Assets/Resources/Items/Cigarettes.prefab");
            Object.DestroyImmediate(root);
        }
    }
}
#endif
