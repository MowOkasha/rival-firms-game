#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace RivalFirms.Editor
{
    /// <summary>The set behind the home screen: half JK Morgan, half Coldman Snacks, two Bosses at one desk.</summary>
    public static partial class StylePassBuilder
    {
        private static readonly Vector3 StagePosition = new Vector3(0f, -60f, 0f);

        private static void BuildMenuStage()
        {
            Transform root = Child(_root, "MenuStage");
            root.position = StagePosition;
            MenuStage stage = root.gameObject.AddComponent<MenuStage>();
            Transform content = Child(root, "Content");

            Material tan = SceneMaterial("MAT_Env_JMK_WallTaupe");
            Material white = SceneMaterial("MAT_Env_CSN_WallWhite");
            Material carpet = SceneMaterial("MAT_Env_JMK_Carpet");
            Material trim = StylePalette.Get("MAT_STA_Trim");
            const float back = 3.4f;

            // Room. The wall behind the desk changes firm in the middle.
            Cube(content, "Floor", new Vector3(0f, -0.05f, 0f), new Vector3(16f, 0.1f, 14f), carpet);
            Cube(content, "WallJk", new Vector3(-4f, 1.5f, back + 0.1f), new Vector3(8f, 3f, 0.2f), tan);
            Cube(content, "WallColdman", new Vector3(4f, 1.5f, back + 0.1f), new Vector3(8f, 3f, 0.2f), white);
            Cube(content, "Divider", new Vector3(0f, 1.5f, back - 0.03f), new Vector3(0.16f, 3f, 0.12f), trim);
            Cube(content, "Skirting", new Vector3(0f, 0.07f, back - 0.02f), new Vector3(16f, 0.14f, 0.05f), trim);
            Cube(content, "Cornice", new Vector3(0f, 2.88f, back - 0.02f), new Vector3(16f, 0.14f, 0.05f), trim);

            BuildStageCeiling(content);

            Material navy = Mat("STY_SignNavy", 0x1D2F5E, 0.25f);
            Material wine = Mat("STY_SignWine", 0x6E1F28, 0.25f);
            Color cream = StylePalette.Rgb(0xF2EAD6);
            StageSign(content, "JK MORGAN", new Vector3(-1.75f, 2.42f, back), 2.5f, 0.42f, navy, cream);
            StageSign(content, "COLDMAN SNACKS", new Vector3(1.75f, 2.42f, back), 2.5f, 0.42f, wine, cream);

            StageProp(content, "JKMorgan/JMK_ExecDesk", new Vector3(0f, 0f, 0.35f), 180f);
            StageProp(content, "JKMorgan/JMK_WoodBookshelf", new Vector3(-3.75f, 0f, back - 0.25f), 180f);
            StageProp(content, "JKMorgan/JMK_PottedPlant", new Vector3(-2.65f, 0f, back - 0.45f), 0f);
            StageProp(content, "Shared/STA_WaterCooler", new Vector3(2.85f, 0f, back - 0.35f), 180f);
            StageProp(content, "JKMorgan/JMK_FilingCabinet", new Vector3(3.65f, 0f, back - 0.4f), 180f);
            StageProp(content, "Shared/STA_Certificate", new Vector3(-0.55f, 1.62f, back), 180f);
            StageProp(content, "Shared/STA_Poster", new Vector3(0.62f, 1.55f, back), 180f);
            StageProp(content, "Shared/STA_WallClock", new Vector3(0f, 2.40f, back - 0.10f), 180f);

            List<MenuStage.Actor> cast = new List<MenuStage.Actor>();
            Transform jkBoss = Actor(content, cast, "the_phrog", FirmId.FirmA, FirmRole.Boss, ItemType.None, MenuStage.Act.Argue, new Vector3(-1.32f, 0f, 0.15f), 104f);
            Transform coldmanBoss = Actor(content, cast, "Victoria", FirmId.FirmB, FirmRole.Boss, ItemType.None, MenuStage.Act.Argue, new Vector3(1.28f, 0f, 0.15f), 256f);
            Transform sneak = Actor(content, cast, "Reaperay", FirmId.FirmA, FirmRole.Analyst, ItemType.BonkMallet, MenuStage.Act.Sneak, new Vector3(2.42f, 0f, 1.05f), 246f);
            Transform spy = Actor(content, cast, "Marcus", FirmId.FirmB, FirmRole.ITHacker, ItemType.SpyCamera, MenuStage.Act.Hold, new Vector3(-2.15f, 0f, 1.95f), 118f);
            Transform intern = Actor(content, cast, "Kyle", FirmId.FirmB, FirmRole.Intern, ItemType.Broom, MenuStage.Act.Hold, new Vector3(1.75f, 0f, 2.35f), 205f);
            Transform worker = Actor(content, cast, "Evelyn", FirmId.FirmA, FirmRole.Analyst, ItemType.CoffeeCup, MenuStage.Act.Hold, new Vector3(-0.35f, 0f, 2.30f), 175f);
            cast[0].target = Head(coldmanBoss);
            cast[1].target = Head(jkBoss);
            cast[2].target = Head(coldmanBoss);
            cast[3].target = Head(coldmanBoss);
            cast[4].target = Head(sneak);
            cast[5].target = Head(jkBoss);
            stage.actors = cast.ToArray();

            StageLight(content, new Vector3(-1.8f, 2.35f, -0.9f), 5.2f, 7f, 0xFFF0DA);
            StageLight(content, new Vector3(1.9f, 2.35f, -0.9f), 5.2f, 7f, 0xFFF0DA);
            StageLight(content, new Vector3(-2.4f, 2.2f, 2.2f), 2.6f, 5f, 0xFFE6BE);
            StageLight(content, new Vector3(2.4f, 2.2f, 2.2f), 2.6f, 5f, 0xF4F3EE);

            // Looks a little left of the desk, which leaves the left of the screen free for the menu.
            Transform spot = Child(root, "CameraSpot");
            spot.localPosition = new Vector3(-1.35f, 1.42f, -4.9f);
            spot.localRotation = Quaternion.Euler(0.5f, 1.5f, 0f);
            stage.cameraSpot = spot;
            stage.fieldOfView = 40f;
            EditorUtility.SetDirty(stage);
        }

        private static void BuildStageCeiling(Transform content)
        {
            Shape tiles = new Shape();
            Shape lights = new Shape();
            Shape beams = new Shape();
            for (int x = -8; x < 8; x++)
            {
                for (int z = -5; z < 4; z++)
                {
                    bool lit = (z == -1 || z == 2) && Mathf.Abs(x + 0.5f) is > 1f and < 3f;
                    (lit ? lights : tiles).DownQuad(new Vector3(x + 0.5f, 2.95f, z + 0.5f), 0.96f, 0.96f);
                }

                beams.Box(new Vector3(x, 2.93f, -0.5f), new Vector3(0.055f, 0.045f, 9f));
            }

            for (int z = -5; z <= 4; z++)
            {
                beams.Box(new Vector3(0f, 2.93f, z), new Vector3(16f, 0.045f, 0.055f));
            }

            Transform holder = Child(content, "Ceiling");
            tiles.Create(holder, "Tiles", Mat("STY_CeilingTile", 0x8C8577, 0.02f));
            beams.Create(holder, "Beams", Mat("STY_CeilingBeam", 0x262320, 0.10f));
            lights.Create(holder, "LightPanels", Mat("STY_CeilingLight", 0xFFF6E2, 0.05f, 0xFFEFD0, 1.55f));
        }

        private static Material SceneMaterial(string name)
        {
            foreach (string guid in AssetDatabase.FindAssets($"{name} t:Material", new[] { "Assets/Materials" }))
            {
                Material material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (material != null && material.name == name)
                {
                    return material;
                }
            }

            Debug.LogError($"[StylePassBuilder] Material {name} not found.");
            return null;
        }

        private static Transform Head(Transform actor)
        {
            return actor.GetComponent<CharacterVisual>().head;
        }

        private static void StageSign(Transform content, string text, Vector3 position, float width, float height, Material board, Color ink)
        {
            Sign(content, text, Vector3.zero, 180f, width, height, board, ink);
            content.GetChild(content.childCount - 1).localPosition = position;
        }

        private static void StageProp(Transform content, string model, Vector3 position, float yaw)
        {
            Place(content, model, Vector3.zero, yaw);
            Transform prop = content.GetChild(content.childCount - 1);
            prop.localPosition = position;
            // Older models carry their own upright rotation, which must be kept.
            prop.rotation = Quaternion.Euler(0f, yaw, 0f) * AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Models/{model}.fbx").transform.rotation;
        }

        private static void StageLight(Transform content, Vector3 position, float intensity, float range, int rgb)
        {
            Light light = Child(content, "StageLight").gameObject.AddComponent<Light>();
            light.transform.localPosition = position;
            light.type = LightType.Point;
            light.intensity = intensity;
            light.range = range;
            light.color = StylePalette.Rgb(rgb);
        }

        private static Transform Actor(
            Transform content,
            List<MenuStage.Actor> cast,
            string look,
            FirmId firm,
            FirmRole role,
            ItemType item,
            MenuStage.Act act,
            Vector3 position,
            float yaw)
        {
            GameObject body = (GameObject)PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Characters/OfficeWorker.prefab"), content);
            body.name = "Actor_" + look;
            body.transform.SetLocalPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            cast.Add(new MenuStage.Actor { body = body.GetComponent<CharacterVisual>(), look = look, firm = firm, role = role, item = item, act = act });
            return body.transform;
        }
    }
}
#endif
