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
    /// Idempotent Milestone 2 Editor wiring utility for "Rival Firms".
    /// Creates/updates the 5 StockDefinition ScriptableObject assets and wires
    /// MarketManager, MatchLoopManager, DeskTerminalUI, MatchHud, wall-mounted
    /// Stock Tickers, Performance Boards, Analyst Desk PCs, and Boss Main Terminals
    /// in Assets/Scenes/AcrossTheHall.unity.
    /// </summary>
    public static class Milestone2SceneWiring
    {
        private const string ScenePath = "Assets/Scenes/AcrossTheHall.unity";
        private const string StocksDir = "Assets/Data/Stocks";
        private const string WorldTextMatPath = "Assets/Materials/Graybox/Mat_WorldText.mat";
        private const string ManagersRootName = "Milestone2Systems";

        private readonly struct StockSeed
        {
            public readonly string FileName;
            public readonly string Ticker;
            public readonly string CompanyName;
            public readonly string Description;
            public readonly float BasePrice;
            public readonly float Volatility;
            public readonly Color AccentColor;
            public readonly string[] PositiveTips;
            public readonly string[] NegativeTips;

            public StockSeed(
                string fileName,
                string ticker,
                string companyName,
                string description,
                float basePrice,
                float volatility,
                Color accentColor,
                string[] positiveTips,
                string[] negativeTips)
            {
                FileName = fileName;
                Ticker = ticker;
                CompanyName = companyName;
                Description = description;
                BasePrice = basePrice;
                Volatility = volatility;
                AccentColor = accentColor;
                PositiveTips = positiveTips;
                NegativeTips = negativeTips;
            }
        }

        [MenuItem("Rival Firms/Wire Milestone 2 Market & Terminals")]
        public static string WireMilestone2()
        {
            // 1. Create or update the 5 StockDefinition ScriptableObject assets
            StockDefinition[] stockAssets = CreateOrUpdateStockAssets();

            // 2. Open AcrossTheHall.unity if not already active
            Scene scene = SceneManager.GetActiveScene();
            if (!string.Equals(scene.path, ScenePath, StringComparison.OrdinalIgnoreCase))
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            if (!scene.IsValid())
            {
                throw new InvalidOperationException($"Could not open scene at {ScenePath}");
            }

            // 3. Idempotently replace Milestone2Systems root object
            WireManagersRoot(scene, stockAssets);

            // 4. Wire Firm A & Firm B displays and terminals
            Material worldTextMat = LoadOrFallbackWorldTextMaterial();

            int tickersWired = 0;
            int boardsWired = 0;
            int analystDesksWired = 0;
            int bossTerminalsWired = 0;

            WireFirmOffice(
                scene,
                "FirmA_Office",
                FirmId.FirmA,
                "JK Morgan",
                -1f,
                worldTextMat,
                ref tickersWired,
                ref boardsWired,
                ref analystDesksWired,
                ref bossTerminalsWired);

            WireFirmOffice(
                scene,
                "FirmB_Office",
                FirmId.FirmB,
                "Coldman Snacks",
                +1f,
                worldTextMat,
                ref tickersWired,
                ref boardsWired,
                ref analystDesksWired,
                ref bossTerminalsWired);

            // 5. Save scene & assets
            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
            if (!saved)
            {
                throw new InvalidOperationException($"Failed to save scene at {ScenePath}");
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            int totalTerminals = analystDesksWired + bossTerminalsWired;
            string summary =
                $"Milestone 2 wired in {ScenePath}: " +
                $"{stockAssets.Length} StockDefinition assets in {StocksDir}, " +
                $"1 {ManagersRootName} root (MarketManager, MatchLoopManager, DeskTerminalUI, MatchHud), " +
                $"{tickersWired} Stock Tickers, " +
                $"{boardsWired} Performance Boards, " +
                $"{analystDesksWired} Analyst Desk PCs + {bossTerminalsWired} Boss Main Terminals ({totalTerminals} terminals total).";

            Debug.Log($"[Milestone2SceneWiring] {summary}");
            return summary;
        }

        // --------------------------------------------------------------------
        // 1. StockDefinition ScriptableObject Assets
        // --------------------------------------------------------------------

        private static StockDefinition[] CreateOrUpdateStockAssets()
        {
            EnsureFolder("Assets", "Data");
            EnsureFolder("Assets/Data", "Stocks");

            StockSeed[] seeds =
            {
                new StockSeed(
                    "Stock_BEAN.asset",
                    "BEAN",
                    "BeanCorp",
                    "Industrial coffee & questionable legumes",
                    100f,
                    0.06f,
                    Hex("#C68B3C"),
                    new[]
                    {
                        "BeanCorp's new 'Triple-Shiver' espresso passed FDA taste tests after the inspector stopped blinking for 14 hours.",
                        "Rumor: BeanCorp just secured an exclusive legume-slurry contract for every airport lounge on the East Coast.",
                        "Leaked memo: BeanCorp's dark roast accidentally yields 300% more caffeine per bean. Analysts expect a buying frenzy.",
                        "BeanCorp CFO caught ordering a solid-gold French press — quarterly earnings are about to explode."
                    },
                    new[]
                    {
                        "Health inspectors found a BeanCorp silo filled 40% with roasted gravel. Recall imminent.",
                        "BeanCorp's 'Decaf Supreme' tested positive for jet fuel and zero coffee. Dump before the bell.",
                        "A viral video shows BeanCorp's mascot fainting from their own cold brew. Expect a sharp selloff.",
                        "BeanCorp's main bean barge just got impounded for smuggling suspiciously loud lentils."
                    }),

                new StockSeed(
                    "Stock_ASBS.asset",
                    "ASBS",
                    "AsbestosOS",
                    "Retro enterprise operating systems",
                    85f,
                    0.05f,
                    Hex("#5B7FA6"),
                    new[]
                    {
                        "AsbestosOS 98 just won a 20-year government contract because nobody else still supports floppy disks.",
                        "Insider word: Three major banks are migrating BACK to AsbestosOS after their cloud servers caught fire.",
                        "AsbestosOS's new 'Zero-Update Guarantee' is trending among furious sysadmins. Demand is surging.",
                        "Leaked benchmark: AsbestosOS boots in 0.4 seconds because it completely ignores modern security checks."
                    },
                    new[]
                    {
                        "AsbestosOS's Y2K26 patch accidentally turned 40,000 enterprise spreadsheets into Minesweeper.",
                        "Whistleblower reveals AsbestosOS's 'firewall' is literally a JPEG of a brick wall. Crash incoming.",
                        "AsbestosOS headquarters lost its own source code on a magnetized Zip disk. Expect panic selling.",
                        "Class-action suit filed after AsbestosOS's screensaver permanently burned Clippy's cousin into 10,000 monitors."
                    }),

                new StockSeed(
                    "Stock_HONK.asset",
                    "HONK",
                    "ClownCoin",
                    "Highly volatile circus cryptocurrency",
                    40f,
                    0.14f,
                    Hex("#FF4FA3"),
                    new[]
                    {
                        "A billionaire just tweeted a single balloon-animal emoji. ClownCoin retail volume is going parabolic.",
                        "ClownCoin's new 'Proof-of-Honk' consensus algorithm was endorsed by three unicycling hedge fund managers.",
                        "Major fast-food chain rumored to accept ClownCoin at the drive-thru by Friday. Moon mission imminent.",
                        "ClownCoin devs burned 10 million tokens inside a tiny car. Scarcity rally incoming!"
                    },
                    new[]
                    {
                        "ClownCoin's lead developer just vanished into a suspiciously small sedan with the liquidity pool.",
                        "ClownCoin's blockchain halted for 4 hours because someone forgot to wind the server crank.",
                        "Regulators classified ClownCoin as 'legally a prank.' Prepare for a vertical nosedive.",
                        "A rogue trading bot accidentally dumped 80% of ClownCoin supply while trying to buy rubber chickens."
                    }),

                new StockSeed(
                    "Stock_MEAT.asset",
                    "MEAT",
                    "SynthMeat",
                    "Lab-grown mystery protein",
                    120f,
                    0.07f,
                    Hex("#E05252"),
                    new[]
                    {
                        "SynthMeat's new 'Ribeye-ish Cube' beat real steak in a blind taste test (participants were very hungry).",
                        "Breaking leak: SynthMeat landed a nationwide school-cafeteria deal for 'Unidentifiable Nuggets.'",
                        "SynthMeat scientists finally stopped the burger patties from humming softly at night. Stock set to soar.",
                        "Celebrity chef endorses SynthMeat's 'Prime Cube' as 'aggressively chewable.' Pre-market orders spiking."
                    },
                    new[]
                    {
                        "SynthMeat recalls Batch #404 after several steaks reportedly rolled off the grill on their own.",
                        "Lab audit reveals SynthMeat's secret umami ingredient is mostly recycled gym-mat foam.",
                        "A SynthMeat factory vat achieved mild sentience and unionized. Production halted indefinitely.",
                        "Food critic hospitalized with 'confused taste buds' after sampling SynthMeat's new Lobster-Adjacent Loaf."
                    }),

                new StockSeed(
                    "Stock_BOOM.asset",
                    "BOOM",
                    "NapalmToys",
                    "Slightly hazardous children's entertainment",
                    150f,
                    0.09f,
                    Hex("#F28C28"),
                    new[]
                    {
                        "NapalmToys' 'Lil' Foundry Molten Playset' just sold out for the holidays in 11 minutes flat.",
                        "Defense contractors are bulk-ordering NapalmToys' 'Super Soaker Thermite Edition.' Huge quarter ahead.",
                        "NapalmToys dodged another safety ban by rebranding its lawn darts as 'aerodynamic garden pegs.'",
                        "Viral unboxing video of NapalmToys' 'Pocket Volcano' hit 50M views (eyebrows grew back). Rally incoming!"
                    },
                    new[]
                    {
                        "Consumer Safety Board raided NapalmToys after the 'Easy-Bake Plasma Oven' melted through a suburb.",
                        "NapalmToys' annual shareholder picnic ended early when the piñata turned out to be a prototype.",
                        "Insurance companies just blacklisted every store carrying NapalmToys' 'Sparkler Plushies.' Sell fast.",
                        "NapalmToys recalled 200,000 'Bouncy Grenades' after discovering they only bounced once."
                    })
            };

            StockDefinition[] assets = new StockDefinition[seeds.Length];
            for (int i = 0; i < seeds.Length; i++)
            {
                StockSeed seed = seeds[i];
                string assetPath = $"{StocksDir}/{seed.FileName}";

                StockDefinition asset = AssetDatabase.LoadAssetAtPath<StockDefinition>(assetPath);
                bool isNew = asset == null;
                if (isNew)
                {
                    asset = ScriptableObject.CreateInstance<StockDefinition>();
                    AssetDatabase.CreateAsset(asset, assetPath);
                }

                SerializedObject so = new SerializedObject(asset);
                TrySetString(so, seed.Ticker, "ticker", "tickerSymbol", "symbol");
                TrySetString(so, seed.CompanyName, "companyName", "displayName", "stockName");
                TrySetString(so, seed.Description, "description", "tagline", "flavorText", "summary");
                TrySetFloat(so, seed.BasePrice, "basePrice", "initialPrice", "startingPrice");
                TrySetFloat(so, seed.Volatility, "volatility", "priceVolatility");
                TrySetColor(so, seed.AccentColor, "accentColor", "brandColor", "tickerColor", "color");
                TrySetStringArray(so, seed.PositiveTips, "positiveTipTemplates", "positiveTips", "bullishTipTemplates", "surgeTipTemplates");
                TrySetStringArray(so, seed.NegativeTips, "negativeTipTemplates", "negativeTips", "bearishTipTemplates", "crashTipTemplates");
                so.ApplyModifiedPropertiesWithoutUndo();

                EditorUtility.SetDirty(asset);
                assets[i] = asset;
            }

            return assets;
        }

        // --------------------------------------------------------------------
        // 2. Milestone2Systems Manager Root
        // --------------------------------------------------------------------

        private static void WireManagersRoot(Scene scene, StockDefinition[] stockAssets)
        {
            // Remove any existing Milestone2Systems root so re-running never creates duplicates
            GameObject[] rootObjects = scene.GetRootGameObjects();
            for (int i = 0; i < rootObjects.Length; i++)
            {
                if (rootObjects[i] != null &&
                    (rootObjects[i].name == ManagersRootName || rootObjects[i].name == "GameManagers"))
                {
                    UnityEngine.Object.DestroyImmediate(rootObjects[i]);
                }
            }

            GameObject managersRoot = new GameObject(ManagersRootName);
            SceneManager.MoveGameObjectToScene(managersRoot, scene);

            managersRoot.AddComponent<NetworkIdentity>();
            MarketManager marketManager = managersRoot.AddComponent<MarketManager>();
            managersRoot.AddComponent<MatchLoopManager>();
            managersRoot.AddComponent<DeskTerminalUI>();
            managersRoot.AddComponent<MatchHud>();

            SerializedObject marketSo = new SerializedObject(marketManager);
            UnityEngine.Object[] stockObjects = new UnityEngine.Object[stockAssets.Length];
            for (int i = 0; i < stockAssets.Length; i++)
            {
                stockObjects[i] = stockAssets[i];
            }
            TrySetObjectRefArray(marketSo, stockObjects, "stockDefinitions");
            marketSo.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(managersRoot);
        }

        // --------------------------------------------------------------------
        // 3. Firm Office Displays & Terminals Wiring
        // --------------------------------------------------------------------

        private static void WireFirmOffice(
            Scene scene,
            string firmOfficeName,
            FirmId firmId,
            string firmDisplay,
            float side,
            Material worldTextMat,
            ref int tickersWired,
            ref int boardsWired,
            ref int analystDesksWired,
            ref int bossTerminalsWired)
        {
            Transform envRoot = FindRootTransform(scene, "Environment");
            if (envRoot == null)
            {
                throw new InvalidOperationException("Could not find 'Environment' root in scene.");
            }

            Transform firmRoot = envRoot.Find(firmOfficeName);
            if (firmRoot == null)
            {
                throw new InvalidOperationException($"Could not find '{firmOfficeName}' under Environment.");
            }

            Transform tradingFloor = firmRoot.Find("Room_TradingFloor");
            if (tradingFloor != null)
            {
                if (WireStockTicker(tradingFloor, firmId, worldTextMat))
                {
                    tickersWired++;
                }

                if (WirePerformanceBoard(tradingFloor, firmId, side, worldTextMat))
                {
                    boardsWired++;
                }

                // 4 Analyst Desks (AnalystDesk_1 .. AnalystDesk_4)
                for (int i = 1; i <= 4; i++)
                {
                    Transform desk = tradingFloor.Find($"AnalystDesk_{i}");
                    if (desk != null)
                    {
                        WireAnalystDeskTerminal(desk.gameObject, firmId, $"{firmDisplay} Analyst Desk #{i}");
                        analystDesksWired++;
                    }
                    else
                    {
                        Debug.LogWarning($"[Milestone2SceneWiring] Missing {firmOfficeName}/Room_TradingFloor/AnalystDesk_{i}");
                    }
                }
            }
            else
            {
                Debug.LogWarning($"[Milestone2SceneWiring] Missing Room_TradingFloor under {firmOfficeName}");
            }

            Transform bossOffice = firmRoot.Find("Room_BossGlassOffice");
            if (bossOffice != null)
            {
                Transform bossScreen = bossOffice.Find("MainBuySellTerminal_Screen");
                if (bossScreen != null)
                {
                    WireBossMainTerminal(bossScreen.gameObject, firmId, $"{firmDisplay} Boss Main Terminal");
                    bossTerminalsWired++;
                }
                else
                {
                    Debug.LogWarning($"[Milestone2SceneWiring] Missing MainBuySellTerminal_Screen under {firmOfficeName}/Room_BossGlassOffice");
                }
            }
            else
            {
                Debug.LogWarning($"[Milestone2SceneWiring] Missing Room_BossGlassOffice under {firmOfficeName}");
            }
        }

        private static bool WireStockTicker(Transform tradingFloor, FirmId firmId, Material worldTextMat)
        {
            Transform tickerDisplayObj = tradingFloor.Find("StockTicker_Display");
            if (tickerDisplayObj == null)
            {
                Debug.LogWarning($"[Milestone2SceneWiring] Missing StockTicker_Display under {tradingFloor.parent.name}");
                return false;
            }

            StockTickerDisplay display = GetOrAddComponent<StockTickerDisplay>(tickerDisplayObj.gameObject);

            // Create/replace unscaled TextMesh child under Room_TradingFloor so non-uniform scale on StockTicker_Display does not stretch text.
            // StockTicker_Display is at z = -9.71 (front face -9.685); UpBar/DownBar are at z = -9.68 (front face -9.66).
            // Offset +0.085m along +Z puts text cleanly proud at z = -9.625 facing into Trading Floor (+Z -> yaw 180°).
            const string textObjName = "StockTicker_TextMesh";
            ReplaceChildIfExists(tradingFloor, textObjName);

            GameObject textGo = new GameObject(textObjName);
            textGo.transform.SetParent(tradingFloor, false);
            textGo.transform.position = tickerDisplayObj.position + new Vector3(0f, 0.04f, 0.085f);
            textGo.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            textGo.transform.localScale = Vector3.one;

            TextMesh tm = textGo.AddComponent<TextMesh>();
            tm.text = $"LIVE MARKET | {(firmId == FirmId.FirmA ? "JK MORGAN" : "COLDMAN SNACKS")}\nConnecting to market feed...";
            tm.fontSize = 32;
            tm.characterSize = 0.024f;
            tm.lineSpacing = 0.95f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Left;
            tm.color = Hex("#E8FAFF");

            ApplyWorldTextMaterial(textGo, tm, worldTextMat);

            SerializedObject so = new SerializedObject(display);
            TrySetEnum(so, (int)firmId, "ownerFirm");
            TrySetObjectRef(so, tm, "tickerTextMesh");
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(display);
            EditorUtility.SetDirty(textGo);
            return true;
        }

        private static bool WirePerformanceBoard(Transform tradingFloor, FirmId firmId, float side, Material worldTextMat)
        {
            Transform boardSurface = tradingFloor.Find("PerformanceBoard_Surface");
            if (boardSurface == null)
            {
                Debug.LogWarning($"[Milestone2SceneWiring] Missing PerformanceBoard_Surface under {tradingFloor.parent.name}");
                return false;
            }

            PerformanceBoardDisplay display = GetOrAddComponent<PerformanceBoardDisplay>(boardSurface.gameObject);

            // PerformanceBoard_Surface is at x = side * 7.30 (thickness 0.05 -> inner face at side * 7.325).
            // Offset side * 0.06m places text cleanly proud at x = side * 7.36 facing into Trading Floor.
            const string textObjName = "PerformanceBoard_TextMesh";
            ReplaceChildIfExists(tradingFloor, textObjName);

            GameObject textGo = new GameObject(textObjName);
            textGo.transform.SetParent(tradingFloor, false);
            textGo.transform.position = boardSurface.position + new Vector3(side * 0.06f, 0f, 0f);
            textGo.transform.rotation = Quaternion.Euler(0f, side < 0f ? 90f : -90f, 0f);
            textGo.transform.localScale = Vector3.one;

            TextMesh tm = textGo.AddComponent<TextMesh>();
            tm.text = $"PERFORMANCE BOARD | {(firmId == FirmId.FirmA ? "JK MORGAN" : "COLDMAN SNACKS")}\nAwaiting trade ledger...";
            tm.fontSize = 32;
            tm.characterSize = 0.022f;
            tm.lineSpacing = 1.05f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Left;
            tm.color = Hex("#181C24");

            ApplyWorldTextMaterial(textGo, tm, worldTextMat);

            SerializedObject so = new SerializedObject(display);
            TrySetEnum(so, (int)firmId, "ownerFirm");
            TrySetObjectRef(so, tm, "boardTextMesh");
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(display);
            EditorUtility.SetDirty(textGo);
            return true;
        }

        private static void WireAnalystDeskTerminal(GameObject deskRoot, FirmId firmId, string label)
        {
            GetOrAddComponent<NetworkIdentity>(deskRoot);

            // Generous trigger collider wrapping desk top & PC monitor (scale is 1,1,1 on AnalystDesk_i)
            BoxCollider col = GetOrAddComponent<BoxCollider>(deskRoot);
            col.isTrigger = true;
            col.center = new Vector3(0f, 0.95f, -0.10f);
            col.size = new Vector3(1.60f, 0.95f, 0.95f);

            DeskTerminalInteractable terminal = GetOrAddComponent<DeskTerminalInteractable>(deskRoot);

            SerializedObject so = new SerializedObject(terminal);
            TrySetEnum(so, (int)firmId, "ownerFirm");
            TrySetBool(so, false, "isBossTerminal");
            TrySetString(so, label, "terminalLabel");
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(deskRoot);
        }

        private static void WireBossMainTerminal(GameObject bossScreen, FirmId firmId, string label)
        {
            GetOrAddComponent<NetworkIdentity>(bossScreen);

            // MainBuySellTerminal_Screen has localScale (0.10, 0.52, 1.25).
            // Local size (10, 2.2, 1.6) produces generous ~1.0m x 1.14m x 2.0m world interactable bounds
            // covering both the screen and executive desk top without blocking movement.
            BoxCollider col = GetOrAddComponent<BoxCollider>(bossScreen);
            col.isTrigger = true;
            col.center = new Vector3(0f, -0.20f, 0f);
            col.size = new Vector3(10.0f, 2.2f, 1.6f);

            DeskTerminalInteractable terminal = GetOrAddComponent<DeskTerminalInteractable>(bossScreen);

            SerializedObject so = new SerializedObject(terminal);
            TrySetEnum(so, (int)firmId, "ownerFirm");
            TrySetBool(so, true, "isBossTerminal");
            TrySetString(so, label, "terminalLabel");
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(bossScreen);
        }

        // --------------------------------------------------------------------
        // Helpers
        // --------------------------------------------------------------------

        private static Material LoadOrFallbackWorldTextMaterial()
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(WorldTextMatPath);
            if (mat != null)
            {
                return mat;
            }

            Shader shader = Shader.Find("RivalFirms/WorldTextDepthTested") ?? Shader.Find("GUI/3D Text Shader");
            if (shader != null)
            {
                mat = new Material(shader);
                EnsureFolder("Assets", "Materials");
                EnsureFolder("Assets/Materials", "Graybox");
                AssetDatabase.CreateAsset(mat, WorldTextMatPath);
                EditorUtility.SetDirty(mat);
            }

            return mat;
        }

        private static void ApplyWorldTextMaterial(GameObject textGo, TextMesh tm, Material worldTextMat)
        {
            MeshRenderer mr = textGo.GetComponent<MeshRenderer>();
            if (mr == null || worldTextMat == null)
            {
                return;
            }

            if (tm.font != null && tm.font.material != null && worldTextMat.GetTexture("_MainTex") == null)
            {
                worldTextMat.SetTexture("_MainTex", tm.font.material.mainTexture);
                EditorUtility.SetDirty(worldTextMat);
            }

            mr.sharedMaterial = worldTextMat;
        }

        private static void ReplaceChildIfExists(Transform parent, string childName)
        {
            List<GameObject> toDestroy = new List<GameObject>();
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);
                if (child.name == childName)
                {
                    toDestroy.Add(child.gameObject);
                }
            }

            for (int i = 0; i < toDestroy.Count; i++)
            {
                UnityEngine.Object.DestroyImmediate(toDestroy[i]);
            }
        }

        private static Transform FindRootTransform(Scene scene, string rootName)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] != null && roots[i].name == rootName)
                {
                    return roots[i].transform;
                }
            }

            return null;
        }

        private static T GetOrAddComponent<T>(GameObject go) where T : Component
        {
            T existing = go.GetComponent<T>();
            return existing != null ? existing : go.AddComponent<T>();
        }

        private static void EnsureFolder(string parent, string child)
        {
            string fullPath = $"{parent}/{child}";
            if (!AssetDatabase.IsValidFolder(fullPath))
            {
                AssetDatabase.CreateFolder(parent, child);
            }
        }

        private static void TrySetString(SerializedObject so, string value, params string[] fieldNames)
        {
            foreach (string field in fieldNames)
            {
                SerializedProperty prop = so.FindProperty(field);
                if (prop != null && prop.propertyType == SerializedPropertyType.String)
                {
                    prop.stringValue = value;
                    return;
                }
            }
        }

        private static void TrySetFloat(SerializedObject so, float value, params string[] fieldNames)
        {
            foreach (string field in fieldNames)
            {
                SerializedProperty prop = so.FindProperty(field);
                if (prop != null && prop.propertyType == SerializedPropertyType.Float)
                {
                    prop.floatValue = value;
                    return;
                }
            }
        }

        private static void TrySetBool(SerializedObject so, bool value, params string[] fieldNames)
        {
            foreach (string field in fieldNames)
            {
                SerializedProperty prop = so.FindProperty(field);
                if (prop != null && prop.propertyType == SerializedPropertyType.Boolean)
                {
                    prop.boolValue = value;
                    return;
                }
            }
        }

        private static void TrySetEnum(SerializedObject so, int enumValueIndex, params string[] fieldNames)
        {
            foreach (string field in fieldNames)
            {
                SerializedProperty prop = so.FindProperty(field);
                if (prop != null && prop.propertyType == SerializedPropertyType.Enum)
                {
                    prop.intValue = enumValueIndex;
                    return;
                }
            }
        }

        private static void TrySetColor(SerializedObject so, Color value, params string[] fieldNames)
        {
            foreach (string field in fieldNames)
            {
                SerializedProperty prop = so.FindProperty(field);
                if (prop != null && prop.propertyType == SerializedPropertyType.Color)
                {
                    prop.colorValue = value;
                    return;
                }
            }
        }

        private static void TrySetObjectRef(SerializedObject so, UnityEngine.Object value, params string[] fieldNames)
        {
            if (value == null) return;
            foreach (string field in fieldNames)
            {
                SerializedProperty prop = so.FindProperty(field);
                if (prop != null && prop.propertyType == SerializedPropertyType.ObjectReference)
                {
                    prop.objectReferenceValue = value;
                    return;
                }
            }
        }

        private static void TrySetStringArray(SerializedObject so, string[] items, params string[] fieldNames)
        {
            foreach (string field in fieldNames)
            {
                SerializedProperty prop = so.FindProperty(field);
                if (prop != null && prop.isArray)
                {
                    prop.arraySize = items.Length;
                    for (int i = 0; i < items.Length; i++)
                    {
                        prop.GetArrayElementAtIndex(i).stringValue = items[i];
                    }
                    return;
                }
            }
        }

        private static void TrySetObjectRefArray(SerializedObject so, UnityEngine.Object[] items, params string[] fieldNames)
        {
            foreach (string field in fieldNames)
            {
                SerializedProperty prop = so.FindProperty(field);
                if (prop != null && prop.isArray)
                {
                    prop.arraySize = items.Length;
                    for (int i = 0; i < items.Length; i++)
                    {
                        prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
                    }
                    return;
                }
            }
        }

        private static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.white;
        }
    }
}
