#if UNITY_EDITOR
using System.Linq;
using Mirror;
using UnityEditor;
using UnityEngine;

namespace RivalFirms.Editor
{
    /// <summary>The company shop in each meeting room, and the floor plan for the map in the corner of the screen.</summary>
    public static partial class StylePassBuilder
    {
        private const float ShopTop = 0.96f;
        private const float ShopZ = -13.3f;

        /// <summary>Where the i-th thing stands on the counter. The counter runs along the wall, left to right as you face it.</summary>
        private static Vector3 ShopSpot(float roomX, int i) => new Vector3(roomX - 5.56f, ShopTop, ShopZ - 1.17f + i * 0.78f);

        private static void BuildShop(Transform room, FirmId firm, float roomX)
        {
            bool jk = firm == FirmId.FirmA;
            Transform shop = Child(room, "Shop_" + firm);
            Material wood = Mat(jk ? "STY_ClosetWood" : "STY_ClosetWhite", jk ? 0x7A4A28 : 0xD9DBDD, 0.15f);
            Material back = Mat("STY_ClosetInside", 0x2A2620, 0.05f);
            Material trim = StylePalette.Get("MAT_STA_Trim");
            Material glow = Mat("STY_ShopGlow", 0xFFE3A0, 0.1f, 0xFFC24A, 1.5f);
            float wall = roomX - 5.88f;
            Solid(shop, "Counter", new Vector3(wall + 0.34f, ShopTop * 0.5f, ShopZ), new Vector3(0.66f, ShopTop, 3.3f), wood);
            Cube(shop, "Top", new Vector3(wall + 0.35f, ShopTop - 0.015f, ShopZ), new Vector3(0.74f, 0.05f, 3.38f), trim);
            Cube(shop, "BackBoard", new Vector3(wall + 0.03f, 1.56f, ShopZ), new Vector3(0.05f, 1.24f, 3.3f), back);
            Cube(shop, "Strip", new Vector3(wall + 0.08f, 2.16f, ShopZ), new Vector3(0.09f, 0.05f, 3.3f), glow);
            Light light = Child(shop, "ShopLight").gameObject.AddComponent<Light>();
            light.transform.position = new Vector3(wall + 1.5f, 1.75f, ShopZ);
            light.type = LightType.Point;
            light.range = 3.6f;
            light.intensity = 1.1f;
            light.color = StylePalette.Rgb(0xFFD79A);

            Transform tag = Child(shop, "ShopTag");
            tag.SetPositionAndRotation(new Vector3(wall + 0.72f, 2.52f, ShopZ), Quaternion.Euler(0f, 90f, 0f));
            Material gold = Mat("STY_ShopTag", 0xE0A52C, 0.05f);
            Color ink = StylePalette.Rgb(0x1B1B1B);
            Cube(tag, "Rim", new Vector3(0f, 0f, -0.012f), new Vector3(1.26f, 0.48f, 0.02f), Mat("STY_HazardBlack", 0x1B1B1B, 0.10f));
            Cube(tag, "Board", Vector3.zero, new Vector3(1.20f, 0.42f, 0.02f), gold);
            Text(tag, "SHOP", new Vector3(0f, 0.065f, 0.013f), Quaternion.Euler(0f, 180f, 0f), 1.0f, 0.24f, ink);
            Text(tag, "LOOK AT SOMETHING AND PRESS E", new Vector3(0f, -0.135f, 0.013f), Quaternion.Euler(0f, 180f, 0f), 1.06f, 0.085f, ink);
            Transform pointer = Child(tag, "Pointer");
            pointer.localPosition = new Vector3(0f, -0.24f, 0f);
            pointer.localRotation = Quaternion.Euler(0f, 0f, 45f);
            Cube(pointer, "Tip", Vector3.zero, new Vector3(0.12f, 0.12f, 0.018f), gold);
            tag.gameObject.AddComponent<FloatingTag>();

            BuildUpgrade(shop, firm, ShopSpot(roomX, 0), "firewall", "the Firewall", "Rival hackers start further behind.", 4000, MakeFirewall);
            BuildUpgrade(shop, firm, ShopSpot(roomX, 1), "backdoor_alarm", "the Back Door Alarm", "Warns you when your back door opens.", 3000, MakeAlarm);
            BuildUpgrade(shop, firm, ShopSpot(roomX, 2), "espresso", "the Espresso Machine", "Your breakroom coffee makes people 35% faster.", 2000, MakeEspresso);

            // Hire, fire and the day's numbers.
            Transform files = Child(shop, "StaffFiles");
            files.SetPositionAndRotation(ShopSpot(roomX, 3), Quaternion.Euler(0f, 90f, 0f));
            Material[] covers = { Mat("STY_BinderBlue", 0x34507E, 0.10f), Mat("STY_BinderRed", 0x8C2F33, 0.10f), Mat("STY_BinderCream", 0xD8CCAE, 0.05f) };
            for (int i = 0; i < 3; i++)
            {
                Cube(files, "Binder", new Vector3(-0.15f + i * 0.085f, 0.17f, -0.08f), new Vector3(0.07f, 0.32f, 0.25f), covers[i]);
            }

            Cube(files, "Folder", new Vector3(0.10f, 0.025f, 0.12f), new Vector3(0.24f, 0.03f, 0.31f), covers[2]);
            Cube(files, "Paper", new Vector3(0.10f, 0.045f, 0.12f), new Vector3(0.20f, 0.008f, 0.27f), Mat("STY_CigPaper", 0xF1EEE6, 0.05f));
            PriceCard(files, "STAFF", Mat("STY_PriceTag", 0xF4E9C4, 0.02f));
        }

        private static GameObject PriceCard(Transform parent, string text, Material card)
        {
            Transform label = Child(parent, "Card");
            label.localPosition = new Vector3(0f, -0.13f, 0.365f);
            Cube(label, "Board", Vector3.zero, new Vector3(0.56f, 0.14f, 0.014f), card);
            Text(label, text, new Vector3(0f, 0f, 0.010f), Quaternion.Euler(0f, 180f, 0f), 0.50f, 0.105f, StylePalette.Rgb(0x2A2620));
            return label.gameObject;
        }

        private static void BuildUpgrade(Transform shop, FirmId firm, Vector3 at, string id, string title, string effect, int price, System.Action<Transform> model)
        {
            Transform spot = Child(shop, "Upgrade_" + id);
            spot.SetPositionAndRotation(at, Quaternion.Euler(0f, 90f, 0f));
            BoxCollider box = spot.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.28f, 0f);
            box.size = new Vector3(0.66f, 0.66f, 0.56f);
            spot.gameObject.AddComponent<NetworkIdentity>();
            model(Child(spot, "Model"));
            UpgradeShelf shelf = spot.gameObject.AddComponent<UpgradeShelf>();
            shelf.ownerFirm = firm;
            shelf.upgradeId = id;
            shelf.title = title;
            shelf.effect = effect;
            shelf.price = price;
            shelf.priceTag = PriceCard(spot, $"${price:N0}", Mat("STY_PriceTag", 0xF4E9C4, 0.02f));
            shelf.ownedTag = PriceCard(spot, "INSTALLED", Mat("STY_OwnedTag", 0x8FD69C, 0.02f));
            shelf.ownedTag.SetActive(false);
        }

        /// <summary>A little brick wall with a flame on it. IT thinks it's funny.</summary>
        private static void MakeFirewall(Transform t)
        {
            Material brick = Mat("STY_ShopBrick", 0xA4472F, 0.05f);
            Material mortar = Mat("STY_ShopMortar", 0xCFC4B4, 0.02f);
            Material orange = Mat("STY_ShopFlame", 0xFF8A1E, 0.1f, 0xFF6A10, 1.6f);
            Cube(t, "Mortar", new Vector3(0f, 0.17f, 0f), new Vector3(0.46f, 0.32f, 0.10f), mortar);
            for (int row = 0; row < 4; row++)
            {
                for (int i = 0; i < 3; i++)
                {
                    float x = -0.155f + i * 0.155f + (row % 2 == 0 ? 0f : 0.035f);
                    Cube(t, "Brick", new Vector3(x, 0.05f + row * 0.08f, 0f), new Vector3(0.14f, 0.066f, 0.125f), brick);
                }
            }

            foreach ((float x, float h) in new[] { (-0.12f, 0.12f), (0f, 0.19f), (0.12f, 0.13f) })
            {
                Cube(t, "Flame", new Vector3(x, 0.33f + h * 0.5f, 0f), new Vector3(0.07f, h, 0.06f), orange);
            }
        }

        private static void MakeAlarm(Transform t)
        {
            Material red = Mat("STY_ShopRed", 0xC22A25, 0.45f);
            Material plate = Mat("STY_GadgetGrey", 0x4B5157, 0.30f);
            Material lamp = Mat("STY_ShopLamp", 0xFF5A48, 0.3f, 0xFF2A18, 1.8f);
            Cube(t, "Stand", new Vector3(0f, 0.03f, 0f), new Vector3(0.34f, 0.06f, 0.24f), plate);
            Cube(t, "Post", new Vector3(0f, 0.16f, -0.06f), new Vector3(0.10f, 0.24f, 0.06f), plate);
            Tube(t, "Bell", new Vector3(0f, 0.27f, 0.00f), 0.135f, 0.09f, red);
            Tube(t, "Rim", new Vector3(0f, 0.27f, 0.045f), 0.155f, 0.02f, red);
            Tube(t, "Knob", new Vector3(0f, 0.27f, 0.07f), 0.03f, 0.05f, plate);
            Cube(t, "Lamp", new Vector3(0f, 0.46f, 0f), new Vector3(0.09f, 0.08f, 0.09f), lamp);
        }

        private static void MakeEspresso(Transform t)
        {
            Material steel = Mat("STY_ShopSteel", 0xB9BEC3, 0.65f);
            Material dark = Mat("STY_GadgetBlack", 0x1F2226, 0.35f);
            Material cup = Mat("STY_CigPaper", 0xF1EEE6, 0.05f);
            Cube(t, "Base", new Vector3(0f, 0.04f, 0.02f), new Vector3(0.42f, 0.07f, 0.34f), dark);
            Cube(t, "Back", new Vector3(0f, 0.24f, -0.09f), new Vector3(0.42f, 0.36f, 0.14f), steel);
            Cube(t, "Head", new Vector3(0f, 0.37f, 0.04f), new Vector3(0.42f, 0.12f, 0.26f), steel);
            foreach (float x in new[] { -0.10f, 0.10f })
            {
                Cube(t, "Spout", new Vector3(x, 0.27f, 0.08f), new Vector3(0.05f, 0.08f, 0.05f), dark);
                Cube(t, "Handle", new Vector3(x, 0.30f, 0.19f), new Vector3(0.035f, 0.03f, 0.12f), dark);
                Cube(t, "Cup", new Vector3(x, 0.115f, 0.08f), new Vector3(0.075f, 0.075f, 0.075f), cup);
                Cube(t, "WarmCup", new Vector3(x, 0.465f, 0.02f), new Vector3(0.075f, 0.065f, 0.075f), cup);
            }
        }

        // ------------------------------------------------------------------
        // Floor plan
        // ------------------------------------------------------------------

        /// <summary>Draws every wall and piece of furniture from above, straight from their colliders.</summary>
        private static void DrawFloorPlan()
        {
            const int perMetre = 12;
            int width = Mathf.RoundToInt(MiniMap.Wide * perMetre);
            int height = Mathf.RoundToInt(MiniMap.Deep * perMetre);
            Color32[] pixels = new Color32[width * height];
            Physics.SyncTransforms();
            Collider[] all = Object.FindObjectsByType<Collider>().Where(c => !c.isTrigger && c.enabled && c.bounds.center.y > -2f && c.bounds.center.y < 6f).ToArray();

            void Paint(Bounds b, System.Func<Color32, Color32> mix)
            {
                int x0 = Mathf.Max(0, Mathf.RoundToInt((b.min.x - MiniMap.West) * perMetre));
                int x1 = Mathf.Min(width, Mathf.Max(x0 + 1, Mathf.RoundToInt((b.max.x - MiniMap.West) * perMetre)));
                int z0 = Mathf.Max(0, Mathf.RoundToInt((b.min.z - MiniMap.South) * perMetre));
                int z1 = Mathf.Min(height, Mathf.Max(z0 + 1, Mathf.RoundToInt((b.max.z - MiniMap.South) * perMetre)));
                for (int z = z0; z < z1; z++)
                {
                    for (int x = x0; x < x1; x++)
                    {
                        pixels[z * width + x] = mix(pixels[z * width + x]);
                    }
                }
            }

            Color32 FloorAt(Bounds b)
            {
                Vector3 c = b.center;
                return c.z > 10f ? new Color32(0x3B, 0x44, 0x48, 255) : c.x < -7f ? new Color32(0x27, 0x3C, 0x6C, 255) : c.x > 7f ? new Color32(0x62, 0x2A, 0x33, 255) : new Color32(0x5E, 0x54, 0x45, 255);
            }

            foreach (Collider floor in all.Where(c => Mathf.Abs(c.bounds.max.y) < 0.06f && c.bounds.size.x > 2f && c.bounds.size.z > 2f))
            {
                Color32 color = FloorAt(floor.bounds);
                Paint(floor.bounds, _ => color);
            }

            bool IsMoving(Collider c) => c.GetComponentInParent<OfficeDoor>() != null || c.GetComponentInParent<WorldPickupItem>() != null || c.GetComponentInParent<NetworkedPlayerController>() != null;
            foreach (Collider thing in all.Where(c => !IsMoving(c) && c.bounds.max.y > 0.35f && c.bounds.min.y < 1f && c.bounds.max.y <= 2.3f))
            {
                Paint(thing.bounds, old => old.a == 0 ? old : (Color32)Color.Lerp(old, Color.white, 0.20f));
            }

            Color32 wall = new Color32(0xEC, 0xE4, 0xD0, 255);
            foreach (Collider solid in all.Where(c => !IsMoving(c) && c.bounds.max.y > 2.3f && c.bounds.min.y < 1f))
            {
                // Thin walls would disappear at this size.
                Bounds b = solid.bounds;
                b.Expand(new Vector3(b.size.x < 0.3f ? 0.3f - b.size.x : 0f, 0f, b.size.z < 0.3f ? 0.3f - b.size.z : 0f));
                Paint(b, _ => wall);
            }

            Color32 gold = new Color32(0xF0, 0xB9, 0x3C, 255);
            foreach (OfficeDoor door in Object.FindObjectsByType<OfficeDoor>())
            {
                Bounds b = door.LeafBounds;
                b.Expand(new Vector3(b.size.x < 0.3f ? 0.3f - b.size.x : 0f, 0f, b.size.z < 0.3f ? 0.3f - b.size.z : 0f));
                Color32 color = door.name.Contains("MainEntrance") ? gold : new Color32(0xA9, 0x8B, 0x62, 255);
                Paint(b, _ => color);
            }

            Texture2D plan = new Texture2D(width, height, TextureFormat.RGBA32, false);
            plan.SetPixels32(pixels);
            string path = $"Assets/Resources/{MiniMap.PicturePath}.png";
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            System.IO.File.WriteAllBytes(path, plan.EncodeToPNG());
            Object.DestroyImmediate(plan);
            AssetDatabase.ImportAsset(path);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 2048;
            importer.SaveAndReimport();
        }
    }
}
#endif
