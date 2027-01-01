using System.Collections.Generic;
using System.Linq;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>Where everybody starts the day: at their own place, according to their job.</summary>
    public static class SpawnSpots
    {
        /// <summary>How long the "you are..." screen stays up. The first day is this much longer.</summary>
        public const float IntroSeconds = 8f;

        // Coldman's side, with the direction to face. JK Morgan's are the mirror image.
        private static readonly (Vector3 at, float yaw)[] Boss = { (new Vector3(36.2f, 0.1f, -4.6f), 180f) };
        private static readonly (Vector3 at, float yaw)[] It = { (new Vector3(15.3f, 0.1f, 7.9f), 180f), (new Vector3(18.6f, 0.1f, 7.4f), 270f) };
        private static readonly (Vector3 at, float yaw)[] Analyst =
        {
            (new Vector3(14.6f, 0.1f, -5.5f), 270f), (new Vector3(14.6f, 0.1f, -0.9f), 270f), (new Vector3(22.2f, 0.1f, -5.0f), 180f),
            (new Vector3(22.2f, 0.1f, 0.6f), 180f), (new Vector3(14.6f, 0.1f, -3.2f), 270f), (new Vector3(17.3f, 0.1f, 1.8f), 270f)
        };

        private static readonly (Vector3 at, float yaw)[] Intern = { (new Vector3(9.0f, 0.1f, 7.6f), 0f), (new Vector3(10.6f, 0.1f, 7.8f), 0f), (new Vector3(31.4f, 0.1f, 8.2f), 180f), (new Vector3(12.0f, 0.1f, 6.0f), 0f) };

        public static IEnumerable<(FirmRole role, Vector3 at, float yaw)> AllFor(FirmId firm)
        {
            foreach (FirmRole role in new[] { FirmRole.Boss, FirmRole.ITHacker, FirmRole.Analyst, FirmRole.Intern })
            {
                for (int i = 0; i < ListFor(role).Length; i++)
                {
                    (Vector3 at, Quaternion turn) = Mirrored(ListFor(role)[i], firm);
                    yield return (role, at, turn.eulerAngles.y);
                }
            }
        }

        private static (Vector3 at, float yaw)[] ListFor(FirmRole role)
        {
            return role switch { FirmRole.Boss => Boss, FirmRole.ITHacker => It, FirmRole.Intern => Intern, _ => Analyst };
        }

        private static (Vector3, Quaternion) Mirrored((Vector3 at, float yaw) spot, FirmId firm)
        {
            bool left = firm == FirmId.FirmA;
            return (new Vector3(left ? -spot.at.x : spot.at.x, spot.at.y, spot.at.z), Quaternion.Euler(0f, left ? -spot.yaw : spot.yaw, 0f));
        }

        private static IEnumerable<NetworkedPlayerController> Staff(FirmId firm)
        {
            return NetworkServer.spawned.Values.Where(i => i != null).Select(i => i.GetComponent<NetworkedPlayerController>())
                .Where(p => p != null && p.firmId == firm).OrderBy(p => p.netId);
        }

        private static bool HasOffices => GameObject.Find("FirmB_BossOfficeDoor") != null;

        /// <summary>Everybody to their own place, standing up.</summary>
        [Server]
        public static void ServerPlaceEveryone()
        {
            if (!HasOffices)
            {
                return; // The test room has its own spawn points.
            }

            foreach (FirmId firm in new[] { FirmId.FirmA, FirmId.FirmB })
            {
                Dictionary<FirmRole, int> used = new Dictionary<FirmRole, int>();
                foreach (NetworkedPlayerController player in Staff(firm))
                {
                    used.TryGetValue(player.role, out int index);
                    used[player.role] = index + 1;
                    (Vector3 at, Quaternion turn) = Mirrored(ListFor(player.role)[index % ListFor(player.role).Length], firm);
                    player.isSeatedAtDesk = false;
                    player.ServerTeleport(at, turn);
                }
            }
        }

        /// <summary>Two rows facing each other across the lobby.</summary>
        [Server]
        public static void ServerLineUp()
        {
            foreach (FirmId firm in new[] { FirmId.FirmA, FirmId.FirmB })
            {
                int index = 0;
                foreach (NetworkedPlayerController player in Staff(firm).Where(p => !p.isAway))
                {
                    player.isSeatedAtDesk = false;
                    ServerPutOnLine(player, index++);
                }
            }
        }

        [Server]
        public static void ServerPutOnLine(NetworkedPlayerController player, int index)
        {
            float side = player.firmId == FirmId.FirmA ? -1f : 1f;
            Vector3 at = new Vector3(side * (5.9f - index / 5 % 2 * 1.1f), 0.1f, -2.9f + index % 5 * 0.85f);
            player.ServerTeleport(at, Quaternion.Euler(0f, side < 0f ? 90f : 270f, 0f));
        }
    }
}
