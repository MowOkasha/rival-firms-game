using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// You, in the bottom left corner: a live close-up with your name and job. Smiles when things go well, cries when
    /// they don't, and otherwise looks around like everybody else at work.
    /// </summary>
    public class PortraitHud : MonoBehaviour
    {
        private const float Size = 168f;
        private static PortraitHud _instance;

        private PortraitCamera _booth;
        private NetworkedPlayerController _listening;
        private Mood _reaction = Mood.Neutral;
        private float _reactUntil;
        private int _pay = -1;

        /// <summary>The face showing right now.</summary>
        public static Mood Face { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            Face = Mood.Neutral;
            GameObject host = new GameObject("PortraitHud");
            DontDestroyOnLoad(host);
            _instance = host.AddComponent<PortraitHud>();
        }

        /// <summary>Pulls a face for a moment.</summary>
        public static void React(Mood mood, float seconds)
        {
            if (_instance != null)
            {
                _instance._reaction = mood;
                _instance._reactUntil = Time.unscaledTime + seconds;
            }
        }

        private static bool Visible(NetworkedPlayerController local)
        {
            return local != null && !VictoryStage.IsShowing && !RoleIntro.IsShowing && !PhotoGallery.IsOpen && !(MatchHud.Instance != null && MatchHud.Instance.IsBoardroomPanelOpen) && NetworkedPlayerController.FilmCamera == null && !local.IsSeatedLocally;
        }

        private void Update()
        {
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            if (local != _listening)
            {
                if (_listening != null)
                {
                    _listening.OnTradeFeedback -= Hear;
                }

                _listening = local;
                _pay = -1;
                if (local != null)
                {
                    local.OnTradeFeedback += Hear;
                }
            }

            if (!Visible(local))
            {
                if (_booth != null)
                {
                    _booth.gameObject.SetActive(false);
                }

                return;
            }

            // Money talks.
            if (_pay >= 0 && local.careerEarnings != _pay)
            {
                React(local.careerEarnings > _pay ? Mood.Happy : Mood.Sad, 4f);
            }

            _pay = local.careerEarnings;
            Face = MoodNow(local);
            if (_booth == null)
            {
                _booth = PortraitCamera.Build();
            }

            _booth.gameObject.SetActive(true);
            _booth.Show(local, Face);
        }

        private void Hear(bool good, string text) => React(good ? Mood.Happy : Mood.Sad, 3f);

        private Mood MoodNow(NetworkedPlayerController local)
        {
            if (local.TryGetComponent(out BonkIdentityController bonk) && (bonk.isKnockedOut || bonk.hasSuitStolen))
            {
                return Mood.Sad;
            }

            if (local.TryGetComponent(out HandEmoteController hands) && hands.TryGetShown(out HandEmoteType emote, out _, out _) && HandEmoteMetadata.FaceFor(emote) is Mood acted)
            {
                return acted;
            }

            if (Time.unscaledTime < _reactUntil)
            {
                return _reaction;
            }

            FirmSystemsManager systems = FirmSystemsManager.Instance;
            bool trouble = systems != null && local.firmId != FirmId.None && (systems.IsPowerCut(local.firmId) || systems.HasIntrusionAlert(local.firmId) || Burnables.FireIn(local.firmId) != null);
            return trouble || local.role == FirmRole.Intern ? Mood.Sad : Mood.Neutral;
        }

        private static string JobOf(FirmRole role)
        {
            return role switch { FirmRole.Boss => "Boss", FirmRole.ITHacker => "IT", FirmRole.Intern => "Intern", FirmRole.Analyst => "Analyst", _ => "New here" };
        }

        private void OnGUI()
        {
            GUI.depth = 20;
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            if (Event.current.type != EventType.Repaint || _booth == null || !Visible(local))
            {
                return;
            }

            MenuGui.Begin();
            Color firm = local.firmId == FirmId.FirmB ? MenuGui.Wine : local.firmId == FirmId.FirmA ? MenuGui.Navy : MenuGui.Hex(0x3A3F49);
            Rect photo = new Rect(24f, MenuGui.Height - Size - 20f, Size, Size);
            string name = string.IsNullOrWhiteSpace(local.displayName) ? "You" : local.displayName;
            string job = JobOf(local.role);
            // Stops short of the item bar on narrow screens.
            float room = (MenuGui.Width - 814f) * 0.5f - photo.xMax - 20f;
            float w = Mathf.Clamp(Mathf.Max(MenuGui.TextWidth(name, 30), MenuGui.TextWidth(job, 26) + 20f) + 40f, 150f, Mathf.Max(150f, room));
            Rect plate = new Rect(photo.xMax - 8f, photo.yMax - 104f, w + 8f, 96f);
            MenuGui.Fill(plate, MenuGui.Hex(0x0E1219, 0.90f), 10f);
            MenuGui.Fill(new Rect(plate.x, plate.yMax - 7f, plate.width, 7f), firm, 3f);
            int size = 30;
            while (size > 17 && MenuGui.TextWidth(name, size) > w - 26f)
            {
                size--;
            }

            MenuGui.Text(new Rect(plate.x + 24f, plate.y + 8f, w - 20f, 42f), name, size, Color.white, anchor: TextAnchor.MiddleLeft);
            MenuGui.Text(new Rect(plate.x + 24f, plate.y + 48f, w - 20f, 36f), job, 27, MenuGui.Gold, MenuGui.Face.Display, TextAnchor.MiddleLeft);

            MenuGui.Fill(new Rect(photo.x - 6f, photo.y - 6f, Size + 12f, Size + 12f), Face == Mood.Happy ? MenuGui.Hex(0x3CB46A) : Face == Mood.Sad ? MenuGui.Hex(0x4C79C9) : MenuGui.Gold, 10f);
            MenuGui.Photo(photo, _booth.Picture);
        }
    }
}
