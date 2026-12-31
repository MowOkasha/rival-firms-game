using System.Text;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Wall-mounted world-space Performance Board for Firm A and Firm B.
    /// Displays the latest 6 executed trades for the owning firm.
    /// </summary>
    public class PerformanceBoardDisplay : MonoBehaviour
    {
        private const int MaxDisplayedTrades = 6;

        [Header("Board Setup")]
        [SerializeField] public FirmId ownerFirm = FirmId.FirmA;
        [SerializeField] public TextMesh boardTextMesh;

        [Header("Refresh")]
        [SerializeField, Min(0.1f)] private float fallbackRefreshInterval = 0.5f;

        private readonly StringBuilder _builder = new StringBuilder(512);
        private MarketManager _subscribedMarket;
        private float _nextRefreshTime;
        private string _lastRenderedText = string.Empty;

        private void Awake()
        {
            if (boardTextMesh == null)
            {
                boardTextMesh = GetComponentInChildren<TextMesh>();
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
            _subscribedMarket.OnTradesUpdated += HandleTradesUpdated;
        }

        private void UnsubscribeMarket()
        {
            if (_subscribedMarket != null)
            {
                _subscribedMarket.OnTradesUpdated -= HandleTradesUpdated;
                _subscribedMarket = null;
            }
        }

        private void HandleTradesUpdated()
        {
            RefreshDisplay();
        }

        /// <summary>
        /// Rebuilds the performance board text with the latest 6 trades for ownerFirm.
        /// </summary>
        public void RefreshDisplay()
        {
            if (boardTextMesh == null)
            {
                return;
            }

            _builder.Clear();
            string firmLabel = FormatFirmLabel(ownerFirm);

            _builder.Append("PERFORMANCE BOARD | ").Append(firmLabel).Append('\n');
            _builder.Append("--------------------------------------------------");

            MarketManager market = MarketManager.Instance;
            if (market == null || market.TradeLog == null)
            {
                _builder.Append("\nAwaiting trade ledger...");
                ApplyText(_builder.ToString());
                return;
            }

            int shown = 0;
            for (int i = market.TradeLog.Count - 1; i >= 0 && shown < MaxDisplayedTrades; i--)
            {
                TradeRecord record = market.TradeLog[i];
                if (record.firmId != ownerFirm)
                {
                    continue;
                }

                string player = string.IsNullOrWhiteSpace(record.playerName) ? "Employee" : record.playerName;
                string action = record.isBuy ? "BUY" : "SELL";
                string ticker = string.IsNullOrWhiteSpace(record.ticker) ? "----" : record.ticker;

                _builder.Append('\n')
                    .Append("Day ")
                    .Append(record.dayNumber)
                    .Append(" | ")
                    .Append(player)
                    .Append(" | ")
                    .Append(action)
                    .Append(' ')
                    .Append(ticker)
                    .Append(" $")
                    .Append(record.dollarAmount.ToString("N0"));

                if (record.isMegaBet)
                {
                    _builder.Append(" [MEGA]");
                }

                shown++;
            }

            if (shown == 0)
            {
                _builder.Append("\nNo trades executed yet.");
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
            boardTextMesh.text = text;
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
