using System.Collections.Generic;
using System.Linq;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Loose things lying around, different every day. Anybody can find a tool and do something stupid with it, which
    /// is why finding one on somebody proves less than you'd like.
    /// </summary>
    public static class OfficeLoot
    {
        /// <summary>Corners of the Coldman office. The JK Morgan ones are the mirror image.</summary>
        public static readonly Vector3[] OfficeSpots =
        {
            new Vector3(8.0f, 0.1f, -8.6f), new Vector3(25.7f, 0.1f, 8.9f), new Vector3(21.5f, 0.1f, 4.6f), new Vector3(25.9f, 0.1f, 3.4f),
            new Vector3(14.6f, 0.1f, 4.9f), new Vector3(8.0f, 0.1f, 5.0f), new Vector3(18.4f, 0.1f, 3.3f), new Vector3(23.4f, 0.1f, 3.3f),
            new Vector3(18.3f, 0.1f, -9.2f), new Vector3(9.0f, 0.1f, -16.4f), new Vector3(18.9f, 0.1f, -11.0f), new Vector3(13.25f, 0.1f, -7.4f),
            new Vector3(24.2f, 0.1f, -9.2f), new Vector3(27.7f, 0.1f, -2.3f), new Vector3(30.3f, 0.1f, 3.4f), new Vector3(27.7f, 0.1f, -9.3f), new Vector3(33.2f, 0.1f, 4.7f), new Vector3(39.4f, 0.1f, 9.3f), new Vector3(40.2f, 0.1f, 3.2f)
        };

        public static readonly Vector3[] LobbySpots =
        {
            new Vector3(6.3f, 0.1f, -9.2f), new Vector3(-6.3f, 0.1f, -9.2f), new Vector3(0f, 0.1f, -8.9f), new Vector3(2.0f, 0.1f, 5.9f), new Vector3(-2.0f, 0.1f, 5.9f), new Vector3(0f, 0.1f, 1.5f)
        };

        private static readonly ItemType[] Trouble = { ItemType.WireCutters, ItemType.CoffeeSpiker, ItemType.FakeEmailUsb, ItemType.Wrench, ItemType.Wrench };
        private static readonly List<GameObject> Placed = new List<GameObject>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Placed.Clear();
        }

        /// <summary>Clears up what nobody took yesterday and hides new things.</summary>
        public static void ServerNewDay()
        {
            if (!NetworkServer.active || UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "TestingPlayground")
            {
                return;
            }

            foreach (GameObject old in Placed.Where(p => p != null))
            {
                NetworkServer.Destroy(old);
            }

            Placed.Clear();
            ToolShelfItem.ServerRestockAll();
            LobbyNpc.ServerNewDay();
            OfficeSafe.ServerRefillAll();
            CeilingHatch.ServerShutAll();
            foreach (float side in new[] { -1f, 1f })
            {
                Scatter(
                    OfficeSpots.Select(p => new Vector3(p.x * side, p.y, p.z)),
                    Trouble[Random.Range(0, Trouble.Length)], ItemType.Lighter, ItemType.Cigarettes, ItemType.Flashlight);
            }

            if (DayEventManager.Is(DayEvent.Dodgeball))
            {
                for (int i = 0; i < 18; i++)
                {
                    Vector3 where = i < 6 ? new Vector3(Random.Range(-5f, 5f), 0.1f, Random.Range(-7f, 1f)) : new Vector3((i % 2 == 0 ? 1f : -1f) * Random.Range(11f, 17.5f), 0.1f, Random.value < 0.5f ? Random.Range(-9f, -7f) : Random.Range(1.2f, 3.2f));
                    Placed.Add(Spawn(ItemType.Wrench, where));
                }
            }

            Scatter(LobbySpots, Random.value < 0.5f ? ItemType.Lighter : ItemType.Cigarettes, Trouble[Random.Range(0, Trouble.Length)]);
        }

        private static void Scatter(IEnumerable<Vector3> spots, params ItemType[] items)
        {
            List<Vector3> free = spots.ToList();
            foreach (ItemType item in items)
            {
                int pick = Random.Range(0, free.Count);
                Placed.Add(Spawn(item, free[pick]));
                free.RemoveAt(pick);
            }
        }

        private static GameObject Spawn(ItemType item, Vector3 at)
        {
            GameObject prefab = NetworkManager.singleton.spawnPrefabs.First(p => p != null && p.GetComponent<WorldPickupItem>() != null);
            GameObject thing = Object.Instantiate(prefab, at, Quaternion.identity);
            thing.GetComponent<WorldPickupItem>().itemType = item;
            NetworkServer.Spawn(thing);
            return thing;
        }
    }
}
