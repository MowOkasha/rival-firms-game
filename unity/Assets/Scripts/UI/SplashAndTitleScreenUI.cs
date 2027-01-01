using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RivalFirms
{
    /// <summary>
    /// The OKSH studios splash and the home screen: host, join, how to play, settings and dev mode.
    /// The home screen sits over the live 3D scene from <see cref="MenuStage"/> and is shown whenever
    /// the player isn't in a game. In builds, Unity's own logo plays before this starts.
    /// </summary>
    public class SplashAndTitleScreenUI : MonoBehaviour
    {
        public enum ScreenState
        {
            DeveloperSplash = 0,
            TitleScreen = 1,
            Dismissed = 2
        }

        private enum Page
        {
            Home = 0,
            Join = 1,
            HowToPlay = 2,
            Settings = 3,
            Dev = 4,
            NoSteam = 5
        }

        private const float SplashDuration = 3.4f;
        private const float SplashFadeOut = 0.5f;
        private const float HomeFadeIn = 0.8f;
        private const float ColumnX = 120f;

        private const string TickerText =
            "BEAN 114.20 ▲14.2%      ASBS 77.60 ▼8.7%      HONK 56.80 ▲42.0%      MEAT 106.40 ▼11.3%      BOOM 194.25 ▲29.5%      ";

        private static readonly (string title, string text)[] HowToPlay =
        {
            ("Make money", "Read insider tips in your firm's email, then buy and sell at your desk before the price moves. After four days, the richer firm wins."),
            ("Trust nobody", "One of your coworkers may secretly work for the other firm. Watch who trades badly and who keeps checking their phone."),
            ("Play dirty", "Send a saboteur across the hall. Cut their power, plant fake emails, start a fire, or knock someone out and steal their identity."),
            ("Meet at the end of the day", "Everyone gathers in the conference room. Look at what went wrong, vote out the suspected mole, and choose tomorrow's Saboteur.")
        };

        public static SplashAndTitleScreenUI Instance { get; private set; }

        /// <summary>Set to true by automated tests to bypass the splash and home screen immediately.</summary>
        public static bool SkipForAutomatedTests;

        private ScreenState _state = ScreenState.DeveloperSplash;
        private Page _page = Page.Home;
        private float _stateTimer;
        private float _pageTimer;
        private int _selected;
        private bool _keyboardUsed;
        private bool _activateSelected;
        private Vector2 _lastMouse;
        private float _tickerScroll;
        private string _code = string.Empty;
        private string _address = "localhost";
        private string _playerName;

        public ScreenState CurrentState => _state;

        public bool IsBlockingConnectionHud => _state != ScreenState.Dismissed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            SkipForAutomatedTests = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            EnsureInstance();
        }

        public static SplashAndTitleScreenUI EnsureInstance()
        {
            if (Instance != null)
            {
                return Instance;
            }

            SplashAndTitleScreenUI existing = FindAnyObjectByType<SplashAndTitleScreenUI>();
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            Instance = new GameObject("SplashAndTitleScreenUI").AddComponent<SplashAndTitleScreenUI>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            transform.SetParent(null);
            DontDestroyOnLoad(gameObject);
            if (SkipForAutomatedTests || InGame)
            {
                _state = ScreenState.Dismissed;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private static bool InGame => NetworkServer.active || NetworkClient.isConnected;

        private static bool IsRejoining => RejoinService.Instance != null && RejoinService.Instance.IsActive;

        private static RivalFirmsNetworkManager Network => NetworkManager.singleton as RivalFirmsNetworkManager;

        public void SkipSplash()
        {
            if (_state == ScreenState.DeveloperSplash)
            {
                ShowTitleScreen();
            }
        }

        public void ShowTitleScreen()
        {
            _state = ScreenState.TitleScreen;
            _stateTimer = 0f;
            OpenPage(Page.Home);
        }

        /// <summary>Opens a page by name. Used by tests to photograph each one.</summary>
        public void OpenPageByName(string page)
        {
            if (System.Enum.TryParse(page, out Page parsed))
            {
                OpenPage(parsed);
            }
        }

        private void OpenPage(Page page)
        {
            _page = page;
            _pageTimer = 0f;
            _keyboardUsed = false;
            GUIUtility.keyboardControl = 0;
        }

        private void Update()
        {
            if (SkipForAutomatedTests || InGame)
            {
                _state = ScreenState.Dismissed;
                return;
            }

            if (IntroVideo.IsPlaying)
            {
                // Nothing underneath should react to the keys that skip it.
                _stateTimer = 0f;
                return;
            }

            if (_state == ScreenState.Dismissed)
            {
                // Back from a game.
                ShowTitleScreen();
            }

            if (Cursor.lockState != CursorLockMode.None || !Cursor.visible)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }

            // Long frames while loading would otherwise swallow the splash.
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            _stateTimer += dt;
            _pageTimer += dt;
            _tickerScroll += dt * 70f;

            if (_state == ScreenState.DeveloperSplash)
            {
                if (_stateTimer >= SplashDuration || (_stateTimer > 0.25f && SkipPressed()))
                {
                    ShowTitleScreen();
                    if (IntroVideo.IsNew)
                    {
                        IntroVideo.Play();
                    }
                }

                return;
            }

            HandleKeyboard();
        }

        private static bool SkipPressed()
        {
            Keyboard keys = Keyboard.current;
            return (keys != null && (keys.spaceKey.wasPressedThisFrame || keys.enterKey.wasPressedThisFrame || keys.escapeKey.wasPressedThisFrame))
                || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);
        }

        private void HandleKeyboard()
        {
            Keyboard keys = Keyboard.current;
            if (keys == null)
            {
                return;
            }

            if (keys.escapeKey.wasPressedThisFrame)
            {
                if (NetworkClient.active || IsRejoining)
                {
                    CancelConnecting();
                }
                else if (_page != Page.Home)
                {
                    MenuGui.Click();
                    OpenPage(Page.Home);
                }
            }

            if (_page != Page.Home || NetworkClient.active || IsRejoining)
            {
                return;
            }

            int move = (keys.downArrowKey.wasPressedThisFrame ? 1 : 0) - (keys.upArrowKey.wasPressedThisFrame ? 1 : 0);
            if (move != 0)
            {
                _selected = Mathf.Max(0, _selected + move);
                _keyboardUsed = true;
            }

            _activateSelected |= _keyboardUsed && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame);
        }

        // ------------------------------------------------------------------
        // Drawing
        // ------------------------------------------------------------------

        private void OnGUI()
        {
            if (_state == ScreenState.Dismissed || IntroVideo.IsPlaying)
            {
                return;
            }

            GUI.depth = -100;
            UiTheme.ApplyDefaultSkinFont();
            MenuGui.Begin();
            if (_state == ScreenState.DeveloperSplash)
            {
                DrawSplash();
                return;
            }

            DrawBackdrop();
            DrawLogo();
            SteamLobby steam = SteamLobby.Instance;
            if (IsRejoining)
            {
                DrawRejoining();
            }
            else if (NetworkClient.active)
            {
                DrawConnecting();
            }
            else
            {
                DrawHomeList(steam);
                switch (_page)
                {
                    case Page.Join:
                        DrawJoin(steam);
                        break;
                    case Page.HowToPlay:
                        DrawHowToPlay();
                        break;
                    case Page.Settings:
                        MenuPages.DrawSettings(DrawSheet("SETTINGS", 640f, DevMode.Available ? 540f : 480f, MenuGui.Navy));
                        break;
                    case Page.Dev:
                        DrawDevMode(steam);
                        break;
                    case Page.NoSteam:
                        DrawNoSteam(steam);
                        break;
                }

                MenuPages.DrawInviteCard(steam);
            }

            DrawFooter(steam);
            float veil = 1f - Mathf.Clamp01(_stateTimer / HomeFadeIn);
            if (veil > 0f)
            {
                MenuGui.Fill(new Rect(0f, 0f, MenuGui.Width, MenuGui.Height), new Color(0f, 0f, 0f, veil));
            }
        }

        /// <summary>A market line races across the dark, five bars shoot up, and the name lands on top of them.</summary>
        private void DrawSplash()
        {
            float w = MenuGui.Width;
            float h = MenuGui.Height;
            float t = _stateTimer;
            MenuGui.Fill(new Rect(0f, 0f, w, h), Color.black);
            float fade = Mathf.Clamp01((SplashDuration - t) / SplashFadeOut);
            GUI.color = new Color(1f, 1f, 1f, fade);

            float cx = w * 0.5f;
            float ground = h * 0.5f + 26f;
            float[] heights = { 70f, 46f, 104f, 82f, 156f };
            const float barWidth = 44f;
            const float gap = 20f;
            float left = cx - (heights.Length * barWidth + (heights.Length - 1) * gap) * 0.5f;
            for (int i = 0; i < heights.Length; i++)
            {
                float grow = EaseOutBack(Mathf.Clamp01((t - 0.35f - i * 0.11f) / 0.42f));
                float height = heights[i] * grow;
                if (height > 1f)
                {
                    bool last = i == heights.Length - 1;
                    bool fell = i == 1 || i == 3;
                    Color color = last ? MenuGui.Gold : fell ? MenuGui.Hex(0xB5353C) : MenuGui.Hex(0x35A861);
                    float x = left + i * (barWidth + gap);
                    MenuGui.Fill(new Rect(x + barWidth * 0.5f - 2f, ground - height - 18f * grow, 4f, height + 18f * grow), color);
                    MenuGui.Fill(new Rect(x, ground - height, barWidth, height), color, 3f);
                }
            }

            // The line that becomes the underline.
            float line = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.7f));
            MenuGui.Fill(new Rect(cx - 260f * line, ground + 8f, 520f * line, 4f), MenuGui.Cream);

            const string name = "OKSH";
            float x0 = cx - MenuGui.TextWidth("O K S H", 150, MenuGui.Face.Display) * 0.5f;
            float step = MenuGui.TextWidth("O K S H", 150, MenuGui.Face.Display) / 4f;
            for (int i = 0; i < name.Length; i++)
            {
                float land = EaseOutBack(Mathf.Clamp01((t - 0.95f - i * 0.08f) / 0.35f));
                if (land > 0.01f)
                {
                    Color ink = new Color(MenuGui.Cream.r, MenuGui.Cream.g, MenuGui.Cream.b, Mathf.Clamp01(land));
                    MenuGui.Text(new Rect(x0 + i * step, ground + 18f + (1f - land) * 46f, step, 160f), name.Substring(i, 1), 150, ink, MenuGui.Face.Display, TextAnchor.UpperCenter);
                }
            }

            float sub = Mathf.Clamp01((t - 1.55f) / 0.4f);
            MenuGui.Text(new Rect(0f, ground + 178f, w, 44f), "S  T  U  D  I  O  S", 27, new Color(MenuGui.Gold.r, MenuGui.Gold.g, MenuGui.Gold.b, sub), MenuGui.Face.Mono, TextAnchor.UpperCenter);
            GUI.color = Color.white;
        }

        private static float EaseOutBack(float t)
        {
            if (t <= 0f)
            {
                return 0f;
            }

            const float overshoot = 1.5f;
            float u = t - 1f;
            return 1f + (overshoot + 1f) * u * u * u + overshoot * u * u;
        }

        private void DrawBackdrop()
        {
            float w = MenuGui.Width;
            float h = MenuGui.Height;
            if (MenuStage.Instance == null)
            {
                MenuGui.Fill(new Rect(0f, 0f, w, h), MenuGui.Hex(0x1A2236));
            }

            Color shade = MenuGui.Hex(0x0D1018);
            MenuGui.ShadeLeft(new Rect(0f, 0f, w * 0.62f, h), new Color(shade.r, shade.g, shade.b, 0.93f));
            MenuGui.Fill(new Rect(0f, h - 54f, w, 54f), new Color(0.03f, 0.03f, 0.04f, 0.92f));
            if (_page != Page.Home)
            {
                MenuGui.Fill(new Rect(0f, 0f, w, h - 54f), new Color(0f, 0f, 0f, 0.28f * Mathf.Clamp01(_pageTimer * 5f)));
            }
        }

        private static void DrawLogo()
        {
            const float y = 84f;
            Color shadow = new Color(0f, 0f, 0f, 0.5f);
            float stock = MenuGui.TextWidth("STOCK", 168, MenuGui.Face.Display);
            float and = MenuGui.TextWidth("&", 168, MenuGui.Face.Display);
            MenuGui.Text(new Rect(ColumnX + 5f, y + 6f, 900f, 180f), "STOCK", 168, shadow, MenuGui.Face.Display);
            MenuGui.Text(new Rect(ColumnX, y, 900f, 180f), "STOCK", 168, MenuGui.Cream, MenuGui.Face.Display);
            MenuGui.Text(new Rect(ColumnX + stock + 26f, y, 200f, 180f), "&", 168, MenuGui.Gold, MenuGui.Face.Display);
            MenuGui.Text(new Rect(ColumnX + stock + and + 57f, y + 6f, 600f, 180f), "AWE", 168, shadow, MenuGui.Face.Display);
            MenuGui.Text(new Rect(ColumnX + stock + and + 52f, y, 600f, 180f), "AWE", 168, MenuGui.Cream, MenuGui.Face.Display);

            MenuGui.Fill(new Rect(ColumnX, y + 188f, 86f, 6f), MenuGui.Hex(0x3C5BB8));
            MenuGui.Fill(new Rect(ColumnX + 86f, y + 188f, 86f, 6f), MenuGui.Hex(0xB5353C));
            MenuGui.Text(new Rect(ColumnX + 190f, y + 172f, 700f, 40f), "Two firms. One hallway. Nobody's honest.", 24, new Color(0.95f, 0.91f, 0.82f, 0.95f), anchor: TextAnchor.MiddleLeft);
        }

        private void DrawHomeList(SteamLobby steam)
        {
            // The list steps aside for the open page on narrow windows.
            if (_page != Page.Home && MenuGui.Width < 1700f)
            {
                return;
            }

            bool ready = steam != null && steam.IsSteamAvailable;
            bool busy = steam != null && steam.IsBusy;
            float y = 350f;
            int index = 0;
            RejoinService rejoin = RejoinService.Instance;
            if (rejoin != null && rejoin.CanRejoin && Line(ref y, ref index, "Rejoin game", "Go back to the match you left"))
            {
                rejoin.RejoinNow();
            }

            if (Line(ref y, ref index, busy ? "Opening..." : "Host a game", "Open an office and invite friends") && !busy)
            {
                if (ready)
                {
                    steam.HostLobby();
                }
                else
                {
                    OpenPage(Page.NoSteam);
                }
            }

            if (Line(ref y, ref index, "Join a game", "Friends, invites and codes"))
            {
                OpenPage(ready ? Page.Join : Page.NoSteam);
            }

            if (Line(ref y, ref index, "How to play", "Watch the video or read the short version"))
            {
                OpenPage(Page.HowToPlay);
            }

            if (Line(ref y, ref index, "Settings", "Sound and screen"))
            {
                OpenPage(Page.Settings);
            }

            if (DevMode.Enabled && Line(ref y, ref index, "Dev mode", "Testing with friends before release"))
            {
                OpenPage(Page.Dev);
            }

            if (Line(ref y, ref index, "Quit", "Clock out"))
            {
                Quit();
            }

            _selected = Mathf.Min(_selected, index - 1);
            if (Event.current.type == EventType.Repaint)
            {
                _activateSelected = false;
            }

            if (_page == Page.Home && steam != null && !string.IsNullOrEmpty(steam.LastStatusMessage))
            {
                float width = Mathf.Min(760f, MenuGui.TextWidth(steam.LastStatusMessage, 23) + 60f);
                Rect note = new Rect(ColumnX - 22f, y + 22f, width, 54f);
                MenuGui.Fill(note, steam.LastStatusIsError ? new Color(0.48f, 0.13f, 0.17f, 0.95f) : new Color(0.11f, 0.18f, 0.37f, 0.95f), 6f);
                MenuGui.Text(new Rect(note.x + 22f, note.y, note.width - 40f, note.height), steam.LastStatusMessage, 23, MenuGui.Cream, anchor: TextAnchor.MiddleLeft);
            }
        }

        private bool Line(ref float y, ref int index, string label, string hint)
        {
            Rect r = new Rect(ColumnX, y, 420f, 74f);
            Vector2 mouse = Event.current.mousePosition;
            if ((mouse - _lastMouse).sqrMagnitude > 4f)
            {
                _lastMouse = mouse;
                _keyboardUsed = false;
            }

            bool hovered = MenuGui.IsHovered(r);
            if (hovered && !_keyboardUsed)
            {
                _selected = index;
            }

            bool selected = _keyboardUsed ? _selected == index : hovered;
            bool clicked = MenuGui.MenuLine(r, label, hint, selected && _page == Page.Home);
            // Keyboard choices are acted on in one event only.
            if (_activateSelected && _selected == index && Event.current.type == EventType.Layout)
            {
                _activateSelected = false;
                MenuGui.Click();
                clicked = true;
            }

            y += 80f;
            index++;
            return clicked;
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        /// <summary>Draws the paper for a page with a close button, and returns the area inside its margins.</summary>
        private Rect DrawSheet(string title, float width, float height, Color header)
        {
            float slide = 1f - Mathf.Clamp01(_pageTimer / 0.22f);
            slide = slide * slide * 60f;
            float x = MenuGui.Width >= 1700f ? Mathf.Max(MenuGui.Width * 0.5f - 130f, MenuGui.Width - width - 110f) : MenuGui.Width - width - 60f;
            float full = height + 78f + 60f;
            Rect sheet = new Rect(x + slide, Mathf.Max(40f, (MenuGui.Height - 54f - full) * 0.5f), width, full);
            MenuGui.Sheet(sheet, title, header);
            Rect close = new Rect(sheet.xMax - 66f, sheet.y + 12f, 50f, 50f);
            if (MenuGui.IsHovered(close))
            {
                MenuGui.Fill(close, new Color(1f, 1f, 1f, 0.16f), 6f);
            }

            MenuGui.Text(close, "×", 42, MenuGui.Cream, anchor: TextAnchor.MiddleCenter);
            if (MenuGui.Clicked(close))
            {
                OpenPage(Page.Home);
            }

            return new Rect(sheet.x + 36f, sheet.y + 78f + 30f, sheet.width - 72f, height);
        }

        private void DrawJoin(SteamLobby steam)
        {
            Rect r = DrawSheet("JOIN A GAME", 700f, 700f, MenuGui.Navy);
            if (steam == null || !steam.IsSteamAvailable)
            {
                return;
            }

            MenuGui.Text(new Rect(r.x, r.y, r.width, 34f), "Friends", 26, MenuGui.Ink, MenuGui.Face.Display);
            MenuPages.DrawFriends(new Rect(r.x, r.y + 40f, r.width, 420f), steam, inviting: false);
            float y = r.y + 486f;
            MenuGui.Text(new Rect(r.x, y, r.width, 34f), "Got a code?", 26, MenuGui.Ink, MenuGui.Face.Display);
            DrawCodeEntry(new Rect(r.x, y + 40f, r.width, 60f), steam);
            DrawStatus(new Rect(r.x, y + 116f, r.width, 70f), steam, "Ask the host for the code in their Esc menu. You need to be Steam friends with them.");
        }

        private void DrawCodeEntry(Rect r, SteamLobby steam)
        {
            bool enter = Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Return && GUI.GetNameOfFocusedControl() == "code";
            _code = MenuGui.Field(new Rect(r.x, r.y, r.width - 180f, r.height), "code", _code, "3F7-K2QX", 24, 28, MenuGui.Face.Mono);
            bool before = GUI.enabled;
            GUI.enabled = before && !string.IsNullOrWhiteSpace(_code) && !steam.IsBusy;
            if (MenuGui.Button(new Rect(r.xMax - 164f, r.y, 164f, r.height), steam.IsBusy ? "Joining..." : "Join") || (enter && GUI.enabled))
            {
                steam.JoinLobbyById(_code);
            }

            GUI.enabled = before;
        }

        private static void DrawStatus(Rect r, SteamLobby steam, string otherwise)
        {
            bool hasStatus = steam != null && !string.IsNullOrEmpty(steam.LastStatusMessage);
            Color color = hasStatus && steam.LastStatusIsError ? MenuGui.Wine : MenuGui.InkSoft;
            MenuGui.Text(r, hasStatus ? steam.LastStatusMessage : otherwise, 20, color, wrap: true);
        }

        private void DrawHowToPlay()
        {
            Rect r = DrawSheet("HOW TO PLAY", 760f, 730f, MenuGui.Navy);
            if (MenuGui.Button(new Rect(r.x, r.y, r.width, 66f), "Watch the video"))
            {
                IntroVideo.Play();
            }

            float y = r.y + 88f;
            for (int i = 0; i < HowToPlay.Length; i++)
            {
                MenuGui.Fill(new Rect(r.x, y + 4f, 52f, 52f), i % 2 == 0 ? MenuGui.Navy : MenuGui.Wine, 26f);
                MenuGui.Text(new Rect(r.x, y + 5f, 52f, 52f), (i + 1).ToString(), 32, MenuGui.Cream, MenuGui.Face.Display, TextAnchor.MiddleCenter);
                MenuGui.Text(new Rect(r.x + 74f, y, r.width - 74f, 40f), HowToPlay[i].title, 32, MenuGui.Ink, MenuGui.Face.Display);
                MenuGui.Text(new Rect(r.x + 74f, y + 40f, r.width - 74f, 90f), HowToPlay[i].text, 20, MenuGui.InkSoft, wrap: true);
                y += 142f;
            }

            MenuGui.Fill(new Rect(r.x, y - 4f, r.width, 2f), MenuGui.PaperShade);
            MenuGui.Text(new Rect(r.x, y + 10f, r.width, 60f), "E use    F slap or bonk    T hand signs    Middle Mouse point    Tab all controls", 19, MenuGui.Ink, anchor: TextAnchor.UpperCenter);
        }

        private void DrawNoSteam(SteamLobby steam)
        {
            Rect r = DrawSheet("STEAM ISN'T RUNNING", 660f, DevMode.Enabled ? 330f : 250f, MenuGui.Wine);
            MenuGui.Text(new Rect(r.x, r.y, r.width, 110f), "Hosting and joining go through your Steam friends. Open Steam, sign in, then press Try again.", 23, MenuGui.Ink, wrap: true);
            if (MenuGui.Button(new Rect(r.x, r.y + 100f, 285f, 62f), "Open Steam", MenuGui.ButtonKind.Secondary))
            {
                Application.OpenURL("steam://open/main");
            }

            if (MenuGui.Button(new Rect(r.x + 303f, r.y + 100f, 285f, 62f), "Try again") && steam != null && steam.RetrySteam())
            {
                OpenPage(Page.Home);
            }

            DrawStatus(new Rect(r.x, r.y + 182f, r.width, 60f), steam, string.Empty);
            if (DevMode.Enabled && MenuGui.Button(new Rect(r.x, r.y + 262f, r.width, 54f), "Test without Steam in Dev mode", MenuGui.ButtonKind.Quiet, 21))
            {
                OpenPage(Page.Dev);
            }
        }

        private void DrawDevMode(SteamLobby steam)
        {
            Rect r = DrawSheet("DEV MODE", 820f, 756f, MenuGui.Hex(0x3A3F47));
            bool ready = steam != null && steam.IsSteamAvailable;
            bool busy = steam != null && steam.IsBusy;

            // 1. Friends anywhere, over Steam
            float y = r.y;
            MenuGui.Text(new Rect(r.x, y, r.width, 38f), "Test with friends over Steam", 32, MenuGui.Navy, MenuGui.Face.Display);
            MenuGui.Text(new Rect(r.x, y + 42f, r.width, 90f), "Until the game has its own Steam page, it borrows Valve's test game, so Steam will show \"Spacewar\". Your friends need this same build open, with Steam running.", 19, MenuGui.InkSoft, wrap: true);
            bool before = GUI.enabled;
            GUI.enabled = before && ready && !busy;
            if (MenuGui.Button(new Rect(r.x, y + 124f, 366f, 60f), busy ? "Opening..." : "Host and invite friends"))
            {
                steam.HostLobby();
            }

            GUI.enabled = before;
            MenuPages.CopyButton(new Rect(r.x + 382f, y + 124f, 366f, 60f), "Copy steps for friends", FriendSteps, MenuGui.ButtonKind.Secondary, 22);
            if (ready)
            {
                DrawCodeEntry(new Rect(r.x, y + 200f, r.width, 56f), steam);
                DrawStatus(new Rect(r.x, y + 268f, r.width, 30f), steam, "Or type a friend's code to join them.");
            }
            else if (MenuGui.Button(new Rect(r.x, y + 200f, r.width, 56f), "Steam isn't running. Open it, then click here", MenuGui.ButtonKind.Secondary, 21) && steam != null)
            {
                steam.RetrySteam();
            }

            // 2. Without Steam
            y += 322f;
            MenuGui.Fill(new Rect(r.x, y - 14f, r.width, 2f), MenuGui.PaperShade);
            MenuGui.Text(new Rect(r.x, y, r.width, 38f), "Same Wi-Fi, no Steam", 32, MenuGui.Navy, MenuGui.Face.Display);
            MenuGui.Text(new Rect(r.x, y + 42f, r.width, 30f), $"Your address is {MenuPages.LocalAddress()}. The other player types it in below.", 19, MenuGui.InkSoft);
            _playerName ??= PlayerPrefs.GetString(ConnectionHud.PlayerNamePrefKey, string.Empty);
            string name = MenuGui.Field(new Rect(r.x, y + 82f, 366f, 56f), "name", _playerName, "Your name", 24, 23);
            if (name != _playerName)
            {
                _playerName = name;
                PlayerPrefs.SetString(ConnectionHud.PlayerNamePrefKey, name.Trim());
            }

            if (MenuGui.Button(new Rect(r.x + 382f, y + 82f, 366f, 56f), "Host on Wi-Fi", MenuGui.ButtonKind.Primary, 22))
            {
                StartLocalHost();
            }

            _address = MenuGui.Field(new Rect(r.x, y + 152f, 366f, 56f), "address", _address, "192.168.1.20", 48, 23, MenuGui.Face.Mono);
            if (MenuGui.Button(new Rect(r.x + 382f, y + 152f, 366f, 56f), "Join this address", MenuGui.ButtonKind.Secondary, 22))
            {
                JoinAddress(_address);
            }

            // 3. Alone
            y += 240f;
            MenuGui.Fill(new Rect(r.x, y - 14f, r.width, 2f), MenuGui.PaperShade);
            MenuGui.Text(new Rect(r.x, y, r.width, 38f), "On your own", 32, MenuGui.Navy, MenuGui.Face.Display);
            MenuGui.Text(new Rect(r.x, y + 42f, r.width, 60f), "Walk around the office without anyone else. In any game you host, the Esc menu also has buttons to skip ahead and test the Double Agent.", 19, MenuGui.InkSoft, wrap: true);
            if (MenuGui.Button(new Rect(r.x, y + 112f, r.width, 56f), "Start a solo test", MenuGui.ButtonKind.Secondary, 22))
            {
                StartLocalHost();
            }
        }

        private static string FriendSteps =>
            "How to join my STOCK & AWE test:\n" +
            "1. Download and unzip the build I sent you.\n" +
            "2. Open Steam and sign in. We need to be Steam friends.\n" +
            "3. Open the game. Steam will say you're playing \"Spacewar\". That's normal for a test.\n" +
            "4. When my invite pops up in the game, press Join. Or choose Join a game and type my code.\n" +
            $"Build version: {Application.version}";

        private static void StartLocalHost()
        {
            RivalFirmsNetworkManager network = Network;
            if (network != null && network.UseLocalTransport())
            {
                network.StartHost();
            }
        }

        private static void JoinAddress(string address)
        {
            RivalFirmsNetworkManager network = Network;
            if (network != null && network.UseLocalTransport())
            {
                network.networkAddress = string.IsNullOrWhiteSpace(address) ? "localhost" : address.Trim();
                network.StartClient();
            }
        }

        private static void CancelConnecting()
        {
            if (RejoinService.Instance != null)
            {
                RejoinService.Instance.Stop();
            }

            if (Network != null)
            {
                Network.LeaveGame();
            }

            if (SteamLobby.Instance != null)
            {
                SteamLobby.Instance.LeaveLobby();
                SteamLobby.Instance.ClearStatus();
            }
        }

        private static void DrawRejoining()
        {
            RejoinService rejoin = RejoinService.Instance;
            string dots = new string('.', 1 + (int)(Time.unscaledTime * 2f) % 3);
            MenuGui.Text(new Rect(ColumnX, 380f, 900f, 80f), (rejoin.AfterDrop ? "Connection lost" : "Going back in") + dots, 56, MenuGui.Cream, MenuGui.Face.Display);
            MenuGui.Text(
                new Rect(ColumnX, 456f, 620f, 80f),
                rejoin.AfterDrop
                    ? $"Getting you back in. Your seat, money and items are safe. Trying for another {rejoin.SecondsLeft} seconds."
                    : "Finding your seat.",
                23, new Color(0.95f, 0.91f, 0.82f, 0.9f), wrap: true);
            if (MenuGui.Button(new Rect(ColumnX, 552f, 220f, 58f), rejoin.AfterDrop ? "Stop trying" : "Cancel", MenuGui.ButtonKind.Secondary))
            {
                CancelConnecting();
            }
        }

        private static void DrawConnecting()
        {
            MenuGui.Text(new Rect(ColumnX, 380f, 800f, 80f), "Taking the elevator up" + new string('.', 1 + (int)(Time.unscaledTime * 2f) % 3), 56, MenuGui.Cream, MenuGui.Face.Display);
            MenuGui.Text(new Rect(ColumnX, 456f, 700f, 40f), "Connecting to the host", 23, new Color(0.95f, 0.91f, 0.82f, 0.9f));
            if (MenuGui.Button(new Rect(ColumnX, 520f, 220f, 58f), "Cancel", MenuGui.ButtonKind.Secondary))
            {
                CancelConnecting();
            }
        }

        private void DrawFooter(SteamLobby steam)
        {
            float w = MenuGui.Width;
            float y = MenuGui.Height - 54f;
            bool ready = steam != null && steam.IsSteamAvailable;
            string who = ready ? steam.PersonaName : "Steam offline";
            float whoWidth = MenuGui.TextWidth(who, 21);
            float right = w - 36f - whoWidth;
            float left = ColumnX + MenuGui.TextWidth(DevMode.BuildLabel, 18, MenuGui.Face.Mono) + 40f;

            // The tape runs between the version and the Steam name.
            Rect tape = new Rect(left, y, Mathf.Max(0f, right - 70f - left), 54f);
            GUI.BeginGroup(MenuGui.Px(tape));
            float textWidth = Mathf.Max(200f, MenuGui.TextWidth(TickerText, 20, MenuGui.Face.Mono));
            for (float x = -(_tickerScroll % textWidth); x < tape.width; x += textWidth)
            {
                MenuGui.Text(new Rect(x, 0f, textWidth, 54f), TickerText, 20, MenuGui.Hex(0xFFC65A, 0.75f), MenuGui.Face.Mono, TextAnchor.MiddleLeft);
            }

            GUI.EndGroup();
            MenuGui.Text(new Rect(ColumnX, y, 500f, 54f), DevMode.BuildLabel, 18, new Color(1f, 1f, 1f, 0.55f), MenuGui.Face.Mono, TextAnchor.MiddleLeft);
            MenuGui.Fill(new Rect(right - 24f, y + 22f, 11f, 11f), ready ? MenuGui.Hex(0x46C46E) : MenuGui.Hex(0xC9554F), 5.5f);
            MenuGui.Text(new Rect(right, y, whoWidth + 10f, 54f), who, 21, MenuGui.Cream, anchor: TextAnchor.MiddleLeft);
        }
    }
}
