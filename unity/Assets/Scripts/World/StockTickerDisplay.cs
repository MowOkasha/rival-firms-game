using System.Text;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Wall-mounted world-space Stock Ticker display for Firm A and Firm B.
    /// Renders live market prices, percentage moves, and the owning firm's
    /// Net Worth and Liquid Cash onto a depth-tested TextMesh.
    /// </summary>
    public class StockTickerDisplay : MonoBehaviour
    {
        [Header("Ticker Setup")]
        [SerializeField] public FirmId ownerFirm = FirmId.FirmA;
        [SerializeField] public TextMesh tickerTextMesh;

        [Header("Refresh")]
        [SerializeField, Min(0.1f)] private float fallbackRefreshInterval = 0.5f;

        private readonly StringBuilder _builder = new StringBuilder(512);
        private MarketManager _subscribedMarket;
        private float _nextRefreshTime;
        private string _lastRenderedText = string.Empty;
        private const int VisibleCharacters = 44;
        private const float ScrollSeconds = 0.11f;
        private string _feed = string.Empty;
        private int _scrollIndex;
        private float _nextScrollTime;

        private void Awake()
        {
            if (tickerTextMesh == null)
            {
                tickerTextMesh = GetComponentInChildren<TextMesh>();
            }
        }

        private void OnEnable()
        {
            TrySubscribeMarket();
            RefreshDisplay();
        }

        private void Start()
        {
            TrySubscribeMarket();
            RefreshDisplay();
        }

        private void OnDisable()
        {
            UnsubscribeMarket();
        }

        private void Update()
        {
            if (_subscribedMarket == null)
            {
                TrySubscribeMarket();
            }

            if (Time.unscaledTime >= _nextRefreshTime)
            {
                _nextRefreshTime = Time.unscaledTime + fallbackRefreshInterval;
                RefreshDisplay();
            }

            ScrollFeed();
        }

        private void TrySubscribeMarket()
        {
            MarketManager market = MarketManager.Instance;
            if (market == null || _subscribedMarket == market)
            {
                return;
            }

            UnsubscribeMarket();
            _subscribedMarket = market;
            _subscribedMarket.OnMarketUpdated += HandleMarketUpdated;
        }

        private void UnsubscribeMarket()
        {
            if (_subscribedMarket != null)
            {
                _subscribedMarket.OnMarketUpdated -= HandleMarketUpdated;
                _subscribedMarket = null;
            }
        }

        private void HandleMarketUpdated()
        {
            RefreshDisplay();
        }

        /// <summary>
        /// Rebuilds the wall-mounted ticker text from the latest MarketManager state.
        /// </summary>
        public void RefreshDisplay()
        {
            if (tickerTextMesh == null)
            {
                return;
            }

            MarketManager market = MarketManager.Instance;
            _builder.Clear();
            if (market == null || market.Stocks.Count == 0)
            {
                _builder.Append(FormatFirmLabel(ownerFirm)).Append("   MARKET CLOSED   AWAITING OPENING BELL   ");
            }
            else
            {
                _builder.Append(FormatFirmLabel(ownerFirm)).Append(market.TryGetWorth(ownerFirm, out float worth) ? " " + MarketManager.Money(worth) : string.Empty).Append("   ");
                for (int i = 0; i < market.Stocks.Count; i++)
                {
                    StockState stock = market.Stocks[i];
                    float change = stock.basePrice > 0.001f ? (stock.currentPrice / stock.basePrice - 1f) * 100f : 0f;
                    _builder.Append(stock.ticker).Append(' ').Append(stock.currentPrice.ToString("0.00"))
                        .Append(change >= 0f ? " ▲" : " ▼").Append(Mathf.Abs(change).ToString("0.0")).Append("%   ");
                }
            }

            _feed = _builder.ToString();
        }

        /// <summary>Scrolls the feed one character at a time, like a real LED strip, colouring rises and falls.</summary>
        private void ScrollFeed()
        {
            if (tickerTextMesh == null || _feed.Length == 0 || Time.unscaledTime < _nextScrollTime)
            {
                return;
            }

            _nextScrollTime = Time.unscaledTime + ScrollSeconds;
            _scrollIndex = (_scrollIndex + 1) % _feed.Length;
            _builder.Clear();
            string open = null;
            for (int i = 0; i < VisibleCharacters; i++)
            {
                int index = (_scrollIndex + i) % _feed.Length;
                string color = ColorAt(index);
                if (color != open)
                {
                    if (open != null)
                    {
                        _builder.Append("</color>");
                    }

                    _builder.Append("<color=").Append(color).Append('>');
                    open = color;
                }

                _builder.Append(_feed[index]);
            }

            _builder.Append("</color>");
            ApplyText(_builder.ToString());
        }

        private string ColorAt(int index)
        {
            // An arrow colours itself and the percentage after it.
            for (int i = index; i >= 0 && _feed[i] != ' '; i--)
            {
                if (_feed[i] == '▲')
                {
                    return "#5CF08A";
                }

                if (_feed[i] == '▼')
                {
                    return "#FF6A5C";
                }
            }

            return "#FFC65A";
        }

        private void ApplyText(string text)
        {
            if (text == _lastRenderedText)
            {
                return;
            }

            _lastRenderedText = text;
            tickerTextMesh.text = text;
        }

        private static string FormatFirmLabel(FirmId firm)
        {
            return firm == FirmId.None ? "FIRM" : FirmNames.GetUpper(firm);
        }
    }
}
