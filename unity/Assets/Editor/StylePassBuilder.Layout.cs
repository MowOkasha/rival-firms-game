#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace RivalFirms.Editor
{
    /// <summary>
    /// What you can see from where: a wall behind each front door, so opening it doesn't show the whole office,
    /// and chest-high screens between the desks that someone crouching can hide behind. Also the length of a day.
    /// </summary>
    public static partial class StylePassBuilder
    {
        private const string EntryWallName = "EntryScreen_Wall";

        private static void BuildLayout()
        {
            Transform holder = Child(_root, "Layout");
            foreach (int s in new[] { -1, 1 })
            {
                bool jk = s < 0;
                string firm = jk ? "FirmA" : "FirmB";
                Renderer entrance = Object.FindObjectsByType<MeshRenderer>().First(r => r.name == firm + "_EntranceWall_SegA");

                // You come in facing this and have to walk round one end of it.
                Solid(holder, EntryWallName, new Vector3(s * 9.68f, 1.9f, -2f), new Vector3(0.2f, 3.8f, 5.6f), entrance.sharedMaterial);

                Material frame = StylePalette.Get("MAT_STA_Trim");
                Material cloth = Mat(jk ? "STY_ScreenNavy" : "STY_ScreenGrey", jk ? 0x3B4A6B : 0x7C828A, 0.02f);
                foreach (float z in new[] { -5.1f, -0.1f })
                {
                    Vector3 middle = new Vector3(s * 13.25f, 0f, z);
                    Solid(holder, "DeskScreen", middle + Vector3.up * 0.68f, new Vector3(0.08f, 1.36f, 2.3f), cloth);
                    Cube(holder, "DeskScreenTop", middle + Vector3.up * 1.375f, new Vector3(0.12f, 0.05f, 2.36f), frame);
                    foreach (float end in new[] { -1.16f, 1.16f })
                    {
                        Cube(holder, "DeskScreenEnd", middle + new Vector3(0f, 0.7f, end), new Vector3(0.12f, 1.4f, 0.05f), frame);
                    }
                }

                // This one is now inside the entry hall, where the door swings.
                Transform spawn = Object.FindObjectsByType<Transform>().FirstOrDefault(t => t.name == $"Spawn_{firm}_1");
                if (spawn != null)
                {
                    spawn.position = new Vector3(s * 8.5f, spawn.position.y, -6.2f);
                }
            }
        }

        private static void SetPace()
        {
            MatchLoopManager match = Object.FindAnyObjectByType<MatchLoopManager>(FindObjectsInactive.Include);
            match.workdayDuration = 300f;
            EditorUtility.SetDirty(match);
            SerializedObject market = new SerializedObject(Object.FindAnyObjectByType<MarketManager>(FindObjectsInactive.Include));
            market.FindProperty("minEventInterval").floatValue = 30f;
            market.FindProperty("maxEventInterval").floatValue = 42f;
            market.FindProperty("minTipLeadTime").floatValue = 50f;
            market.FindProperty("maxTipLeadTime").floatValue = 65f;
            market.FindProperty("minEventSwingPercent").floatValue = 0.12f;
            market.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
#endif
