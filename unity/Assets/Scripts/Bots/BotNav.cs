using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace RivalFirms
{
    /// <summary>
    /// Where bots can walk, and where they have to stand to use things. Worked out from the office itself when hosting
    /// starts. Every doorway is its own kind of ground, so a bot's route only goes through doors it could really open.
    /// </summary>
    public static class BotNav
    {
        private const int FirstDoorArea = 3;
        private static NavMeshDataInstance _instance;
        private static OfficeDoor[] _doors = System.Array.Empty<OfficeDoor>();
        private static readonly Dictionary<Component, Vector3> StandPoints = new Dictionary<Component, Vector3>();
        private static readonly Dictionary<Component, Transform> Seats = new Dictionary<Component, Transform>();
        private static Transform[] _seatMarkers = System.Array.Empty<Transform>();

        public static bool Ready { get; private set; }

        public static IReadOnlyList<OfficeDoor> Doors => _doors;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Clear();
        }

        public static void Build()
        {
            Clear();
            _doors = Object.FindObjectsByType<OfficeDoor>().OrderBy(d => d.name).ToArray();
            if (_doors.Length == 0 || _doors.Length > 32 - FirstDoorArea)
            {
                return;
            }

            _seatMarkers = Object.FindObjectsByType<Transform>().Where(t => t.name.StartsWith("Seat_", System.StringComparison.Ordinal)).ToArray();
            Bounds bounds = new Bounds(new Vector3(0f, 1.2f, -1f), new Vector3(62f, 3f, 42f));
            List<NavMeshBuildSource> sources = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(bounds, ~0, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), sources);
            HashSet<Component> leaves = new HashSet<Component>(_doors.Select(d => (Component)d.Leaf));
            sources.RemoveAll(s => s.component == null
                || leaves.Contains(s.component)
                || (s.component is Collider c && c.isTrigger)
                || s.component.GetComponentInParent<NetworkedPlayerController>() != null
                || s.component.GetComponentInParent<WorldPickupItem>() != null);

            for (int i = 0; i < _doors.Length; i++)
            {
                Bounds leaf = _doors[i].LeafBounds;
                bool alongX = leaf.size.x > leaf.size.z;
                sources.Add(new NavMeshBuildSource
                {
                    shape = NavMeshBuildSourceShape.ModifierBox,
                    transform = Matrix4x4.Translate(new Vector3(leaf.center.x, 0.6f, leaf.center.z)),
                    size = new Vector3(alongX ? leaf.size.x + 0.4f : 0.5f, 2.4f, alongX ? 0.5f : leaf.size.z + 0.4f),
                    area = FirstDoorArea + i
                });
            }

            NavMeshBuildSettings settings = NavMesh.GetSettingsByIndex(0);
            settings.agentRadius = 0.34f;
            settings.agentHeight = 1.7f;
            settings.agentClimb = 0.2f;
            settings.overrideVoxelSize = true;
            settings.voxelSize = 0.085f;
            settings.minRegionArea = 1f;
            NavMeshData data = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
            if (data != null)
            {
                _instance = NavMesh.AddNavMeshData(data);
                Ready = _instance.valid;
                Debug.Log($"[BotNav] Bots can use the office: {_doors.Length} doors, ready={Ready}.");
            }
        }

        public static void Clear()
        {
            if (_instance.valid)
            {
                _instance.Remove();
            }

            Ready = false;
            _doors = System.Array.Empty<OfficeDoor>();
            StandPoints.Clear();
            Seats.Clear();
        }

        /// <summary>Everywhere this character could get to by opening doors they have the right to open.</summary>
        public static NavMeshQueryFilter FilterFor(NetworkedPlayerController player)
        {
            int mask = (1 << FirstDoorArea) - 1;
            for (int i = 0; i < _doors.Length; i++)
            {
                if (_doors[i] != null && _doors[i].CouldOpen(player))
                {
                    mask |= 1 << (FirstDoorArea + i);
                }
            }

            return new NavMeshQueryFilter { agentTypeID = NavMesh.GetSettingsByIndex(0).agentTypeID, areaMask = mask };
        }

        private static NavMeshQueryFilter Anywhere => new NavMeshQueryFilter { agentTypeID = NavMesh.GetSettingsByIndex(0).agentTypeID, areaMask = NavMesh.AllAreas };

        public static bool OnFloor(Vector3 near, float within, out Vector3 point)
        {
            bool found = NavMesh.SamplePosition(near, out NavMeshHit hit, within, Anywhere);
            point = found ? hit.position : near;
            return found;
        }

        public static bool TryPath(NetworkedPlayerController player, Vector3 to, NavMeshPath path)
        {
            return OnFloor(player.transform.position, 1.2f, out Vector3 start)
                && OnFloor(to, 1.2f, out Vector3 end)
                && NavMesh.CalculatePath(start, end, FilterFor(player), path)
                && path.status == NavMeshPathStatus.PathComplete;
        }

        /// <summary>Somewhere to stand with a clear view of the thing, on the right side of any wall.</summary>
        public static Vector3 StandPoint(Component thing)
        {
            if (StandPoints.TryGetValue(thing, out Vector3 known) && !(thing is WorldPickupItem))
            {
                return known;
            }

            Collider collider = thing.GetComponent<Collider>() ?? thing.GetComponentInChildren<Collider>();
            Bounds bounds = collider != null ? collider.bounds : new Bounds(thing.transform.position, Vector3.one * 0.5f);
            Vector3 centre = bounds.center;
            Vector3 best = centre;
            float bestScore = float.MaxValue;
            for (int i = 0; i < 48; i++)
            {
                float angle = i % 16 / 16f * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                float edge = Mathf.Min(bounds.extents.x / Mathf.Max(0.01f, Mathf.Abs(dir.x)), bounds.extents.z / Mathf.Max(0.01f, Mathf.Abs(dir.z)));
                Vector3 spot = centre + dir * (edge + 0.45f + i / 16 * 0.35f);
                spot.y = 0.1f;
                if (!OnFloor(spot, 0.45f, out Vector3 floor))
                {
                    continue;
                }

                // Visitors talk to reception from the lobby, not from behind the desk.
                if (thing is SecretaryInteractable && Mathf.Abs(floor.x) > Mathf.Abs(centre.x) - 0.5f)
                {
                    continue;
                }

                Vector3 eye = floor + Vector3.up * 1.5f;
                float distance = Vector3.Distance(eye, bounds.ClosestPoint(eye));
                float score = distance + (SeesPoint(eye, bounds, thing.transform) ? 0f : 10f);
                if (distance < 3.2f && score < bestScore)
                {
                    bestScore = score;
                    best = floor;
                }
            }

            StandPoints[thing] = best;
            return best;
        }

        private static bool SeesPoint(Vector3 eye, Bounds bounds, Transform thing)
        {
            Vector3 target = bounds.ClosestPoint(eye);
            if (!Physics.Linecast(eye, target, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore))
            {
                return true;
            }

            return hit.transform.IsChildOf(thing) || (hit.point - target).sqrMagnitude < 0.3f;
        }

        /// <summary>The chair belonging to a desk or terminal.</summary>
        public static Transform SeatOf(Component desk)
        {
            if (!Seats.TryGetValue(desk, out Transform seat))
            {
                Vector3 at = desk.transform.position;
                seat = _seatMarkers
                    .Where(s => s != null && Flat(s.position - at).magnitude < 2.2f && s.name.EndsWith(desk.name, System.StringComparison.Ordinal))
                    .OrderBy(s => Flat(s.position - at).sqrMagnitude)
                    .FirstOrDefault();
                Seats[desk] = seat;
            }

            return seat;
        }

        /// <summary>A random spot on the floor of a room-sized area.</summary>
        public static bool RandomSpot(Vector3 around, float radius, out Vector3 point)
        {
            Vector2 offset = Random.insideUnitCircle * radius;
            return OnFloor(around + new Vector3(offset.x, 0f, offset.y), 1.5f, out point);
        }

        public static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
