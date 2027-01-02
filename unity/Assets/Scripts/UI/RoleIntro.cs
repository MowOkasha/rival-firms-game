using UnityEngine;
using UnityEngine.InputSystem;

namespace RivalFirms
{
    /// <summary>
    /// Right before you start work: who you are, what you can do, and your own character with your name over it. Shows
    /// on the first day, and again on any morning your job has changed.
    /// </summary>
    public class RoleIntro : MonoBehaviour
    {
        private const float FadeSeconds = 0.35f;
        private const float NoSkipSeconds = 0.8f;
        private static RoleIntro _instance;

        private string _shown = string.Empty;
        private int _day;
        private float _since = -99f;
        private bool _open;
        private RoleStage _stage;

        public static bool IsShowing => _instance != null && _instance._open;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            GameObject host = new GameObject("RoleIntro");
            DontDestroyOnLoad(host);
            _instance = host.AddComponent<RoleIntro>();
        }

        private void Update()
        {
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            MatchLoopManager match = MatchLoopManager.Instance;
            bool working = local != null && match != null && match.currentPhase == MatchPhase.Workday && local.firmId != FirmId.None && NetworkedPlayerController.FilmCamera == null;
            if (!working)
            {
                Close();
                if (match == null || match.currentPhase != MatchPhase.Boardroom)
                {
                    _shown = string.Empty;
                }

                _day = 0;
                return;
            }

            string key = $"{local.firmId}|{local.role}";
            if (_day != match.currentDay)
            {
                _day = match.currentDay;
                if (key != _shown)
                {
                    _open = true;
                    _since = Time.unscaledTime;
                }
            }

            if (!_open)
            {
                return;
            }

            // The job can arrive a moment after the day does.
            _shown = key;
            if (_stage == null)
            {
                _stage = RoleStage.Build();
            }

            _stage.Dress(local);
            float age = Time.unscaledTime - _since;
            bool pressed = Application.isFocused && ((Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame));
            if (age > SpawnSpots.IntroSeconds || (pressed && age > NoSkipSeconds))
            {
                Close();
            }
        }

        private void Close()
        {
            _open = false;
            if (_stage != null)
            {
                Destroy(_stage.gameObject);
                _stage = null;
            }
        }

        private static (string title, string[] can) Describe(FirmRole role)
        {
            return role switch
            {
                FirmRole.Boss => ("THE BOSS", new[]
                {
                    "Bet company money on calls and puts. Up to 5x back.",
                    "Slap lazy staff with F. They work faster.",
                    "Buy tools from the closet and hand them to your Saboteur.",
                    "Start and run the daily meeting. Your vote counts twice."
                }),
                FirmRole.ITHacker => ("IT", new[]
                {
                    "Hack the rivals from the server room to see their money.",
                    "Kick hackers out when the alarm goes.",
                    "Scan emails and links before somebody opens a virus.",
                    "Fix computers and power faster than anyone."
                }),
                FirmRole.Intern => ("THE INTERN", new[]
                {
                    "You can't trade. You got demoted.",
                    "Put out a fire or catch an intruder to get your job back.",
                    "Check IDs for free: press E on anyone in your office.",
                    "Or walk up to the rival Boss and ask for a job."
                }),
                _ => ("AN ANALYST", new[]
                {
                    "Trade the candles: buy the dip, sell the top.",
                    "You keep 10% of the profit you make.",
                    "Read the emails. Some tips are secret, some links are traps.",
                    "Tell the Boss what you know. They place the big bets."
                })
            };
        }

        private void OnGUI()
        {
            GUI.depth = -2000;
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            if (!_open || local == null || _stage == null || Event.current.type != EventType.Repaint)
            {
                return;
            }

            MenuGui.Begin();
            float age = Time.unscaledTime - _since;
            float w = MenuGui.Width;
            float h = MenuGui.Height;
            bool jk = local.firmId == FirmId.FirmA;
            Color firm = jk ? MenuGui.Navy : MenuGui.Wine;
            Color deep = Color.Lerp(firm, Color.black, 0.55f);
            MenuGui.Fill(new Rect(0f, 0f, w, h), deep);

            // You, on the left.
            float split = w * 0.44f;
            MenuGui.Photo(new Rect(0f, 0f, split, h), _stage.Picture);
            string name = string.IsNullOrWhiteSpace(local.displayName) ? "You" : local.displayName;
            Rect tag = new Rect(0f, h * 0.115f, split, 60f);
            MenuGui.Text(new Rect(tag.x + 3f, tag.y + 3f, tag.width, tag.height), name, 44, new Color(0f, 0f, 0f, 0.7f), anchor: TextAnchor.MiddleCenter);
            MenuGui.Text(tag, name, 44, Color.white, anchor: TextAnchor.MiddleCenter);

            // What that means, on the right.
            float slide = (1f - Mathf.SmoothStep(0f, 1f, age / 0.45f)) * 140f;
            float x = split + 40f + slide;
            float right = w - 90f - x + slide;
            (string title, string[] can) = Describe(local.role);
            SecretRoleManager secret = SecretRoleManager.Instance;
            bool mole = secret != null && (secret.LocalIsDoubleAgent || secret.LocalIsDoubleDoubleAgent);
            float y = h * 0.5f - (mole ? 440f : 370f);
            MenuGui.Text(new Rect(x, y, right, 50f), "YOU ARE", 42, MenuGui.Gold, MenuGui.Face.Display);
            MenuGui.Text(new Rect(x, y + 34f, right, 190f), title, 170, MenuGui.Cream, MenuGui.Face.Display);
            string at = $"at {FirmNames.Get(local.firmId)}";
            float pill = MenuGui.TextWidth(at, 30) + 44f;
            MenuGui.Fill(new Rect(x, y + 222f, pill, 50f), firm, 8f);
            MenuGui.Outline(new Rect(x, y + 222f, pill, 50f), MenuGui.Hex(0xF7F1E1, 0.35f), 2f, 8f);
            MenuGui.Text(new Rect(x, y + 222f, pill, 50f), at, 30, Color.white, anchor: TextAnchor.MiddleCenter);

            y += 306f;
            for (int i = 0; i < can.Length; i++)
            {
                float show = Mathf.Clamp01((age - 0.5f - i * 0.28f) / 0.25f);
                Rect card = new Rect(x + (1f - show) * 60f, y, right, 84f);
                MenuGui.Fill(card, new Color(MenuGui.Paper.r, MenuGui.Paper.g, MenuGui.Paper.b, show), 10f);
                MenuGui.Fill(new Rect(card.x, card.y, 12f, card.height), new Color(MenuGui.Gold.r, MenuGui.Gold.g, MenuGui.Gold.b, show), 6f);
                MenuGui.Text(new Rect(card.x + 34f, card.y, card.width - 50f, card.height), can[i], 29, new Color(MenuGui.Ink.r, MenuGui.Ink.g, MenuGui.Ink.b, show), anchor: TextAnchor.MiddleLeft, wrap: true);
                y += 98f;
            }

            if (mole)
            {
                float show = Mathf.Clamp01((age - 1.7f) / 0.25f);
                Rect card = new Rect(x, y + 6f, right, 112f);
                MenuGui.Fill(card, new Color(0.10f, 0.02f, 0.03f, 0.96f * show), 10f);
                MenuGui.Outline(card, new Color(0.95f, 0.25f, 0.22f, show), 4f, 10f);
                MenuGui.Text(new Rect(card.x + 28f, card.y + 8f, card.width - 50f, 46f), $"SECRET: YOU REALLY WORK FOR {FirmNames.GetUpper(secret.LocalTrueAllegianceFirm)}", 37, new Color(1f, 0.45f, 0.38f, show), MenuGui.Face.Display, TextAnchor.MiddleLeft);
                MenuGui.Text(new Rect(card.x + 28f, card.y + 56f, card.width - 50f, 44f), "Ruin this place quietly. Press B to text your real Boss.", 25, new Color(1f, 0.92f, 0.88f, show), anchor: TextAnchor.MiddleLeft);
            }

            float left = Mathf.Clamp01(1f - age / SpawnSpots.IntroSeconds);
            MenuGui.Fill(new Rect(0f, h - 10f, w * left, 10f), MenuGui.Gold);
            MenuGui.Text(new Rect(w - 560f, h - 64f, 520f, 40f), "Press any key to start work", 22, MenuGui.Hex(0xF7F1E1, 0.75f), anchor: TextAnchor.MiddleRight);

            float black = Mathf.Max(1f - age / FadeSeconds, (age - SpawnSpots.IntroSeconds + FadeSeconds) / FadeSeconds);
            if (black > 0f)
            {
                MenuGui.Fill(new Rect(0f, 0f, w, h), new Color(0f, 0f, 0f, Mathf.Clamp01(black)));
            }
        }
    }
}
