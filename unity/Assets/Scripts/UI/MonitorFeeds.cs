using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Keeps unattended office monitors alive: one shared idle desktop per firm and computer type, plus the
    /// scrolling stock chart on the spare monitors. Refreshes about twice a second.
    /// </summary>
    public class MonitorFeeds : MonoBehaviour
    {
        private const float RefreshSeconds = 0.5f;
        private const float SampleSeconds = 1.5f;
        private const int MaxSamples = 72;
        private const float ChartAspect = 1.9f;

        private static readonly Color[] LineColors =
        {
            new Color(0.93f, 0.66f, 0.32f), new Color(0.38f, 0.76f, 0.95f), new Color(1f, 0.84f, 0.24f),
            new Color(0.95f, 0.42f, 0.52f), new Color(0.98f, 0.50f, 0.20f)
        };

        private static MonitorFeeds _instance;

        private readonly Dictionary<int, RenderTexture> _idle = new Dictionary<int, RenderTexture>();
        private readonly Dictionary<int, float> _aspects = new Dictionary<int, float>();
        private readonly List<int> _keys = new List<int>();
        private readonly List<float[]> _history = new List<float[]>();
        private RenderTexture _chart;
        private float _nextRefresh;
        private float _nextSample;
        private bool _drawThisFrame;
        private GUIStyle _chartLabel;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
        }

        private RenderTexture _virus;
        private RenderTexture _burnt;

        public static Texture TroubleTexture(DeskTrouble trouble) => _instance == null ? null : trouble == DeskTrouble.Virus ? _instance._virus : _instance._burnt;

        public static Texture ChartTexture => _instance != null ? _instance._chart : null;

        public static void EnsureExists()
        {
            if (_instance == null && Application.isPlaying)
            {
                _instance = new GameObject("MonitorFeeds").AddComponent<MonitorFeeds>();
            }
        }

        public static Texture GetIdleTexture(MonitorKind kind, FirmId firm)
        {
            return _instance != null && _instance._idle.TryGetValue(Key(kind, firm), out RenderTexture texture) ? texture : null;
        }

        private static int Key(MonitorKind kind, FirmId firm) => (int)kind * 10 + (int)firm;

        private void OnDestroy()
        {
            foreach (RenderTexture texture in _idle.Values)
            {
                Release(texture);
            }

            Release(_chart);
            Release(_virus);
            Release(_burnt);
            if (_instance == this)
            {
                _instance = null;
            }
        }

        private static void Release(RenderTexture texture)
        {
            if (texture != null)
            {
                texture.Release();
                Destroy(texture);
            }
        }

        private void Update()
        {
            MarketManager market = MarketManager.Instance;
            if (market == null || Time.unscaledTime < _nextSample)
            {
                return;
            }

            _nextSample = Time.unscaledTime + SampleSeconds;
            if (market.Stocks.Count == 0)
            {
                _history.Clear();
                return;
            }

            float[] sample = new float[market.Stocks.Count];
            for (int i = 0; i < sample.Length; i++)
            {
                StockState stock = market.Stocks[i];
                sample[i] = stock.basePrice > 0.01f ? stock.currentPrice / stock.basePrice : 1f;
            }

            _history.Add(sample);
            if (_history.Count > MaxSamples)
            {
                _history.RemoveAt(0);
            }
        }

        private void OnGUI()
        {
            // Layout and Repaint must draw the same controls, so decide once per frame.
            if (Event.current.type == EventType.Layout)
            {
                _drawThisFrame = (NetworkClient.active || NetworkServer.active) && Time.unscaledTime >= _nextRefresh;
                if (_drawThisFrame)
                {
                    _nextRefresh = Time.unscaledTime + RefreshSeconds;
                    CollectScreens();
                }
            }

            if (!_drawThisFrame || (Event.current.type != EventType.Layout && Event.current.type != EventType.Repaint))
            {
                return;
            }

            UiTheme.ApplyDefaultSkinFont();
            for (int i = 0; i < _keys.Count; i++)
            {
                int key = _keys[i];
                MonitorKind kind = (MonitorKind)(key / 10);
                FirmId firm = (FirmId)(key % 10);
                RenderTexture texture = _idle[key];
                Rect rect = MonitorGui.Begin(texture, _aspects[key], null, null);
                switch (kind)
                {
                    case MonitorKind.Desk:
                    case MonitorKind.BossDesk:
                        if (DeskTerminalUI.Instance != null)
                        {
                            DeskTerminalUI.Instance.DrawIdle(rect, kind == MonitorKind.BossDesk, firm);
                        }
                        break;
                    case MonitorKind.ITTerminal:
                        if (ITHackerUI.Instance != null)
                        {
                            ITHackerUI.Instance.DrawIdle(rect, firm);
                        }
                        break;
                    case MonitorKind.SecurityCameras:
                        DrawSecurityStandby(rect, firm);
                        break;
                }
                MonitorGui.End(texture);
            }

            if (Event.current.type == EventType.Repaint)
            {
                MonitorGui.EnsureTexture(ref _chart, ChartAspect, "MarketChartFeed");

                Rect rect = MonitorGui.Begin(_chart, ChartAspect, null, null);
                DrawChart(rect);
                MonitorGui.End(_chart);

                MonitorGui.EnsureTexture(ref _virus, 1.3f, "VirusScreen");
                rect = MonitorGui.Begin(_virus, 1.3f, null, null);
                bool blink = Mathf.Repeat(Time.unscaledTime, 1f) < 0.5f;
                Fill(rect, blink ? new Color(0.55f, 0.02f, 0.04f) : new Color(0.05f, 0.05f, 0.35f));
                Label(new Rect(rect.x, rect.y + rect.height * 0.14f, rect.width, 190f), "VIRUS!", 170, Color.white, TextAnchor.MiddleCenter);
                Label(new Rect(rect.x, rect.y + rect.height * 0.46f, rect.width, 80f), "YOU ARE THE 1,000,000th VISITOR", 42, new Color(1f, 0.9f, 0.3f), TextAnchor.MiddleCenter);
                Label(new Rect(rect.x, rect.y + rect.height * 0.64f, rect.width, 130f), "CALL IT TO RESTART\nTHIS COMPUTER", 52, Color.white, TextAnchor.MiddleCenter);
                MonitorGui.End(_virus);

                MonitorGui.EnsureTexture(ref _burnt, 1.3f, "BurntScreen");
                rect = MonitorGui.Begin(_burnt, 1.3f, null, null);
                Fill(rect, new Color(0.03f, 0.025f, 0.02f));
                for (int i = 0; i < 14; i++)
                {
                    float glow = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3f + i * 1.7f);
                    Fill(new Rect(rect.x + (i * 173 % 100) / 100f * rect.width, rect.y + (i * 71 % 100) / 100f * rect.height, 26f, 10f), new Color(0.9f, 0.3f, 0.05f, 0.35f + 0.5f * glow));
                }

                Label(rect, "BURNT", 130, new Color(0.6f, 0.25f, 0.1f), TextAnchor.MiddleCenter);
                MonitorGui.End(_burnt);
            }
        }

        private void CollectScreens()
        {
            _keys.Clear();
            IReadOnlyList<MonitorScreen> screens = MonitorScreen.Active;
            for (int i = 0; i < screens.Count; i++)
            {
                MonitorScreen screen = screens[i];
                int key = Key(screen.kind, screen.ownerFirm);
                if (screen.mainScreen == null || _keys.Contains(key))
                {
                    continue;
                }

                _keys.Add(key);
                _aspects[key] = screen.Aspect;
                _idle.TryGetValue(key, out RenderTexture texture);
                MonitorGui.EnsureTexture(ref texture, screen.Aspect, $"Idle_{screen.kind}_{screen.ownerFirm}");
                _idle[key] = texture;
            }
        }

        private static void Fill(Rect rect, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        private void EnsureLabel()
        {
            if (_chartLabel == null)
            {
                _chartLabel = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft };
                UiTheme.ApplyMonoFont(_chartLabel);
            }
        }

        private void Label(Rect rect, string text, int size, Color color, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            EnsureLabel();
            _chartLabel.fontSize = size;
            _chartLabel.normal.textColor = color;
            _chartLabel.alignment = anchor;
            GUI.Label(rect, text, _chartLabel);
        }

        private void DrawSecurityStandby(Rect rect, FirmId firm)
        {
            Fill(rect, new Color(0.03f, 0.06f, 0.06f));
            string[] cams = { "LOBBY", "BACKDOOR", "BREAKROOM", "PRINTER" };
            Color green = new Color(0.42f, 0.95f, 0.62f);
            float w = rect.width * 0.5f;
            float h = (rect.height - 70f) * 0.5f;
            for (int i = 0; i < cams.Length; i++)
            {
                Rect cell = new Rect((i % 2) * w + 8f, 70f + (i / 2) * h + 8f, w - 16f, h - 16f);
                Fill(cell, new Color(0.07f, 0.14f, 0.13f));
                float scan = Mathf.Repeat(Time.unscaledTime * 0.35f + i * 0.23f, 1f);
                Fill(new Rect(cell.x, cell.y + scan * (cell.height - 6f), cell.width, 6f), new Color(0.2f, 0.5f, 0.4f, 0.35f));
                Label(cell, $"CAM {i + 1}\n{cams[i]}", 30, green, TextAnchor.MiddleCenter);
            }

            Label(new Rect(18f, 6f, rect.width - 36f, 58f), $"{FirmNames.GetUpper(firm)} CCTV", 34, green);
        }

        private void DrawChart(Rect rect)
        {
            Fill(rect, new Color(0.03f, 0.05f, 0.09f));
            Label(new Rect(24f, 8f, rect.width - 48f, 60f), "NYSE LIVE", 40, new Color(0.75f, 0.85f, 1f));

            const float legendWidth = 300f;
            Rect plot = new Rect(24f, 78f, rect.width - legendWidth - 48f, rect.height - 104f);
            Fill(plot, new Color(0.05f, 0.08f, 0.14f));
            for (int i = 1; i < 6; i++)
            {
                Fill(new Rect(plot.x, plot.y + plot.height * i / 6f, plot.width, 2f), new Color(0.16f, 0.22f, 0.32f));
            }

            MarketManager market = MarketManager.Instance;
            if (market == null || market.Stocks.Count == 0 || _history.Count == 0)
            {
                Label(plot, "MARKET CLOSED", 48, new Color(0.45f, 0.55f, 0.7f), TextAnchor.MiddleCenter);
                return;
            }

            float min = float.MaxValue;
            float max = float.MinValue;
            foreach (float[] sample in _history)
            {
                foreach (float value in sample)
                {
                    min = Mathf.Min(min, value);
                    max = Mathf.Max(max, value);
                }
            }

            float range = Mathf.Max(0.08f, max - min);
            float middle = (min + max) * 0.5f;
            float step = plot.width / (MaxSamples - 1);
            for (int s = 0; s < market.Stocks.Count; s++)
            {
                Color color = LineColors[s % LineColors.Length];
                float previousY = 0f;
                for (int i = 0; i < _history.Count; i++)
                {
                    if (s >= _history[i].Length)
                    {
                        continue;
                    }

                    float y = plot.center.y - (_history[i][s] - middle) / range * plot.height * 0.88f;
                    float x = plot.x + i * step;
                    if (i > 0)
                    {
                        Fill(new Rect(x - step, Mathf.Min(previousY, y) - 2f, 4f, Mathf.Abs(previousY - y) + 5f), color);
                    }

                    Fill(new Rect(x - step * (i > 0 ? 1f : 0f), y - 2f, step + 1f, 5f), color);
                    previousY = y;
                }

                StockState stock = market.Stocks[s];
                float change = stock.basePrice > 0.01f ? (stock.currentPrice / stock.basePrice - 1f) * 100f : 0f;
                Rect row = new Rect(plot.xMax + 24f, plot.y + s * plot.height / 5f, legendWidth, plot.height / 5f);
                Label(new Rect(row.x, row.y, row.width, row.height * 0.5f), $"{stock.ticker} {stock.currentPrice:0}", 40, color);
                Label(
                    new Rect(row.x, row.y + row.height * 0.45f, row.width, row.height * 0.5f),
                    $"{change:+0.0;-0.0}%",
                    34,
                    change >= 0f ? new Color(0.35f, 0.95f, 0.5f) : new Color(1f, 0.42f, 0.42f));
            }
        }
    }
}
