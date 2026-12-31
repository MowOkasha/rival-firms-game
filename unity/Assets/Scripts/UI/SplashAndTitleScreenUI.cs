using System;
using System.Collections.Generic;
using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RivalFirms
{
    /// <summary>
    /// Handles the two-part black splash sequence ("MADE WITH UNITY" -> "OKSH studios")
    /// followed by a live-animated NYSE stock-chart Title Screen ("STOCK & AWE")
    /// before revealing ConnectionHud.
    /// </summary>
    public class SplashAndTitleScreenUI : MonoBehaviour
    {
        public enum ScreenState
        {
            UnitySplash = 0,
            DeveloperSplash = 1,
            TitleScreen = 2,
            Dismissed = 3
        }

        private const float UnitySplashDuration = 2.4f;
        private const float DevSplashDuration = 2.6f;
        private const float SplashFadeIn = 0.45f;
        private const float SplashFadeOut = 0.45f;

        private const int ChartSampleCount = 72;
        private const float ChartStepInterval = 0.14f;

        private struct CandleSample
        {
            public float Open;
            public float Close;
            public float High;
            public float Low;
        }

        public static SplashAndTitleScreenUI Instance { get; private set; }

        /// <summary>
        /// Set to true by automated tests to bypass the splash and title screen immediately.
        /// </summary>
        public static bool SkipForAutomatedTests;

        private ScreenState _state = ScreenState.UnitySplash;
        private float _stateTimer;

        // Live animated NYSE chart state
        private readonly List<CandleSample> _candles = new List<CandleSample>(ChartSampleCount + 4);
        private readonly List<float> _greenLine = new List<float>(ChartSampleCount + 4);
        private readonly List<float> _goldLine = new List<float>(ChartSampleCount + 4);
        private float _chartAccum;
        private float _tickerScrollX;
        private float _lastGreenPrice = 0.54f;
        private float _lastGoldPrice = 0.48f;
        private float _lastCandleClose = 0.50f;
        private float _trendPhase;

        // Cached textures & styles
        private Texture2D _whiteTex;
        private GUIStyle _splashTitleStyle;
        private GUIStyle _splashSubStyle;
        private GUIStyle _emblemStyle;
        private GUIStyle _gameTitleStyle;
        private GUIStyle _gameSubStyle;
        private GUIStyle _tickerTapeStyle;
        private GUIStyle _priceTagStyle;
        private GUIStyle _playBtnStyle;
        private GUIStyle _quitBtnStyle;
        private GUIStyle _hintStyle;
        private bool _stylesReady;

        private Texture2D _playNormalTex;
        private Texture2D _playHoverTex;
        private Texture2D _quitNormalTex;
        private Texture2D _quitHoverTex;

        private static readonly string TickerBannerText =
            "   BEAN  $114.20  +14.2% ▲      |      ASBS  $77.60  -8.7% ▼      |      HONK  $56.80  +42.0% ▲      |      MEAT  $106.40  -11.3% ▼      |      BOOM  $194.25  +29.5% ▲      |      JMK  JK MORGAN  $100K      |      CSN  COLDMAN SNACKS  $100K      |   ";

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

            GameObject go = new GameObject("SplashAndTitleScreenUI");
            Instance = go.AddComponent<SplashAndTitleScreenUI>();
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
            SeedInitialChart();

            if (SkipForAutomatedTests || NetworkClient.active || NetworkServer.active)
            {
                _state = ScreenState.Dismissed;
            }
            else
            {
                _state = ScreenState.UnitySplash;
                _stateTimer = 0f;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            DestroyTex(ref _whiteTex);
            DestroyTex(ref _playNormalTex);
            DestroyTex(ref _playHoverTex);
            DestroyTex(ref _quitNormalTex);
            DestroyTex(ref _quitHoverTex);
        }

        private static void DestroyTex(ref Texture2D tex)
        {
            if (tex != null)
            {
                Destroy(tex);
                tex = null;
            }
        }

        public void SkipSplash()
        {
            if (_state == ScreenState.UnitySplash)
            {
                _state = ScreenState.DeveloperSplash;
                _stateTimer = 0f;
            }
            else if (_state == ScreenState.DeveloperSplash)
            {
                _state = ScreenState.TitleScreen;
                _stateTimer = 0f;
            }
        }

        public void ShowTitleScreen()
        {
            _state = ScreenState.TitleScreen;
            _stateTimer = 0f;
        }

        public void DismissToConnectionHud()
        {
            _state = ScreenState.Dismissed;
        }

        private void Update()
        {
            if (_state == ScreenState.Dismissed)
            {
                return;
            }

            if (SkipForAutomatedTests || NetworkClient.active || NetworkServer.active)
            {
                _state = ScreenState.Dismissed;
                return;
            }

            if (Cursor.lockState != CursorLockMode.None || !Cursor.visible)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }

            float dt = Time.unscaledDeltaTime;
            _stateTimer += dt;

            if (_state == ScreenState.UnitySplash)
            {
                if (_stateTimer >= UnitySplashDuration || WasSkipPressed())
                {
                    _state = ScreenState.DeveloperSplash;
                    _stateTimer = 0f;
                }
            }
            else if (_state == ScreenState.DeveloperSplash)
            {
                if (_stateTimer >= DevSplashDuration || WasSkipPressed())
                {
                    _state = ScreenState.TitleScreen;
                    _stateTimer = 0f;
                }
            }
            else if (_state == ScreenState.TitleScreen)
            {
                UpdateLiveStockChart(dt);
                _tickerScrollX += dt * 78f;

                if (Keyboard.current != null &&
                    (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame))
                {
                    DismissToConnectionHud();
                }
            }
        }

        private bool WasSkipPressed()
        {
            if (_stateTimer < 0.25f)
            {
                return false;
            }

            if (Keyboard.current != null &&
                (Keyboard.current.spaceKey.wasPressedThisFrame ||
                 Keyboard.current.enterKey.wasPressedThisFrame ||
                 Keyboard.current.escapeKey.wasPressedThisFrame))
            {
                return true;
            }

            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            {
                return true;
            }

            return false;
        }

        private void SeedInitialChart()
        {
            _candles.Clear();
            _greenLine.Clear();
            _goldLine.Clear();

            _lastCandleClose = 0.50f;
            _lastGreenPrice = 0.56f;
            _lastGoldPrice = 0.44f;
            _trendPhase = 0f;

            for (int i = 0; i < ChartSampleCount; i++)
            {
                PushNextChartSample();
            }
        }

        private void UpdateLiveStockChart(float dt)
        {
            _chartAccum += dt;
            while (_chartAccum >= ChartStepInterval)
            {
                _chartAccum -= ChartStepInterval;
                PushNextChartSample();
            }
        }

        private void PushNextChartSample()
        {
            _trendPhase += 0.28f;
            float wave = Mathf.Sin(_trendPhase) * 0.035f + Mathf.Cos(_trendPhase * 2.1f) * 0.022f;

            float open = _lastCandleClose;
            float delta = wave + UnityEngine.Random.Range(-0.075f, 0.078f);
            float close = Mathf.Clamp(open + delta, 0.14f, 0.86f);
            float high = Mathf.Clamp(Mathf.Max(open, close) + UnityEngine.Random.Range(0.01f, 0.06f), 0.16f, 0.92f);
            float low = Mathf.Clamp(Mathf.Min(open, close) - UnityEngine.Random.Range(0.01f, 0.06f), 0.08f, 0.84f);
            _lastCandleClose = close;

            _candles.Add(new CandleSample { Open = open, Close = close, High = high, Low = low });
            if (_candles.Count > ChartSampleCount)
            {
                _candles.RemoveAt(0);
            }

            _lastGreenPrice = Mathf.Clamp(_lastGreenPrice + Mathf.Sin(_trendPhase * 0.7f) * 0.025f + UnityEngine.Random.Range(-0.055f, 0.060f), 0.18f, 0.88f);
            _greenLine.Add(_lastGreenPrice);
            if (_greenLine.Count > ChartSampleCount)
            {
                _greenLine.RemoveAt(0);
            }

            _lastGoldPrice = Mathf.Clamp(_lastGoldPrice + Mathf.Cos(_trendPhase * 0.55f) * 0.022f + UnityEngine.Random.Range(-0.048f, 0.048f), 0.15f, 0.85f);
            _goldLine.Add(_lastGoldPrice);
            if (_goldLine.Count > ChartSampleCount)
            {
                _goldLine.RemoveAt(0);
            }
        }

        private void EnsureStyles()
        {
            if (_whiteTex == null)
            {
                _whiteTex = MakeTex(Color.white);
            }

            if (_stylesReady)
            {
                return;
            }

            _stylesReady = true;

            _playNormalTex = MakeTex(new Color(0.11f, 0.68f, 0.40f, 0.96f));
            _playHoverTex = MakeTex(new Color(0.16f, 0.80f, 0.48f, 1f));
            _quitNormalTex = MakeTex(new Color(0.16f, 0.19f, 0.25f, 0.92f));
            _quitHoverTex = MakeTex(new Color(0.24f, 0.28f, 0.36f, 0.98f));

            _splashTitleStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 62,
                fontStyle = FontStyle.Bold,
                richText = true
            };
            _splashTitleStyle.normal.textColor = Color.white;
            UiTheme.ApplyDisplayFont(_splashTitleStyle);

            _splashSubStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 18,
                fontStyle = FontStyle.Bold
            };
            _splashSubStyle.normal.textColor = new Color(0.68f, 0.72f, 0.78f, 1f);
            UiTheme.ApplyMonoFont(_splashSubStyle);

            _emblemStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 40,
                fontStyle = FontStyle.Bold
            };
            _emblemStyle.normal.textColor = new Color(0.95f, 0.78f, 0.28f, 1f);
            UiTheme.ApplyDisplayFont(_emblemStyle);

            _gameTitleStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 86,
                fontStyle = FontStyle.Bold
            };
            _gameTitleStyle.normal.textColor = new Color(0.98f, 0.84f, 0.30f, 1f);
            UiTheme.ApplyDisplayFont(_gameTitleStyle);

            _gameSubStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 18,
                fontStyle = FontStyle.Bold
            };
            _gameSubStyle.normal.textColor = new Color(0.84f, 0.89f, 0.95f, 1f);
            UiTheme.ApplyBodyFont(_gameSubStyle);

            _tickerTapeStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleLeft,
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                wordWrap = false
            };
            _tickerTapeStyle.normal.textColor = new Color(0.24f, 0.92f, 0.56f, 0.95f);
            UiTheme.ApplyMonoFont(_tickerTapeStyle);

            _priceTagStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleRight,
                fontSize = 12,
                fontStyle = FontStyle.Bold
            };
            _priceTagStyle.normal.textColor = new Color(0.45f, 0.55f, 0.68f, 0.85f);
            UiTheme.ApplyMonoFont(_priceTagStyle);

            _playBtnStyle = new GUIStyle(GUI.skin.button)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 26,
                fontStyle = FontStyle.Bold
            };
            _playBtnStyle.normal.background = _playNormalTex;
            _playBtnStyle.hover.background = _playHoverTex;
            _playBtnStyle.active.background = _playHoverTex;
            _playBtnStyle.normal.textColor = Color.white;
            _playBtnStyle.hover.textColor = Color.white;
            UiTheme.ApplyDisplayFont(_playBtnStyle);

            _quitBtnStyle = new GUIStyle(GUI.skin.button)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 16,
                fontStyle = FontStyle.Bold
            };
            _quitBtnStyle.normal.background = _quitNormalTex;
            _quitBtnStyle.hover.background = _quitHoverTex;
            _quitBtnStyle.active.background = _quitHoverTex;
            _quitBtnStyle.normal.textColor = new Color(0.85f, 0.88f, 0.92f, 1f);
            _quitBtnStyle.hover.textColor = Color.white;
            UiTheme.ApplyBodyFont(_quitBtnStyle);

            _hintStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 12
            };
            _hintStyle.normal.textColor = new Color(0.48f, 0.52f, 0.58f, 0.85f);
            UiTheme.ApplyMonoFont(_hintStyle);
        }

        private static Texture2D MakeTex(Color color)
        {
            Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            tex.SetPixel(0, 0, color);
            tex.Apply();
            return tex;
        }

        private void OnGUI()
        {
            if (_state == ScreenState.Dismissed)
            {
                return;
            }

            GUI.depth = -100;
            UiTheme.ApplyDefaultSkinFont();
            EnsureStyles();

            switch (_state)
            {
                case ScreenState.UnitySplash:
                    DrawBlackSplash("MADE WITH UNITY", "POWERED BY UNITY 6", UnitySplashDuration, isUnityCube: true);
                    break;
                case ScreenState.DeveloperSplash:
                    DrawBlackSplash("OKSH studios", "PRESENTS", DevSplashDuration, isUnityCube: false);
                    break;
                case ScreenState.TitleScreen:
                    DrawNyseTitleScreen();
                    break;
            }
        }

        private void DrawBlackSplash(string title, string subtitle, float duration, bool isUnityCube)
        {
            float w = Screen.width;
            float h = Screen.height;

            // Pure black background
            DrawRect(new Rect(0f, 0f, w, h), Color.black);

            float alpha = ComputeFadeAlpha(_stateTimer, duration, SplashFadeIn, SplashFadeOut);
            Color prev = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);

            float cx = w * 0.5f;
            float cy = h * 0.5f;

            if (isUnityCube)
            {
                // Minimalist white Unity-style wireframe cube emblem
                float boxSize = 72f;
                Rect box = new Rect(cx - boxSize * 0.5f, cy - 116f, boxSize, boxSize);
                DrawOutline(box, 3f, new Color(1f, 1f, 1f, alpha));
                DrawOutline(new Rect(box.x + 14f, box.y + 14f, box.width - 28f, box.height - 28f), 2f, new Color(0.75f, 0.78f, 0.85f, alpha));
            }
            else
            {
                // Minimalist gold/white OKSH studios bar-chart emblem
                Rect badge = new Rect(cx - 48f, cy - 120f, 96f, 76f);
                DrawOutline(badge, 2.5f, new Color(0.95f, 0.78f, 0.28f, alpha));
                DrawRect(new Rect(badge.x + 18f, badge.y + 42f, 14f, 22f), new Color(0.20f, 0.86f, 0.48f, alpha));
                DrawRect(new Rect(badge.x + 41f, badge.y + 28f, 14f, 36f), new Color(0.95f, 0.78f, 0.28f, alpha));
                DrawRect(new Rect(badge.x + 64f, badge.y + 14f, 14f, 50f), new Color(0.20f, 0.86f, 0.48f, alpha));
            }

            GUI.Label(new Rect(0f, cy - 28f, w, 74f), title, _splashTitleStyle);
            GUI.Label(new Rect(0f, cy + 48f, w, 30f), subtitle, _splashSubStyle);
            GUI.Label(new Rect(0f, h - 42f, w, 24f), "CLICK OR PRESS SPACE TO SKIP", _hintStyle);

            GUI.color = prev;
        }

        private void DrawNyseTitleScreen()
        {
            float w = Screen.width;
            float h = Screen.height;

            // Deep Wall Street terminal dark background
            DrawRect(new Rect(0f, 0f, w, h), new Color(0.035f, 0.048f, 0.075f, 1f));

            // Chart plotting area
            float topBarH = 38f;
            float bottomBarH = 38f;
            Rect chartRect = new Rect(0f, topBarH, w, h - topBarH - bottomBarH);

            DrawStockGrid(chartRect);
            DrawCandlesticks(chartRect);
            DrawTrendLine(chartRect, _greenLine, new Color(0.18f, 0.92f, 0.52f, 0.90f), 3f);
            DrawTrendLine(chartRect, _goldLine, new Color(0.96f, 0.78f, 0.25f, 0.75f), 2f);

            // Subtle dark vignette scrim behind the center title card for razor-sharp readability
            float cardW = Mathf.Min(680f, w - 60f);
            float cardH = 310f;
            Rect cardRect = new Rect((w - cardW) * 0.5f, (h - cardH) * 0.5f, cardW, cardH);
            DrawRect(cardRect, new Color(0.04f, 0.06f, 0.09f, 0.84f));
            DrawOutline(cardRect, 2f, new Color(0.95f, 0.78f, 0.28f, 0.85f));

            // Single clean Title + Subtitle + Buttons
            GUI.Label(new Rect(cardRect.x, cardRect.y + 24f, cardRect.width, 96f), "STOCK & AWE", _gameTitleStyle);
            GUI.Label(new Rect(cardRect.x + 20f, cardRect.y + 120f, cardRect.width - 40f, 30f),
                "JK Morgan vs. Coldman Snacks  —  Hostile Takeovers & Workplace Sabotage", _gameSubStyle);
            GUI.Label(new Rect(cardRect.x, cardRect.y + 150f, cardRect.width, 24f), "by OKSH studios", _hintStyle);

            float btnW = 240f;
            float btnH = 52f;
            if (GUI.Button(new Rect((w - btnW) * 0.5f, cardRect.y + 190f, btnW, btnH), "PLAY", _playBtnStyle))
            {
                DismissToConnectionHud();
            }

#if !UNITY_EDITOR
            if (GUI.Button(new Rect((w - 150f) * 0.5f, cardRect.y + 252f, 150f, 34f), "QUIT", _quitBtnStyle))
            {
                Application.Quit();
            }
#endif

            // Top & Bottom Live Scrolling NYSE Ticker Tapes
            DrawScrollingTickerTape(new Rect(0f, 0f, w, topBarH), _tickerScrollX);
            DrawScrollingTickerTape(new Rect(0f, h - bottomBarH, w, bottomBarH), _tickerScrollX * 1.25f + 220f);
        }

        private void DrawStockGrid(Rect area)
        {
            Color gridColor = new Color(0.14f, 0.20f, 0.29f, 0.45f);
            int hLines = 8;
            for (int i = 1; i < hLines; i++)
            {
                float y = area.y + area.height * (i / (float)hLines);
                DrawRect(new Rect(area.x, y, area.width, 1f), gridColor);
                float priceVal = Mathf.Lerp(220f, 20f, i / (float)hLines);
                GUI.Label(new Rect(area.xMax - 84f, y - 10f, 76f, 20f), $"${priceVal:0.00}", _priceTagStyle);
            }

            int vLines = 14;
            for (int i = 1; i < vLines; i++)
            {
                float x = area.x + area.width * (i / (float)vLines);
                DrawRect(new Rect(x, area.y, 1f, area.height), gridColor);
            }
        }

        private void DrawCandlesticks(Rect area)
        {
            if (_candles.Count == 0)
            {
                return;
            }

            float stepX = area.width / Mathf.Max(1, ChartSampleCount - 1);
            float bodyW = Mathf.Max(4f, stepX * 0.56f);

            for (int i = 0; i < _candles.Count; i++)
            {
                CandleSample c = _candles[i];
                float cx = area.x + i * stepX;
                float yOpen = area.yMax - c.Open * area.height;
                float yClose = area.yMax - c.Close * area.height;
                float yHigh = area.yMax - c.High * area.height;
                float yLow = area.yMax - c.Low * area.height;

                bool bullish = c.Close >= c.Open;
                Color col = bullish
                    ? new Color(0.12f, 0.78f, 0.44f, 0.42f)
                    : new Color(0.88f, 0.24f, 0.28f, 0.42f);

                // Wick
                DrawRect(new Rect(cx - 1f, yHigh, 2f, Mathf.Max(2f, yLow - yHigh)), col);

                // Body
                float top = Mathf.Min(yOpen, yClose);
                float bodyH = Mathf.Max(3f, Mathf.Abs(yClose - yOpen));
                DrawRect(new Rect(cx - bodyW * 0.5f, top, bodyW, bodyH), col);
            }
        }

        private void DrawTrendLine(Rect area, List<float> samples, Color color, float thickness)
        {
            if (samples.Count < 2)
            {
                return;
            }

            float stepX = area.width / Mathf.Max(1, ChartSampleCount - 1);
            for (int i = 0; i < samples.Count - 1; i++)
            {
                Vector2 p1 = new Vector2(area.x + i * stepX, area.yMax - samples[i] * area.height);
                Vector2 p2 = new Vector2(area.x + (i + 1) * stepX, area.yMax - samples[i + 1] * area.height);
                DrawLine(p1, p2, color, thickness);
            }

            // Glowing live head dot on latest sample
            Vector2 last = new Vector2(area.x + (samples.Count - 1) * stepX, area.yMax - samples[samples.Count - 1] * area.height);
            DrawRect(new Rect(last.x - 4f, last.y - 4f, 8f, 8f), color);
        }

        private void DrawScrollingTickerTape(Rect bar, float scrollOffset)
        {
            DrawRect(bar, new Color(0.02f, 0.03f, 0.05f, 0.96f));
            DrawRect(new Rect(bar.x, bar.yMax - 1f, bar.width, 1f), new Color(0.95f, 0.78f, 0.28f, 0.55f));

            GUIContent content = new GUIContent(TickerBannerText);
            float textWidth = Mathf.Max(600f, _tickerTapeStyle.CalcSize(content).x);
            float offset = -(scrollOffset % textWidth);

            GUI.BeginGroup(bar);
            for (float x = offset; x < bar.width + textWidth; x += textWidth)
            {
                GUI.Label(new Rect(x, 0f, textWidth, bar.height), content, _tickerTapeStyle);
            }
            GUI.EndGroup();
        }

        private void DrawRect(Rect rect, Color color)
        {
            Color prev = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, _whiteTex);
            GUI.color = prev;
        }

        private void DrawOutline(Rect rect, float t, Color color)
        {
            DrawRect(new Rect(rect.x, rect.y, rect.width, t), color);
            DrawRect(new Rect(rect.x, rect.yMax - t, rect.width, t), color);
            DrawRect(new Rect(rect.x, rect.y, t, rect.height), color);
            DrawRect(new Rect(rect.xMax - t, rect.y, t, rect.height), color);
        }

        private void DrawLine(Vector2 p1, Vector2 p2, Color color, float width)
        {
            Matrix4x4 prevMatrix = GUI.matrix;
            Color prevColor = GUI.color;

            float length = Vector2.Distance(p1, p2);
            if (length < 0.001f)
            {
                return;
            }

            float angle = Mathf.Atan2(p2.y - p1.y, p2.x - p1.x) * Mathf.Rad2Deg;
            GUI.color = color;
            GUIUtility.RotateAroundPivot(angle, p1);
            GUI.DrawTexture(new Rect(p1.x, p1.y - width * 0.5f, length, width), _whiteTex);

            GUI.matrix = prevMatrix;
            GUI.color = prevColor;
        }

        private static float ComputeFadeAlpha(float t, float duration, float fadeIn, float fadeOut)
        {
            if (t < fadeIn)
            {
                return Mathf.Clamp01(t / Mathf.Max(0.01f, fadeIn));
            }

            float remaining = duration - t;
            if (remaining < fadeOut)
            {
                return Mathf.Clamp01(remaining / Mathf.Max(0.01f, fadeOut));
            }

            return 1f;
        }
    }
}
