#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace RivalFirms.Editor
{
    /// <summary>
    /// One place for every colour in the game. Creates a real Unity material per name and points all models at it.
    /// Needed because colours exported from Blender arrive far too dark and without any glow.
    /// </summary>
    public static class StylePalette
    {
        private const string ModelMaterialFolder = "Assets/Materials/Models";
        private const string ModelFolder = "Assets/Models";

        private readonly struct Swatch
        {
            public readonly string Name;
            public readonly int Rgb;
            public readonly float Smoothness;
            public readonly float Metallic;
            public readonly int Glow;
            public readonly float GlowStrength;
            public readonly float Alpha;

            public Swatch(string name, int rgb, float smoothness = 0.12f, float metallic = 0f, int glow = 0, float glowStrength = 0f, float alpha = 1f)
            {
                Name = name;
                Rgb = rgb;
                Smoothness = smoothness;
                Metallic = metallic;
                Glow = glow;
                GlowStrength = glowStrength;
                Alpha = alpha;
            }
        }

        // Used by the models.
        private static readonly Swatch[] ModelSwatches =
        {
            // Characters. Skin, hair and clothes are tinted per person at runtime.
            new Swatch("MAT_CHR_Skin", 0xE3C08F, 0.08f), new Swatch("MAT_CHR_Hair", 0x5A3A22, 0.10f),
            new Swatch("MAT_CHR_Eye", 0x231A14, 0.10f), new Swatch("MAT_CHR_Shirt", 0xE9E7E0, 0.06f),
            new Swatch("MAT_CHR_Sleeve", 0xE9E7E0, 0.06f), new Swatch("MAT_CHR_Pants", 0x25305E, 0.06f),
            new Swatch("MAT_CHR_Tie", 0x0F6B66, 0.20f), new Swatch("MAT_CHR_Jacket", 0x23252C, 0.08f),
            new Swatch("MAT_CHR_Belt", 0x2B2521, 0.25f), new Swatch("MAT_CHR_Buckle", 0x9A9C9E, 0.55f, 0.6f),
            new Swatch("MAT_CHR_Shoe", 0x4A3022, 0.30f), new Swatch("MAT_CHR_Tear", 0x8CC4EE, 0.70f),

            // New props
            new Swatch("MAT_STA_DoorWood", 0xA67343, 0.20f), new Swatch("MAT_STA_DoorKick", 0x2C2926, 0.25f),
            new Swatch("MAT_STA_Trim", 0x2B2927, 0.28f), new Swatch("MAT_STA_DoorGlass", 0x7E8986, 0.70f),
            new Swatch("MAT_STA_Pot", 0x45484A, 0.15f), new Swatch("MAT_STA_Soil", 0x3B2C20), new Swatch("MAT_STA_Stem", 0x5C6B33),
            new Swatch("MAT_STA_Leaf", 0x3F8A35, 0.22f), new Swatch("MAT_STA_LeafDark", 0x2C6B2C, 0.22f),
            new Swatch("MAT_STA_White", 0xE6E4DD, 0.30f), new Swatch("MAT_STA_Black", 0x2A2B2D, 0.28f),
            new Swatch("MAT_STA_Jug", 0x6A5FC0, 0.60f), new Swatch("MAT_STA_Paper", 0xEFEBDD), new Swatch("MAT_STA_Gold", 0xE0B03A, 0.40f),
            new Swatch("MAT_STA_Ink", 0x3A3D44), new Swatch("MAT_STA_PosterBlue", 0x2C4A7C), new Swatch("MAT_STA_Beige", 0xD2C49C, 0.22f),
            new Swatch("MAT_STA_Red", 0xC43A32, 0.40f), new Swatch("MAT_STA_Steel", 0xA9ADB2, 0.60f, 0.55f),
            new Swatch("MAT_STA_Purple", 0x7B49C4, 0.40f), new Swatch("MAT_STA_Teal", 0x2E8C86, 0.30f),
            new Swatch("MAT_STA_PhoneScreen", 0x2F5E8C, 0.70f, 0f, 0x6FC4FF, 0.9f), new Swatch("MAT_STA_Straw", 0xCDA95A),
            new Swatch("MAT_STA_Toxic", 0x6BD13A, 0.55f, 0f, 0x6BD13A, 0.5f),

            // JK Morgan
            new Swatch("MAT_JMK_WoodHoney", 0xAC7846, 0.24f), new Swatch("MAT_JMK_WoodMahogany", 0x966338, 0.24f),
            new Swatch("MAT_JMK_CubicleFabric", 0x8B8C90, 0.04f), new Swatch("MAT_JMK_CobaltBlue", 0x2C4396, 0.14f),
            new Swatch("MAT_JMK_PlasticBeige", 0xD0C29A, 0.22f), new Swatch("MAT_JMK_TrimDark", 0x2E2F32, 0.22f),
            new Swatch("MAT_JMK_SteelGray", 0x7F848A, 0.40f, 0.35f), new Swatch("MAT_JMK_LeatherBeige", 0xCDB98B, 0.26f),
            new Swatch("MAT_JMK_WhitePlaque", 0xEBE7DA), new Swatch("MAT_JMK_PlantGreen", 0x3F8A35, 0.20f),
            new Swatch("MAT_JMK_RedAccent", 0xBE3A34, 0.25f), new Swatch("MAT_JMK_YellowAccent", 0xE0B03A, 0.25f),
            new Swatch("MAT_JMK_WallTaupe", 0xBFA97F), new Swatch("MAT_JMK_WallSage", 0x7C9080), new Swatch("MAT_JMK_Carpet", 0x3B3836),
            new Swatch("MAT_JMK_WaterJugBlue", 0x6A5FC0, 0.60f), new Swatch("MAT_JMK_EmissiveFluorescent", 0xFFF3D8, 0.1f, 0f, 0xFFF0CF, 1.6f),
            new Swatch("MAT_JMK_EmissiveCRT", 0x22303A, 0.50f), new Swatch("MAT_JMK_EmissiveGreen", 0x2A7A40, 0.3f, 0f, 0x35D461, 1.6f),
            new Swatch("MAT_JMK_EmissiveAmber", 0xA86A1E, 0.3f, 0f, 0xFFB347, 1.6f), new Swatch("MAT_JMK_EmissiveRed", 0x9A2A2E, 0.3f, 0f, 0xFF3B47, 1.5f),

            // Coldman Snacks
            new Swatch("MAT_CSN_DeskWhite", 0xE4E3DD, 0.26f), new Swatch("MAT_CSN_PaleOak", 0xC79E68, 0.22f), new Swatch("MAT_CSN_Carpet", 0x3C3E42),
            new Swatch("MAT_CSN_Aluminum", 0xA7ABB0, 0.45f, 0.40f), new Swatch("MAT_CSN_BlackSteel", 0x33353A, 0.34f, 0.15f),
            new Swatch("MAT_CSN_MeshDark", 0x3A3C42, 0.08f), new Swatch("MAT_CSN_Glass", 0xCFE4E8, 0.85f, 0f, 0, 0f, 0.22f),
            new Swatch("MAT_CSN_HoodieYellow", 0xD9A93A, 0.05f), new Swatch("MAT_CSN_HoodieRed", 0xBE3A34, 0.05f),
            new Swatch("MAT_CSN_HoodieCobalt", 0x3A62BA, 0.05f), new Swatch("MAT_CSN_LimeAccent", 0x7C9A48, 0.08f), new Swatch("MAT_CSN_HairDark", 0x3A2A20),
            new Swatch("MAT_CSN_EmissiveLED", 0xF8FBFF, 0.1f, 0f, 0xF8FBFF, 1.6f), new Swatch("MAT_CSN_EmissiveChartBlue", 0x1C2C3E, 0.5f, 0f, 0x38B6FF, 0.35f),
            new Swatch("MAT_CSN_EmissiveChartGreen", 0x1C3A2A, 0.5f, 0f, 0x2CE67A, 0.45f), new Swatch("MAT_CSN_EmissiveChartRed", 0x452024, 0.5f, 0f, 0xFF4A5A, 0.45f),
            new Swatch("MAT_CSN_EmissiveDarkTerm", 0x1D2632, 0.5f),

            // Shared
            new Swatch("MAT_SHD_WarmWood", 0xA57648, 0.24f), new Swatch("MAT_SHD_DarkWood", 0x785236, 0.22f), new Swatch("MAT_SHD_CreamStone", 0xE3D9C2, 0.34f),
            new Swatch("MAT_SHD_BrushedSteel", 0x9BA0A6, 0.50f, 0.45f), new Swatch("MAT_SHD_DarkMetal", 0x36383D, 0.30f, 0.15f),
            new Swatch("MAT_SHD_Brass", 0xC99E48, 0.55f, 0.5f), new Swatch("MAT_SHD_Glass", 0xCFE4E8, 0.85f, 0f, 0, 0f, 0.24f),
            new Swatch("MAT_SHD_Ceramic", 0xEDEAE0, 0.45f), new Swatch("MAT_SHD_BrownLeather", 0x8A5A36, 0.28f), new Swatch("MAT_SHD_PipeGray", 0x6E747B, 0.35f, 0.3f),
            new Swatch("MAT_SHD_EmissiveAmber", 0xA86A1E, 0.3f, 0f, 0xFFB347, 1.6f), new Swatch("MAT_SHD_EmissiveScreen", 0x2C5E7C, 0.5f, 0f, 0x4BC2FF, 0.6f)
        };

        // Already used by objects in the scene; only their colours change.
        private static readonly Swatch[] SceneSwatches =
        {
            new Swatch("MAT_Env_JMK_WallTaupe", 0xC4AD80, 0.05f), new Swatch("MAT_Env_JMK_WallSage", 0x7C9080, 0.05f),
            new Swatch("MAT_Env_JMK_Carpet", 0x4C4743, 0.02f), new Swatch("MAT_Env_JMK_CobaltAccent", 0x5A4A3A, 0.15f),
            new Swatch("MAT_Env_CSN_WallWhite", 0xD3CEC1, 0.05f), new Swatch("MAT_Env_CSN_Carpet", 0x4B4E52, 0.02f),
            new Swatch("MAT_Env_CSN_PaleOak", 0xC79E68, 0.18f), new Swatch("MAT_Env_SHD_NeutralWall", 0xCDB990, 0.05f),
            new Swatch("MAT_Env_SHD_NeutralFloor", 0x9A8C76, 0.22f), new Swatch("MAT_Env_SHD_MaintWall", 0x7A7D7C, 0.05f),
            new Swatch("MAT_Env_SHD_MaintFloor", 0x55575A, 0.10f),
            new Swatch("Mat_FirmA_Wall", 0x7C9080, 0.05f), new Swatch("Mat_FirmA_Floor", 0x4C4743, 0.02f), new Swatch("Mat_FirmA_Accent", 0x2B2927, 0.20f),
            new Swatch("Mat_FirmB_Wall", 0xD3CEC1, 0.05f), new Swatch("Mat_FirmB_Floor", 0x4B4E52, 0.02f), new Swatch("Mat_FirmB_Accent", 0x2B2927, 0.20f),
            new Swatch("Mat_Neutral_Wood", 0x8F5E36, 0.20f), new Swatch("Mat_Prop_Dark", 0x36383C, 0.20f), new Swatch("Mat_Prop_Light", 0xD8D5CA, 0.25f),
            new Swatch("Mat_Emissive_Amber", 0xC98A3A, 0.1f, 0f, 0xFFB25A, 1.8f), new Swatch("Mat_Emissive_Green", 0x2A7A40, 0.3f, 0f, 0x35D461, 1.6f),
            new Swatch("Mat_Emissive_Red", 0x9A2A2E, 0.3f, 0f, 0xFF3B47, 1.5f), new Swatch("Mat_Emissive_Screen", 0x15181C, 0.3f),
            new Swatch("MAT_OH_CafeWalnut", 0x7A4C2C, 0.22f), new Swatch("MAT_OH_CafeDarkMetal", 0x36383D, 0.30f), new Swatch("MAT_OH_CafeGreenAccent", 0x2A7A4A, 0.16f),
            new Swatch("MAT_OH_CafeFridgeGlow", 0xDCEBF0, 0.2f, 0f, 0xDCEBF0, 0.8f), new Swatch("MAT_OH_EmissiveAmber", 0xC98A3A, 0.2f, 0f, 0xFFB25A, 1.6f),
            new Swatch("MAT_OH_EmissiveGreen", 0x2A7A40, 0.2f, 0f, 0x35D461, 1.6f), new Swatch("MAT_OH_ElevatorFrameDark", 0x2F3134, 0.3f),
            new Swatch("MAT_OH_ElevatorSteel", 0xA9ABAC, 0.55f, 0.45f)
        };

        public static string Apply()
        {
            Directory.CreateDirectory(ModelMaterialFolder);
            Dictionary<string, Material> materials = new Dictionary<string, Material>();
            foreach (Swatch swatch in ModelSwatches)
            {
                string path = $"{ModelMaterialFolder}/{swatch.Name}.mat";
                Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    AssetDatabase.CreateAsset(material, path);
                }

                Paint(material, swatch);
                materials[swatch.Name] = material;
            }

            int painted = 0;
            foreach (Swatch swatch in SceneSwatches)
            {
                foreach (string guid in AssetDatabase.FindAssets($"{swatch.Name} t:Material", new[] { "Assets/Materials" }))
                {
                    Material material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                    if (material != null && material.name == swatch.Name)
                    {
                        Paint(material, swatch);
                        painted++;
                    }
                }
            }

            AssetDatabase.SaveAssets();
            int remapped = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { ModelFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is not ModelImporter importer)
                {
                    continue;
                }

                Dictionary<AssetImporter.SourceAssetIdentifier, Object> current = importer.GetExternalObjectMap();
                bool changed = false;
                foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (asset is Renderer renderer)
                    {
                        foreach (Material used in renderer.sharedMaterials)
                        {
                            if (used == null || !materials.TryGetValue(used.name, out Material target) || used == target)
                            {
                                continue;
                            }

                            AssetImporter.SourceAssetIdentifier id = new AssetImporter.SourceAssetIdentifier(typeof(Material), used.name);
                            if (!current.TryGetValue(id, out Object mapped) || mapped != target)
                            {
                                importer.AddRemap(id, target);
                                changed = true;
                            }
                        }
                    }
                }

                if (changed)
                {
                    importer.SaveAndReimport();
                    remapped++;
                }
            }

            return $"{materials.Count} model materials, {painted} scene materials, {remapped} models relinked";
        }

        public static Material Get(string name)
        {
            return AssetDatabase.LoadAssetAtPath<Material>($"{ModelMaterialFolder}/{name}.mat");
        }

        public static Color Rgb(int rgb, float alpha = 1f)
        {
            return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, alpha);
        }

        private static void Paint(Material material, Swatch swatch)
        {
            material.SetColor("_BaseColor", Rgb(swatch.Rgb, swatch.Alpha));
            material.SetFloat("_Smoothness", swatch.Smoothness);
            material.SetFloat("_Metallic", swatch.Metallic);
            SetGlow(material, Rgb(swatch.Glow) * swatch.GlowStrength);
            if (swatch.Alpha < 1f)
            {
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", 0f);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }

            EditorUtility.SetDirty(material);
        }

        public static void SetGlow(Material material, Color glow)
        {
            bool glows = glow.maxColorComponent > 0.001f;
            material.SetColor("_EmissionColor", glow);
            // Without the direct-emission flag Unity strips the emission keyword again, which is why nothing in the office glowed.
            material.globalIlluminationFlags = glows ? (MaterialGlobalIlluminationFlags.RealtimeDirectEmission | MaterialGlobalIlluminationFlags.BakedEmission) : MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            if (glows)
            {
                material.EnableKeyword("_EMISSION");
            }
            else
            {
                material.DisableKeyword("_EMISSION");
            }
        }
    }
}
#endif
