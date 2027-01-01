using System.Collections.Generic;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>Host only: where extinguisher smoke hangs in the air. Bots can't see through it.</summary>
    public static class SmokeScreen
    {
        public const float Seconds = 5f;
        private const float Radius = 1.15f;
        private static readonly List<(Vector3 at, float until)> Clouds = new List<(Vector3, float)>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Clouds.Clear();

        public static void Add(Vector3 at)
        {
            Clouds.RemoveAll(c => Time.time > c.until);
            Clouds.Add((at, Time.time + Seconds));
        }

        public static bool Blocks(Vector3 from, Vector3 to)
        {
            Vector3 way = to - from;
            float length = way.magnitude;
            if (length < 0.01f)
            {
                return false;
            }

            way /= length;
            foreach ((Vector3 at, float until) in Clouds)
            {
                if (Time.time < until && (from + way * Mathf.Clamp(Vector3.Dot(at - from, way), 0f, length) - at).sqrMagnitude < Radius * Radius)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
