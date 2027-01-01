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
        public EmailKind kind;

        /// <summary>1 if it says the price will rise, -1 if it says it will fall, 0 if it doesn't say (such as an unopened link).</summary>
        public sbyte direction;

        /// <summary>The address in a <see cref="EmailKind.Link"/> email.</summary>
        public string link;
        public bool linkOpened;
        public string openedBy;
        public bool isFlaggedForIT;
        public bool isVerifiedByIT;
        public bool verifiedResultIsForged;
        public string relatedTicker;
    }

    public enum EmailKind : byte
    {
        Digest = 0,

        /// <summary>Secret, sent to one firm only.</summary>
        Tip = 1,

        /// <summary>A report behind a link. Real ones hold a tip, fake ones a virus.</summary>
        Link = 2,

        /// <summary>Public, sent to everyone at once.</summary>
        News = 3
    }

    public enum OptionKind : byte
    {
        None = 0,
        Call = 1,
        Put = 2
    }

    /// <summary>
    /// A call (price goes up) or put (price goes down) made on credit. Nothing is paid until it closes.
    /// </summary>
    [Serializable]
    public struct OptionBet
    {
        public int betId;
        public int recordId;
        public FirmId firmId;
        public uint ownerNetId;
        public string ownerName;
        public int stockIndex;
        public string ticker;
        public OptionKind kind;
        public float stake;
        public float startPrice;

        /// <summary>The workday clock reading at which it closes.</summary>
        public float closesAtClock;

        /// <summary>What the bet would pay back right now, before taking off the stake.</summary>
        public float ValueAt(float price)
        {
            float move = startPrice > 0.01f ? (price - startPrice) / startPrice : 0f;
            return stake * Math.Min(MarketManager.OptionMaxReturn, MarketManager.OptionLeverage * Math.Max(0f, kind == OptionKind.Put ? -move : move));
        }

        public float ProfitAt(float price) => ValueAt(price) - stake;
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

        /// <summary>Set for call and put bets. <see cref="optionProfit"/> is only filled in once the bet has closed.</summary>
        public OptionKind option;
        public bool optionClosed;
        public float optionProfit;

        public string Verb => option == OptionKind.Call ? "CALL" : option == OptionKind.Put ? "PUT" : isBuy ? "BUY" : "SELL";

        /// <summary>True only after a rival audit publicly exposed this trade as forged. Unexposed forgeries stay server-only.</summary>
        public bool isScandalLeaked;
    }
}
