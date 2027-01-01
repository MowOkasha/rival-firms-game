#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace RivalFirms.Editor
{
    /// <summary>The results stage: gold steps and confetti on the left, a rain cloud and cardboard boxes on the right.</summary>
    public static partial class StylePassBuilder
    {
        private static readonly Vector3 VictoryPosition = new Vector3(0f, -180f, 0f);

        private static void BuildVictoryStage()
        {
            Transform root = Child(_root, "VictoryStage");
            root.position = VictoryPosition;
            VictoryStage stage = root.gameObject.AddComponent<VictoryStage>();
            Transform content = Child(root, "Content");
            stage.content = content.gameObject;

            Material trim = StylePalette.Get("MAT_STA_Trim");
            Material gold = Mat("STY_StageGold", 0xD9A432, 0.45f);
            Material goldTop = Mat("STY_StageGoldTop", 0xF2CC63, 0.35f);
            Material warm = Mat("STY_StageWarmWall", 0xC98F3A, 0.05f);
            Material cold = Mat("STY_StageColdWall", 0x59636F, 0.05f);
            Material red = Mat("STY_StageCarpet", 0x8E2430, 0.02f);
            Material concrete = Mat("STY_StageConcrete", 0x4B5058, 0.05f);
            Material card = Mat("STY_StageCard", 0xB98B58, 0.02f);
            Material cardDark = Mat("STY_StageCardDark", 0x8C663D, 0.02f);
            const float back = 3.1f;

            Solid(content, "FloorWon", new Vector3(-5f, -0.1f, -1.5f), new Vector3(10f, 0.2f, 11f), red);
            Solid(content, "FloorLost", new Vector3(5f, -0.1f, -1.5f), new Vector3(10f, 0.2f, 11f), concrete);
            Cube(content, "WallWon", new Vector3(-5f, 3f, back + 0.1f), new Vector3(10f, 6f, 0.2f), warm);
            Cube(content, "WallLost", new Vector3(5f, 3f, back + 0.1f), new Vector3(10f, 6f, 0.2f), cold);
            Cube(content, "Divider", new Vector3(0f, 3f, back - 0.05f), new Vector3(0.18f, 6f, 0.16f), trim);
            Cube(content, "FloorLine", new Vector3(0f, 0.006f, -1.5f), new Vector3(0.10f, 0.012f, 11f), trim);
            Cube(content, "Skirting", new Vector3(0f, 0.09f, back - 0.02f), new Vector3(20f, 0.18f, 0.05f), trim);

            // Sunburst behind the winners.
            Transform rays = Child(content, "Rays");
            rays.localPosition = new Vector3(-2.75f, 1.9f, back - 0.02f);
            for (int i = 0; i < 9; i++)
            {
                Transform ray = Child(rays, "Ray");
                ray.localRotation = Quaternion.Euler(0f, 0f, -80f + i * 20f);
                Cube(ray, "Beam", new Vector3(0f, 2.3f, 0f), new Vector3(0.42f, 3.4f, 0.015f), goldTop);
            }

            // Gold steps: three in front, three behind and higher up.
            Solid(content, "StepBack", new Vector3(-2.75f, 0.32f, 1.55f), new Vector3(4.5f, 0.64f, 1.15f), gold);
            Cube(content, "StepBackTop", new Vector3(-2.75f, 0.645f, 1.55f), new Vector3(4.56f, 0.03f, 1.21f), goldTop);
            Solid(content, "StepFront", new Vector3(-2.75f, 0.12f, 0.35f), new Vector3(4.5f, 0.24f, 1.25f), gold);
            Cube(content, "StepFrontTop", new Vector3(-2.75f, 0.245f, 0.35f), new Vector3(4.56f, 0.03f, 1.31f), goldTop);

            // The losers' back row stands on a pallet.
            Solid(content, "Pallet", new Vector3(2.75f, 0.25f, 1.55f), new Vector3(4.5f, 0.50f, 1.15f), cardDark);

            List<Transform> won = new List<Transform>();
            List<Transform> lost = new List<Transform>();
            foreach ((float side, List<Transform> list, float front, float rear) in new[] { (-1f, won, 0.27f, 0.67f), (1f, lost, 0.01f, 0.51f) })
            {
                // Middle first, so the Boss is in the centre.
                foreach (float z in new[] { 0.25f, 1.5f })
                {
                    // The back row looks through the gaps.
                    foreach (float x in z < 1f ? new[] { 0f, -1.35f, 1.35f } : new[] { -side * 0.37f, side * 1.17f, -side * 1.85f })
                    {
                        Transform spot = Child(content, $"Spot_{(side < 0f ? "Won" : "Lost")}_{list.Count + 1}");
                        bool first = z < 1f;
                        // Turned in a little, so both sides can see each other.
                        spot.localPosition = new Vector3(side * 2.75f + x, (first ? front : rear) + 0.06f, z);
                        spot.localRotation = Quaternion.Euler(0f, 180f + side * 8f, 0f);
                        list.Add(spot);
                    }
                }
            }

            stage.winnerSpots = won.ToArray();
            stage.loserSpots = lost.ToArray();

            // Signs. Which firm is on which side depends on the result.
            Material navy = Mat("STY_SignNavy", 0x1D2F5E, 0.25f);
            Material wine = Mat("STY_SignWine", 0x6E1F28, 0.25f);
            Color cream = StylePalette.Rgb(0xF2EAD6);
            GameObject Firm(string name, float x, bool jk)
            {
                Transform holder = Child(content, name);
                StageSign(holder, jk ? "JK MORGAN" : "COLDMAN SNACKS", new Vector3(x, 2.72f, back), 2.3f, 0.50f, jk ? navy : wine, cream);
                return holder.gameObject;
            }

            stage.jkWon = Firm("JkWon", -5.75f, true);
            stage.coldmanWon = Firm("ColdmanWon", -5.75f, false);
            stage.jkLost = Firm("JkLost", 5.85f, true);
            stage.coldmanLost = Firm("ColdmanLost", 5.85f, false);

            // Winners' side.
            Transform party = Child(content, "PartyOnly");
            stage.partyOnly = party.gameObject;
            StageProp(party, "JKMorgan/JMK_PottedPlant", new Vector3(-5.5f, 0f, 2.3f), 0f);
            Shape cash = new Shape();
            Shape bands = new Shape();
            System.Random random = new System.Random(4);
            foreach ((float x, float z, int high) in new[] { (-5.45f, 0.9f, 5), (-5.15f, 1.25f, 3), (-5.55f, 1.35f, 7), (-5.2f, 0.55f, 2), (-0.32f, 1.9f, 4), (-0.30f, 1.45f, 2) })
            {
                for (int i = 0; i < high; i++)
                {
                    Vector3 at = new Vector3(x + (float)random.NextDouble() * 0.03f, 0.05f + i * 0.085f, z + (float)random.NextDouble() * 0.03f);
                    cash.Box(at, new Vector3(0.30f, 0.08f, 0.17f));
                    bands.Box(at, new Vector3(0.07f, 0.084f, 0.175f));
                }
            }

            cash.Create(party, "Cash", Mat("STY_StageCash", 0x4E9A5B, 0.05f));
            bands.Create(party, "CashBands", StylePalette.Get("MAT_STA_Paper"));
            Confetti(party, new Vector3(-2.9f, 4.9f, 0.4f));

            // Losers' side.
            Transform gloom = Child(content, "GloomOnly");
            stage.gloomOnly = gloom.gameObject;
            BuildCloud(gloom, new Vector3(2.75f, 3.05f, 1.1f));
            MovingBox(gloom, new Vector3(5.05f, 0f, 0.55f), 14f, card, cardDark);
            MovingBox(gloom, new Vector3(5.55f, 0f, 1.35f), -9f, card, cardDark);
            MovingBox(gloom, new Vector3(0.62f, 0f, -0.25f), 22f, card, cardDark);
            StageProp(gloom, "JKMorgan/JMK_PottedPlant", new Vector3(5.1f, 0.14f, 2.2f), 40f);
            gloom.GetChild(gloom.childCount - 1).Rotate(0f, 0f, 78f, Space.World);
            StageProp(gloom, "Shared/STA_OfficeBin", new Vector3(0.45f, 0f, 1.9f), 12f);

            StageLight(content, new Vector3(-2.75f, 4.1f, -2.9f), 15f, 9f, 0xFFE2A8);
            StageLight(content, new Vector3(-4.9f, 2.6f, -1.0f), 4f, 6f, 0xFFD27A);
            StageLight(content, new Vector3(2.75f, 3.6f, -3.3f), 12f, 9f, 0xB9CCE6);
            StageLight(content, new Vector3(4.9f, 2.2f, -0.6f), 2.2f, 5f, 0x8FB0DC);

            Camera lens = Child(content, "StageCamera").gameObject.AddComponent<Camera>();
            lens.nearClipPlane = 0.1f;
            lens.farClipPlane = 60f;
            lens.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderPostProcessing = true;
            stage.lens = lens;
            EditorUtility.SetDirty(stage);
        }

        private static void Solid(Transform parent, string name, Vector3 position, Vector3 size, Material material)
        {
            Cube(parent, name, position, size, material);
            parent.GetChild(parent.childCount - 1).gameObject.AddComponent<BoxCollider>();
        }

        /// <summary>An open cardboard box with somebody's desk in it.</summary>
        private static void MovingBox(Transform parent, Vector3 position, float yaw, Material card, Material dark)
        {
            Transform box = Child(parent, "MovingBox");
            box.SetLocalPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            Cube(box, "Base", new Vector3(0f, 0.17f, 0f), new Vector3(0.52f, 0.34f, 0.40f), card);
            Cube(box, "Inside", new Vector3(0f, 0.345f, 0f), new Vector3(0.46f, 0.012f, 0.34f), dark);
            Cube(box, "Tape", new Vector3(0f, 0.17f, -0.201f), new Vector3(0.52f, 0.05f, 0.005f), dark);
            foreach (float s in new[] { -1f, 1f })
            {
                Transform flap = Child(box, "Flap");
                flap.SetLocalPositionAndRotation(new Vector3(s * 0.26f, 0.34f, 0f), Quaternion.Euler(0f, 0f, s * -38f));
                Cube(flap, "Card", new Vector3(s * 0.09f, 0f, 0f), new Vector3(0.18f, 0.012f, 0.40f), card);
            }

            StageProp(box, "Shared/STA_DeskPhone", new Vector3(-0.10f, 0.33f, 0.02f), 30f);
            Cube(box, "Folder", new Vector3(0.12f, 0.43f, 0.04f), new Vector3(0.03f, 0.24f, 0.26f), StylePalette.Get("MAT_STA_PosterBlue"));
            Cube(box, "Papers", new Vector3(0.17f, 0.41f, 0.02f), new Vector3(0.035f, 0.20f, 0.24f), StylePalette.Get("MAT_STA_Paper"));
        }

        private static void BuildCloud(Transform parent, Vector3 position)
        {
            Transform cloud = Child(parent, "Cloud");
            cloud.localPosition = position;
            Material grey = Mat("STY_StageCloud", 0x6C7480, 0.02f);
            Material pale = Mat("STY_StageCloudPale", 0x8A929D, 0.02f);
            Mesh lump = Boulder();
            (Vector3 at, float size, Material look)[] lumps =
            {
                (new Vector3(-1.35f, 0f, 0f), 0.62f, grey), (new Vector3(-0.65f, 0.20f, 0.05f), 0.86f, pale), (new Vector3(0.15f, 0.28f, 0f), 1.00f, pale),
                (new Vector3(0.95f, 0.14f, 0.05f), 0.82f, grey), (new Vector3(1.55f, -0.02f, 0f), 0.56f, grey), (new Vector3(-0.25f, -0.10f, -0.25f), 0.66f, grey),
                (new Vector3(0.55f, -0.08f, -0.25f), 0.62f, grey)
            };
            foreach ((Vector3 at, float size, Material look) in lumps)
            {
                GameObject part = new GameObject("Lump");
                part.transform.SetParent(cloud, false);
                part.transform.SetLocalPositionAndRotation(at, Quaternion.Euler(at.x * 90f, at.y * 200f, 0f));
                part.transform.localScale = Vector3.one * size * 0.62f;
                part.AddComponent<MeshFilter>().sharedMesh = lump;
                part.AddComponent<MeshRenderer>().sharedMaterial = look;
            }

            Rain(cloud);
        }

        /// <summary>A ball with flat sides, to match everything else.</summary>
        private static Mesh Boulder()
        {
            float g = (1f + Mathf.Sqrt(5f)) * 0.5f;
            List<Vector3> points = new List<Vector3>
            {
                new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0), new Vector3(0, -1, g), new Vector3(0, 1, g),
                new Vector3(0, -1, -g), new Vector3(0, 1, -g), new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1)
            };
            int[] faces =
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
            };
            List<Vector3> vertices = new List<Vector3>();
            for (int i = 0; i < faces.Length; i += 3)
            {
                Vector3 a = points[faces[i]].normalized, b = points[faces[i + 1]].normalized, c = points[faces[i + 2]].normalized;
                Vector3 ab = (a + b).normalized, bc = (b + c).normalized, ca = (c + a).normalized;
                vertices.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
            }

            int[] order = new int[vertices.Count];
            for (int i = 0; i < order.Length; i++)
            {
                order[i] = i;
            }

            Mesh mesh = new Mesh { name = "VictoryStage_Boulder" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(order, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            Meshes.Add(mesh);
            return mesh;
        }

        private static Material ParticleMaterial(string name)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetFloat("_Cull", 0f);
            material.doubleSidedGI = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void Confetti(Transform parent, Vector3 position)
        {
            ParticleSystem system = Child(parent, "Confetti").gameObject.AddComponent<ParticleSystem>();
            system.transform.localPosition = position;
            ParticleSystem.MainModule main = system.main;
            main.loop = true;
            main.prewarm = false;
            main.startLifetime = 6f;
            main.startSpeed = 0f;
            main.startSize3D = true;
            main.startSizeX = new ParticleSystem.MinMaxCurve(0.05f, 0.09f);
            main.startSizeY = new ParticleSystem.MinMaxCurve(0.07f, 0.13f);
            main.startSizeZ = 1f;
            main.startRotation3D = true;
            main.startRotationX = main.startRotationY = main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 0.05f;
            main.maxParticles = 420;
            main.useUnscaledTime = false;
            Gradient colours = new Gradient { mode = GradientMode.Fixed };
            colours.SetKeys(
                new[]
                {
                    new GradientColorKey(StylePalette.Rgb(0xF0B93C), 0.25f), new GradientColorKey(StylePalette.Rgb(0xE24B4B), 0.45f), new GradientColorKey(StylePalette.Rgb(0x3E7BE0), 0.65f),
                    new GradientColorKey(StylePalette.Rgb(0x49B36B), 0.85f), new GradientColorKey(StylePalette.Rgb(0xF4EFE0), 1f)
                },
                new[] { new GradientAlphaKey(1f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(colours) { mode = ParticleSystemGradientMode.RandomColor };

            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 46f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0.05f, 130) });
            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(5.2f, 0.9f, 3.6f);
            ParticleSystem.VelocityOverLifetimeModule drift = system.velocityOverLifetime;
            drift.enabled = true;
            drift.x = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
            drift.y = new ParticleSystem.MinMaxCurve(-0.95f, -0.5f);
            drift.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
            ParticleSystem.RotationOverLifetimeModule spin = system.rotationOverLifetime;
            spin.enabled = true;
            spin.separateAxes = true;
            spin.x = new ParticleSystem.MinMaxCurve(-5f, 5f);
            spin.y = new ParticleSystem.MinMaxCurve(-4f, 4f);
            spin.z = new ParticleSystem.MinMaxCurve(-3f, 3f);

            ParticleSystemRenderer look = system.GetComponent<ParticleSystemRenderer>();
            look.renderMode = ParticleSystemRenderMode.Mesh;
            look.mesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            look.alignment = ParticleSystemRenderSpace.Local;
            look.sharedMaterial = ParticleMaterial("STY_Confetti");
            look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static void Rain(Transform parent)
        {
            ParticleSystem system = Child(parent, "Rain").gameObject.AddComponent<ParticleSystem>();
            system.transform.localPosition = new Vector3(0.1f, -0.25f, -0.1f);
            ParticleSystem.MainModule main = system.main;
            main.loop = true;
            main.startLifetime = 0.62f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.020f);
            main.startColor = StylePalette.Rgb(0xA9C6EA);
            main.maxParticles = 200;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 120f;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(3.3f, 0.05f, 1.5f);
            ParticleSystem.VelocityOverLifetimeModule fall = system.velocityOverLifetime;
            fall.enabled = true;
            fall.y = -4.6f;
            ParticleSystemRenderer look = system.GetComponent<ParticleSystemRenderer>();
            look.renderMode = ParticleSystemRenderMode.Stretch;
            look.velocityScale = 0.045f;
            look.lengthScale = 2f;
            look.sharedMaterial = ParticleMaterial("STY_Rain");
            look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
#endif
