using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// The floor plan in the bottom right corner: where you are, which way you look, and the places that matter. The
    /// picture itself is drawn by StylePassBuilder whenever the office changes, so the two always match.
    /// </summary>
    public class MiniMap : MonoBehaviour
    {
        // The part of the building in the picture, in metres. StylePassBuilder uses the same numbers.
        public const float West = -42f;
        public const float South = -19f;
        public const float Wide = 84f;
        public const float Deep = 40f;
        public const string PicturePath = "UI/FloorPlan";

        private const float W = 392f;
        private const float H = 286f;
        private const float PerMetre = 11.2f;

        private readonly struct Place
        {
            public readonly string Name;
            public readonly Vector2 At;
            public readonly bool Important;

            public Place(string name, float x, float z, bool important = false)
            {
                Name = name;
                At = new Vector2(x, z);
                Important = important;
            }
        }

        // Coldman's side. JK Morgan's rooms are the mirror image, except the meeting room, which is a copy.
        private static readonly Place[] Office =
        {
            new Place("BOSS", 37f, -6.6f, true), new Place("MEETING", 14.6f, -14.6f, true), new Place("FRONT DOOR", 7f, -2f, true),
            new Place("SHOP", 9.3f, -12.2f), new Place("SERVERS", 17.5f, 7.4f), new Place("BREAK", 10.4f, 7.4f), new Place("PRINTER", 37.4f, 1.2f), new Place("LOUNGE", 29.8f, 7.4f),
            new Place("SAFE", 29.6f, 2.5f), new Place("WINDOW", 38.5f, 9.1f), new Place("HATCH", 28.9f, -6.2f)
        };

        private static MiniMap _instance;
        private Texture2D _plan;
        private Texture2D _arrow;
        private bool _looked;

        public static bool IsShowing => _instance != null && _instance.Visible();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            GameObject host = new GameObject("MiniMap");
            DontDestroyOnLoad(host);
            _instance = host.AddComponent<MiniMap>();
        }

        private bool Visible()
        {
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            if (local == null || VictoryStage.IsShowing || RoleIntro.IsShowing || PhotoGallery.IsOpen || NetworkedPlayerController.FilmCamera != null || local.IsSeatedLocally
                || (BurnerPhoneUI.Instance != null && BurnerPhoneUI.Instance.IsOpen))
            {
                return false;
            }

            if (!_looked)
            {
                _looked = true;
                _plan = Resources.Load<Texture2D>(PicturePath);
            }

            // The test room has its own walls.
            return _plan != null && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "TestingPlayground";
        }

        private void OnGUI()
        {
            GUI.depth = 20;
            if (Event.current.type != EventType.Repaint || !Visible())
            {
                return;
            }

            MenuGui.Begin();
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            Vector2 you = new Vector2(local.transform.position.x, local.transform.position.z);
            Rect frame = new Rect(MenuGui.Width - W - 22f, MenuGui.Height - H - 54f, W, H);
            MenuGui.Fill(new Rect(frame.x - 5f, frame.y - 5f, W + 10f, H + 46f), MenuGui.Hex(0x0E1219, 0.92f), 12f);
            MenuGui.Fill(frame, MenuGui.Hex(0x171C26));

            // Cut out the part of the plan around you.
            Rect seen = new Rect(you.x - W / PerMetre * 0.5f, you.y - H / PerMetre * 0.5f, W / PerMetre, H / PerMetre);
            float x0 = Mathf.Max(seen.xMin, West);
            float x1 = Mathf.Min(seen.xMax, West + Wide);
            float z0 = Mathf.Max(seen.yMin, South);
            float z1 = Mathf.Min(seen.yMax, South + Deep);
            if (x1 > x0 && z1 > z0)
            {
                Rect on = new Rect(frame.x + (x0 - seen.xMin) * PerMetre, frame.y + (seen.yMax - z1) * PerMetre, (x1 - x0) * PerMetre, (z1 - z0) * PerMetre);
                MenuGui.Photo(on, _plan, new Rect((x0 - West) / Wide, (z0 - South) / Deep, (x1 - x0) / Wide, (z1 - z0) / Deep));
            }

            bool jk = local.firmId == FirmId.FirmA;
            bool hired = jk || local.firmId == FirmId.FirmB;
            foreach (Place place in Office)
            {
                Mark(frame, seen, place, Where(place, jk), false, false);
                if (!place.Important)
                {
                    Mark(frame, seen, place, Where(place, !jk), hired, true);
                }
            }

            Label(frame, seen, new Vector2(0f, 5.2f), "LOBBY", MenuGui.Cream);
            Label(frame, seen, new Vector2(0f, 17f), "POWER", MenuGui.Cream);
            Label(frame, seen, new Vector2(34f, 12.45f), "FIRE ESCAPE", MenuGui.Cream);
            Label(frame, seen, new Vector2(-34f, 12.45f), "FIRE ESCAPE", MenuGui.Cream);
            Label(frame, seen, new Vector2(0f, -8.4f), "ELEVATORS", MenuGui.Cream);

            // Last, so nothing is printed over them.
            foreach (Place place in Office)
            {
                if (place.Important)
                {
                    Mark(frame, seen, place, Where(place, !jk), hired, true);
                }
            }

            DrawEmergencies(local, frame, seen);

            if (Burnables.FireIn(local.firmId) is IBurnable fire && Mathf.Repeat(Time.unscaledTime, 0.7f) < 0.45f)
            {
                Vector2 at = Pin(frame, seen, new Vector2(fire.FirePoint.x, fire.FirePoint.z), 12f, out _);
                MenuGui.Fill(new Rect(at.x - 10f, at.y - 10f, 20f, 20f), MenuGui.Hex(0xFF4A1C), 10f);
            }

            DrawYou(new Vector2(frame.x + W * 0.5f, frame.y + H * 0.5f), local.ViewCamera != null ? local.ViewCamera.transform.eulerAngles.y : local.transform.eulerAngles.y);
            MenuGui.Text(new Rect(frame.x + 10f, frame.yMax + 4f, W - 20f, 34f), OfficeZones.IsInNeutralZone(local.transform.position) ? "Lobby" : RoomName(local), 20, Color.white, anchor: TextAnchor.MiddleLeft);
            MenuGui.Text(new Rect(frame.x + 10f, frame.yMax + 4f, W - 20f, 34f), "Tab  controls", 18, MenuGui.Hex(0xA9B6CB), anchor: TextAnchor.MiddleRight);
        }

        /// <summary>Our stolen money, and friends who can't get up by themselves.</summary>
        private static void DrawEmergencies(NetworkedPlayerController local, Rect frame, Rect seen)
        {
            OfficeSafe safe = OfficeSafe.Of(local.firmId);
            if (safe != null && safe.bagIsOut && Mathf.Repeat(Time.unscaledTime, 0.8f) < 0.6f)
            {
                Flag(frame, seen, safe.bagAt, "$$$", MenuGui.Green);
            }

            foreach (NetworkIdentity identity in NetworkClient.spawned.Values)
            {
                if (identity != null && identity.TryGetComponent(out BonkIdentityController mate) && mate.isTased && !mate.IsHidden
                    && identity.TryGetComponent(out NetworkedPlayerController who) && who != local && who.firmId == local.firmId)
                {
                    Flag(frame, seen, who.transform.position, $"HELP {who.displayName}", MenuGui.Hex(0xD8432B));
                }
            }
        }

        private static void Flag(Rect frame, Rect seen, Vector3 at, string text, Color color)
        {
            float w = MenuGui.TextWidth(text, 16) + 16f;
            Vector2 spot = Pin(frame, seen, new Vector2(at.x, at.z), 14f, out _);
            spot.x = Mathf.Clamp(spot.x, frame.x + w * 0.5f + 3f, frame.xMax - w * 0.5f - 3f);
            MenuGui.Fill(new Rect(spot.x - w * 0.5f, spot.y - 12f, w, 24f), color, 6f);
            MenuGui.Text(new Rect(spot.x - w * 0.5f, spot.y - 12f, w, 24f), text, 16, Color.white, anchor: TextAnchor.MiddleCenter);
        }

        private static string RoomName(NetworkedPlayerController local)
        {
            Vector3 at = local.transform.position;
            if (OfficeZones.IsUpstairs(at))
            {
                return at.z > 10f ? "Fire escape" : "Empty floor upstairs";
            }

            if (at.z > 10f && Mathf.Abs(at.x) > 27f)
            {
                return "Fire escape";
            }

            if (at.z > 10f)
            {
                return at.z > 14f ? "Power room" : "Back corridor";
            }

            return FirmNames.Get(at.x < 0f ? FirmId.FirmA : FirmId.FirmB);
        }

        private static Vector2 Where(Place place, bool coldman)
        {
            if (coldman)
            {
                return place.At;
            }

            return place.Name == "MEETING" || place.Name == "SHOP" ? place.At + Vector2.left * 28f : new Vector2(-place.At.x, place.At.y);
        }

        /// <summary>Your own important places stay on the edge of the map when they're too far away to see.</summary>
        private static void Mark(Rect frame, Rect seen, Place place, Vector2 at, bool mine, bool own)
        {
            if (!(mine && place.Important))
            {
                Label(frame, seen, at, !own && place.Important ? place.Name : place.Name, own ? MenuGui.Cream : MenuGui.Hex(0xFF9C8F));
                return;
            }

            float w = MenuGui.TextWidth(place.Name, 16) + 16f;
            Vector2 spot = Pin(frame, seen, at, 14f, out bool outside);
            spot.x = Mathf.Clamp(spot.x, frame.x + w * 0.5f + 3f, frame.xMax - w * 0.5f - 3f);
            MenuGui.Fill(new Rect(spot.x - w * 0.5f, spot.y - 12f, w, 24f), new Color(MenuGui.Gold.r, MenuGui.Gold.g, MenuGui.Gold.b, outside ? 0.72f : 1f), 6f);
            MenuGui.Text(new Rect(spot.x - w * 0.5f, spot.y - 12f, w, 24f), place.Name, 16, MenuGui.Ink, anchor: TextAnchor.MiddleCenter);
        }

        private static void Label(Rect frame, Rect seen, Vector2 at, string text, Color color)
        {
            Vector2 spot = Pin(frame, seen, at, 0f, out bool outside);
            float w = MenuGui.TextWidth(text, 14);
            if (outside || spot.x - w * 0.5f < frame.x || spot.x + w * 0.5f > frame.xMax || spot.y < frame.y + 9f || spot.y > frame.yMax - 9f)
            {
                return;
            }

            MenuGui.Text(new Rect(spot.x - 80f + 1f, spot.y - 10f + 1f, 160f, 20f), text, 14, new Color(0f, 0f, 0f, 0.8f), anchor: TextAnchor.MiddleCenter);
            MenuGui.Text(new Rect(spot.x - 80f, spot.y - 10f, 160f, 20f), text, 14, color, anchor: TextAnchor.MiddleCenter);
        }

        private static Vector2 Pin(Rect frame, Rect seen, Vector2 at, float margin, out bool outside)
        {
            Vector2 spot = new Vector2(frame.x + (at.x - seen.xMin) * PerMetre, frame.y + (seen.yMax - at.y) * PerMetre);
            outside = !frame.Contains(spot);
            return new Vector2(Mathf.Clamp(spot.x, frame.x + margin, frame.xMax - margin), Mathf.Clamp(spot.y, frame.y + margin, frame.yMax - margin));
        }

        private void DrawYou(Vector2 at, float yaw)
        {
            if (_arrow == null)
            {
                _arrow = MakeArrow();
            }

            Matrix4x4 before = GUI.matrix;
            Rect spot = new Rect(at.x - 15f, at.y - 15f, 30f, 30f);
            GUIUtility.RotateAroundPivot(yaw, MenuGui.Px(spot).center);
            MenuGui.Stamp(new Rect(spot.x - 3f, spot.y - 3f, 36f, 36f), _arrow, MenuGui.Hex(0x0E1219));
            MenuGui.Stamp(spot, _arrow, MenuGui.Hex(0x4BE07A));
            GUI.matrix = before;
        }

        private static Texture2D MakeArrow()
        {
            const int size = 64;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // A dart pointing up, with a notch in its tail.
                    float side = Mathf.Abs(x - 31.5f);
                    float top = (62f - y) * 0.46f - side;
                    float tail = y - 4f - (1f - side / 28f) * 13f;
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(Mathf.Min(top, tail) + 0.5f)));
                }
            }

            texture.Apply();
            return texture;
        }

        private void OnDestroy() => Destroy(_arrow);
    }
}
