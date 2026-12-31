using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RivalFirms
{
    /// <summary>
    /// Fullscreen Developer Splash ("OKSH studio") and Title Screen ("STOCK & AWE")
    /// shown before ConnectionHud on startup. Automatically dismisses when networking
    /// activates or when SkipForAutomatedTests is enabled.
    /// </summary>
    public class SplashAndTitleScreenUI : MonoBehaviour
    {
        public enum ScreenState
        {
            DeveloperSplash = 0,
            TitleScreen = 1,
            Dismissed = 2
        }

        public static SplashAndTitleScreenUI Instance { get; private set; }
        public static bool SkipForAutomatedTests;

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

        /// <summary>
        /// Returns the active singleton instance, finding or creating one if needed.
        /// </summary>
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
                return Instance;
            }

            GameObject go = new GameObject("SplashAndTitleScreenUI");
            return go.AddComponent<SplashAndTitleScreenUI>();
        }

        private const string TitleArtResourcePath = "UI/GameTitleArt";
        private const float SplashDurationSeconds = 3.2f;
        private const float SplashFadeInSeconds = 0.65f;
        private const float SplashFadeOutSeconds = 0.70f;
        private const float TitleFadeInSeconds = 0.45f;

        private ScreenState _state = ScreenState.DeveloperSplash;
        private float _splashElapsed;
        private float _titleElapsed;

        private Texture2D _titleArtTexture;
        private bool _titleArtAttemptedLoad;

        private bool _stylesInitialized;
        private Texture2D _charcoalTex;
        private Texture2D _goldTex;
        private Texture2D _emblemFillTex;
        private Texture2D _fallbackGradientTex;
        private Texture2D _vignetteTex;
        private Texture2D _badgeBgTex;
        private Texture2D _playBtnTex;
        private Texture2D _playBtnHoverTex;
        private Texture2D _quitBtnTex;
        private Texture2D _quitBtnHoverTex;

        private GUIStyle _splashTitleStyle;
        private GUIStyle _splashSubtitleStyle;
        private GUIStyle _emblemMonogramStyle;
        private GUIStyle _skipHintStyle;
        private GUIStyle _gameTitleStyle;
        private GUIStyle _gameTitleShadowStyle;
        private GUIStyle _gameSubtitleStyle;
        private GUIStyle _bylineStyle;
        private GUIStyle _playButtonStyle;
        private GUIStyle _quitButtonStyle;

        public ScreenState CurrentState => _state;
        public bool IsBlockingConnectionHud => _state == ScreenState.DeveloperSplash || _state == ScreenState.TitleScreen;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;

            if (ShouldAutoDismiss())
            {
                _state = ScreenState.Dismissed;
            }
            else
            {
                _state = ScreenState.DeveloperSplash;
                _splashElapsed = 0f;
                _titleElapsed = 0f;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        private void Update()
        {
            if (_state == ScreenState.Dismissed)
            {
                return;
            }

            if (ShouldAutoDismiss())
            {
                _state = ScreenState.Dismissed;
                return;
            }

            if (_state == ScreenState.DeveloperSplash)
            {
                _splashElapsed += Time.unscaledDeltaTime;

                if (_splashElapsed >= SplashDurationSeconds || WasSkipPressedThisFrame())
                {
                    EnterTitleScreen();
                }
            }
            else if (_state == ScreenState.TitleScreen)
            {
                _titleElapsed += Time.unscaledDeltaTime;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            DestroyTexture(ref _charcoalTex);
            DestroyTexture(ref _goldTex);
            DestroyTexture(ref _emblemFillTex);
            DestroyTexture(ref _fallbackGradientTex);
            DestroyTexture(ref _vignetteTex);
            DestroyTexture(ref _badgeBgTex);
            DestroyTexture(ref _playBtnTex);
            DestroyTexture(ref _playBtnHoverTex);
            DestroyTexture(ref _quitBtnTex);
            DestroyTexture(ref _quitBtnHoverTex);

            // Never destroy _titleArtTexture because it is owned by Resources.
            _titleArtTexture = null;
        }

        /// <summary>
        /// Skips the developer splash directly to the game title screen.
        /// </summary>
        public void SkipSplash()
        {
            if (_state == ScreenState.DeveloperSplash)
            {
                EnterTitleScreen();
            }
        }

        /// <summary>
        /// Transitions directly to the title screen.
        /// </summary>
        public void ShowTitleScreen()
        {
            EnterTitleScreen();
        }

        /// <summary>
        /// Dismisses both splash and title screens so ConnectionHud is shown.
        /// </summary>
        public void DismissToConnectionHud()
        {
            _state = ScreenState.Dismissed;
        }

        private void EnterTitleScreen()
        {
            _state = ScreenState.TitleScreen;
            _titleElapsed = 0f;
            EnsureTitleArtLoaded();
        }

        private static bool ShouldAutoDismiss()
        {
            return SkipForAutomatedTests || NetworkClient.active || NetworkServer.active;
        }

        private static bool WasSkipPressedThisFrame()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && (
                keyboard.spaceKey.wasPressedThisFrame
                || keyboard.enterKey.wasPressedThisFrame
                || keyboard.numpadEnterKey.wasPressedThisFrame
                || keyboard.escapeKey.wasPressedThisFrame))
            {
                return true;
            }

            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                return true;
            }

            return false;
        }

        private void EnsureTitleArtLoaded()
        {
            if (_titleArtAttemptedLoad)
            {
                return;
            }

            _titleArtTexture = Resources.Load<Texture2D>(TitleArtResourcePath);
            _titleArtAttemptedLoad = true;
        }

        private void EnsureStyles()
        {
            if (_stylesInitialized)
            {
                return;
            }

            _charcoalTex = CreateSolidTexture(new Color(0.055f, 0.062f, 0.082f, 1f));
            _goldTex = CreateSolidTexture(new Color(0.86f, 0.69f, 0.28f, 1f));
            _emblemFillTex = CreateSolidTexture(new Color(0.11f, 0.13f, 0.18f, 1f));
            _fallbackGradientTex = CreateVerticalGradientTexture(
                new Color(0.14f, 0.10f, 0.04f, 1f),
                new Color(0.06f, 0.07f, 0.11f, 1f),
                new Color(0.03f, 0.035f, 0.055f, 1f));
            _vignetteTex = CreateSolidTexture(new Color(0.04f, 0.05f, 0.07f, 0.56f));
            _badgeBgTex = CreateSolidTexture(new Color(0.055f, 0.065f, 0.095f, 0.86f));
            _playBtnTex = CreateSolidTexture(new Color(0.14f, 0.58f, 0.34f, 0.96f));
            _playBtnHoverTex = CreateSolidTexture(new Color(0.19f, 0.70f, 0.41f, 1f));
            _quitBtnTex = CreateSolidTexture(new Color(0.24f, 0.25f, 0.30f, 0.92f));
            _quitBtnHoverTex = CreateSolidTexture(new Color(0.55f, 0.19f, 0.20f, 0.98f));

            _splashTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 64,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _splashTitleStyle.normal.textColor = new Color(0.96f, 0.94f, 0.88f, 1f);
            UiTheme.ApplyDisplayFont(_splashTitleStyle);

            _splashSubtitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _splashSubtitleStyle.normal.textColor = new Color(0.86f, 0.69f, 0.28f, 1f);
            UiTheme.ApplyMonoFont(_splashSubtitleStyle);

            _emblemMonogramStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 34,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _emblemMonogramStyle.normal.textColor = new Color(0.92f, 0.76f, 0.34f, 1f);
            UiTheme.ApplyDisplayFont(_emblemMonogramStyle);

            _skipHintStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                alignment = TextAnchor.LowerRight
            };
            _skipHintStyle.normal.textColor = new Color(0.68f, 0.70f, 0.76f, 0.72f);
            UiTheme.ApplyMonoFont(_skipHintStyle);

            _gameTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 76,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _gameTitleStyle.normal.textColor = new Color(0.98f, 0.84f, 0.38f, 1f);
            UiTheme.ApplyDisplayFont(_gameTitleStyle);

            _gameTitleShadowStyle = new GUIStyle(_gameTitleStyle);
            _gameTitleShadowStyle.normal.textColor = new Color(0.02f, 0.02f, 0.03f, 0.90f);

            _gameSubtitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };
            _gameSubtitleStyle.normal.textColor = new Color(0.94f, 0.95f, 0.98f, 1f);
            UiTheme.ApplyBodyFont(_gameSubtitleStyle);

            _bylineStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _bylineStyle.normal.textColor = new Color(0.86f, 0.73f, 0.42f, 0.95f);
            UiTheme.ApplyMonoFont(_bylineStyle);

            _playButtonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 26,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _playButtonStyle.normal.background = _playBtnTex;
            _playButtonStyle.hover.background = _playBtnHoverTex;
            _playButtonStyle.active.background = _playBtnHoverTex;
            _playButtonStyle.normal.textColor = Color.white;
            _playButtonStyle.hover.textColor = Color.white;
            _playButtonStyle.active.textColor = Color.white;
            UiTheme.ApplyDisplayFont(_playButtonStyle);

            _quitButtonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _quitButtonStyle.normal.background = _quitBtnTex;
            _quitButtonStyle.hover.background = _quitBtnHoverTex;
            _quitButtonStyle.active.background = _quitBtnHoverTex;
            _quitButtonStyle.normal.textColor = new Color(0.90f, 0.92f, 0.95f, 1f);
            _quitButtonStyle.hover.textColor = Color.white;
            _quitButtonStyle.active.textColor = Color.white;
            UiTheme.ApplyDisplayFont(_quitButtonStyle);

            _stylesInitialized = true;
        }

        private void OnGUI()
        {
            if (_state == ScreenState.Dismissed)
            {
                return;
            }

            if (ShouldAutoDismiss())
            {
                if (Event.current != null && Event.current.type == EventType.Layout)
                {
                    _state = ScreenState.Dismissed;
                }
                return;
            }

            UiTheme.ApplyDefaultSkinFont();
            EnsureStyles();

            int prevDepth = GUI.depth;
            GUI.depth = -100;

            if (_state == ScreenState.DeveloperSplash)
            {
                DrawDeveloperSplash();
            }
            else if (_state == ScreenState.TitleScreen)
            {
                DrawTitleScreen();
            }

            GUI.depth = prevDepth;
        }

        private void DrawDeveloperSplash()
        {
            Rect fullRect = new Rect(0f, 0f, Screen.width, Screen.height);
            GUI.DrawTexture(fullRect, _charcoalTex);

            float alpha = ComputeSplashAlpha(_splashElapsed);
            Color prevColor = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);

            float cx = Screen.width * 0.5f;
            float cy = Screen.height * 0.5f;

            // Crisp centered emblem (gold border frame + dark slate core + OKSH monogram + gold ticker bars)
            const float emblemSize = 96f;
            Rect emblemOuter = new Rect(cx - emblemSize * 0.5f, cy - 138f, emblemSize, emblemSize);
            Rect emblemInner = new Rect(emblemOuter.x + 4f, emblemOuter.y + 4f, emblemSize - 8f, emblemSize - 8f);
            GUI.DrawTexture(emblemOuter, _goldTex);
            GUI.DrawTexture(emblemInner, _emblemFillTex);

            // Stylized ascending candlestick / market bars inside emblem bottom
            GUI.DrawTexture(new Rect(emblemInner.x + 18f, emblemInner.yMax - 20f, 10f, 12f), _goldTex);
            GUI.DrawTexture(new Rect(emblemInner.x + 34f, emblemInner.yMax - 26f, 10f, 18f), _goldTex);
            GUI.DrawTexture(new Rect(emblemInner.x + 50f, emblemInner.yMax - 32f, 10f, 24f), _goldTex);
            GUI.DrawTexture(new Rect(emblemInner.x + 66f, emblemInner.yMax - 22f, 10f, 14f), _goldTex);

            GUI.Label(new Rect(emblemInner.x, emblemInner.y + 8f, emblemInner.width, 46f), "OK", _emblemMonogramStyle);

            // Bold developer title
            GUI.Label(new Rect(cx - 320f, cy - 22f, 640f, 76f), "OKSH studio", _splashTitleStyle);

            // Gold accent divider
            GUI.DrawTexture(new Rect(cx - 90f, cy + 56f, 180f, 2f), _goldTex);

            // Subtitle in MonoFont
            GUI.Label(new Rect(cx - 260f, cy + 68f, 520f, 34f), "PRESENTS...", _splashSubtitleStyle);

            GUI.color = prevColor;

            // Subtle skip hint
            GUI.Label(new Rect(Screen.width - 300f, Screen.height - 38f, 280f, 24f), "Click or press SPACE to skip", _skipHintStyle);
        }

        private void DrawTitleScreen()
        {
            EnsureTitleArtLoaded();

            Rect fullRect = new Rect(0f, 0f, Screen.width, Screen.height);

            // Rich dark-gold gradient backdrop (acts as fallback & framing behind aspect-fitted poster)
            GUI.DrawTexture(fullRect, _fallbackGradientTex, ScaleMode.StretchToFill);

            if (_titleArtTexture != null)
            {
                GUI.DrawTexture(fullRect, _titleArtTexture, ScaleMode.ScaleToFit, true);
            }

            // Subtle dark scrim so title badge & CTA buttons always read crisply
            GUI.DrawTexture(fullRect, _vignetteTex);

            float fadeAlpha = SmoothStep(Mathf.Clamp01(_titleElapsed / TitleFadeInSeconds));
            Color prevColor = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, fadeAlpha);

            float cx = Screen.width * 0.5f;
            float cy = Screen.height * 0.5f;

            // Title Badge Card
            float badgeWidth = Mathf.Min(760f, Screen.width - 48f);
            const float badgeHeight = 204f;
            Rect badgeRect = new Rect(cx - badgeWidth * 0.5f, Mathf.Max(42f, cy - 196f), badgeWidth, badgeHeight);

            // Gold top & bottom trim on the badge
            GUI.DrawTexture(new Rect(badgeRect.x - 2f, badgeRect.y - 2f, badgeRect.width + 4f, badgeRect.height + 4f), _goldTex);
            GUI.DrawTexture(badgeRect, _badgeBgTex);
            GUI.DrawTexture(new Rect(badgeRect.x, badgeRect.y, badgeRect.width, 5f), _goldTex);

            // Bold "STOCK & AWE" title with drop shadow
            Rect titleRect = new Rect(badgeRect.x + 16f, badgeRect.y + 18f, badgeRect.width - 32f, 88f);
            GUI.Label(new Rect(titleRect.x + 3f, titleRect.y + 3f, titleRect.width, titleRect.height), "STOCK & AWE", _gameTitleShadowStyle);
            GUI.Label(titleRect, "STOCK & AWE", _gameTitleStyle);

            // Funny subtitle
            Rect subtitleRect = new Rect(badgeRect.x + 28f, badgeRect.y + 108f, badgeRect.width - 56f, 48f);
            GUI.Label(
                subtitleRect,
                "JK Morgan vs. Coldman Snacks — Hostile Takeovers & Workplace Sabotage",
                _gameSubtitleStyle);

            // Studio credit
            Rect bylineRect = new Rect(badgeRect.x + 28f, badgeRect.y + 162f, badgeRect.width - 56f, 28f);
            GUI.Label(bylineRect, "by OKSH studio", _bylineStyle);

            // Action buttons
            const float playWidth = 260f;
            const float playHeight = 58f;
            float buttonTop = badgeRect.yMax + 34f;
            Rect playRect = new Rect(cx - playWidth * 0.5f, buttonTop, playWidth, playHeight);

            // Gold highlight frame around PLAY button
            GUI.DrawTexture(new Rect(playRect.x - 2f, playRect.y - 2f, playRect.width + 4f, playRect.height + 4f), _goldTex);
            if (GUI.Button(playRect, "PLAY", _playButtonStyle))
            {
                if (OfficeAmbienceAndFoleyManager.Instance != null)
                {
                    OfficeAmbienceAndFoleyManager.Instance.PlayUiClick();
                }

                DismissToConnectionHud();
            }

#if !UNITY_EDITOR
            const float quitWidth = 180f;
            const float quitHeight = 40f;
            Rect quitRect = new Rect(cx - quitWidth * 0.5f, playRect.yMax + 14f, quitWidth, quitHeight);
            if (GUI.Button(quitRect, "QUIT", _quitButtonStyle))
            {
                Application.Quit();
            }
#endif

            GUI.color = prevColor;
        }

        private static float ComputeSplashAlpha(float elapsed)
        {
            if (elapsed < SplashFadeInSeconds)
            {
                return SmoothStep(Mathf.Clamp01(elapsed / SplashFadeInSeconds));
            }

            float fadeOutStart = SplashDurationSeconds - SplashFadeOutSeconds;
            if (elapsed > fadeOutStart)
            {
                float t = Mathf.Clamp01((elapsed - fadeOutStart) / SplashFadeOutSeconds);
                return 1f - SmoothStep(t);
            }

            return 1f;
        }

        private static float SmoothStep(float t)
        {
            return t * t * (3f - 2f * t);
        }

        private static Texture2D CreateSolidTexture(Color color)
        {
            Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Point
            };
            tex.SetPixel(0, 0, color);
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateVerticalGradientTexture(Color top, Color mid, Color bottom)
        {
            const int height = 64;
            Texture2D tex = new Texture2D(1, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            for (int y = 0; y < height; y++)
            {
                float t = y / (float)(height - 1);
                // Texture2D y=0 is bottom, y=height-1 is top
                Color c = t < 0.5f
                    ? Color.Lerp(bottom, mid, t * 2f)
                    : Color.Lerp(mid, top, (t - 0.5f) * 2f);
                tex.SetPixel(0, y, c);
            }

            tex.Apply();
            return tex;
        }

        private static void DestroyTexture(ref Texture2D tex)
        {
            if (tex != null)
            {
                Destroy(tex);
                tex = null;
            }
        }
    }
}
