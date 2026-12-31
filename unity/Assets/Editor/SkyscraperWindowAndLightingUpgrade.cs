using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace RivalFirms.Editor
{
    /// <summary>
    /// Idempotent Editor upgrade script for "Rival Firms":
    /// 1. Mirrors OFL fonts to Assets/Resources/Fonts/ and builds depth-tested world text materials.
    /// 2. Opens panoramic skyscraper glass windows (with solid safety colliders and dark metal mullions)
    ///    on JK Morgan's West outer wall, Coldman Snacks' East outer wall, and both Conference Room South walls.
    /// 3. Builds a forced-perspective low-poly Manhattan skyline (26 zero-collider towers including
    ///    Empire State, Chrysler, and One WTC silhouettes) with a procedural glowing window-grid texture
    ///    and golden-hour sunset skybox + aerial perspective fog.
    /// 4. Polishes golden-hour directional sunlight, Trilight ambient lighting, indoor point-light balance,
    ///    and AcrossTheHallVolumeProfile post-processing.
    /// 5. Upgrades world-space TextMesh fonts/labels and wires OfficeAmbienceAndFoleyManager in both
    ///    AcrossTheHall.unity and TestingPlayground.unity.
    /// </summary>
    public static class SkyscraperWindowAndLightingUpgrade
    {
        private const string AcrossTheHallScenePath = "Assets/Scenes/AcrossTheHall.unity";
        private const string TestingPlaygroundScenePath = "Assets/Scenes/TestingPlayground.unity";
        private const string VolumeProfilePath = "Assets/Settings/AcrossTheHallVolumeProfile.asset";

        private const string SourceFontsDir = "Assets/Fonts";
        private const string ResourcesFontsDir = "Assets/Resources/Fonts";
        private const string ArtMaterialsDir = "Assets/Materials/ArtDirection";
        private const string GrayboxMaterialsDir = "Assets/Materials/Graybox";

        private const string DisplayFontName = "BebasNeue-Regular.ttf";
        private const string BodyFontName = "SpaceGrotesk-Medium.ttf";
        private const string MonoFontName = "IBMPlexMono-Medium.ttf";

        private const string WorldTextDisplayMatPath = ArtMaterialsDir + "/Mat_WorldText_Display.mat";
        private const string WorldTextMonoMatPath = ArtMaterialsDir + "/Mat_WorldText_Mono.mat";
        private const string NycWindowTexPath = ArtMaterialsDir + "/Tex_NYC_WindowGrid.png";
        private const string NycSkyscraperMatPath = ArtMaterialsDir + "/Mat_NYC_Skyscraper.mat";
        private const string NycSkyscraperCoolMatPath = ArtMaterialsDir + "/Mat_NYC_Skyscraper_Cool.mat";
        private const string NycSpireMatPath = ArtMaterialsDir + "/Mat_NYC_Spire.mat";
        private const string NycBeaconRedMatPath = ArtMaterialsDir + "/Mat_NYC_BeaconRed.mat";
        private const string NycCrownGlowMatPath = ArtMaterialsDir + "/Mat_NYC_CrownGlow.mat";
        private const string MullionMatPath = ArtMaterialsDir + "/Mat_WindowMullion_Dark.mat";
        private const string GoldenHourSkyboxMatPath = ArtMaterialsDir + "/Mat_Sky_GoldenHour.mat";

        private const string PanoramicWindowsRootName = "PanoramicWindows";
        private const string NycSkylineRootName = "NYCSkylineBackdrop";

        private const float CeilingHeight = 3.8f;
        private const float WallThickness = 0.25f;

        private struct UpgradeAssets
        {
            public Font DisplayFont;
            public Font MonoFont;
            public Material WorldTextDisplayMat;
            public Material WorldTextMonoMat;
            public Material GlassMat;
            public Material MullionMat;
            public Material JmkWallMat;
            public Material CsnWallMat;
            public Material NycSkyscraperMat;
            public Material NycSkyscraperCoolMat;
            public Material NycSpireMat;
            public Material NycBeaconRedMat;
            public Material NycCrownGlowMat;
            public Material GoldenHourSkyboxMat;
        }

        private enum LandmarkStyle
        {
            StandardBox,
            SteppedSetback,
            TwinPenthouse,
            EmpireState,
            Chrysler,
            OneWtc
        }

        private struct TowerSpec
        {
            public string Name;
            public float X;
            public float Z;
            public float Width;
            public float Depth;
            public float TotalHeight;
            public float TopY;
            public LandmarkStyle Style;
            public bool HasBeacon;
            public bool UseCoolGlass;
        }

        [MenuItem("Rival Firms/Apply NYC Skyline, Fonts & Lighting")]
        public static string ApplySkylineAndLighting()
        {
            EnsureFolders();

            // 1. Mirror OFL fonts to Assets/Resources/Fonts/ and build world-text + skyline materials
            int fontsCopied = MirrorFontsToResources();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            UpgradeAssets assets = BuildOrLoadAssets();

            // 2. Open AcrossTheHall.unity and apply windows, skyline, lighting, fonts, and ambience
            Scene mainScene = EditorSceneManager.OpenScene(AcrossTheHallScenePath, OpenSceneMode.Single);
            if (!mainScene.IsValid())
            {
                throw new InvalidOperationException($"Could not open scene at {AcrossTheHallScenePath}");
            }

            DestroyRootIfExists(mainScene, PanoramicWindowsRootName);
            DestroyRootIfExists(mainScene, NycSkylineRootName);

            int windowBaysCreated = BuildPanoramicWindows(mainScene, assets);
            int towersCreated = BuildNycSkylineBackdrop(mainScene, assets);
            int pointLightsTuned = ApplyGoldenHourLightingAndAtmosphere(mainScene, assets);
            UpdateVolumeProfile(mainScene);

            (int mainTextUpgraded, int mainTextRenamed) = UpgradeSceneWorldText(mainScene, assets);
            string mainAmbienceStatus = WireOfficeAmbienceManager(mainScene);

            EditorSceneManager.MarkSceneDirty(mainScene);
            if (!EditorSceneManager.SaveScene(mainScene, AcrossTheHallScenePath))
            {
                throw new InvalidOperationException($"Failed to save scene at {AcrossTheHallScenePath}");
            }

            // 3. Open TestingPlayground.unity and upgrade world labels + wire OfficeAmbienceAndFoleyManager
            int playgroundTextUpgraded = 0;
            int playgroundTextRenamed = 0;
            string playgroundAmbienceStatus = "skipped (scene missing)";

            if (File.Exists(Path.Combine(Directory.GetCurrentDirectory(), TestingPlaygroundScenePath)))
            {
                Scene playgroundScene = EditorSceneManager.OpenScene(TestingPlaygroundScenePath, OpenSceneMode.Single);
                if (playgroundScene.IsValid())
                {
                    (playgroundTextUpgraded, playgroundTextRenamed) = UpgradeSceneWorldText(playgroundScene, assets);
                    playgroundAmbienceStatus = WireOfficeAmbienceManager(playgroundScene);

                    EditorSceneManager.MarkSceneDirty(playgroundScene);
                    if (!EditorSceneManager.SaveScene(playgroundScene, TestingPlaygroundScenePath))
                    {
                        throw new InvalidOperationException($"Failed to save scene at {TestingPlaygroundScenePath}");
                    }
                }

                // Return to AcrossTheHall.unity as active scene
                EditorSceneManager.OpenScene(AcrossTheHallScenePath, OpenSceneMode.Single);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string summary =
                $"Applied NYC Skyline, Fonts & Lighting: " +
                $"{fontsCopied} OFL font(s) newly mirrored to {ResourcesFontsDir}; " +
                $"{windowBaysCreated} panoramic skyscraper window bays (solid colliders preserved); " +
                $"{towersCreated} forced-perspective NYC towers (0 colliders, Empire State / Chrysler / One WTC); " +
                $"Golden-Hour sun + Trilight ambient + {pointLightsTuned} indoor point lights re-balanced + ACES VolumeProfile updated; " +
                $"World TextMesh upgraded: {mainTextUpgraded} in AcrossTheHall ({mainTextRenamed} renamed), " +
                $"{playgroundTextUpgraded} in TestingPlayground ({playgroundTextRenamed} renamed); " +
                $"Ambience wiring: AcrossTheHall ({mainAmbienceStatus}), TestingPlayground ({playgroundAmbienceStatus}).";

            Debug.Log($"[SkyscraperWindowAndLightingUpgrade] {summary}");
            return summary;
        }

        // --------------------------------------------------------------------
        // 1. Folders, OFL Font Mirroring & Procedural Materials
        // --------------------------------------------------------------------

        private static void EnsureFolders()
        {
            EnsureFolder("Assets", "Resources");
            EnsureFolder("Assets/Resources", "Fonts");
            EnsureFolder("Assets", "Materials");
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

        private static int MirrorFontsToResources()
        {
            string[] fontFiles = { DisplayFontName, BodyFontName, MonoFontName };
            int copied = 0;

            for (int i = 0; i < fontFiles.Length; i++)
            {
                string srcPath = $"{SourceFontsDir}/{fontFiles[i]}";
                string dstPath = $"{ResourcesFontsDir}/{fontFiles[i]}";

                if (AssetDatabase.LoadAssetAtPath<Font>(dstPath) != null)
                {
                    continue;
                }

                if (AssetDatabase.LoadAssetAtPath<Font>(srcPath) == null)
                {
                    Debug.LogWarning($"[SkyscraperWindowAndLightingUpgrade] Source font not found at {srcPath}");
                    continue;
                }

                if (AssetDatabase.CopyAsset(srcPath, dstPath))
                {
                    copied++;
                }
                else
                {
                    Debug.LogWarning($"[SkyscraperWindowAndLightingUpgrade] Failed to copy {srcPath} to {dstPath}");
                }
            }

            return copied;
        }

        private static UpgradeAssets BuildOrLoadAssets()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null)
            {
                throw new InvalidOperationException("Could not find 'Universal Render Pipeline/Lit' shader.");
            }

            Font displayFont = LoadFontPreferResources(DisplayFontName);
            Font monoFont = LoadFontPreferResources(MonoFontName);

            Material worldTextDisplayMat = CreateOrUpdateWorldTextMaterial(WorldTextDisplayMatPath, displayFont, $"{ResourcesFontsDir}/{DisplayFontName}");
            Material worldTextMonoMat = CreateOrUpdateWorldTextMaterial(WorldTextMonoMatPath, monoFont, $"{ResourcesFontsDir}/{MonoFontName}");

            // Prefer existing Mat_Glass from Graybox, fallback to CSN Glass, else create URP transparent glass
            Material glassMat = AssetDatabase.LoadAssetAtPath<Material>($"{GrayboxMaterialsDir}/Mat_Glass.mat")
                ?? AssetDatabase.LoadAssetAtPath<Material>($"{ArtMaterialsDir}/MAT_Env_CSN_Glass.mat")
                ?? CreateGlassMaterial(urpLit, $"{ArtMaterialsDir}/Mat_SkyscraperGlass.mat", new Color(0.68f, 0.87f, 0.95f, 0.24f));

            Material mullionMat = CreateOrUpdateLitMaterial(urpLit, MullionMatPath, Hex("#1E232B"), 0.55f, 0.48f);

            Material jmkWallMat = AssetDatabase.LoadAssetAtPath<Material>($"{ArtMaterialsDir}/MAT_Env_JMK_WallTaupe.mat")
                ?? AssetDatabase.LoadAssetAtPath<Material>($"{GrayboxMaterialsDir}/Mat_FirmA_Wall.mat")
                ?? CreateOrUpdateLitMaterial(urpLit, $"{ArtMaterialsDir}/MAT_Env_JMK_WallTaupe.mat", Hex("#9E9382"), 0f, 0.15f);

            Material csnWallMat = AssetDatabase.LoadAssetAtPath<Material>($"{ArtMaterialsDir}/MAT_Env_CSN_WallWhite.mat")
                ?? AssetDatabase.LoadAssetAtPath<Material>($"{GrayboxMaterialsDir}/Mat_FirmB_Wall.mat")
                ?? CreateOrUpdateLitMaterial(urpLit, $"{ArtMaterialsDir}/MAT_Env_CSN_WallWhite.mat", Hex("#F0F2F5"), 0f, 0.28f);

            Texture2D windowGridTex = GenerateAndSaveNycWindowTexture();

            Material nycSkyscraperMat = CreateOrUpdateSkyscraperMaterial(
                urpLit,
                NycSkyscraperMatPath,
                windowGridTex,
                Hex("#C8D0DC"),
                new Color(1.05f, 0.92f, 0.78f, 1f),
                new Vector2(1.0f, 1.4f));

            Material nycSkyscraperCoolMat = CreateOrUpdateSkyscraperMaterial(
                urpLit,
                NycSkyscraperCoolMatPath,
                windowGridTex,
                Hex("#B2C4DA"),
                new Color(0.85f, 0.95f, 1.08f, 1f),
                new Vector2(1.15f, 1.55f));

            Material nycSpireMat = CreateOrUpdateLitMaterial(urpLit, NycSpireMatPath, Hex("#7A8494"), 0.70f, 0.65f);
            Material nycBeaconRedMat = CreateOrUpdateEmissiveMaterial(urpLit, NycBeaconRedMatPath, Hex("#801018"), Hex("#FF2430") * 2.8f);
            Material nycCrownGlowMat = CreateOrUpdateEmissiveMaterial(urpLit, NycCrownGlowMatPath, Hex("#C4A478"), Hex("#FFD699") * 1.45f);
            Material goldenHourSkyboxMat = CreateOrUpdateGoldenHourSkyboxMaterial();

            return new UpgradeAssets
            {
                DisplayFont = displayFont,
                MonoFont = monoFont,
                WorldTextDisplayMat = worldTextDisplayMat,
                WorldTextMonoMat = worldTextMonoMat,
                GlassMat = glassMat,
                MullionMat = mullionMat,
                JmkWallMat = jmkWallMat,
                CsnWallMat = csnWallMat,
                NycSkyscraperMat = nycSkyscraperMat,
                NycSkyscraperCoolMat = nycSkyscraperCoolMat,
                NycSpireMat = nycSpireMat,
                NycBeaconRedMat = nycBeaconRedMat,
                NycCrownGlowMat = nycCrownGlowMat,
                GoldenHourSkyboxMat = goldenHourSkyboxMat
            };
        }

        private static Font LoadFontPreferResources(string fontFileName)
        {
            Font font = AssetDatabase.LoadAssetAtPath<Font>($"{ResourcesFontsDir}/{fontFileName}")
                ?? AssetDatabase.LoadAssetAtPath<Font>($"{SourceFontsDir}/{fontFileName}");
            if (font == null)
            {
                Debug.LogWarning($"[SkyscraperWindowAndLightingUpgrade] Font not found: {fontFileName}");
            }
            return font;
        }

        private static Material CreateOrUpdateWorldTextMaterial(string assetPath, Font font, string fontAssetPath)
        {
            Shader shader = Shader.Find("RivalFirms/WorldTextDepthTested")
                ?? Shader.Find("GUI/3D Text Shader");
            if (shader == null)
            {
                throw new InvalidOperationException("Could not find 'RivalFirms/WorldTextDepthTested' or 'GUI/3D Text Shader'.");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else
            {
                mat.shader = shader;
            }

            Texture fontTex = ResolveFontTexture(font, fontAssetPath);
            if (fontTex != null)
            {
                mat.SetTexture("_MainTex", fontTex);
            }

            mat.SetColor("_Color", Color.white);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Texture ResolveFontTexture(Font font, string fontAssetPath)
        {
            if (font != null && font.material != null && font.material.mainTexture != null)
            {
                return font.material.mainTexture;
            }

            if (!string.IsNullOrEmpty(fontAssetPath))
            {
                UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(fontAssetPath);
                for (int i = 0; i < subAssets.Length; i++)
                {
                    if (subAssets[i] is Texture tex)
                    {
                        return tex;
                    }
                }
            }

            return null;
        }

        private static Texture2D GenerateAndSaveNycWindowTexture()
        {
            const int width = 256;
            const int height = 512;
            const int cellW = 16; // 16 window columns
            const int cellH = 16; // 32 floors

            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[width * height];

            Color facadeDark = Hex("#0E1420");
            Color spandrelBand = Hex("#151D2D");
            Color mechBand = Hex("#101622");
            Color unlitTop = Hex("#19263B");
            Color unlitBottom = Hex("#111B2B");

            Color[] litPalette =
            {
                Hex("#FFD584"), // Warm gold
                Hex("#FFAC4A"), // Rich amber
                Hex("#FFF1CC"), // Warm incandescent cream
                Hex("#FFE09A"), // Soft golden-hour office
                Hex("#78DBFA")  // Cool cyan trading terminal glow
            };

            System.Random rng = new System.Random(19870420);

            int cols = width / cellW;
            int rows = height / cellH;

            for (int r = 0; r < rows; r++)
            {
                bool isMechanicalFloor = (r % 12 == 0) || (r == rows - 1);
                // Floors tend to have clustered lit offices (e.g., an active department working late)
                float floorLitBias = isMechanicalFloor ? 0f : (rng.NextDouble() < 0.35 ? 0.58f : 0.28f);

                for (int c = 0; c < cols; c++)
                {
                    bool isLit = !isMechanicalFloor && rng.NextDouble() < floorLitBias;
                    Color winColor = Color.black;
                    float brightness = 1f;

                    if (isLit)
                    {
                        int pick = rng.Next(100);
                        if (pick < 34) winColor = litPalette[0];
                        else if (pick < 56) winColor = litPalette[1];
                        else if (pick < 74) winColor = litPalette[2];
                        else if (pick < 86) winColor = litPalette[3];
                        else winColor = litPalette[4];

                        brightness = 0.78f + (float)rng.NextDouble() * 0.28f;
                    }

                    for (int ly = 0; ly < cellH; ly++)
                    {
                        int py = r * cellH + ly;
                        for (int lx = 0; lx < cellW; lx++)
                        {
                            int px = c * cellW + lx;
                            Color pixel;

                            if (isMechanicalFloor)
                            {
                                pixel = (ly % 3 == 0) ? facadeDark : mechBand;
                            }
                            else if (ly < 3 || ly >= 13)
                            {
                                // Horizontal spandrel slab between floors
                                pixel = (ly == 2 || ly == 13) ? facadeDark : spandrelBand;
                            }
                            else if (lx < 3 || lx >= 13)
                            {
                                // Vertical architectural mullion
                                pixel = facadeDark;
                            }
                            else
                            {
                                // Glass pane interior (lx: 3..12, ly: 3..12)
                                float t = (ly - 3f) / 9f; // 0 = sill, 1 = ceiling
                                if (isLit)
                                {
                                    // Slightly brighter near ceiling fixture, warmer/dimmer near desk sill
                                    float vShade = Mathf.Lerp(0.72f, 1.05f, t) * brightness;
                                    pixel = new Color(
                                        Mathf.Clamp01(winColor.r * vShade),
                                        Mathf.Clamp01(winColor.g * vShade),
                                        Mathf.Clamp01(winColor.b * vShade),
                                        1f);
                                }
                                else
                                {
                                    pixel = Color.Lerp(unlitBottom, unlitTop, t);
                                }
                            }

                            pixels[py * width + px] = pixel;
                        }
                    }
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();

            byte[] pngBytes = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);

            string fullDiskPath = Path.Combine(Directory.GetCurrentDirectory(), NycWindowTexPath);
            string dir = Path.GetDirectoryName(fullDiskPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            File.WriteAllBytes(fullDiskPath, pngBytes);
            AssetDatabase.ImportAsset(NycWindowTexPath, ImportAssetOptions.ForceSynchronousImport);

            if (AssetImporter.GetAtPath(NycWindowTexPath) is TextureImporter importer)
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.filterMode = FilterMode.Bilinear;
                importer.mipmapEnabled = true;
                importer.maxTextureSize = 512;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(NycWindowTexPath);
        }

        private static Material CreateOrUpdateSkyscraperMaterial(
            Shader shader,
            string assetPath,
            Texture2D windowTex,
            Color baseTint,
            Color emissionColor,
            Vector2 tiling)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", baseTint);
            mat.SetFloat("_Metallic", 0.25f);
            mat.SetFloat("_Smoothness", 0.45f);
            mat.SetFloat("_Surface", 0f);
            mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");

            if (windowTex != null)
            {
                mat.SetTexture("_BaseMap", windowTex);
                mat.SetTextureScale("_BaseMap", tiling);
                mat.SetTexture("_EmissionMap", windowTex);
                mat.SetTextureScale("_EmissionMap", tiling);
            }

            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emissionColor);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateOrUpdateGoldenHourSkyboxMaterial()
        {
            Shader skyShader = Shader.Find("Skybox/Procedural");
            if (skyShader == null)
            {
                Debug.LogWarning("[SkyscraperWindowAndLightingUpgrade] Could not find 'Skybox/Procedural' shader.");
                return null;
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(GoldenHourSkyboxMatPath);
            if (mat == null)
            {
                mat = new Material(skyShader);
                AssetDatabase.CreateAsset(mat, GoldenHourSkyboxMatPath);
            }
            else
            {
                mat.shader = skyShader;
            }

            mat.SetFloat("_SunDisk", 2f); // High Quality Sun Disk
            mat.SetFloat("_SunSize", 0.045f);
            mat.SetFloat("_SunSizeConvergence", 6f);
            mat.SetFloat("_AtmosphereThickness", 1.45f);
            mat.SetColor("_SkyTint", Hex("#5B6E96"));
            mat.SetColor("_GroundColor", Hex("#382A36"));
            mat.SetFloat("_Exposure", 1.15f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // --------------------------------------------------------------------
        // 2. Panoramic Skyscraper Glass Windows (Zero World-Size Bloat)
        // --------------------------------------------------------------------

        private static int BuildPanoramicWindows(Scene scene, UpgradeAssets assets)
        {
            GameObject rootGo = new GameObject(PanoramicWindowsRootName);
            SceneManager.MoveGameObjectToScene(rootGo, scene);
            Transform root = rootGo.transform;

            int baysCreated = 0;

            Transform envRoot = FindRootTransform(scene, "Environment");
            if (envRoot != null)
            {
                // West Outer Wall — JK Morgan (x = -27, z: -10..+10)
                Transform firmAOffice = envRoot.Find("FirmA_Office");
                if (firmAOffice != null)
                {
                    baysCreated += ReplaceFirmOuterWallWithWindows(
                        firmAOffice,
                        "FirmA",
                        -1f,
                        root,
                        assets.JmkWallMat,
                        assets.GlassMat,
                        assets.MullionMat);
                }

                // East Outer Wall — Coldman Snacks (x = +27, z: -10..+10)
                Transform firmBOffice = envRoot.Find("FirmB_Office");
                if (firmBOffice != null)
                {
                    baysCreated += ReplaceFirmOuterWallWithWindows(
                        firmBOffice,
                        "FirmB",
                        +1f,
                        root,
                        assets.CsnWallMat,
                        assets.GlassMat,
                        assets.MullionMat);
                }
            }

            // South Walls of BOTH Conference Rooms (z = -18, flanking Boardroom Strategy Screen)
            Transform confRoot = FindRootTransform(scene, "StepAConferenceRooms");
            if (confRoot != null)
            {
                Transform firmAConf = confRoot.Find("FirmA_ConferenceRoom");
                if (firmAConf != null)
                {
                    baysCreated += ReplaceConferenceSouthWallWithWindows(
                        firmAConf,
                        "FirmA",
                        -14f,
                        root,
                        assets.JmkWallMat,
                        assets.GlassMat,
                        assets.MullionMat);
                }

                Transform firmBConf = confRoot.Find("FirmB_ConferenceRoom");
                if (firmBConf != null)
                {
                    baysCreated += ReplaceConferenceSouthWallWithWindows(
                        firmBConf,
                        "FirmB",
                        +14f,
                        root,
                        assets.CsnWallMat,
                        assets.GlassMat,
                        assets.MullionMat);
                }
            }

            EditorUtility.SetDirty(rootGo);
            return baysCreated;
        }

        private static int ReplaceFirmOuterWallWithWindows(
            Transform firmOffice,
            string firmName,
            float side,
            Transform windowsRoot,
            Material wallMat,
            Material glassMat,
            Material mullionMat)
        {
            Transform oldOuterWall = firmOffice.Find($"{firmName}_OuterWall");
            if (oldOuterWall != null)
            {
                oldOuterWall.gameObject.SetActive(false);
                EditorUtility.SetDirty(oldOuterWall.gameObject);
            }

            Transform group = new GameObject($"{firmName}_OuterPanoramicWall").transform;
            group.SetParent(windowsRoot, false);

            float wallX = side * 27f;

            // 1. South corner pier (z: -10.125 .. -9.0)
            CreateSolidBox($"{firmName}_OuterPier_South", group,
                new Vector3(wallX, CeilingHeight * 0.5f, -9.5625f),
                new Vector3(WallThickness, CeilingHeight, 1.125f), wallMat);

            // 2. Boss Glass Office Panoramic Window Bay (z: -9.0 .. -2.0, 7.0m wide)
            BuildWindowBayAlongZ(
                $"{firmName}_BossOffice_SkyWindow",
                group,
                wallX,
                -9.0f,
                -2.0f,
                0.85f,
                3.35f,
                4,
                wallMat,
                glassMat,
                mullionMat);

            // 3. Structural pier at z = -2.0..-1.5 where Boss_NorthWall joins outer wall
            CreateSolidBox($"{firmName}_OuterPier_Mid", group,
                new Vector3(wallX, CeilingHeight * 0.5f, -1.75f),
                new Vector3(WallThickness, CeilingHeight, 0.50f), wallMat);

            // 4. Printer Corner Clerestory/Panoramic Window Bay (z: -1.5 .. +3.5, 5.0m wide, sill above 1.44m filing cabinets)
            BuildWindowBayAlongZ(
                $"{firmName}_PrinterCorner_SkyWindow",
                group,
                wallX,
                -1.5f,
                3.5f,
                1.50f,
                3.35f,
                3,
                wallMat,
                glassMat,
                mullionMat);

            // 5. Breaker Closet solid outer wall (z: +3.5 .. +10.125)
            CreateSolidBox($"{firmName}_OuterWall_BreakerSolid", group,
                new Vector3(wallX, CeilingHeight * 0.5f, 6.8125f),
                new Vector3(WallThickness, CeilingHeight, 6.625f), wallMat);

            return 2;
        }

        private static int ReplaceConferenceSouthWallWithWindows(
            Transform confRoom,
            string firmName,
            float centerX,
            Transform windowsRoot,
            Material wallMat,
            Material glassMat,
            Material mullionMat)
        {
            Transform oldSouthWall = confRoom.Find($"{firmName}_Conf_SouthWall");
            if (oldSouthWall != null)
            {
                oldSouthWall.gameObject.SetActive(false);
                EditorUtility.SetDirty(oldSouthWall.gameObject);
            }

            Transform group = new GameObject($"{firmName}_Conference_PanoramicSouthWall").transform;
            group.SetParent(windowsRoot, false);

            const float wallZ = -18f;

            // Left corner pier (centerX - 6.125 .. centerX - 5.65)
            CreateSolidBox($"{firmName}_ConfSouth_PierLeft", group,
                new Vector3(centerX - 5.8875f, CeilingHeight * 0.5f, wallZ),
                new Vector3(0.475f, CeilingHeight, WallThickness), wallMat);

            // Left tall panoramic corner window flanking Boardroom Strategy Screen (centerX - 5.65 .. centerX - 2.85)
            BuildWindowBayAlongX(
                $"{firmName}_Conf_SouthWindow_Left",
                group,
                wallZ,
                centerX - 5.65f,
                centerX - 2.85f,
                0.65f,
                3.40f,
                2,
                wallMat,
                glassMat,
                mullionMat);

            // Center solid wall behind the 5.4m Boardroom Strategy Screen (centerX - 2.85 .. centerX + 2.85)
            CreateSolidBox($"{firmName}_ConfSouth_CenterScreenWall", group,
                new Vector3(centerX, CeilingHeight * 0.5f, wallZ),
                new Vector3(5.70f, CeilingHeight, WallThickness), wallMat);

            // Right tall panoramic corner window flanking Boardroom Strategy Screen (centerX + 2.85 .. centerX + 5.65)
            BuildWindowBayAlongX(
                $"{firmName}_Conf_SouthWindow_Right",
                group,
                wallZ,
                centerX + 2.85f,
                centerX + 5.65f,
                0.65f,
                3.40f,
                2,
                wallMat,
                glassMat,
                mullionMat);

            // Right corner pier (centerX + 5.65 .. centerX + 6.125)
            CreateSolidBox($"{firmName}_ConfSouth_PierRight", group,
                new Vector3(centerX + 5.8875f, CeilingHeight * 0.5f, wallZ),
                new Vector3(0.475f, CeilingHeight, WallThickness), wallMat);

            return 2;
        }

        private static void BuildWindowBayAlongZ(
            string name,
            Transform parent,
            float wallX,
            float zMin,
            float zMax,
            float sillHeight,
            float headerBottom,
            int paneCount,
            Material wallMat,
            Material glassMat,
            Material mullionMat)
        {
            Transform bay = new GameObject(name).transform;
            bay.SetParent(parent, false);

            float len = zMax - zMin;
            float centerZ = (zMin + zMax) * 0.5f;
            float glassHeight = headerBottom - sillHeight;
            float glassCenterY = sillHeight + glassHeight * 0.5f;
            float headerHeight = CeilingHeight - headerBottom;

            // Kickplate & Header (solid wall + solid collider)
            CreateSolidBox("Kickplate", bay,
                new Vector3(wallX, sillHeight * 0.5f, centerZ),
                new Vector3(WallThickness, sillHeight, len), wallMat);
            CreateSolidBox("Header", bay,
                new Vector3(wallX, headerBottom + headerHeight * 0.5f, centerZ),
                new Vector3(WallThickness, headerHeight, len), wallMat);

            // Transparent URP Glass Pane WITH full-thickness safety BoxCollider so players can NEVER fall out
            GameObject glassPane = CreateVisualPrimitive("GlassPane", PrimitiveType.Cube, bay,
                new Vector3(wallX, glassCenterY, centerZ),
                new Vector3(0.06f, glassHeight, len), glassMat, false);
            BoxCollider safetyCol = glassPane.AddComponent<BoxCollider>();
            safetyCol.isTrigger = false;
            safetyCol.size = new Vector3(WallThickness / 0.06f, 1f, 1f);

            // Dark metal sill, head rail, transom bar, and vertical mullions (visual only)
            CreateVisualPrimitive("SillRail", PrimitiveType.Cube, bay,
                new Vector3(wallX, sillHeight + 0.04f, centerZ),
                new Vector3(WallThickness + 0.06f, 0.08f, len), mullionMat, false);
            CreateVisualPrimitive("HeadRail", PrimitiveType.Cube, bay,
                new Vector3(wallX, headerBottom - 0.04f, centerZ),
                new Vector3(WallThickness + 0.04f, 0.08f, len), mullionMat, false);

            if (glassHeight > 2.0f)
            {
                float transomY = headerBottom - 0.55f;
                CreateVisualPrimitive("TransomBar", PrimitiveType.Cube, bay,
                    new Vector3(wallX, transomY, centerZ),
                    new Vector3(0.14f, 0.06f, len), mullionMat, false);
            }

            for (int i = 0; i <= paneCount; i++)
            {
                float mz = Mathf.Lerp(zMin + 0.04f, zMax - 0.04f, (float)i / paneCount);
                CreateVisualPrimitive($"Mullion_{i}", PrimitiveType.Cube, bay,
                    new Vector3(wallX, glassCenterY, mz),
                    new Vector3(0.16f, glassHeight, 0.08f), mullionMat, false);
            }
        }

        private static void BuildWindowBayAlongX(
            string name,
            Transform parent,
            float wallZ,
            float xMin,
            float xMax,
            float sillHeight,
            float headerBottom,
            int paneCount,
            Material wallMat,
            Material glassMat,
            Material mullionMat)
        {
            Transform bay = new GameObject(name).transform;
            bay.SetParent(parent, false);

            float len = xMax - xMin;
            float centerX = (xMin + xMax) * 0.5f;
            float glassHeight = headerBottom - sillHeight;
            float glassCenterY = sillHeight + glassHeight * 0.5f;
            float headerHeight = CeilingHeight - headerBottom;

            // Kickplate & Header (solid wall + solid collider)
            CreateSolidBox("Kickplate", bay,
                new Vector3(centerX, sillHeight * 0.5f, wallZ),
                new Vector3(len, sillHeight, WallThickness), wallMat);
            CreateSolidBox("Header", bay,
                new Vector3(centerX, headerBottom + headerHeight * 0.5f, wallZ),
                new Vector3(len, headerHeight, WallThickness), wallMat);

            // Transparent URP Glass Pane WITH full-thickness safety BoxCollider so players can NEVER fall out
            GameObject glassPane = CreateVisualPrimitive("GlassPane", PrimitiveType.Cube, bay,
                new Vector3(centerX, glassCenterY, wallZ),
                new Vector3(len, glassHeight, 0.06f), glassMat, false);
            BoxCollider safetyCol = glassPane.AddComponent<BoxCollider>();
            safetyCol.isTrigger = false;
            safetyCol.size = new Vector3(1f, 1f, WallThickness / 0.06f);

            // Dark metal sill, head rail, transom bar, and vertical mullions (visual only)
            CreateVisualPrimitive("SillRail", PrimitiveType.Cube, bay,
                new Vector3(centerX, sillHeight + 0.04f, wallZ),
                new Vector3(len, 0.08f, WallThickness + 0.06f), mullionMat, false);
            CreateVisualPrimitive("HeadRail", PrimitiveType.Cube, bay,
                new Vector3(centerX, headerBottom - 0.04f, wallZ),
                new Vector3(len, 0.08f, WallThickness + 0.04f), mullionMat, false);

            float transomY = headerBottom - 0.60f;
            CreateVisualPrimitive("TransomBar", PrimitiveType.Cube, bay,
                new Vector3(centerX, transomY, wallZ),
                new Vector3(len, 0.06f, 0.14f), mullionMat, false);

            for (int i = 0; i <= paneCount; i++)
            {
                float mx = Mathf.Lerp(xMin + 0.04f, xMax - 0.04f, (float)i / paneCount);
                CreateVisualPrimitive($"Mullion_{i}", PrimitiveType.Cube, bay,
                    new Vector3(mx, glassCenterY, wallZ),
                    new Vector3(0.08f, glassHeight, 0.16f), mullionMat, false);
            }
        }

        // --------------------------------------------------------------------
        // 3. Forced-Perspective Low-Poly Fake NYC Skyline (26 Towers, 0 Colliders)
        // --------------------------------------------------------------------

        private static int BuildNycSkylineBackdrop(Scene scene, UpgradeAssets assets)
        {
            GameObject rootGo = new GameObject(NycSkylineRootName);
            SceneManager.MoveGameObjectToScene(rootGo, scene);
            Transform root = rootGo.transform;

            TowerSpec[] specs =
            {
                // ---- SOUTH MANHATTAN SKYLINE (z = -28..-58, 12 towers incl. 3 iconic landmarks) ----
                new TowerSpec { Name = "Iconic_EmpireState", X = -15f, Z = -46f, Width = 8.4f, Depth = 7.2f, TotalHeight = 65f, TopY = 36f, Style = LandmarkStyle.EmpireState, HasBeacon = true, UseCoolGlass = false },
                new TowerSpec { Name = "Iconic_Chrysler", X = 17f, Z = -45f, Width = 7.6f, Depth = 7.6f, TotalHeight = 61f, TopY = 34f, Style = LandmarkStyle.Chrysler, HasBeacon = true, UseCoolGlass = false },
                new TowerSpec { Name = "Iconic_OneWTC", X = 1f, Z = -55f, Width = 9.0f, Depth = 9.0f, TotalHeight = 65f, TopY = 40f, Style = LandmarkStyle.OneWtc, HasBeacon = true, UseCoolGlass = true },

                new TowerSpec { Name = "NYC_South_01", X = -33f, Z = -34f, Width = 7.5f, Depth = 6.8f, TotalHeight = 36f, TopY = 14f, Style = LandmarkStyle.SteppedSetback, HasBeacon = false, UseCoolGlass = false },
                new TowerSpec { Name = "NYC_South_02", X = -24f, Z = -31f, Width = 6.2f, Depth = 6.0f, TotalHeight = 28f, TopY = 8f, Style = LandmarkStyle.StandardBox, HasBeacon = false, UseCoolGlass = true },
                new TowerSpec { Name = "NYC_South_03", X = -8f, Z = -33f, Width = 5.8f, Depth = 5.5f, TotalHeight = 30f, TopY = 10f, Style = LandmarkStyle.TwinPenthouse, HasBeacon = false, UseCoolGlass = false },
                new TowerSpec { Name = "NYC_South_04", X = 8f, Z = -32f, Width = 6.4f, Depth = 6.2f, TotalHeight = 32f, TopY = 11f, Style = LandmarkStyle.SteppedSetback, HasBeacon = false, UseCoolGlass = true },
                new TowerSpec { Name = "NYC_South_05", X = 26f, Z = -34f, Width = 7.0f, Depth = 6.4f, TotalHeight = 35f, TopY = 13f, Style = LandmarkStyle.StandardBox, HasBeacon = false, UseCoolGlass = false },
                new TowerSpec { Name = "NYC_South_06", X = 35f, Z = -39f, Width = 8.0f, Depth = 7.2f, TotalHeight = 44f, TopY = 20f, Style = LandmarkStyle.SteppedSetback, HasBeacon = true, UseCoolGlass = true },
                new TowerSpec { Name = "NYC_South_07", X = -42f, Z = -48f, Width = 8.8f, Depth = 8.0f, TotalHeight = 50f, TopY = 24f, Style = LandmarkStyle.SteppedSetback, HasBeacon = true, UseCoolGlass = false },
                new TowerSpec { Name = "NYC_South_08", X = -27f, Z = -56f, Width = 8.2f, Depth = 7.6f, TotalHeight = 54f, TopY = 27f, Style = LandmarkStyle.TwinPenthouse, HasBeacon = true, UseCoolGlass = true },
                new TowerSpec { Name = "NYC_South_09", X = 29f, Z = -54f, Width = 8.5f, Depth = 7.8f, TotalHeight = 52f, TopY = 26f, Style = LandmarkStyle.SteppedSetback, HasBeacon = true, UseCoolGlass = false },

                // ---- WEST MANHATTAN SKYLINE (x = -36..-58, 7 towers outside JK Morgan) ----
                new TowerSpec { Name = "NYC_West_01", X = -38f, Z = -18f, Width = 6.5f, Depth = 7.2f, TotalHeight = 34f, TopY = 12f, Style = LandmarkStyle.SteppedSetback, HasBeacon = false, UseCoolGlass = false },
                new TowerSpec { Name = "NYC_West_02", X = -41f, Z = -8f, Width = 7.2f, Depth = 6.6f, TotalHeight = 42f, TopY = 18f, Style = LandmarkStyle.TwinPenthouse, HasBeacon = true, UseCoolGlass = false },
                new TowerSpec { Name = "NYC_West_03", X = -39f, Z = 3f, Width = 6.4f, Depth = 7.0f, TotalHeight = 30f, TopY = 9f, Style = LandmarkStyle.StandardBox, HasBeacon = false, UseCoolGlass = true },
                new TowerSpec { Name = "NYC_West_04", X = -48f, Z = -24f, Width = 8.0f, Depth = 8.2f, TotalHeight = 52f, TopY = 26f, Style = LandmarkStyle.SteppedSetback, HasBeacon = true, UseCoolGlass = true },
                new TowerSpec { Name = "NYC_West_05", X = -53f, Z = -11f, Width = 8.6f, Depth = 8.4f, TotalHeight = 58f, TopY = 31f, Style = LandmarkStyle.SteppedSetback, HasBeacon = true, UseCoolGlass = false },
                new TowerSpec { Name = "NYC_West_06", X = -50f, Z = 2f, Width = 7.8f, Depth = 7.4f, TotalHeight = 46f, TopY = 21f, Style = LandmarkStyle.TwinPenthouse, HasBeacon = false, UseCoolGlass = false },
                new TowerSpec { Name = "NYC_West_07", X = -44f, Z = 13f, Width = 7.0f, Depth = 6.8f, TotalHeight = 26f, TopY = 6f, Style = LandmarkStyle.StandardBox, HasBeacon = false, UseCoolGlass = true },

                // ---- EAST MANHATTAN SKYLINE (x = +36..+58, 7 towers outside Coldman Snacks) ----
                new TowerSpec { Name = "NYC_East_01", X = 38f, Z = -18f, Width = 6.6f, Depth = 7.0f, TotalHeight = 36f, TopY = 14f, Style = LandmarkStyle.SteppedSetback, HasBeacon = false, UseCoolGlass = true },
                new TowerSpec { Name = "NYC_East_02", X = 40f, Z = -7f, Width = 7.0f, Depth = 6.8f, TotalHeight = 44f, TopY = 20f, Style = LandmarkStyle.SteppedSetback, HasBeacon = true, UseCoolGlass = true },
                new TowerSpec { Name = "NYC_East_03", X = 39f, Z = 4f, Width = 6.2f, Depth = 6.6f, TotalHeight = 28f, TopY = 8f, Style = LandmarkStyle.StandardBox, HasBeacon = false, UseCoolGlass = false },
                new TowerSpec { Name = "NYC_East_04", X = 49f, Z = -23f, Width = 8.2f, Depth = 7.8f, TotalHeight = 54f, TopY = 27f, Style = LandmarkStyle.TwinPenthouse, HasBeacon = true, UseCoolGlass = false },
                new TowerSpec { Name = "NYC_East_05", X = 54f, Z = -9f, Width = 8.8f, Depth = 8.4f, TotalHeight = 60f, TopY = 33f, Style = LandmarkStyle.SteppedSetback, HasBeacon = true, UseCoolGlass = true },
                new TowerSpec { Name = "NYC_East_06", X = 50f, Z = 3f, Width = 7.6f, Depth = 7.2f, TotalHeight = 42f, TopY = 18f, Style = LandmarkStyle.StandardBox, HasBeacon = false, UseCoolGlass = false },
                new TowerSpec { Name = "NYC_East_07", X = 44f, Z = 13f, Width = 6.8f, Depth = 6.8f, TotalHeight = 22f, TopY = 4f, Style = LandmarkStyle.StandardBox, HasBeacon = false, UseCoolGlass = true }
            };

            for (int i = 0; i < specs.Length; i++)
            {
                BuildTower(root, specs[i], assets);
            }

            EditorUtility.SetDirty(rootGo);
            return specs.Length;
        }

        private static void BuildTower(Transform parent, TowerSpec spec, UpgradeAssets assets)
        {
            Transform tower = new GameObject(spec.Name).transform;
            tower.SetParent(parent, false);
            tower.position = new Vector3(spec.X, 0f, spec.Z);

            Material bodyMat = spec.UseCoolGlass ? assets.NycSkyscraperCoolMat : assets.NycSkyscraperMat;
            float baseY = spec.TopY - spec.TotalHeight;

            switch (spec.Style)
            {
                case LandmarkStyle.EmpireState:
                    BuildEmpireStateSilhouette(tower, baseY, spec, bodyMat, assets);
                    break;

                case LandmarkStyle.Chrysler:
                    BuildChryslerSilhouette(tower, baseY, spec, bodyMat, assets);
                    break;

                case LandmarkStyle.OneWtc:
                    BuildOneWtcSilhouette(tower, baseY, spec, bodyMat, assets);
                    break;

                case LandmarkStyle.SteppedSetback:
                {
                    float mainH = spec.TotalHeight * 0.72f;
                    float midH = spec.TotalHeight * 0.20f;
                    float crownH = spec.TotalHeight * 0.08f;

                    CreateSkylineBox("MainShaft", tower, new Vector3(0f, baseY + mainH * 0.5f, 0f),
                        new Vector3(spec.Width, mainH, spec.Depth), bodyMat);
                    CreateSkylineBox("SetbackMid", tower, new Vector3(0f, baseY + mainH + midH * 0.5f, 0f),
                        new Vector3(spec.Width * 0.74f, midH, spec.Depth * 0.74f), bodyMat);
                    CreateSkylineBox("Crown", tower, new Vector3(0f, baseY + mainH + midH + crownH * 0.5f, 0f),
                        new Vector3(spec.Width * 0.48f, crownH, spec.Depth * 0.48f), assets.NycSpireMat);

                    if (spec.HasBeacon)
                    {
                        AddSpireAndBeacon(tower, spec.TopY, 5.0f, assets);
                    }
                    break;
                }

                case LandmarkStyle.TwinPenthouse:
                {
                    CreateSkylineBox("MainShaft", tower, new Vector3(0f, baseY + spec.TotalHeight * 0.5f, 0f),
                        new Vector3(spec.Width, spec.TotalHeight, spec.Depth), bodyMat);
                    CreateSkylineBox("Penthouse_L", tower, new Vector3(-spec.Width * 0.22f, spec.TopY + 1.4f, 0f),
                        new Vector3(spec.Width * 0.34f, 2.8f, spec.Depth * 0.52f), assets.NycSpireMat);
                    CreateSkylineBox("Penthouse_R", tower, new Vector3(spec.Width * 0.22f, spec.TopY + 1.0f, 0f),
                        new Vector3(spec.Width * 0.30f, 2.0f, spec.Depth * 0.46f), assets.NycSpireMat);

                    if (spec.HasBeacon)
                    {
                        AddSpireAndBeacon(tower, spec.TopY + 2.8f, 3.8f, assets);
                    }
                    break;
                }

                default:
                {
                    CreateSkylineBox("MainShaft", tower, new Vector3(0f, baseY + spec.TotalHeight * 0.5f, 0f),
                        new Vector3(spec.Width, spec.TotalHeight, spec.Depth), bodyMat);
                    CreateSkylineBox("RoofParapet", tower, new Vector3(0f, spec.TopY + 0.45f, 0f),
                        new Vector3(spec.Width * 0.92f, 0.9f, spec.Depth * 0.92f), assets.NycSpireMat);
                    break;
                }
            }
        }

        private static void BuildEmpireStateSilhouette(Transform tower, float baseY, TowerSpec spec, Material bodyMat, UpgradeAssets assets)
        {
            float y = baseY;
            // Tier 1: Podium base
            float h1 = spec.TotalHeight * 0.24f;
            CreateSkylineBox("ESB_Podium", tower, new Vector3(0f, y + h1 * 0.5f, 0f),
                new Vector3(spec.Width * 1.25f, h1, spec.Depth * 1.15f), bodyMat);
            y += h1;

            // Tier 2: Main Art Deco shaft
            float h2 = spec.TotalHeight * 0.46f;
            CreateSkylineBox("ESB_MainShaft", tower, new Vector3(0f, y + h2 * 0.5f, 0f),
                new Vector3(spec.Width * 0.92f, h2, spec.Depth * 0.85f), bodyMat);
            y += h2;

            // Tier 3: First setback
            float h3 = spec.TotalHeight * 0.16f;
            CreateSkylineBox("ESB_Setback1", tower, new Vector3(0f, y + h3 * 0.5f, 0f),
                new Vector3(spec.Width * 0.66f, h3, spec.Depth * 0.62f), bodyMat);
            y += h3;

            // Tier 4: Observatory crown + warm glowing uplight ring
            float h4 = spec.TotalHeight * 0.14f;
            CreateSkylineBox("ESB_Observatory", tower, new Vector3(0f, y + h4 * 0.5f, 0f),
                new Vector3(spec.Width * 0.42f, h4, spec.Depth * 0.42f), bodyMat);
            CreateSkylineBox("ESB_CrownGlowRing", tower, new Vector3(0f, y + h4 - 0.5f, 0f),
                new Vector3(spec.Width * 0.45f, 0.9f, spec.Depth * 0.45f), assets.NycCrownGlowMat);
            y += h4;

            // Mooring mast + tall tapered needle spire + aviation beacon
            CreateSkylineCylinder("ESB_MooringMast", tower, new Vector3(0f, y + 2.6f, 0f),
                new Vector3(1.5f, 2.6f, 1.5f), assets.NycSpireMat);
            AddSpireAndBeacon(tower, y + 5.2f, 9.5f, assets);
        }

        private static void BuildChryslerSilhouette(Transform tower, float baseY, TowerSpec spec, Material bodyMat, UpgradeAssets assets)
        {
            float y = baseY;
            float hMain = spec.TotalHeight * 0.72f;
            CreateSkylineBox("Chrysler_Shaft", tower, new Vector3(0f, y + hMain * 0.5f, 0f),
                new Vector3(spec.Width, hMain, spec.Depth), bodyMat);
            y += hMain;

            // Stepped Art Deco terraced silver/gold crown (5 narrowing tiers)
            float crownTotal = spec.TotalHeight * 0.28f;
            int tiers = 5;
            float tierH = crownTotal / tiers;
            for (int t = 0; t < tiers; t++)
            {
                float frac = 1f - (t * 0.17f);
                Material tierMat = (t % 2 == 0) ? assets.NycSpireMat : assets.NycCrownGlowMat;
                CreateSkylineBox($"Chrysler_CrownTier_{t}", tower, new Vector3(0f, y + tierH * 0.5f, 0f),
                    new Vector3(spec.Width * 0.78f * frac, tierH * 0.96f, spec.Depth * 0.78f * frac), tierMat);
                y += tierH;
            }

            AddSpireAndBeacon(tower, y, 8.5f, assets);
        }

        private static void BuildOneWtcSilhouette(Transform tower, float baseY, TowerSpec spec, Material bodyMat, UpgradeAssets assets)
        {
            // Stacked tapering chamfered prism shaft (alternating 45-degree rotated inner chamfer for iconic faceted silhouette)
            int segments = 4;
            float segH = spec.TotalHeight / segments;
            float y = baseY;

            for (int s = 0; s < segments; s++)
            {
                float scale = Mathf.Lerp(1.0f, 0.74f, (float)s / (segments - 1));
                CreateSkylineBox($"OneWTC_Shaft_{s}", tower, new Vector3(0f, y + segH * 0.5f, 0f),
                    new Vector3(spec.Width * scale, segH + 0.1f, spec.Depth * scale), bodyMat);

                GameObject chamfer = CreateSkylineBox($"OneWTC_Facet_{s}", tower, new Vector3(0f, y + segH * 0.5f, 0f),
                    new Vector3(spec.Width * scale * 0.90f, segH, spec.Depth * scale * 0.90f), bodyMat);
                chamfer.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
                y += segH;
            }

            // Communications ring + tall broadcast needle + beacon
            CreateSkylineCylinder("OneWTC_CommRing", tower, new Vector3(0f, y + 1.0f, 0f),
                new Vector3(spec.Width * 0.52f, 1.0f, spec.Depth * 0.52f), assets.NycCrownGlowMat);
            AddSpireAndBeacon(tower, y + 2.0f, 11.0f, assets);
        }

        private static void AddSpireAndBeacon(Transform tower, float baseY, float spireHeight, UpgradeAssets assets)
        {
            CreateSkylineCylinder("SpireNeedle", tower, new Vector3(0f, baseY + spireHeight * 0.5f, 0f),
                new Vector3(0.32f, spireHeight * 0.5f, 0.32f), assets.NycSpireMat);
            CreateVisualPrimitive("AviationBeacon", PrimitiveType.Sphere, tower,
                new Vector3(0f, baseY + spireHeight + 0.25f, 0f),
                new Vector3(0.65f, 0.65f, 0.65f), assets.NycBeaconRedMat, false);
        }

        private static GameObject CreateSkylineBox(string name, Transform parent, Vector3 localPos, Vector3 size, Material mat)
        {
            return CreateVisualPrimitive(name, PrimitiveType.Cube, parent, localPos, size, mat, false);
        }

        private static GameObject CreateSkylineCylinder(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            return CreateVisualPrimitive(name, PrimitiveType.Cylinder, parent, localPos, scale, mat, false);
        }

        // --------------------------------------------------------------------
        // 4. Golden-Hour Office Lighting & URP Volume Polish
        // --------------------------------------------------------------------

        private static int ApplyGoldenHourLightingAndAtmosphere(Scene scene, UpgradeAssets assets)
        {
            // Skybox & Golden-Dusk Aerial Perspective Fog (starts at 38m so indoor office is 100% fog-free)
            if (assets.GoldenHourSkyboxMat != null)
            {
                RenderSettings.skybox = assets.GoldenHourSkyboxMat;
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("#9EB8D8");
            RenderSettings.ambientEquatorColor = Hex("#C8B9A6");
            RenderSettings.ambientGroundColor = Hex("#4B4650");

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Hex("#D89C72");
            RenderSettings.fogStartDistance = 38f;
            RenderSettings.fogEndDistance = 110f;

            // Directional Sun Light — warm golden-hour slant across skyscraper windows
            Light directionalSun = FindDirectionalLight(scene);
            if (directionalSun == null)
            {
                GameObject sunGo = new GameObject("Directional Light");
                SceneManager.MoveGameObjectToScene(sunGo, scene);
                directionalSun = sunGo.AddComponent<Light>();
                directionalSun.type = LightType.Directional;
            }

            directionalSun.transform.rotation = Quaternion.Euler(22f, 145f, 0f);
            directionalSun.color = Hex("#FFE0B2");
            directionalSun.intensity = 1.35f;
            directionalSun.shadows = LightShadows.Soft;
            directionalSun.shadowStrength = 0.65f;
            RenderSettings.sun = directionalSun;
            EditorUtility.SetDirty(directionalSun);

            // Re-balance ALL indoor Point Lights to eliminate blown-out white ceiling hotspots
            int tunedCount = 0;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                Light[] lights = roots[r].GetComponentsInChildren<Light>(true);
                for (int i = 0; i < lights.Length; i++)
                {
                    Light l = lights[i];
                    if (l.type != LightType.Point)
                    {
                        continue;
                    }

                    string pathName = GetHierarchyHint(l.transform);
                    if (pathName.IndexOf("Maint", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        l.color = Hex("#FF9E3D");
                        l.intensity = 4.5f;
                        tunedCount++;
                    }
                    else if (pathName.IndexOf("Neutral", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             pathName.IndexOf("Lobby", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             pathName.IndexOf("Cafe", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        l.color = Hex("#FFF1DA");
                        l.intensity = 7.5f;
                        tunedCount++;
                    }
                    else if (pathName.IndexOf("FirmA", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             pathName.IndexOf("JKMorgan", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        l.color = Hex("#FFE8C8");
                        l.intensity = 6.5f;
                        tunedCount++;
                    }
                    else if (pathName.IndexOf("FirmB", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             pathName.IndexOf("Coldman", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        l.color = Hex("#F0F6FF");
                        l.intensity = 7.0f;
                        tunedCount++;
                    }
                    else
                    {
                        l.color = Hex("#FFF1DA");
                        l.intensity = Mathf.Min(l.intensity, 7.0f);
                        tunedCount++;
                    }

                    EditorUtility.SetDirty(l);
                }
            }

            return tunedCount;
        }

        private static void UpdateVolumeProfile(Scene scene)
        {
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumeProfilePath);
            }

            if (!profile.TryGet(out Tonemapping tonemapping))
            {
                tonemapping = profile.Add<Tonemapping>(true);
            }
            tonemapping.active = true;
            tonemapping.mode.Override(TonemappingMode.ACES);

            if (!profile.TryGet(out Bloom bloom))
            {
                bloom = profile.Add<Bloom>(true);
            }
            bloom.active = true;
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(0.35f);

            if (!profile.TryGet(out Vignette vignette))
            {
                vignette = profile.Add<Vignette>(true);
            }
            vignette.active = true;
            vignette.intensity.Override(0.18f);

            if (!profile.TryGet(out ColorAdjustments colorAdj))
            {
                colorAdj = profile.Add<ColorAdjustments>(true);
            }
            colorAdj.active = true;
            colorAdj.saturation.Override(8f);
            colorAdj.contrast.Override(5f);

            EditorUtility.SetDirty(profile);

            // Ensure Global Volume in scene references this profile and cameras render post-processing
            GameObject[] roots = scene.GetRootGameObjects();
            Volume foundVol = null;
            for (int r = 0; r < roots.Length; r++)
            {
                Volume vol = roots[r].GetComponentInChildren<Volume>(true);
                if (vol != null && vol.isGlobal)
                {
                    foundVol = vol;
                    vol.sharedProfile = profile;
                    EditorUtility.SetDirty(vol);
                }

                Camera[] cams = roots[r].GetComponentsInChildren<Camera>(true);
                for (int c = 0; c < cams.Length; c++)
                {
                    // Skip disabled CCTV security cameras; enable post-processing on main/overview cameras
                    if (cams[c].name.StartsWith("SecCam_", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    UniversalAdditionalCameraData camData = cams[c].GetComponent<UniversalAdditionalCameraData>();
                    if (camData != null && !camData.renderPostProcessing)
                    {
                        camData.renderPostProcessing = true;
                        EditorUtility.SetDirty(camData);
                    }
                }
            }

            if (foundVol == null)
            {
                GameObject volGo = new GameObject("Global Volume");
                SceneManager.MoveGameObjectToScene(volGo, scene);
                Volume vol = volGo.AddComponent<Volume>();
                vol.isGlobal = true;
                vol.sharedProfile = profile;
                EditorUtility.SetDirty(volGo);
            }
        }

        // --------------------------------------------------------------------
        // 5. World-Space TextMesh Font/Label Upgrade & Ambience Wiring
        // --------------------------------------------------------------------

        private static (int upgradedCount, int renamedCount) UpgradeSceneWorldText(Scene scene, UpgradeAssets assets)
        {
            int upgraded = 0;
            int renamed = 0;

            GameObject[] roots = scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                TextMesh[] meshes = roots[r].GetComponentsInChildren<TextMesh>(true);
                for (int i = 0; i < meshes.Length; i++)
                {
                    TextMesh tm = meshes[i];
                    if (tm == null)
                    {
                        continue;
                    }

                    bool isMonoReadout = IsMonoWorldText(tm.transform);
                    Font targetFont = isMonoReadout ? assets.MonoFont : assets.DisplayFont;
                    Material targetMat = isMonoReadout ? assets.WorldTextMonoMat : assets.WorldTextDisplayMat;

                    if (targetFont != null)
                    {
                        tm.font = targetFont;
                    }

                    MeshRenderer mr = tm.GetComponent<MeshRenderer>();
                    if (mr != null && targetMat != null)
                    {
                        mr.sharedMaterial = targetMat;
                        EditorUtility.SetDirty(mr);
                    }

                    string originalText = tm.text ?? string.Empty;
                    string updatedText = RenameLegacyFirmLabels(originalText);
                    if (!string.Equals(originalText, updatedText, StringComparison.Ordinal))
                    {
                        tm.text = updatedText;
                        renamed++;
                    }

                    EditorUtility.SetDirty(tm);
                    upgraded++;
                }
            }

            return (upgraded, renamed);
        }

        private static bool IsMonoWorldText(Transform t)
        {
            string hint = GetHierarchyHint(t);
            return hint.IndexOf("StockTicker_TextMesh", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   hint.IndexOf("PerformanceBoard_TextMesh", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   hint.IndexOf("BoardroomScreen", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   hint.IndexOf("BoardroomStrategyScreen", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string RenameLegacyFirmLabels(string input)
        {
            if (string.IsNullOrEmpty(input))
            {
                return input;
            }

            string result = input;
            result = Regex.Replace(result, @"\bAPEX\s+CAPITAL\b", "JK MORGAN", RegexOptions.IgnoreCase);
            result = Regex.Replace(result, @"\bFIRM\s+A\b", "JK MORGAN", RegexOptions.IgnoreCase);
            result = Regex.Replace(result, @"\bCRIMSON\s+CAPITAL\b", "COLDMAN SNACKS", RegexOptions.IgnoreCase);
            result = Regex.Replace(result, @"\bCRIMSON\b", "COLDMAN SNACKS", RegexOptions.IgnoreCase);
            result = Regex.Replace(result, @"\bFIRM\s+B\b", "COLDMAN SNACKS", RegexOptions.IgnoreCase);
            return result;
        }

        private static string WireOfficeAmbienceManager(Scene scene)
        {
            Type ambienceType = ResolveAmbienceManagerType();
            if (ambienceType == null)
            {
                Debug.LogWarning(
                    "[SkyscraperWindowAndLightingUpgrade] Type 'RivalFirms.OfficeAmbienceAndFoleyManager' not found in loaded assemblies yet. " +
                    "Re-run 'Rival Firms/Apply NYC Skyline, Fonts & Lighting' once OfficeAmbienceAndFoleyManager.cs is compiled.");
                return "pending (OfficeAmbienceAndFoleyManager script not compiled yet)";
            }

            GameObject[] roots = scene.GetRootGameObjects();

            // Idempotency check: if already present anywhere in the scene, keep it
            for (int i = 0; i < roots.Length; i++)
            {
                Component existing = roots[i].GetComponentInChildren(ambienceType, true);
                if (existing != null)
                {
                    return $"already present on '{existing.gameObject.name}'";
                }
            }

            // Prefer StepBSystems, else AudioSystems, else create AudioSystems
            GameObject target = FindRootGameObject(scene, "StepBSystems")
                ?? FindRootGameObject(scene, "AudioSystems");

            bool createdNew = false;
            if (target == null)
            {
                target = new GameObject("AudioSystems");
                SceneManager.MoveGameObjectToScene(target, scene);
                createdNew = true;
            }

            target.AddComponent(ambienceType);
            EditorUtility.SetDirty(target);

            return createdNew
                ? $"added on new '{target.name}'"
                : $"added on existing '{target.name}'";
        }

        private static Type ResolveAmbienceManagerType()
        {
            Type direct = Type.GetType("RivalFirms.OfficeAmbienceAndFoleyManager, Assembly-CSharp");
            if (direct != null && typeof(Component).IsAssignableFrom(direct))
            {
                return direct;
            }

            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                Type t = assemblies[i].GetType("RivalFirms.OfficeAmbienceAndFoleyManager", false);
                if (t != null && typeof(Component).IsAssignableFrom(t))
                {
                    return t;
                }
            }

            return null;
        }

        // --------------------------------------------------------------------
        // Helpers
        // --------------------------------------------------------------------

        private static GameObject CreateSolidBox(string name, Transform parent, Vector3 pos, Vector3 size, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;

            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null)
            {
                r.sharedMaterial = mat;
            }

            return go;
        }

        private static GameObject CreateVisualPrimitive(
            string name,
            PrimitiveType primitiveType,
            Transform parent,
            Vector3 localPos,
            Vector3 localScale,
            Material mat,
            bool castShadows)
        {
            GameObject go = GameObject.CreatePrimitive(primitiveType);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;

            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                UnityEngine.Object.DestroyImmediate(col);
            }

            Renderer r = go.GetComponent<Renderer>();
            if (r != null)
            {
                if (mat != null)
                {
                    r.sharedMaterial = mat;
                }

                r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.receiveShadows = castShadows;
            }

            return go;
        }

        private static Material CreateOrUpdateLitMaterial(Shader shader, string assetPath, Color color, float metallic, float smoothness)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, assetPath);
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

        private static Material CreateOrUpdateEmissiveMaterial(Shader shader, string assetPath, Color baseColor, Color emissionColor)
        {
            Material mat = CreateOrUpdateLitMaterial(shader, assetPath, baseColor, 0.1f, 0.5f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emissionColor);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateGlassMaterial(Shader shader, string assetPath, Color tint)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Metallic", 0.05f);
            mat.SetFloat("_Smoothness", 0.92f);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_AlphaClip", 0f);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Light FindDirectionalLight(Scene scene)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                Light[] lights = roots[r].GetComponentsInChildren<Light>(true);
                for (int i = 0; i < lights.Length; i++)
                {
                    if (lights[i].type == LightType.Directional)
                    {
                        return lights[i];
                    }
                }
            }

            return null;
        }

        private static string GetHierarchyHint(Transform t)
        {
            if (t == null) return string.Empty;
            string p1 = t.parent != null ? t.parent.name : string.Empty;
            string p2 = (t.parent != null && t.parent.parent != null) ? t.parent.parent.name : string.Empty;
            return $"{p2}/{p1}/{t.name}";
        }

        private static Transform FindRootTransform(Scene scene, string rootName)
        {
            GameObject go = FindRootGameObject(scene, rootName);
            return go != null ? go.transform : null;
        }

        private static GameObject FindRootGameObject(Scene scene, string rootName)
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

        private static void DestroyRootIfExists(Scene scene, string rootName)
        {
            GameObject existing = FindRootGameObject(scene, rootName);
            if (existing != null)
            {
                UnityEngine.Object.DestroyImmediate(existing);
            }
        }

        private static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;
        }
    }
}
