#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace RivalFirms.Editor
{
    /// <summary>
    /// The CRT modelled into JK Morgan's Boss desk was turned away from the Boss's chair.
    /// This turns it towards the chair each time the model is imported. The matching glass position is in
    /// <see cref="PropFacingAndMonitorWiring"/>.
    /// </summary>
    public sealed class BossDeskMonitorFix : AssetPostprocessor
    {
        /// <summary>Degrees towards the chair, around the monitor's own foot.</summary>
        public const float Turn = 50f;

        private static readonly Vector2 Foot = new Vector2(-0.68f, 0.10f);

        public override uint GetVersion()
        {
            return 1;
        }

        private void OnPostprocessModel(GameObject model)
        {
            if (!assetPath.EndsWith("JMK_ExecDesk.fbx", System.StringComparison.Ordinal))
            {
                return;
            }

            Mesh mesh = model.GetComponentInChildren<MeshFilter>().sharedMesh;
            Vector3[] vertices = mesh.vertices;
            Vector3[] normals = mesh.normals;
            Vector4[] tangents = mesh.tangents;
            Quaternion turn = Quaternion.AngleAxis(Turn, Vector3.forward); // the model's own up axis is Z
            foreach (int i in MonitorVertices(vertices))
            {
                Vector3 local = turn * new Vector3(vertices[i].x - Foot.x, vertices[i].y - Foot.y, 0f);
                vertices[i] = new Vector3(local.x + Foot.x, local.y + Foot.y, vertices[i].z);
                normals[i] = turn * normals[i];
                if (tangents.Length > 0)
                {
                    Vector3 t = turn * new Vector3(tangents[i].x, tangents[i].y, tangents[i].z);
                    tangents[i] = new Vector4(t.x, t.y, t.z, tangents[i].w);
                }
            }

            mesh.vertices = vertices;
            mesh.normals = normals;
            if (tangents.Length > 0)
            {
                mesh.tangents = tangents;
            }

            mesh.RecalculateBounds();
        }

        /// <summary>Everything standing on the desk top at the monitor's end.</summary>
        private static IEnumerable<int> MonitorVertices(Vector3[] vertices)
        {
            for (int i = 0; i < vertices.Length; i++)
            {
                if (vertices[i].z > 0.783f && vertices[i].x < -0.45f)
                {
                    yield return i;
                }
            }
        }
    }
}
#endif
