using System;

namespace RivalFirms
{
    /// <summary>
    /// Live networked snapshot of a single tradeable stock.
    /// Pure value struct with Mirror-serializable fields only.
    /// </summary>
    [Serializable]
    public struct StockState
    {
        public string ticker;
        public string companyName;
        public float currentPrice;
        public float previousPrice;
        public float basePrice;
        public float lastEventDeltaPercent;
    }

    /// <summary>
    /// Live networked financial ledger for one firm (Firm A or Firm B).
    /// Pure value struct with Mirror-serializable fields only.
    /// </summary>
    [Serializable]
    public struct FirmFinanceState
    {
        public FirmId firmId;
        public float liquidCash;
        public float baseEquity;
        public float stockValuation;
        public float netWorth;
        public float dayStartNetWorth;
        public int sharesBean;
        public int sharesAsbs;
        public int sharesHonk;
        public int sharesMeat;
        public int sharesBoom;

        public int GetShares(int stockIndex)
        {
            return stockIndex switch
            {
                0 => sharesBean,
                1 => sharesAsbs,
                2 => sharesHonk,
                3 => sharesMeat,
                4 => sharesBoom,
                _ => 0
            };
        }

        public void SetShares(int stockIndex, int value)
        {
            int clamped = value < 0 ? 0 : value;
            switch (stockIndex)
            {
                case 0:
                    sharesBean = clamped;
                    break;
                case 1:
                    sharesAsbs = clamped;
                    break;
                case 2:
                    sharesHonk = clamped;
                    break;
                case 3:
                    sharesMeat = clamped;
                    break;
                case 4:
                    sharesBoom = clamped;
                    break;
            }
        }
    }

    /// <summary>
    /// Email delivered to a firm's inbox (Insider Market Tip or Daily Digest).
    /// Sent only to players allowed to read that inbox. Whether it is forged is never sent;
    /// clients only learn it through verifiedResultIsForged after an IT Header Scan.
    /// </summary>
    [Serializable]
    public struct MarketEmail
    {
        public int emailId;
        public FirmId targetFirm;
        public int daySent;
        public float timeSent;
        public string sender;
        public string subject;
        public string body;
        public bool isInsiderTip;
        public bool isFlaggedForIT;
        public bool isVerifiedByIT;
        public bool verifiedResultIsForged;
        public string relatedTicker;
    }

    /// <summary>
    /// Networked audit log entry for an executed stock trade.
    /// </summary>
    [Serializable]
    public struct TradeRecord
    {
        public int recordId;
        public FirmId firmId;
        public string playerName;
        public string ticker;
        public bool isBuy;
        public float dollarAmount;
        public int shares;
        public int dayNumber;
        public bool isMegaBet;

        /// <summary>True only after a rival audit publicly exposed this trade as forged. Unexposed forgeries stay server-only.</summary>
        public bool isScandalLeaked;
    }
}
