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

            _builder.Clear();
            string firmLabel = FormatFirmLabel(ownerFirm);
            MarketManager market = MarketManager.Instance;

            if (market == null)
            {
                _builder.Append("LIVE MARKET | ").Append(firmLabel).Append('\n');
                _builder.Append("Connecting to market feed...");
                ApplyText(_builder.ToString());
                return;
            }

            FirmFinanceState finance = market.GetFirmFinance(ownerFirm);
            _builder.Append("LIVE MARKET | ")
                .Append(firmLabel)
                .Append(" NET WORTH: $")
                .Append(finance.netWorth.ToString("N0"))
                .Append(" (CASH: $")
                .Append(finance.liquidCash.ToString("N0"))
                .Append(")\n");

            _builder.Append("--------------------------------------------------");

            int stockCount = market.Stocks != null ? market.Stocks.Count : 0;
            if (stockCount == 0)
            {
                _builder.Append("\nMarket closed — awaiting opening bell.");
            }
            else
            {
                for (int i = 0; i < stockCount; i++)
                {
                    StockState stock = market.Stocks[i];
                    float referencePrice = stock.basePrice > 0.001f
                        ? stock.basePrice
                        : (stock.previousPrice > 0.001f ? stock.previousPrice : stock.currentPrice);

                    float deltaPct = referencePrice > 0.001f
                        ? ((stock.currentPrice - referencePrice) / referencePrice) * 100f
                        : 0f;

                    string arrow = deltaPct > 0.05f ? "▲" : (deltaPct < -0.05f ? "▼" : "─");
                    string sign = deltaPct >= 0f ? "+" : string.Empty;

                    _builder.Append('\n')
                        .Append((stock.ticker ?? "----").PadRight(6))
                        .Append('$')
                        .Append(stock.currentPrice.ToString("0.00").PadLeft(7))
                        .Append("  ")
                        .Append(arrow)
                        .Append(" (")
                        .Append(sign)
                        .Append(deltaPct.ToString("0.0"))
                        .Append("%)");
                }
            }

            ApplyText(_builder.ToString());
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
            return firm switch
            {
                FirmId.FirmA => "FIRM A",
                FirmId.FirmB => "FIRM B",
                _ => "FIRM"
            };
        }
    }
}
