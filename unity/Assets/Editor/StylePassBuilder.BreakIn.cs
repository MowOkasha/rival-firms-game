#if UNITY_EDITOR
using System.Linq;
using Mirror;
using UnityEngine;

namespace RivalFirms.Editor
{
    /// <summary>
    /// Ways into an office that aren't doors: an elevator to the empty floor above, a hole in its floor with a cable
    /// down into Storage, and a fire escape from the back corridor with a window into Files. Also the safe that makes
    /// it worth the trouble. Written for Coldman's side (x above 0) and mirrored for JK Morgan.
    /// </summary>
    public static partial class StylePassBuilder
    {
        // The loose ceiling panels, lined up with the ceiling grid.
        private const float HatchX0 = 27f;
        private const float HatchX1 = 28f;
        private const float HatchZ0 = -8f;
        private const float HatchZ1 = -5f;
        private const float HatchX = 27.57f;

        private const float UpY = 4f;
        private const float UpTop = 7f;
        private const float EscapeX1 = 41.2f;
        private const float EscapeZ1 = 13.2f;
        private const float StairX0 = 30f;
        private const float StairX1 = 36.4f;
        private const float StairZ = 11.7f;

        private const float WindowX0 = 37.9f;
        private const float WindowX1 = 39.1f;
        private const float WindowY0 = 0.85f;
        private const float WindowY1 = 2.2f;

        private static bool IsHatchTile(float x, float z) => Mathf.Abs(x) > HatchX0 && Mathf.Abs(x) < HatchX1 && z > HatchZ0 && z < HatchZ1;

        private static void Solid2(Transform holder, string name, int s, float x0, float x1, float y0, float y1, float z0, float z1, Material material)
        {
            Solid(holder, name, new Vector3(s * (x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f), new Vector3(Mathf.Abs(x1 - x0), y1 - y0, z1 - z0), material);
        }

        /// <summary>A wall you feel but don't see, so nobody falls off the building.</summary>
        private static void Rail(Transform holder, int s, float x0, float x1, float y0, float y1, float z0, float z1)
        {
            BoxCollider box = Child(holder, "SafetyRail").gameObject.AddComponent<BoxCollider>();
            box.transform.position = new Vector3(s * (x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f);
            box.size = new Vector3(Mathf.Abs(x1 - x0), y1 - y0, z1 - z0);
        }

        /// <summary>The ceiling slab over the far half of an office, with a hole where the hatch goes.</summary>
        private static void SlabWithHatch(Transform holder, int s, Material material)
        {
            void Slab(float x0, float x1, float z0, float z1) => Solid2(holder, "Inner_Slab", s, x0, x1, 3.8f, UpY, z0, z1, material);
            Slab(HatchX1, OuterX, -10f, 10f);
            Slab(HatchX0, HatchX1, -10f, HatchZ0);
            Slab(HatchX0, HatchX1, HatchZ1, 10f);
        }

        private static void BackWallWithWindow(Transform holder, int s, Material wall)
        {
            void Piece(string name, float x0, float x1, float y0, float y1) => Solid2(holder, name, s, x0, x1, y0, y1, 9.89f, 10.11f, wall);
            Piece(InnerWall, OldOuterX, WindowX0, 0f, WallHeight);
            Piece(InnerWall, WindowX1, OuterX, 0f, WallHeight);
            Piece("WindowSill", WindowX0, WindowX1, 0f, WindowY0);
            Piece("WindowTop", WindowX0, WindowX1, WindowY1, WallHeight);
        }

        private static void BuildBreakIns()
        {
            Transform holder = Child(_root, "BreakIn");
            Material concrete = Mat("STY_BareConcrete", 0x807D76, 0.04f);
            Material dust = Mat("STY_BareFloor", 0x6A665E, 0.03f);
            Material steel = Mat("STY_EscapeSteel", 0x3A3F45, 0.35f);
            Material grate = Mat("STY_EscapeGrate", 0x565C63, 0.30f);
            Material yellow = Mat("STY_SignYellow", 0xD9A62A, 0.20f);
            Material brick = Surface("STY_BrickOutside", "Brick", 0xA5604A, 0.03f, 0.67f);

            BuildEmptyFloor(Child(holder, "EmptyFloor"), concrete, dust, steel, yellow);
            foreach (int s in new[] { -1, 1 })
            {
                FirmId firm = s < 0 ? FirmId.FirmA : FirmId.FirmB;
                BuildFireEscape(Child(holder, "FireEscape_" + firm), s, firm, steel, grate, yellow, brick);
                BuildHatch(Child(holder, "Hatch_" + firm), s, firm, steel, yellow);
                BuildSafe(Child(holder, "Safe_" + firm), s, firm);
            }

            BuildElevators(Child(holder, "Elevators"), steel);
        }

        // ------------------------------------------------------------------
        // The empty floor
        // ------------------------------------------------------------------

        private static void BuildEmptyFloor(Transform holder, Material concrete, Material dust, Material steel, Material yellow)
        {
            const float wall = 0.2f;
            void Floor(float x0, float x1, float z0, float z1) => Cube(holder, "BareFloor", new Vector3((x0 + x1) * 0.5f, UpY + 0.006f, (z0 + z1) * 0.5f), new Vector3(Mathf.Abs(x1 - x0), 0.012f, z1 - z0), dust);

            // The lobby's own ceiling may be thin, so this part brings its own slab.
            Solid(holder, "LobbySlab", new Vector3(0f, UpY - 0.1f, -6f), new Vector3(14.2f, 0.19f, 8f), concrete);
            Floor(-HatchX0, HatchX0, -10f, -2f);
            Solid(holder, "UpSouth", new Vector3(0f, (UpY + UpTop) * 0.5f, -10f - wall * 0.5f), new Vector3(OuterX * 2f + wall * 2f, UpTop - UpY, wall), concrete);
            Solid(holder, "UpNorth", new Vector3(0f, (UpY + UpTop) * 0.5f, -2f + wall * 0.5f), new Vector3(35f * 2f, UpTop - UpY, wall), concrete);
            Solid(holder, "UpCeiling", new Vector3(0f, UpTop + 0.1f, 0f), new Vector3(OuterX * 2f + 0.4f, 0.2f, 20.4f), concrete);

            Material card = Mat("STY_BoxCard", 0xA9855A, 0.03f);
            Material sheet = Mat("STY_PlasticSheet", 0xB9C6C9, 0.45f);
            Material lamp = Mat("STY_WorkLamp", 0xFFF1CC, 0.1f, 0xFFE3A6, 2.2f);
            foreach (int s in new[] { -1, 1 })
            {
                Floor(s * HatchX0, s * HatchX1, -10f, HatchZ0);
                Floor(s * HatchX0, s * HatchX1, HatchZ1, -2f);
                Floor(s * HatchX1, s * OuterX, -10f, -2f);
                Floor(s * 35f, s * OuterX, -2f, 10f);
                void Box(string name, float x0, float x1, float y0, float y1, float z0, float z1, Material m) => Solid2(holder, name, s, x0, x1, y0, y1, z0, z1, m);
                Box("UpOuter", OuterX, OuterX + wall, UpY, UpTop, -10f, 10.2f, concrete);
                Box("UpInner", 35f - wall, 35f, UpY, UpTop, -2f, 10.2f, concrete);
                Box("UpBack", 35f, 37.4f, UpY, UpTop, 10f, 10.2f, concrete);
                Box("UpBack", 39.2f, OuterX, UpY, UpTop, 10f, 10.2f, concrete);
                Box("UpLintel", 37.4f, 39.2f, UpY + 2.4f, UpTop, 10f, 10.2f, concrete);

                // Columns and building rubbish to weave between. Always leaves a way past.
                foreach (float x in new[] { 10f, 18f, 26f, 34f })
                {
                    Box("UpColumn", x - 0.28f, x + 0.28f, UpY, UpTop, -6.28f, -5.72f, concrete);
                }

                Box("Pallet", 12.5f, 14.1f, UpY, UpY + 1.1f, -9.7f, -8.4f, card);
                Box("Pallet", 21.5f, 22.9f, UpY, UpY + 1.4f, -3.5f, -2.1f, card);
                Box("Pallet", 31.3f, 32.6f, UpY, UpY + 0.9f, -9.8f, -8.7f, card);
                Box("Pallet", 39.4f, 40.8f, UpY, UpY + 1.2f, 1.5f, 3.1f, card);
                foreach ((float x, float z0, float z1) in new[] { (16f, -10f, -6.9f), (23.8f, -5.2f, -2f) })
                {
                    Box("PlasticSheet", x - 0.02f, x + 0.02f, UpY, UpY + 2.5f, z0, z1, sheet);
                    Cube(holder, "SheetRail", new Vector3(s * x, UpY + 2.53f, (z0 + z1) * 0.5f), new Vector3(0.06f, 0.06f, z1 - z0), steel);
                }

                // Bare bulbs on a wire.
                foreach ((float x, float z) in new[] { (5f, -6f), (14f, -5f), (22f, -7f), (29.5f, -4.2f), (38f, -5f), (38f, 5f) })
                {
                    Cube(holder, "Wire", new Vector3(s * x, UpTop - 0.35f, z), new Vector3(0.015f, 0.7f, 0.015f), steel);
                    Cube(holder, "Bulb", new Vector3(s * x, UpTop - 0.74f, z), new Vector3(0.11f, 0.14f, 0.11f), lamp);
                    Light light = Child(holder, "BulbLight").gameObject.AddComponent<Light>();
                    light.transform.position = new Vector3(s * x, UpTop - 0.9f, z);
                    light.type = LightType.Point;
                    light.color = StylePalette.Rgb(0xFFD9A0);
                    light.intensity = 3.4f;
                    light.range = 9f;
                }

                bool jk = s < 0;
                Material brand = Mat(jk ? "STY_SignNavy" : "STY_SignWine", jk ? 0x1D2F5E : 0x6E1F28, 0.25f);
                Sign(holder, jk ? "◄ ABOVE JK MORGAN" : "ABOVE COLDMAN SNACKS ►", new Vector3(s * 5.4f, UpY + 1.9f, -2.01f), 180f, 3.0f, 0.34f, brand, StylePalette.Rgb(0xF2EAD6));
                Sign(holder, "FIRE EXIT", new Vector3(s * 38.3f, UpY + 2.62f, 9.99f), 180f, 1.3f, 0.24f, Mat("STY_ExitGreen", 0x1F7A46, 0.2f, 0x1F7A46, 0.5f), Color.white);
            }

            Sign(holder, "FLOOR UNDER CONSTRUCTION. NOBODY SHOULD BE HERE.", new Vector3(0f, UpY + 2.55f, -2.01f), 180f, 4.6f, 0.26f, yellow, StylePalette.Rgb(0x2A2620));
        }

        // ------------------------------------------------------------------
        // Elevators
        // ------------------------------------------------------------------

        private static void BuildElevators(Transform holder, Material frame)
        {
            Material steel = Mat("STY_ElevatorSteel", 0xA9AFB5, 0.65f);
            Material dark = Mat("STY_RackBack", 0x33373B, 0.10f);
            Material glow = Mat("STY_ElevatorGlow", 0xFFC46B, 0.2f, 0xFFB347, 1.6f);
            foreach (float x in new[] { -2.2f, 2.2f })
            {
                // Downstairs the doors are there already. Upstairs gets a pair that matches.
                foreach (float side in new[] { -1f, 1f })
                {
                    Cube(holder, "Door", new Vector3(x + side * 0.48f, UpY + 1.19f, -9.93f), new Vector3(0.95f, 2.38f, 0.06f), steel);
                    Cube(holder, "Post", new Vector3(x + side * 1.06f, UpY + 1.28f, -9.90f), new Vector3(0.20f, 2.56f, 0.20f), frame);
                }

                Cube(holder, "Header", new Vector3(x, UpY + 2.48f, -9.90f), new Vector3(2.32f, 0.20f, 0.20f), frame);
                Cube(holder, "Gap", new Vector3(x, UpY + 1.19f, -9.895f), new Vector3(0.02f, 2.38f, 0.012f), dark);
                Cube(holder, "Lamp", new Vector3(x, UpY + 2.48f, -9.79f), new Vector3(0.34f, 0.10f, 0.02f), glow);

                Lift(holder, new Vector3(x, 1.2f, -9.62f), true, new Vector3(x, UpY + 0.08f, -8.7f));
                Lift(holder, new Vector3(x, UpY + 1.2f, -9.80f), false, new Vector3(x, 0.08f, -8.5f));
            }
        }

        private static void Lift(Transform holder, Vector3 at, bool up, Vector3 exit)
        {
            Transform button = Child(holder, up ? "ElevatorUp" : "ElevatorDown");
            button.position = at;
            BoxCollider box = button.gameObject.AddComponent<BoxCollider>();
            box.size = new Vector3(2.1f, 2.4f, 0.22f);
            box.isTrigger = true;
            button.gameObject.AddComponent<NetworkIdentity>();
            ElevatorRide ride = button.gameObject.AddComponent<ElevatorRide>();
            ride.goesUp = up;
            ride.exit = exit;
            ride.exitYaw = 0f;
        }

        // ------------------------------------------------------------------
        // Fire escape
        // ------------------------------------------------------------------

        private static void BuildFireEscape(Transform holder, int s, FirmId firm, Material steel, Material grate, Material yellow, Material brick)
        {
            // The end of the corridor, now with a way out.
            Transform end = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).First(t => t.name == (s < 0 ? "Maint_WestWall" : "Maint_EastWall"));
            Material wall = end.GetComponent<Renderer>().sharedMaterial;
            end.gameObject.SetActive(false);
            const float doorZ0 = 10.4f;
            const float doorZ1 = 11.5f;
            Solid2(holder, "EscapeEnd", s, 26.9f, 27.1f, 0f, WallHeight, 10f, doorZ0, wall);
            Solid2(holder, "EscapeEnd", s, 26.9f, 27.1f, 0f, WallHeight, doorZ1, 14.1f, wall);
            Solid2(holder, "EscapeLintel", s, 26.9f, 27.1f, 2.3f, WallHeight, doorZ0, doorZ1, wall);
            Sign(holder, "FIRE ESCAPE", new Vector3(s * 26.89f, 2.52f, (doorZ0 + doorZ1) * 0.5f), s < 0 ? 90f : 270f, 1.1f, 0.22f, Mat("STY_ExitGreen", 0x1F7A46, 0.2f, 0x1F7A46, 0.5f), Color.white);

            // Landing along the back of the building. The stairs go up beside it.
            Solid2(holder, "Landing", s, 26.9f, EscapeX1, -0.12f, 0f, 10.1f, EscapeZ1, grate);
            Solid2(holder, "UpperLanding", s, StairX1, EscapeX1, UpY - 0.12f, UpY, 10.1f, EscapeZ1, grate);
            for (float x = 27.6f; x < EscapeX1; x += 0.7f)
            {
                Cube(holder, "GrateBar", new Vector3(s * x, 0.004f, (10.1f + EscapeZ1) * 0.5f), new Vector3(0.05f, 0.008f, EscapeZ1 - 10.1f), steel);
                if (x > StairX1)
                {
                    Cube(holder, "GrateBar", new Vector3(s * x, UpY + 0.004f, (10.1f + EscapeZ1) * 0.5f), new Vector3(0.05f, 0.008f, EscapeZ1 - 10.1f), steel);
                }
            }

            // Steps to look at, a smooth ramp to walk on.
            const int steps = 20;
            float run = (StairX1 - StairX0) / steps;
            float middle = (StairZ + EscapeZ1) * 0.5f;
            float wide = EscapeZ1 - StairZ;
            for (int i = 0; i < steps; i++)
            {
                Cube(holder, "Step", new Vector3(s * (StairX0 + run * (i + 0.5f)), UpY * (i + 1) / steps - 0.03f, middle), new Vector3(run + 0.05f, 0.05f, wide - 0.06f), grate);
            }

            float length = Mathf.Sqrt((StairX1 - StairX0) * (StairX1 - StairX0) + UpY * UpY);
            float slope = Mathf.Atan2(UpY, StairX1 - StairX0) * Mathf.Rad2Deg;
            BoxCollider ramp = Child(holder, "StairRamp").gameObject.AddComponent<BoxCollider>();
            ramp.transform.SetPositionAndRotation(new Vector3(s * (StairX0 + StairX1) * 0.5f, UpY * 0.5f, middle), Quaternion.Euler(0f, 0f, s * slope));
            ramp.center = new Vector3(0f, -0.10f, 0f);
            ramp.size = new Vector3(length + 0.1f, 0.2f, wide);
            foreach (float z in new[] { StairZ, EscapeZ1 - 0.04f })
            {
                Transform beam = Child(holder, "Stringer");
                beam.SetPositionAndRotation(ramp.transform.position + new Vector3(0f, -0.10f, z - middle), ramp.transform.rotation);
                Cube(beam, "Beam", Vector3.zero, new Vector3(length, 0.22f, 0.05f), steel);
                Cube(beam, "HandRail", new Vector3(0f, 1.05f, 0f), new Vector3(length, 0.05f, 0.05f), steel);
                for (int i = 0; i <= 5; i++)
                {
                    float along = Mathf.Lerp(-length * 0.5f, length * 0.5f, i / 5f);
                    Cube(holder, "Post", beam.TransformPoint(new Vector3(along, 0.5f, 0f)), new Vector3(0.04f, 1.05f, 0.04f), steel);
                }
            }

            // Railings round the edges.
            void Fence(float x0, float x1, float z0, float z1, float y)
            {
                bool alongX = Mathf.Abs(x1 - x0) > Mathf.Abs(z1 - z0);
                float fence = alongX ? x1 - x0 : z1 - z0;
                foreach (float h in new[] { 0.55f, 1.05f })
                {
                    Cube(holder, "RailBar", new Vector3(s * (x0 + x1) * 0.5f, y + h, (z0 + z1) * 0.5f), alongX ? new Vector3(fence, 0.045f, 0.045f) : new Vector3(0.045f, 0.045f, fence), steel);
                }

                int posts = Mathf.Max(1, Mathf.RoundToInt(fence / 1.2f));
                for (int i = 0; i <= posts; i++)
                {
                    Cube(holder, "RailPost", new Vector3(s * Mathf.Lerp(x0, x1, i / (float)posts), y + 0.53f, Mathf.Lerp(z0, z1, i / (float)posts)), new Vector3(0.05f, 1.06f, 0.05f), steel);
                }
            }

            Fence(27.1f, StairX0, EscapeZ1 - 0.04f, EscapeZ1 - 0.04f, 0f);
            Fence(StairX1, EscapeX1, EscapeZ1 - 0.04f, EscapeZ1 - 0.04f, 0f);
            Fence(EscapeX1 - 0.04f, EscapeX1 - 0.04f, 10.1f, EscapeZ1, 0f);
            Fence(StairX1, EscapeX1, EscapeZ1 - 0.04f, EscapeZ1 - 0.04f, UpY);
            Fence(EscapeX1 - 0.04f, EscapeX1 - 0.04f, 10.1f, EscapeZ1, UpY);
            Fence(StairX1 + 0.03f, StairX1 + 0.03f, 10.1f, StairZ, UpY);
            Rail(holder, s, 27f, EscapeX1, 0f, 6.9f, EscapeZ1, EscapeZ1 + 0.2f);
            Rail(holder, s, EscapeX1, EscapeX1 + 0.2f, 0f, 6.9f, 10f, EscapeZ1 + 0.2f);
            Rail(holder, s, StairX0 + 0.4f, StairX1, 0f, 6.9f, StairZ - 0.06f, StairZ);
            Rail(holder, s, StairX1 - 0.06f, StairX1, UpY, 6.9f, 10.1f, StairZ);
            foreach (float x in new[] { 27.3f, StairX1 + 0.1f, EscapeX1 - 0.1f })
            {
                Cube(holder, "Leg", new Vector3(s * x, -4f, EscapeZ1 - 0.1f), new Vector3(0.14f, 8f, 0.14f), steel);
            }

            Cube(holder, "Leg", new Vector3(s * (EscapeX1 - 0.1f), UpY * 0.5f, EscapeZ1 - 0.1f), new Vector3(0.10f, UpY, 0.10f), steel);
            Cube(holder, "Leg", new Vector3(s * (StairX1 + 0.1f), UpY * 0.5f, EscapeZ1 - 0.1f), new Vector3(0.10f, UpY, 0.10f), steel);

            // The outside of the building, above and below.
            Shape skin = new Shape();
            void Skin(float x0, float x1, float y0, float y1, float z) => skin.Box(new Vector3(s * (x0 + x1) * 0.5f, (y0 + y1) * 0.5f, z), new Vector3(x1 - x0, y1 - y0, 0.06f));
            Skin(27.1f, WindowX0 - 0.08f, 0f, 3.95f, 10.125f);
            Skin(WindowX1 + 0.08f, 41.2f, 0f, 3.95f, 10.125f);
            Skin(WindowX0 - 0.08f, WindowX1 + 0.08f, 0f, WindowY0 - 0.06f, 10.125f);
            Skin(WindowX0 - 0.08f, WindowX1 + 0.08f, WindowY1 + 0.08f, 3.95f, 10.125f);
            Skin(35f, 37.4f, 3.95f, 7.2f, 10.215f);
            Skin(39.2f, 41.2f, 3.95f, 7.2f, 10.215f);
            Skin(37.4f, 39.2f, UpY + 2.4f, 7.2f, 10.215f);
            skin.Create(holder, "Brick", brick);

            foreach ((float x, float y) in new[] { (28.6f, 2.9f), (39.9f, 2.9f), (38.3f, 6.75f) })
            {
                Cube(holder, "WallLamp", new Vector3(s * x, y, 10.24f), new Vector3(0.22f, 0.14f, 0.18f), Mat("STY_WorkLamp", 0xFFF1CC, 0.1f, 0xFFE3A6, 2.2f));
                Light light = Child(holder, "WallLampLight").gameObject.AddComponent<Light>();
                light.transform.position = new Vector3(s * x, y - 0.15f, 10.7f);
                light.type = LightType.Point;
                light.color = StylePalette.Rgb(0xFFCF8E);
                light.intensity = 2.6f;
                light.range = 7f;
            }

            BuildWindow(Child(holder, "Window"), s, firm, steel);
        }

        private static void BuildWindow(Transform holder, int s, FirmId firm, Material frame)
        {
            float x = s * (WindowX0 + WindowX1) * 0.5f;
            float wide = WindowX1 - WindowX0;
            holder.position = new Vector3(x, 0f, 10f);
            Material glass = Mat("STY_WindowPane", 0x9FC3D1, 0.85f);
            Material trim = StylePalette.Get("MAT_STA_Trim");
            foreach (float side in new[] { -1f, 1f })
            {
                Cube(holder, "Jamb", new Vector3(side * (wide * 0.5f - 0.03f), (WindowY0 + WindowY1) * 0.5f, 0f), new Vector3(0.07f, WindowY1 - WindowY0, 0.30f), trim);
            }

            Cube(holder, "Ledge", new Vector3(0f, WindowY0 - 0.02f, 0f), new Vector3(wide + 0.16f, 0.06f, 0.40f), trim);
            Cube(holder, "Head", new Vector3(0f, WindowY1 - 0.02f, 0f), new Vector3(wide + 0.16f, 0.08f, 0.32f), trim);

            // The wall's skirting and cornice carry on past the window.
            Cube(holder, "Skirting", new Vector3(0f, 0.07f, -0.128f), new Vector3(wide, 0.14f, 0.036f), trim);
            Cube(holder, "Cornice", new Vector3(0f, CeilingY - 0.075f, -0.132f), new Vector3(wide, 0.15f, 0.045f), trim);

            // The top pane stays put, the bottom one slides up behind it.
            float half = (WindowY1 - WindowY0) * 0.5f;
            void Pane(Transform at)
            {
                Cube(at, "Glass", Vector3.zero, new Vector3(wide - 0.14f, half - 0.06f, 0.015f), glass);
                foreach (float e in new[] { -1f, 1f })
                {
                    Cube(at, "Bar", new Vector3(0f, e * (half * 0.5f - 0.02f), 0f), new Vector3(wide - 0.12f, 0.05f, 0.04f), frame);
                }

                Cube(at, "Bar", Vector3.zero, new Vector3(0.03f, half, 0.03f), frame);
            }

            Transform top = Child(holder, "TopPane");
            top.localPosition = new Vector3(0f, WindowY1 - half * 0.5f, 0.05f);
            Pane(top);
            Transform sash = Child(holder, "Sash");
            sash.localPosition = new Vector3(0f, WindowY0 + half * 0.5f, 0f);
            Pane(sash);

            BoxCollider box = holder.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, (WindowY0 + WindowY1) * 0.5f, 0f);
            box.size = new Vector3(wide, WindowY1 - WindowY0, 0.24f);
            holder.gameObject.AddComponent<NetworkIdentity>();
            FireEscapeWindow window = holder.gameObject.AddComponent<FireEscapeWindow>();
            window.ownerFirm = firm;
            window.sash = sash;
            window.outside = new Vector3(x, 0.06f, 10.95f);
            window.sill = new Vector3(x, WindowY0 + 0.05f, 10f);
            window.inside = new Vector3(x, 0.06f, 9.15f);
            window.raise = half - 0.04f;
        }

        // ------------------------------------------------------------------
        // The hole in the ceiling
        // ------------------------------------------------------------------

        private static void BuildHatch(Transform holder, int s, FirmId firm, Material steel, Material yellow)
        {
            float x = s * (HatchX0 + HatchX1) * 0.5f;
            float middle = (HatchZ0 + HatchZ1) * 0.5f;
            float deep = HatchZ1 - HatchZ0;
            Material black = Mat("STY_HazardBlack", 0x1B1B1B, 0.10f);
            Material tile = Surface("STY_TileJK", "CeilingTiles", 0xCFC4AC, 0.02f, 1f);
            Material beam = Mat("STY_CeilingBeam", 0x262320, 0.10f);

            // Shut: three ceiling tiles from below, a steel cover from above.
            Transform shut = Child(holder, "Shut");
            Solid(shut, "Cover", new Vector3(x, UpY - 0.09f, middle), new Vector3(1f, 0.2f, deep), steel);
            for (int i = 0; i < 3; i++)
            {
                float z = HatchZ0 + i + 0.5f;
                Cube(shut, "LoosePanel", new Vector3(x, s < 0 ? CeilingY + 0.02f : 3.77f, z), new Vector3(0.96f, 0.03f, 0.96f), s < 0 ? tile : steel);
                Cube(shut, "Handle", new Vector3(x, UpY + 0.05f, z), new Vector3(0.34f, 0.05f, 0.05f), yellow);
                if (i > 0 && s < 0)
                {
                    Cube(shut, "PanelFrame", new Vector3(x, CeilingY - 0.018f, HatchZ0 + i), new Vector3(1f, 0.045f, 0.055f), beam);
                }
            }

            // Always: a striped edge, and a shaft so you never see between the floors.
            for (int i = 0; i < 12; i++)
            {
                Cube(holder, "Edge", new Vector3(s * (HatchX1 + 0.06f), UpY + 0.02f, HatchZ0 + (i + 0.5f) * deep / 12f), new Vector3(0.12f, 0.02f, deep / 12f), i % 2 == 0 ? yellow : black);
            }

            // Coldman's ceiling is open, so there is nothing to box in.
            foreach (float z in s < 0 ? new[] { HatchZ0, HatchZ1 } : new float[0])
            {
                Cube(holder, "Shaft", new Vector3(x, (CeilingY + 3.8f) * 0.5f, z), new Vector3(1f, 3.8f - CeilingY, 0.03f), beam);
            }

            if (s < 0)
            Cube(holder, "Shaft", new Vector3(s * HatchX1, (CeilingY + 3.8f) * 0.5f, middle), new Vector3(0.03f, 3.8f - CeilingY, deep), beam);

            // Open: the panels lean against a column, and the cable runs down to the far wall of Storage.
            Transform open = Child(holder, "Open");
            for (int i = 0; i < 3; i++)
            {
                Transform leaning = Child(open, "LeaningPanel");
                leaning.SetPositionAndRotation(new Vector3(s * (28.9f + i * 0.09f), UpY + 0.47f, -3.0f), Quaternion.Euler(0f, 0f, s * (12f + i * 2f)));
                Cube(leaning, "Panel", Vector3.zero, new Vector3(0.03f, 0.96f, 0.96f), tile);
            }

            Vector3 top = new Vector3(s * HatchX, UpY + 0.34f, -4.55f);
            Vector3 bottom = new Vector3(s * HatchX, 0.06f, -8.05f);
            Vector3 run = (bottom - top).normalized;
            const float hands = 2.05f;
            Vector3 high = top + Vector3.up * hands;
            Vector3 hook = high - run * ((UpTop - high.y) / -run.y);
            Vector3 anchor = high + run * (high.y / -run.y);
            Transform cable = Child(open, "Cable");
            cable.SetPositionAndRotation((hook + anchor) * 0.5f, Quaternion.LookRotation(anchor - hook));
            Cube(cable, "Wire", Vector3.zero, new Vector3(0.028f, 0.028f, Vector3.Distance(hook, anchor)), black);
            Cube(open, "Hook", hook + Vector3.down * 0.05f, new Vector3(0.16f, 0.12f, 0.16f), steel);
            Cube(open, "Weight", anchor + Vector3.up * 0.06f, new Vector3(0.34f, 0.14f, 0.26f), steel);

            BoxCollider above = Child(holder, "HatchTop").gameObject.AddComponent<BoxCollider>();
            above.transform.position = new Vector3(x, UpY + 0.12f, middle);
            above.size = new Vector3(0.98f, 0.28f, deep);
            above.isTrigger = true;
            above.gameObject.AddComponent<NetworkIdentity>();
            CeilingHatch hatch = above.gameObject.AddComponent<CeilingHatch>();
            hatch.ownerFirm = firm;
            hatch.whenShut = new[] { shut.gameObject };
            hatch.whenOpen = new[] { open.gameObject };
            hatch.top = top;
            hatch.bottom = bottom;

            BoxCollider below = Child(holder, "CableEnd").gameObject.AddComponent<BoxCollider>();
            below.transform.position = new Vector3(s * HatchX, 1.05f, -8.75f);
            below.size = new Vector3(0.5f, 1.9f, 1.3f);
            below.isTrigger = true;
            below.enabled = false;
            below.gameObject.AddComponent<NetworkIdentity>();
            below.gameObject.AddComponent<ZipLineEnd>().hatch = hatch;
            hatch.cableEnd = below;
            open.gameObject.SetActive(false);

            Sign(holder, "MAINTENANCE HATCH", new Vector3(s * 27.57f, UpY + 1.7f, -2.01f), 180f, 1.5f, 0.22f, yellow, StylePalette.Rgb(0x2A2620));
        }

        // ------------------------------------------------------------------
        // The safe
        // ------------------------------------------------------------------

        private static void BuildSafe(Transform holder, int s, FirmId firm)
        {
            // Local +Z is the front. It stands against the far wall of the Archive.
            holder.SetPositionAndRotation(new Vector3(s * 30.52f, 0f, 2.55f), Quaternion.Euler(0f, s < 0 ? 90f : 270f, 0f));
            Material body = Mat("STY_SafeBody", 0x2F3B36, 0.45f);
            Material inside = Mat("STY_ClosetInside", 0x2A2620, 0.05f);
            Material brass = Mat("STY_SafeBrass", 0xC9A24A, 0.70f);
            Material notes = Mat("STY_BankNotes", 0x6FA86B, 0.05f);
            const float w = 0.86f;
            const float h = 1.12f;
            const float d = 0.66f;
            Cube(holder, "Back", new Vector3(0f, h * 0.5f, -d * 0.5f + 0.04f), new Vector3(w, h, 0.08f), body);
            Cube(holder, "Base", new Vector3(0f, 0.06f, 0f), new Vector3(w, 0.12f, d), body);
            Cube(holder, "Top", new Vector3(0f, h - 0.04f, 0f), new Vector3(w, 0.08f, d), body);
            Cube(holder, "Dark", new Vector3(0f, h * 0.5f, -d * 0.5f + 0.085f), new Vector3(w - 0.16f, h - 0.2f, 0.01f), inside);
            Cube(holder, "Shelf", new Vector3(0f, 0.56f, -0.02f), new Vector3(w - 0.14f, 0.03f, d - 0.14f), inside);
            foreach (float side in new[] { -1f, 1f })
            {
                Cube(holder, "Side", new Vector3(side * (w * 0.5f - 0.04f), h * 0.5f, 0f), new Vector3(0.08f, h, d), body);
            }

            Transform cash = Child(holder, "Cash");
            for (int i = 0; i < 9; i++)
            {
                Cube(cash, "Stack", new Vector3(-0.22f + i % 3 * 0.22f, (i < 6 ? 0.17f : 0.62f) + (i / 3 % 2) * 0.09f, 0.02f), new Vector3(0.19f, 0.085f, 0.36f), notes);
                Cube(cash, "Band", new Vector3(-0.22f + i % 3 * 0.22f, (i < 6 ? 0.17f : 0.62f) + (i / 3 % 2) * 0.09f, 0.02f), new Vector3(0.195f, 0.088f, 0.05f), brass);
            }

            Transform hinge = Child(holder, "DoorHinge");
            hinge.localPosition = new Vector3(-w * 0.5f, h * 0.5f, d * 0.5f);
            Cube(hinge, "Door", new Vector3(w * 0.5f, 0f, 0.03f), new Vector3(w - 0.02f, h - 0.04f, 0.07f), body);
            Cube(hinge, "Plate", new Vector3(w * 0.5f, 0.02f, 0.07f), new Vector3(0.44f, 0.52f, 0.012f), Mat("STY_SafePlate", 0x3F4F48, 0.5f));
            GameObject dial = Tube(hinge, "Dial", new Vector3(w * 0.5f, 0.12f, 0.095f), 0.085f, 0.05f, brass);
            dial.name = "Dial";
            Cube(hinge, "Mark", new Vector3(w * 0.5f, 0.175f, 0.123f), new Vector3(0.012f, 0.045f, 0.006f), body);
            foreach (float turn in new[] { 0f, 60f, 120f })
            {
                Transform spoke = Child(hinge, "Spoke");
                spoke.localPosition = new Vector3(w * 0.5f, -0.14f, 0.10f);
                spoke.localRotation = Quaternion.Euler(0f, 0f, turn);
                Cube(spoke, "Bar", Vector3.zero, new Vector3(0.24f, 0.022f, 0.022f), brass);
            }

            Sign(holder.parent, s < 0 ? "JK MORGAN SAFE" : "COLDMAN SAFE", holder.position + new Vector3(s * 0.33f, 1.62f, 0f), s < 0 ? 90f : 270f, 1.1f, 0.18f, Mat(s < 0 ? "STY_SignNavy" : "STY_SignWine", s < 0 ? 0x1D2F5E : 0x6E1F28, 0.25f), StylePalette.Rgb(0xF2EAD6));
            BoxCollider box = holder.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, h * 0.5f, 0.02f);
            box.size = new Vector3(w, h, d + 0.08f);
            holder.gameObject.AddComponent<NetworkIdentity>();
            OfficeSafe safe = holder.gameObject.AddComponent<OfficeSafe>();
            safe.ownerFirm = firm;
            safe.door = hinge;
            safe.cash = cash.gameObject;
        }
    }
}
#endif
