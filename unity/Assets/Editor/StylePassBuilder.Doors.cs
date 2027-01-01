#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace RivalFirms.Editor
{
    /// <summary>Doors that fit the hallways they open into, and counter screens that face the people who work there.</summary>
    public static partial class StylePassBuilder
    {
        private const float InnerDoorWidth = 1.6f;

        /// <summary>
        /// The inside doors were as wide as the hallways, so an open one went through the wall opposite. Makes the doorway
        /// narrower on both sides and the door with it. The doors only change once; the new bits of wall are built every time.
        /// </summary>
        private static void FitDoors()
        {
            Transform holder = Child(_root, "DoorWalls");
            foreach (OfficeDoor door in Object.FindObjectsByType<OfficeDoor>().Where(d => !d.name.Contains("MainEntrance")))
            {
                Transform pivot = door.transform.Find("DoorPivot");
                Renderer leaf = pivot != null && pivot.Find("SHD_DoorVisual") is Transform visual ? visual.GetComponent<Renderer>() : null;
                if (leaf == null)
                {
                    continue;
                }

                Bounds b = leaf.bounds;
                bool alongX = b.size.x > b.size.z;
                Vector3 across = alongX ? Vector3.right : Vector3.forward;
                Vector3 centre = door.transform.position;
                float hinge = Vector3.Dot(pivot.position - centre, across);
                const float oldHalf = 1.1f;
                const float half = InnerDoorWidth * 0.5f;
                if (Mathf.Abs(hinge) > half + 0.1f)
                {
                    // Squeeze along the door, whichever way its own axes point.
                    Vector3 local = pivot.InverseTransformDirection(across);
                    float squeeze = half / Mathf.Abs(hinge);
                    Vector3 scale = pivot.localScale;
                    pivot.localScale = Mathf.Abs(local.x) > 0.7f ? new Vector3(scale.x * squeeze, scale.y, scale.z) : new Vector3(scale.x, scale.y, scale.z * squeeze);
                    pivot.position = centre + across * (Mathf.Sign(hinge) * half) + Vector3.up * (pivot.position.y - centre.y);
                    EditorUtility.SetDirty(pivot);
                }

                Material wall = FirmWall(centre.x < 0f ? -1 : 1);
                const float piece = oldHalf - half;
                foreach (int side in new[] { -1, 1 })
                {
                    Vector3 at = centre + across * (side * (half + piece * 0.5f));
                    at.y = WallHeight * 0.5f;
                    Solid(holder, InnerWall, at, alongX ? new Vector3(piece, WallHeight, 0.235f) : new Vector3(0.235f, WallHeight, piece), wall);
                }
            }
        }

        /// <summary>The receptionists' monitors and the barista's till had their backs to the staff.</summary>
        private static void TurnCounterScreens()
        {
            Mesh original = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Shared/SHD_ReceptionDesk.fbx").GetComponentInChildren<MeshFilter>().sharedMesh;
            Mesh turned = null;
            foreach (MeshFilter desk in Object.FindObjectsByType<MeshFilter>().Where(m => m.name.EndsWith("_Reception_DeskVisual", System.StringComparison.Ordinal)))
            {
                if (turned == null)
                {
                    turned = WithScreenTurned(original, desk.GetComponent<MeshRenderer>().sharedMaterials, desk.transform);
                }

                desk.sharedMesh = turned;
                EditorUtility.SetDirty(desk);
            }

            Material glow = Object.FindObjectsByType<MeshRenderer>().SelectMany(r => r.sharedMaterials).FirstOrDefault(m => m != null && m.name == "MAT_SHD_EmissiveScreen");
            foreach (Transform screen in Object.FindObjectsByType<Transform>().Where(t => t.name == "POS_Screen"))
            {
                // Its bright side is the back one. Leaning it the other way shows that to the barista.
                screen.localRotation = Quaternion.Euler(-22f, 0f, 0f);
                EditorUtility.SetDirty(screen);
                if (glow != null && screen.Find("POS_ScreenGlow") is Transform face && face.TryGetComponent(out MeshRenderer bright))
                {
                    bright.sharedMaterial = glow;
                    EditorUtility.SetDirty(bright);
                }
            }
        }

        /// <summary>The same desk with its monitor turned half way round on the spot.</summary>
        private static Mesh WithScreenTurned(Mesh original, Material[] materials, Transform desk)
        {
            Mesh copy = Object.Instantiate(original);
            copy.name = "ReceptionDesk_ScreenTurned";
            Vector3[] points = copy.vertices;
            Vector3[] normals = copy.normals;
            int[] monitor = Enumerable.Range(0, copy.subMeshCount)
                .Where(i => materials[i].name == "MAT_SHD_DarkMetal" || materials[i].name == "MAT_SHD_EmissiveScreen")
                .SelectMany(i => copy.GetTriangles(i)).Distinct().ToArray();
            Vector3 up = desk.InverseTransformDirection(Vector3.up).normalized;
            Bounds b = new Bounds(points[monitor[0]], Vector3.zero);
            foreach (int i in monitor)
            {
                b.Encapsulate(points[i]);
            }

            Quaternion half = Quaternion.AngleAxis(180f, up);
            foreach (int i in monitor)
            {
                points[i] = b.center + half * (points[i] - b.center);
                normals[i] = half * normals[i];
            }

            copy.vertices = points;
            copy.normals = normals;
            copy.RecalculateBounds();
            Meshes.Add(copy);
            return copy;
        }
    }
}
#endif
