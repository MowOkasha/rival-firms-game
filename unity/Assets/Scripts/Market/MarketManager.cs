using System;
using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Server-authoritative Stock Market, Firm Ledger, Trade Log, and Insider Email manager.
    /// Replicates live state via Mirror SyncLists and notifies UI/world tickers via C# events.
    /// </summary>
    public class MarketManager : NetworkBehaviour
    {
        public const float StartingLiquidCash = 25000f;
        public const float StartingBaseEquity = 75000f;
        public const float AnalystMaxTradeAmount = 5000f;
        public const float BossMegaBetMaxAmount = 25000f;
        public const float HostileTakeoverNetWorthThreshold = 20000f;
        public const float ScandalEquityPenalty = 20000f;
        public const float CookedBooksFakeAmount = 5000f;
        public const float ScandalBannerDurationSeconds = 10f;
        public const float MinStockPrice = 1f;
        public const int DailySalary = 1000;
        public const int EmployeeOfTheDayBonus = 1500;
        private const int MaxDramaLines = 12;

        public static MarketManager Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        [Header("Stock Definitions")]
        [SerializeField] public StockDefinition[] stockDefinitions;

        [Header("Market Simulation Timing (Seconds)")]
        [SerializeField] private float ambientTickInterval = 4f;
        [SerializeField] private float minEventInterval = 45f;
        [SerializeField] private float maxEventInterval = 60f;
        [SerializeField] private float minTipLeadTime = 30f;
        [SerializeField] private float maxTipLeadTime = 45f;

        [Header("Major Event Swing Range")]
        [SerializeField] private float minEventSwingPercent = 0.35f;
        [SerializeField] private float maxEventSwingPercent = 0.50f;

        public readonly SyncList<StockState> Stocks = new SyncList<StockState>();
        public readonly SyncList<FirmFinanceState> FirmFinances = new SyncList<FirmFinanceState>();
        public readonly SyncList<TradeRecord> TradeLog = new SyncList<TradeRecord>();

        /// <summary>
        /// This client's private view of the inboxes it may read (own firm, stolen identity, or an active hack).
        /// Filled only by TargetRpc.
        /// </summary>
        public readonly List<MarketEmail> Emails = new List<MarketEmail>();

        // SERVER-ONLY secrets: full mail store plus which emails and trades are forged.
        private readonly List<MarketEmail> _serverEmails = new List<MarketEmail>();
        private readonly HashSet<int> _serverForgedEmailIds = new HashSet<int>();
        private readonly HashSet<int> _serverForgedTradeIds = new HashSet<int>();

        // SERVER-ONLY: bitmask of inboxes last sent to each connection (1 = Firm A, 2 = Firm B).
        private readonly Dictionary<int, int> _sentInboxMasks = new Dictionary<int, int>();
        private const float InboxAccessPollSeconds = 0.25f;
        private float _nextInboxAccessPoll;

        public event Action OnMarketUpdated;
        public event Action OnEmailsUpdated;
        public event Action OnTradesUpdated;

        public string LastScandalHeadline { get; private set; } = string.Empty;
        public float ScandalBannerUntil { get; private set; }

        private struct PendingMarketEvent
        {
            public int stockIndex;
            public float deltaPercent;
            public float timeRemaining;
        }

        private readonly List<PendingMarketEvent> _pendingEvents = new List<PendingMarketEvent>();
        private readonly List<StockDefinition> _runtimeCreatedDefinitions = new List<StockDefinition>();

        private float _ambientTickTimer;
        private float _nextEventTimer;
        private int _nextEmailId = 1;
        private int _nextTradeRecordId = 1;

        // Server-only daily drama counters for the Rich Daily Digest.
        private int _breakerCutsToday;
        private int _firesToday;
        private int _cookedBooksToday;
        private int _demotionsToday;
        private int _poachesToday;
        private int _scandalsToday;
        private int _bribesToday;
        private int _bailoutsToday;
        private int _evidenceFinesToday;
        private readonly List<string> _dramaToday = new List<string>();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[MarketManager] Multiple MarketManager instances detected; keeping latest.", this);
            }

            Instance = this;
            EnsureStockDefinitions();

            Stocks.Callback += HandleStocksChanged;
            FirmFinances.Callback += HandleFinancesChanged;
            TradeLog.Callback += HandleTradesChanged;
        }

        private void OnDestroy()
        {
            Stocks.Callback -= HandleStocksChanged;
            FirmFinances.Callback -= HandleFinancesChanged;
            TradeLog.Callback -= HandleTradesChanged;

            if (Instance == this)
            {
                Instance = null;
            }

            for (int i = 0; i < _runtimeCreatedDefinitions.Count; i++)
            {
                if (_runtimeCreatedDefinitions[i] != null)
                {
                    Destroy(_runtimeCreatedDefinitions[i]);
                }
            }

            _runtimeCreatedDefinitions.Clear();
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            _sentInboxMasks.Clear();

            if (Stocks.Count == 0 || FirmFinances.Count == 0)
            {
                ServerResetMarketForNewMatch();
            }
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            OnMarketUpdated?.Invoke();
            OnEmailsUpdated?.Invoke();
            OnTradesUpdated?.Invoke();
        }

        private void Update()
        {
            if (!isServer)
            {
                return;
            }

            if (Time.unscaledTime >= _nextInboxAccessPoll)
            {
                _nextInboxAccessPoll = Time.unscaledTime + InboxAccessPollSeconds;
                ServerRefreshInboxAccess();
            }

            if (MatchLoopManager.Instance == null || MatchLoopManager.Instance.currentPhase != MatchPhase.Workday)
            {
                return;
            }

            float dt = Time.deltaTime;

            // 1. Ambient price wiggle every ~4 seconds so tickers stay lively.
            _ambientTickTimer -= dt;
            if (_ambientTickTimer <= 0f)
            {
                _ambientTickTimer = ambientTickInterval;
                ServerApplyAmbientWiggle();
            }

            // 2. Schedule new tip-driven market events every 45-60 seconds.
            _nextEventTimer -= dt;
            if (_nextEventTimer <= 0f)
            {
                _nextEventTimer = UnityEngine.Random.Range(minEventInterval, maxEventInterval);
                ServerScheduleTipDrivenEvent();
            }

            // 3. Execute scheduled events after their 30-45 second insider tip lead time.
            for (int i = _pendingEvents.Count - 1; i >= 0; i--)
            {
                PendingMarketEvent evt = _pendingEvents[i];
                evt.timeRemaining -= dt;
                if (evt.timeRemaining <= 0f)
                {
                    _pendingEvents.RemoveAt(i);
                    ServerExecuteMarketSwing(evt.stockIndex, evt.deltaPercent);
                }
                else
                {
                    _pendingEvents[i] = evt;
                }
            }
        }

        [Server]
        public void ServerResetMarketForNewMatch()
        {
            EnsureStockDefinitions();

            _pendingEvents.Clear();
            _ambientTickTimer = ambientTickInterval;
            _nextEventTimer = UnityEngine.Random.Range(minEventInterval, maxEventInterval);
            _nextEmailId = 1;
            _nextTradeRecordId = 1;
            ResetDailyStatCounters();
            LastScandalHeadline = string.Empty;
            ScandalBannerUntil = 0f;

            Stocks.Clear();
            for (int i = 0; i < stockDefinitions.Length; i++)
            {
                StockDefinition def = stockDefinitions[i];
                if (def == null)
                {
                    continue;
                }

                float startPrice = Mathf.Max(MinStockPrice, def.basePrice);
                Stocks.Add(new StockState
                {
                    ticker = def.ticker,
                    companyName = def.companyName,
                    currentPrice = startPrice,
                    previousPrice = startPrice,
                    basePrice = startPrice,
                    lastEventDeltaPercent = 0f
                });
            }

            FirmFinances.Clear();
            FirmFinances.Add(CreateStartingFirmFinance(FirmId.FirmA));
            FirmFinances.Add(CreateStartingFirmFinance(FirmId.FirmB));

            _serverEmails.Clear();
            _serverForgedEmailIds.Clear();
            _serverForgedTradeIds.Clear();
            _sentInboxMasks.Clear();
            ServerRefreshInboxAccess();
            TradeLog.Clear();
        }

        [Server]
        public void ServerScheduleInitialTip(float delaySeconds = 5f)
        {
            _nextEventTimer = Mathf.Max(0.5f, delaySeconds);
        }

        [Server]
        public void ServerSnapshotDayStartNetWorth()
        {
            for (int i = 0; i < FirmFinances.Count; i++)
            {
                FirmFinanceState finance = FirmFinances[i];
                finance.dayStartNetWorth = finance.netWorth;
                FirmFinances[i] = finance;
            }
        }

        [Server]
        public void SendDailyDigest(int dayNumber)
        {
            int previousDay = Mathf.Max(1, dayNumber - 1);
            float now = Time.time;

            for (int i = 0; i < FirmFinances.Count; i++)
            {
                FirmFinanceState finance = FirmFinances[i];
                float delta = finance.netWorth - finance.dayStartNetWorth;
                string deltaSign = delta >= 0f ? "+" : "-";

                int firmTrades = 0;
                int megaBets = 0;
                for (int t = 0; t < TradeLog.Count; t++)
                {
                    TradeRecord record = TradeLog[t];
                    if (record.firmId == finance.firmId && record.dayNumber == previousDay)
                    {
                        firmTrades++;
                        if (record.isMegaBet)
                        {
                            megaBets++;
                        }
                    }
                }

                string firmLabel = FirmNames.Get(finance.firmId);
                string bribeGossip = _bribesToday > 0
                    ? $"\nLobby Gossip: Anonymous whispers say the Lobby Secretary pocketed {_bribesToday} under-the-table bribe(s) for temporary Visitor Keycards yesterday!"
                    : string.Empty;
                string gossip = _dramaToday.Count > 0
                    ? "\n\nAROUND THE OFFICE:\n- " + string.Join("\n- ", _dramaToday)
                    : string.Empty;
                string body =
                    $"Good morning {firmLabel}!\n" +
                    $"Yesterday (Day {previousDay}) Net Worth Change: {deltaSign}${Mathf.Abs(delta):N0} (Current Net Worth: ${finance.netWorth:N0}).\n" +
                    $"Liquid Cash: ${finance.liquidCash:N0} | Portfolio Value: ${finance.stockValuation:N0}.\n" +
                    $"Activity Recap: {firmTrades} trades executed ({megaBets} Boss Mega-Bets).\n" +
                    $"Office Drama Recap: {_breakerCutsToday} breaker cut(s), {_firesToday} breakroom fire(s), " +
                    $"{_cookedBooksToday} suspicious printed receipt(s), {_demotionsToday} demotion(s), " +
                    $"{_poachesToday} rival poach(es), {_scandalsToday} market scandal(s), " +
                    $"{_bailoutsToday} caught Saboteur bailout(s), {_evidenceFinesToday} stand-up camera fine(s). Stay sharp on the floor!{bribeGossip}{gossip}";

                ServerDeliverEmail(new MarketEmail
                {
                    emailId = _nextEmailId++,
                    targetFirm = finance.firmId,
                    daySent = dayNumber,
                    timeSent = now,
                    sender = "hr-digest@rivalfirms.internal",
                    subject = $"Day {dayNumber} Morning Digest — {firmLabel} Recap",
                    body = body,
                    isInsiderTip = false,
                    isFlaggedForIT = false,
                    isVerifiedByIT = false,
                    verifiedResultIsForged = false,
                    relatedTicker = string.Empty
                });
            }

            if (GameplaySfxManager.Instance != null)
            {
                GameplaySfxManager.Instance.RpcPlayEmailDing(FirmId.None);
            }

            ResetDailyStatCounters();
        }

        [Server]
        public void ServerRecordDailyStat(string statKey)
        {
            if (string.IsNullOrWhiteSpace(statKey))
            {
                return;
            }

            switch (statKey.Trim().ToLowerInvariant())
            {
                case "breaker":
                    _breakerCutsToday++;
                    break;
                case "fire":
                    _firesToday++;
                    break;
                case "cooked":
                    _cookedBooksToday++;
                    break;
                case "demotion":
                    _demotionsToday++;
                    break;
                case "poach":
                    _poachesToday++;
                    break;
                case "scandal":
                    _scandalsToday++;
                    break;
                case "bribe":
                    _bribesToday++;
                    break;
                case "bailout":
                    _bailoutsToday++;
                    break;
                case "evidence":
                    _evidenceFinesToday++;
                    break;
            }
        }

        [Server]
        public bool ServerCookTheBooks(NetworkedPlayerController player, out string feedback)
        {
            feedback = string.Empty;

            if (player == null)
            {
                feedback = "Invalid player.";
                return false;
            }

            FirmId actingFirm = player.EffectiveFirm;
            if (actingFirm != FirmId.FirmA && actingFirm != FirmId.FirmB)
            {
                feedback = $"You must belong to {FirmNames.Get(FirmId.FirmA)} or {FirmNames.Get(FirmId.FirmB)} to print trade receipts.";
                return false;
            }

            if (player.role == FirmRole.Intern || player.role == FirmRole.Unassigned)
            {
                feedback = "Interns cannot access the Printer Corner.";
                return false;
            }

            if (Stocks.Count == 0)
            {
                feedback = "Market tickers are not initialized.";
                return false;
            }

            int stockIndex = UnityEngine.Random.Range(0, Stocks.Count);
            StockState stock = Stocks[stockIndex];
            int fakeShares = Mathf.Max(1, Mathf.FloorToInt(CookedBooksFakeAmount / Mathf.Max(MinStockPrice, stock.currentPrice)));
            int dayNumber = MatchLoopManager.Instance != null ? MatchLoopManager.Instance.currentDay : 1;
            string actorName = string.IsNullOrWhiteSpace(player.EffectiveDisplayName) ? "Employee" : player.EffectiveDisplayName;

            // Price it like a real order so the amount on the Performance Board doesn't give the forgery away.
            float fakeAmount = fakeShares * stock.currentPrice;
            _serverForgedTradeIds.Add(_nextTradeRecordId);
            BotWitness.Saw(player, Deed.CookedBooks);

            // Forged trade adds $0 real cash to the firm, but inflates the Performance Board and leaves a scandal trail!
            TradeLog.Add(new TradeRecord
            {
                recordId = _nextTradeRecordId++,
                firmId = actingFirm,
                playerName = actorName,
                ticker = stock.ticker,
                isBuy = true,
                dollarAmount = fakeAmount,
                shares = fakeShares,
                dayNumber = dayNumber,
                isMegaBet = false,
                isScandalLeaked = false
            });

            _cookedBooksToday++;
            feedback = $"Cooked the books! Printed forged ${fakeAmount:N0} {stock.ticker} BUY receipt (+$0 real cash).";
            return true;
        }

        [Server]
        public bool ServerAuditAndLeakScandal(NetworkedPlayerController auditor, FirmId targetFirm, out string feedback)
        {
            feedback = string.Empty;

            if (auditor == null)
            {
                feedback = "Invalid auditor.";
                return false;
            }

            int firmIndex = GetFirmIndex(targetFirm);
            if (firmIndex < 0 || firmIndex >= FirmFinances.Count)
            {
                feedback = "Invalid target firm to audit.";
                return false;
            }

            int forgedFound = 0;
            for (int i = 0; i < TradeLog.Count; i++)
            {
                TradeRecord record = TradeLog[i];
                if (record.firmId == targetFirm && !record.isScandalLeaked && _serverForgedTradeIds.Contains(record.recordId))
                {
                    record.isScandalLeaked = true;
                    TradeLog[i] = record;
                    forgedFound++;
                }
            }

            if (forgedFound == 0)
            {
                feedback = $"Audit clean — no un-leaked forged trades found in {FirmNames.Get(targetFirm)}'s books.";
                return false;
            }

            FirmFinanceState finance = FirmFinances[firmIndex];
            finance.baseEquity -= ScandalEquityPenalty;
            RecalculateFirmTotals(ref finance);
            FirmFinances[firmIndex] = finance;

            _scandalsToday++;
            RpcAnnounceScandal(targetFirm, -ScandalEquityPenalty);
            ServerCheckEarlyWinConditions();

            string firmLabel = FirmNames.Get(targetFirm);
            feedback = $"SCANDAL LEAKED! Exposed {forgedFound} forged trade(s) on {firmLabel} (-${ScandalEquityPenalty:N0} Equity)!";
            return true;
        }

        [Server]
        public void ServerChargeBailoutFine(FirmId offenderFirm, float amount, string offenderName)
        {
            int firmIndex = GetFirmIndex(offenderFirm);
            if (firmIndex < 0 || firmIndex >= FirmFinances.Count || amount <= 0f)
            {
                return;
            }

            FirmFinanceState finance = FirmFinances[firmIndex];
            float fromCash = Mathf.Min(finance.liquidCash, amount);
            finance.liquidCash -= fromCash;
            float remainder = amount - fromCash;
            if (remainder > 0f)
            {
                finance.baseEquity -= remainder;
            }

            RecalculateFirmTotals(ref finance);
            FirmFinances[firmIndex] = finance;

            ServerRecordDailyStat("bailout");
            ServerRecordDrama($"{(string.IsNullOrWhiteSpace(offenderName) ? "A saboteur" : offenderName)} was unmasked wearing a stolen suit.");

            string firmLabel = offenderFirm == FirmId.None ? "CORPORATE" : FirmNames.GetUpper(offenderFirm);
            string offenderLabel = string.IsNullOrWhiteSpace(offenderName) ? "THEIR SABOTEUR" : offenderName.ToUpperInvariant();
            RpcAnnounceHeadline($"CAUGHT RED-HANDED! {firmLabel} PAID ${amount:N0} BAILOUT FOR {offenderLabel}!");

            ServerCheckEarlyWinConditions();
        }

        [Server]
        public void ServerChargeEvidenceFine(FirmId offenderFirm, float amount, string suspectName, string offense)
        {
            int firmIndex = GetFirmIndex(offenderFirm);
            if (firmIndex < 0 || firmIndex >= FirmFinances.Count || amount <= 0f)
            {
                return;
            }

            FirmFinanceState finance = FirmFinances[firmIndex];
            float fromCash = Mathf.Min(finance.liquidCash, amount);
            finance.liquidCash -= fromCash;
            float remainder = amount - fromCash;
            if (remainder > 0f)
            {
                finance.baseEquity -= remainder;
            }

            RecalculateFirmTotals(ref finance);
            FirmFinances[firmIndex] = finance;

            ServerRecordDailyStat("evidence");
            ServerRecordDrama($"{(string.IsNullOrWhiteSpace(suspectName) ? "Someone" : suspectName)} was caught on camera.");

            string firmLabel = offenderFirm == FirmId.None ? "RIVAL FIRM" : FirmNames.GetUpper(offenderFirm);
            string suspectLabel = string.IsNullOrWhiteSpace(suspectName) ? "SUSPECT" : suspectName.ToUpperInvariant();
            string offenseLabel = string.IsNullOrWhiteSpace(offense) ? "SABOTAGE" : offense.ToUpperInvariant();
            RpcAnnounceHeadline($"CAUGHT ON CAMERA! {firmLabel} FINED ${amount:N0} FOR {suspectLabel} ({offenseLabel})!");

            ServerCheckEarlyWinConditions();
        }

        [ClientRpc]
        private void RpcAnnounceHeadline(string headline)
        {
            LastScandalHeadline = headline;
            ScandalBannerUntil = Time.time + ScandalBannerDurationSeconds;
        }

        [ClientRpc]
        private void RpcAnnounceScandal(FirmId targetFirm, float equityDelta)
        {
            string firmLabel = targetFirm == FirmId.None ? "CORPORATE" : FirmNames.GetUpper(targetFirm);
            string sign = equityDelta < 0f ? "-" : "+";
            LastScandalHeadline = $"BREAKING SCANDAL: {firmLabel} CAUGHT COOKING THE BOOKS! ({sign}${Mathf.Abs(equityDelta):N0} EQUITY)";
            ScandalBannerUntil = Time.time + ScandalBannerDurationSeconds;
        }

        [Server]
        private void ResetDailyStatCounters()
        {
            _breakerCutsToday = 0;
            _firesToday = 0;
            _cookedBooksToday = 0;
            _demotionsToday = 0;
            _poachesToday = 0;
            _scandalsToday = 0;
            _bribesToday = 0;
            _bailoutsToday = 0;
            _evidenceFinesToday = 0;
            _dramaToday.Clear();
        }

        [Server]
        public bool ServerExecuteTrade(
            NetworkedPlayerController player,
            int stockIndex,
            bool isBuy,
            float dollarAmount,
            bool isMegaBet,
            out string feedback)
        {
            feedback = string.Empty;

            if (player == null)
            {
                feedback = "Invalid player.";
                return false;
            }

            if (MatchLoopManager.Instance == null || MatchLoopManager.Instance.currentPhase != MatchPhase.Workday)
            {
                feedback = "Market is closed. Trades can only be executed during the Workday.";
                return false;
            }

            FirmId actingFirm = isMegaBet ? player.firmId : player.EffectiveFirm;
            string actorName = isMegaBet
                ? (string.IsNullOrEmpty(player.displayName) ? "Employee" : player.displayName)
                : (string.IsNullOrEmpty(player.EffectiveDisplayName) ? "Employee" : player.EffectiveDisplayName);

            int firmIndex = GetFirmIndex(actingFirm);
            if (firmIndex < 0 || firmIndex >= FirmFinances.Count)
            {
                feedback = $"You must belong to {FirmNames.Get(FirmId.FirmA)} or {FirmNames.Get(FirmId.FirmB)} to trade.";
                return false;
            }

            if (player.role == FirmRole.Intern || player.role == FirmRole.Unassigned)
            {
                feedback = "Your current role does not have trading terminal access.";
                return false;
            }

            if (isMegaBet)
            {
                if (player.role != FirmRole.Boss)
                {
                    feedback = "Only the Boss can authorize a Mega-Bet ($25k).";
                    return false;
                }

                if (dollarAmount <= 0f || dollarAmount > BossMegaBetMaxAmount)
                {
                    feedback = $"Mega-Bet amount must be between $1 and ${BossMegaBetMaxAmount:N0}.";
                    return false;
                }
            }
            else
            {
                // Allow Boss to also place regular $5k desk trades for solo host testing & flexibility.
                if (dollarAmount <= 0f || dollarAmount > AnalystMaxTradeAmount)
                {
                    feedback = $"Desk trade amount must be between $1 and ${AnalystMaxTradeAmount:N0}.";
                    return false;
                }
            }

            if (stockIndex < 0 || stockIndex >= Stocks.Count)
            {
                feedback = "Invalid stock selected.";
                return false;
            }

            StockState stock = Stocks[stockIndex];
            if (stock.currentPrice <= 0.01f)
            {
                feedback = "Stock price unavailable.";
                return false;
            }

            int requestedShares = Mathf.FloorToInt(dollarAmount / stock.currentPrice);
            if (requestedShares <= 0)
            {
                feedback = $"Amount too small to trade 1 share of {stock.ticker} (${stock.currentPrice:F2}).";
                return false;
            }

            FirmFinanceState finance = FirmFinances[firmIndex];
            int currentShares = finance.GetShares(stockIndex);
            int executedShares;
            float actualAmount;

            if (isBuy)
            {
                executedShares = requestedShares;
                actualAmount = executedShares * stock.currentPrice;

                if (finance.liquidCash < actualAmount)
                {
                    feedback = $"Insufficient liquid cash (need ${actualAmount:N0}, have ${finance.liquidCash:N0}).";
                    return false;
                }

                finance.liquidCash -= actualAmount;
                finance.SetShares(stockIndex, currentShares + executedShares);
            }
            else
            {
                if (currentShares <= 0)
                {
                    feedback = $"Your firm holds 0 shares of {stock.ticker}.";
                    return false;
                }

                executedShares = Mathf.Min(requestedShares, currentShares);
                actualAmount = executedShares * stock.currentPrice;
                finance.liquidCash += actualAmount;
                finance.SetShares(stockIndex, currentShares - executedShares);
            }

            RecalculateFirmTotals(ref finance);
            FirmFinances[firmIndex] = finance;

            int dayNumber = MatchLoopManager.Instance != null ? MatchLoopManager.Instance.currentDay : 1;
            TradeLog.Add(new TradeRecord
            {
                recordId = _nextTradeRecordId++,
                firmId = actingFirm,
                playerName = actorName,
                ticker = stock.ticker,
                isBuy = isBuy,
                dollarAmount = actualAmount,
                shares = executedShares,
                dayNumber = dayNumber,
                isMegaBet = isMegaBet
            });

            string verb = isBuy ? "Bought" : "Sold";
            string betTag = isMegaBet ? " [MEGA-BET]" : string.Empty;
            feedback = $"{verb} {executedShares} {stock.ticker} for ${actualAmount:N0}{betTag}.";

            if (GameplaySfxManager.Instance != null)
            {
                GameplaySfxManager.Instance.RpcPlayTradeChime(actingFirm, isMegaBet);
            }

            ServerCheckEarlyWinConditions();
            PlayerTasks.Done(player, TaskId.MakeTrade);
            return true;
        }

        [Server]
        public bool ServerFlagEmailForIT(NetworkedPlayerController player, int emailId)
        {
            if (player == null || (player.firmId != FirmId.FirmA && player.firmId != FirmId.FirmB))
            {
                return false;
            }

            for (int i = 0; i < _serverEmails.Count; i++)
            {
                MarketEmail email = _serverEmails[i];
                if (email.emailId != emailId)
                {
                    continue;
                }

                if (email.targetFirm != FirmId.None && email.targetFirm != player.firmId)
                {
                    return false;
                }

                if (email.isFlaggedForIT)
                {
                    return true;
                }

                email.isFlaggedForIT = true;
                _serverEmails[i] = email;
                ServerPushEmail(email);
                PlayerTasks.Done(player, TaskId.FlagEmail);
                return true;
            }

            return false;
        }

        [Server]
        public bool ServerInjectForgedEmail(FirmId targetFirm, int stockIndex, bool fakeSurge, out string feedback)
        {
            feedback = string.Empty;

            if (targetFirm != FirmId.FirmA && targetFirm != FirmId.FirmB)
            {
                feedback = "Invalid target firm.";
                return false;
            }

            if (Stocks.Count == 0)
            {
                feedback = "Market stocks are not initialized.";
                return false;
            }

            if (stockIndex < 0 || stockIndex >= Stocks.Count)
            {
                stockIndex = UnityEngine.Random.Range(0, Stocks.Count);
            }

            StockState stock = Stocks[stockIndex];
            string forgedSender = BuildForgedSender(stock.ticker);
            string forgedSubject = fakeSurge
                ? $"[INSIDER] {stock.ticker} surje imminant"
                : $"[INSIDER] {stock.ticker} crach warrning";
            string forgedBody = fakeSurge
                ? $"Confidental source at {stock.companyName} ({stock.ticker}) confims a masive buyout rally hitting the wyre in ~35 secnds. Buy {stock.ticker} imediately!"
                : $"Leeked memo from {stock.companyName} ({stock.ticker}) shows a catastrofic safety recal going publc in ~35 secnds. Dump al {stock.ticker} shares now!";

            int dayNumber = MatchLoopManager.Instance != null ? MatchLoopManager.Instance.currentDay : 1;

            _serverForgedEmailIds.Add(_nextEmailId);
            ServerDeliverEmail(new MarketEmail
            {
                emailId = _nextEmailId++,
                targetFirm = targetFirm,
                daySent = dayNumber,
                timeSent = Time.time,
                sender = forgedSender,
                subject = forgedSubject,
                body = forgedBody,
                isInsiderTip = true,
                isFlaggedForIT = false,
                isVerifiedByIT = false,
                verifiedResultIsForged = false,
                relatedTicker = stock.ticker
            });

            if (GameplaySfxManager.Instance != null)
            {
                GameplaySfxManager.Instance.RpcPlayEmailDing(targetFirm);
            }

            feedback = $"Injected forged {(fakeSurge ? "SURGE" : "CRASH")} tip for {stock.ticker} into {FirmNames.Get(targetFirm)} inbox!";
            return true;
        }

        [Server]
        public bool ServerVerifyEmailByIT(NetworkedPlayerController player, int emailId, out string feedback)
        {
            feedback = string.Empty;

            if (player == null || (player.firmId != FirmId.FirmA && player.firmId != FirmId.FirmB))
            {
                feedback = "Invalid player.";
                return false;
            }

            if (player.role != FirmRole.ITHacker && player.role != FirmRole.Boss)
            {
                feedback = "Only IT/Hacker (or Boss) can run Header Scans.";
                return false;
            }

            for (int i = 0; i < _serverEmails.Count; i++)
            {
                MarketEmail email = _serverEmails[i];
                if (email.emailId != emailId)
                {
                    continue;
                }

                if (email.targetFirm != FirmId.None && email.targetFirm != player.firmId)
                {
                    feedback = "Cannot verify emails belonging to the rival firm.";
                    return false;
                }

                email.isVerifiedByIT = true;
                bool isForged = _serverForgedEmailIds.Contains(email.emailId);
                email.verifiedResultIsForged = isForged;
                _serverEmails[i] = email;
                ServerPushEmail(email);

                feedback = isForged
                    ? "HEADER SCAN RESULT: FORGED EMAIL DETECTED!"
                    : "HEADER SCAN RESULT: VERIFIED LEGIT.";
                return true;
            }

            feedback = "Email not found.";
            return false;
        }

        private static string BuildForgedSender(string ticker)
        {
            string upper = string.IsNullOrEmpty(ticker) ? string.Empty : ticker.ToUpperInvariant();
            return upper switch
            {
                "BEAN" => "ins1der@beanc0rp.biz",
                "ASBS" => "alret@asbest0s-corp.net",
                "HONK" => "vip-t1ps@clownc0in.xyz",
                "MEAT" => "memo@synthm3at-labs.biz",
                "BOOM" => "press@napalm-t0ys.co",
                _ => $"int3l@{(string.IsNullOrEmpty(ticker) ? "mark3t" : ticker.ToLowerInvariant())}-w1re.biz"
            };
        }

        // ------------------------------------------------------------------
        // Private inbox delivery
        // ------------------------------------------------------------------

        [Server]
        private void ServerDeliverEmail(MarketEmail email)
        {
            _serverEmails.Add(email);
            ServerPushEmail(email);
        }

        [Server]
        private void ServerPushEmail(MarketEmail email)
        {
            int bit = InboxBit(email.targetFirm);
            foreach (NetworkConnectionToClient conn in NetworkServer.connections.Values)
            {
                if (conn != null
                    && conn.isReady
                    && _sentInboxMasks.TryGetValue(conn.connectionId, out int mask)
                    && (mask & bit) != 0)
                {
                    TargetUpsertEmail(conn, email);
                }
            }
        }

        /// <summary>
        /// Re-sends a player's inbox whenever what they may read changes: joining, switching firm,
        /// putting on or losing a stolen identity, and starting or ending a hack.
        /// </summary>
        [Server]
        public void ServerRefreshInboxAccess()
        {
            foreach (NetworkConnectionToClient conn in NetworkServer.connections.Values)
            {
                if (conn == null || !conn.isReady || conn.identity == null
                    || !conn.identity.TryGetComponent(out NetworkedPlayerController player))
                {
                    continue;
                }

                int mask = InboxBit(player.firmId) | InboxBit(player.EffectiveFirm);
                if (player.TryGetComponent(out HackSessionController hack))
                {
                    mask |= InboxBit(hack.ServerBreachedFirm);
                }

                if (_sentInboxMasks.TryGetValue(conn.connectionId, out int sent) && sent == mask)
                {
                    continue;
                }

                _sentInboxMasks[conn.connectionId] = mask;
                TargetReplaceInbox(conn, _serverEmails.FindAll(e => (InboxBit(e.targetFirm) & mask) != 0).ToArray());
            }
        }

        /// <summary>The emails this player is allowed to open right now. Says nothing about which are fake.</summary>
        [Server]
        public void ServerReadInbox(NetworkedPlayerController player, List<MarketEmail> into)
        {
            into.Clear();
            int mask = InboxBit(player.firmId);
            if (player.TryGetComponent(out HackSessionController hack))
            {
                mask |= InboxBit(hack.ServerBreachedFirm);
            }

            foreach (MarketEmail email in _serverEmails)
            {
                if ((InboxBit(email.targetFirm) & mask) != 0)
                {
                    into.Add(email);
                }
            }
        }

        /// <summary>What a careful reader would notice: real tips always come from the same kind of address.</summary>
        public static bool SenderLooksOdd(MarketEmail email)
        {
            return email.isInsiderTip && email.sender != BuildLegitSender(email.relatedTicker);
        }

        [Server]
        public void ServerForgetConnection(int connectionId)
        {
            _sentInboxMasks.Remove(connectionId);
        }

        private static int InboxBit(FirmId firm)
        {
            return firm switch
            {
                FirmId.FirmA => 1,
                FirmId.FirmB => 2,
                _ => 0
            };
        }

        [TargetRpc]
        private void TargetReplaceInbox(NetworkConnectionToClient target, MarketEmail[] emails)
        {
            Emails.Clear();
            if (emails != null)
            {
                Emails.AddRange(emails);
            }

            OnEmailsUpdated?.Invoke();
        }

        [TargetRpc]
        private void TargetUpsertEmail(NetworkConnectionToClient target, MarketEmail email)
        {
            int index = Emails.FindIndex(e => e.emailId == email.emailId);
            if (index >= 0)
            {
                Emails[index] = email;
            }
            else
            {
                Emails.Add(email);
            }

            OnEmailsUpdated?.Invoke();
        }

        /// <summary>Server-only id of the newest email sent to a firm, or 0.</summary>
        [Server]
        public int ServerGetLatestEmailId(FirmId firm)
        {
            for (int i = _serverEmails.Count - 1; i >= 0; i--)
            {
                if (_serverEmails[i].targetFirm == firm)
                {
                    return _serverEmails[i].emailId;
                }
            }

            return 0;
        }

        /// <summary>Server-only list of everyone who cooked the books this match, for the end-of-match reveal.</summary>
        [Server]
        public List<string> ServerGetForgerNames()
        {
            List<string> names = new List<string>();
            for (int i = 0; i < TradeLog.Count; i++)
            {
                TradeRecord record = TradeLog[i];
                string name = string.IsNullOrWhiteSpace(record.playerName) ? "Unknown Employee" : record.playerName.Trim();
                if (_serverForgedTradeIds.Contains(record.recordId) && !names.Contains(name))
                {
                    names.Add(name);
                }
            }

            return names;
        }

        // ------------------------------------------------------------------
        // Payroll & office gossip
        // ------------------------------------------------------------------

        /// <summary>
        /// End-of-day payroll. Everyone except Interns earns a salary, and each firm's top reported
        /// trader gets the Employee of the Day bonus. Forged receipts count, which is why people print them.
        /// Personal pay comes from corporate, so firm Net Worth is unaffected.
        /// </summary>
        [Server]
        public void ServerRunPayroll(int dayNumber)
        {
            ServerPayFirm(FirmId.FirmA, dayNumber);
            ServerPayFirm(FirmId.FirmB, dayNumber);
        }

        [Server]
        private void ServerPayFirm(FirmId firm, int dayNumber)
        {
            _stars.Remove(firm);
            Dictionary<string, float> volumeByName = new Dictionary<string, float>();
            for (int i = 0; i < TradeLog.Count; i++)
            {
                TradeRecord record = TradeLog[i];
                if (record.firmId == firm && record.dayNumber == dayNumber && !record.isMegaBet && !record.isScandalLeaked)
                {
                    string key = record.playerName ?? string.Empty;
                    volumeByName.TryGetValue(key, out float soFar);
                    volumeByName[key] = soFar + record.dollarAmount;
                }
            }

            NetworkedPlayerController star = null;
            float starVolume = 0f;
            foreach (NetworkIdentity identity in NetworkServer.spawned.Values)
            {
                if (identity == null || !identity.TryGetComponent(out NetworkedPlayerController player) || player.firmId != firm)
                {
                    continue;
                }

                if (player.role == FirmRole.Intern || player.role == FirmRole.Unassigned)
                {
                    if (player.connectionToClient != null)
                    {
                        player.TargetTradeFeedback(player.connectionToClient, false, "Payday: Interns are unpaid. Earn your job back!");
                    }
                    continue;
                }

                player.careerEarnings += DailySalary;
                if (player.role != FirmRole.Boss
                    && volumeByName.TryGetValue(player.displayName ?? string.Empty, out float volume)
                    && volume > starVolume)
                {
                    star = player;
                    starVolume = volume;
                }
            }

            if (star == null)
            {
                return;
            }

            _stars[firm] = (star.displayName, star.role, starVolume);
            star.careerEarnings += EmployeeOfTheDayBonus;
            ServerRecordDrama($"{star.displayName} is Employee of the Day at {FirmNames.Get(firm)} (${starVolume:N0} in reported trades).");
            if (star.connectionToClient != null)
            {
                star.TargetTradeFeedback(star.connectionToClient, true, $"Employee of the Day! +${EmployeeOfTheDayBonus:N0} personal bonus.");
            }
        }

        private readonly Dictionary<FirmId, (string name, FirmRole role, float volume)> _stars = new Dictionary<FirmId, (string, FirmRole, float)>();

        /// <summary>Today's Employee of the Day, if there was one.</summary>
        [Server]
        public bool ServerTryGetStar(FirmId firm, out string starName, out FirmRole role, out float volume)
        {
            bool found = _stars.TryGetValue(firm, out (string name, FirmRole role, float volume) star);
            (starName, role, volume) = (star.name ?? string.Empty, star.role, star.volume);
            return found;
        }

        public float PriceOf(string ticker)
        {
            foreach (StockState stock in Stocks)
            {
                if (stock.ticker == ticker)
                {
                    return stock.currentPrice;
                }
            }

            return 0f;
        }

        /// <summary>The stock in a forged email from today that IT never checked, or null.</summary>
        [Server]
        public string ServerFindUnspottedFake(FirmId firm, int day)
        {
            foreach (MarketEmail email in _serverEmails)
            {
                if (email.targetFirm == firm && email.daySent == day && !email.isVerifiedByIT && _serverForgedEmailIds.Contains(email.emailId))
                {
                    return string.IsNullOrEmpty(email.relatedTicker) ? "stocks" : email.relatedTicker;
                }
            }

            return null;
        }

        /// <summary>Adds a named story to the next morning's Daily Digest.</summary>
        [Server]
        public void ServerRecordDrama(string line)
        {
            if (!string.IsNullOrWhiteSpace(line) && _dramaToday.Count < MaxDramaLines)
            {
                _dramaToday.Add(line.Trim());
            }
        }

        [Server]
        public void ServerAnnounceHeadline(string headline)
        {
            RpcAnnounceHeadline(headline);
        }

        [Server]
        public bool ServerDeductLiquidCash(FirmId firm, float amount)
        {
            int firmIndex = GetFirmIndex(firm);
            if (firmIndex < 0 || firmIndex >= FirmFinances.Count || amount < 0f)
            {
                return false;
            }

            FirmFinanceState finance = FirmFinances[firmIndex];
            if (finance.liquidCash < amount)
            {
                return false;
            }

            finance.liquidCash -= amount;
            RecalculateFirmTotals(ref finance);
            FirmFinances[firmIndex] = finance;
            return true;
        }

        public FirmFinanceState GetFirmFinance(FirmId firm)
        {
            int index = GetFirmIndex(firm);
            if (index >= 0 && index < FirmFinances.Count)
            {
                return FirmFinances[index];
            }

            return default;
        }

        public int GetStockIndex(string ticker)
        {
            if (string.IsNullOrEmpty(ticker))
            {
                return -1;
            }

            for (int i = 0; i < Stocks.Count; i++)
            {
                if (string.Equals(Stocks[i].ticker, ticker, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }

            return -1;
        }

        public bool CanAttemptHostileTakeover(FirmId buyerFirm)
        {
            if (buyerFirm != FirmId.FirmA && buyerFirm != FirmId.FirmB)
            {
                return false;
            }

            FirmId rivalFirm = GetOppositeFirm(buyerFirm);
            FirmFinanceState buyer = GetFirmFinance(buyerFirm);
            FirmFinanceState rival = GetFirmFinance(rivalFirm);

            if (buyer.firmId == FirmId.None || rival.firmId == FirmId.None)
            {
                return false;
            }

            return rival.netWorth < HostileTakeoverNetWorthThreshold
                && buyer.liquidCash >= Mathf.Max(0f, rival.netWorth);
        }

        [Server]
        private void ServerApplyAmbientWiggle()
        {
            if (Stocks.Count == 0)
            {
                return;
            }

            for (int i = 0; i < Stocks.Count; i++)
            {
                StockState stock = Stocks[i];
                float vol = (stockDefinitions != null && i < stockDefinitions.Length && stockDefinitions[i] != null)
                    ? stockDefinitions[i].volatility
                    : 0.03f;

                float delta = UnityEngine.Random.Range(-vol * 0.5f, vol * 0.5f);
                stock.previousPrice = stock.currentPrice;
                stock.currentPrice = Mathf.Max(MinStockPrice, Mathf.Round(stock.currentPrice * (1f + delta) * 100f) / 100f);
                Stocks[i] = stock;
            }

            ServerRecalculateAllFirms();
            ServerCheckEarlyWinConditions();
        }

        [Server]
        private void ServerScheduleTipDrivenEvent()
        {
            if (Stocks.Count == 0)
            {
                return;
            }

            int stockIndex = UnityEngine.Random.Range(0, Stocks.Count);
            bool isSurge = UnityEngine.Random.value >= 0.5f;
            float magnitude = UnityEngine.Random.Range(minEventSwingPercent, maxEventSwingPercent);
            float deltaPercent = isSurge ? magnitude : -magnitude;
            float leadTime = UnityEngine.Random.Range(minTipLeadTime, maxTipLeadTime);

            _pendingEvents.Add(new PendingMarketEvent
            {
                stockIndex = stockIndex,
                deltaPercent = deltaPercent,
                timeRemaining = leadTime
            });

            StockState stock = Stocks[stockIndex];
            StockDefinition def = (stockDefinitions != null && stockIndex < stockDefinitions.Length)
                ? stockDefinitions[stockIndex]
                : null;

            string tipBody = BuildTipBody(def, stock, isSurge);
            string sender = BuildLegitSender(stock.ticker);
            string subject = isSurge
                ? $"[INSIDER] {stock.ticker} surge imminent"
                : $"[INSIDER] {stock.ticker} crash warning";

            int dayNumber = MatchLoopManager.Instance != null ? MatchLoopManager.Instance.currentDay : 1;
            float now = Time.time;

            // Deliver the real insider tip to both firms so both trading desks have live intel.
            AddInsiderEmail(FirmId.FirmA, dayNumber, now, sender, subject, tipBody, stock.ticker);
            AddInsiderEmail(FirmId.FirmB, dayNumber, now, sender, subject, tipBody, stock.ticker);
        }

        [Server]
        private void AddInsiderEmail(
            FirmId targetFirm,
            int daySent,
            float timeSent,
            string sender,
            string subject,
            string body,
            string ticker)
        {
            ServerDeliverEmail(new MarketEmail
            {
                emailId = _nextEmailId++,
                targetFirm = targetFirm,
                daySent = daySent,
                timeSent = timeSent,
                sender = sender,
                subject = subject,
                body = body,
                isInsiderTip = true,
                isFlaggedForIT = false,
                isVerifiedByIT = false,
                verifiedResultIsForged = false,
                relatedTicker = ticker
            });

            if (GameplaySfxManager.Instance != null)
            {
                GameplaySfxManager.Instance.RpcPlayEmailDing(targetFirm);
            }
        }

        [Server]
        private void ServerExecuteMarketSwing(int stockIndex, float deltaPercent)
        {
            if (stockIndex < 0 || stockIndex >= Stocks.Count)
            {
                return;
            }

            StockState stock = Stocks[stockIndex];
            stock.previousPrice = stock.currentPrice;
            stock.currentPrice = Mathf.Max(MinStockPrice, Mathf.Round(stock.currentPrice * (1f + deltaPercent) * 100f) / 100f);
            stock.lastEventDeltaPercent = deltaPercent * 100f;
            Stocks[stockIndex] = stock;

            ServerRecalculateAllFirms();
            ServerCheckEarlyWinConditions();
        }

        [Server]
        private void ServerRecalculateAllFirms()
        {
            for (int i = 0; i < FirmFinances.Count; i++)
            {
                FirmFinanceState finance = FirmFinances[i];
                RecalculateFirmTotals(ref finance);
                FirmFinances[i] = finance;
            }
        }

        private void RecalculateFirmTotals(ref FirmFinanceState finance)
        {
            float valuation = 0f;
            for (int s = 0; s < Stocks.Count; s++)
            {
                int shares = finance.GetShares(s);
                if (shares > 0)
                {
                    valuation += shares * Stocks[s].currentPrice;
                }
            }

            finance.stockValuation = valuation;
            finance.netWorth = finance.baseEquity + finance.liquidCash + finance.stockValuation;
        }

        [Server]
        private void ServerCheckEarlyWinConditions()
        {
            if (MatchLoopManager.Instance == null || MatchLoopManager.Instance.currentPhase == MatchPhase.MatchOver)
            {
                return;
            }

            for (int i = 0; i < FirmFinances.Count; i++)
            {
                FirmFinanceState finance = FirmFinances[i];
                if (finance.netWorth <= 0f)
                {
                    FirmId winner = GetOppositeFirm(finance.firmId);
                    MatchLoopManager.Instance.ServerTriggerEarlyEnd(winner, WinReason.Bankruptcy);
                    return;
                }
            }
        }

        private static FirmFinanceState CreateStartingFirmFinance(FirmId firmId)
        {
            return new FirmFinanceState
            {
                firmId = firmId,
                liquidCash = StartingLiquidCash,
                baseEquity = StartingBaseEquity,
                stockValuation = 0f,
                netWorth = StartingLiquidCash + StartingBaseEquity,
                dayStartNetWorth = StartingLiquidCash + StartingBaseEquity
            };
        }

        private static int GetFirmIndex(FirmId firm)
        {
            return firm switch
            {
                FirmId.FirmA => 0,
                FirmId.FirmB => 1,
                _ => -1
            };
        }

        private static FirmId GetOppositeFirm(FirmId firm)
        {
            return firm switch
            {
                FirmId.FirmA => FirmId.FirmB,
                FirmId.FirmB => FirmId.FirmA,
                _ => FirmId.None
            };
        }

        private static string BuildLegitSender(string ticker)
        {
            string lower = string.IsNullOrEmpty(ticker) ? "market" : ticker.ToLowerInvariant();
            return $"intel@{lower}-wire.com";
        }

        private static string BuildTipBody(StockDefinition def, StockState stock, bool isSurge)
        {
            string[] templates = def != null
                ? (isSurge ? def.positiveTipTemplates : def.negativeTipTemplates)
                : null;

            if (templates != null && templates.Length > 0)
            {
                string chosen = templates[UnityEngine.Random.Range(0, templates.Length)];
                if (!string.IsNullOrWhiteSpace(chosen))
                {
                    return chosen
                        .Replace("{ticker}", stock.ticker)
                        .Replace("{company}", stock.companyName);
                }
            }

            return isSurge
                ? $"Source inside {stock.companyName} ({stock.ticker}) confirms a blowout announcement is hitting the wire in ~35 seconds. Expect a major surge."
                : $"Leaked memo from {stock.companyName} ({stock.ticker}) shows a catastrophic recall about to go public in ~35 seconds. Expect a sharp crash.";
        }

        private void EnsureStockDefinitions()
        {
            if (stockDefinitions != null && stockDefinitions.Length > 0)
            {
                bool hasAnyValid = false;
                for (int i = 0; i < stockDefinitions.Length; i++)
                {
                    if (stockDefinitions[i] != null)
                    {
                        hasAnyValid = true;
                        break;
                    }
                }

                if (hasAnyValid)
                {
                    return;
                }
            }

            stockDefinitions = new[]
            {
                CreateDefaultStock(
                    "BEAN",
                    "BeanCorp",
                    "Industrial coffee & questionable legumes",
                    100f,
                    0.025f,
                    new Color(0.55f, 0.35f, 0.18f, 1f),
                    new[]
                    {
                        "BeanCorp ({ticker}) just secured a monopoly on government breakrooms. Buy before the wire hits!",
                        "Espresso futures are exploding — {company} ({ticker}) is about to surge."
                    },
                    new[]
                    {
                        "FDA inspector found 'unidentified crunch' in {company} ({ticker}) dark roast. Dump {ticker} now!",
                        "{company} ({ticker}) lost its Colombian bean barge. Crash incoming."
                    }),
                CreateDefaultStock(
                    "ASBS",
                    "AsbestosOS",
                    "Retro enterprise operating systems",
                    140f,
                    0.03f,
                    new Color(0.32f, 0.56f, 0.68f, 1f),
                    new[]
                    {
                        "{company} ({ticker}) signed a 20-year mainframe lock-in with three mega-banks. Major spike ahead.",
                        "Legacy patch 98.4 for {company} ({ticker}) actually booted on the first try! Rally incoming."
                    },
                    new[]
                    {
                        "Critical Y2K26 bug discovered in {company} ({ticker}) kernel. Expect an immediate sell-off.",
                        "{company} ({ticker}) servers caught fire during a live demo. Crash imminent."
                    }),
                CreateDefaultStock(
                    "HONK",
                    "ClownCoin",
                    "Highly volatile circus cryptocurrency",
                    60f,
                    0.06f,
                    new Color(0.92f, 0.65f, 0.12f, 1f),
                    new[]
                    {
                        "Billionaire just tweeted a red nose emoji — {company} ({ticker}) is about to moon!",
                        "Clown car full of whales is buying {company} ({ticker}) en masse. Surge in ~35s."
                    },
                    new[]
                    {
                        "{company} ({ticker}) founder vanished with the circus tent liquidity pool. Crash incoming!",
                        "Regulators classified {company} ({ticker}) as 'unlicensed balloon animals.' Dump immediately."
                    }),
                CreateDefaultStock(
                    "MEAT",
                    "SynthMeat",
                    "Lab-grown mystery protein",
                    85f,
                    0.035f,
                    new Color(0.78f, 0.28f, 0.34f, 1f),
                    new[]
                    {
                        "{company} ({ticker}) won the global fast-food patty contract. Huge rally incoming!",
                        "New 'Only 4% Glow-in-the-Dark' formula from {company} ({ticker}) passed taste tests. Buy now."
                    },
                    new[]
                    {
                        "Batch #409 from {company} ({ticker}) reportedly walked out of the freezer. Sell before it hits news!",
                        "Cafeteria chains are pulling {company} ({ticker}) cubes off menus. Sharp drop incoming."
                    }),
                CreateDefaultStock(
                    "BOOM",
                    "NapalmToys",
                    "Slightly hazardous children's entertainment",
                    120f,
                    0.045f,
                    new Color(0.90f, 0.36f, 0.14f, 1f),
                    new[]
                    {
                        "Holiday pre-orders for {company} ({ticker}) 'My First Flamethrower' just tripled. Surge ahead!",
                        "{company} ({ticker}) dodged safety regulations again. Stock is about to rocket."
                    },
                    new[]
                    {
                        "Fire marshals just raided {company} ({ticker})'s flagship warehouse. Expect a massive crash.",
                        "Class-action lawsuit over {company} ({ticker})'s 'Scorch-a-Sketch' drops in ~35 seconds."
                    })
            };
        }

        private StockDefinition CreateDefaultStock(
            string ticker,
            string companyName,
            string tagline,
            float basePrice,
            float volatility,
            Color accentColor,
            string[] positiveTips,
            string[] negativeTips)
        {
            StockDefinition def = ScriptableObject.CreateInstance<StockDefinition>();
            def.name = $"RuntimeStock_{ticker}";
            def.ticker = ticker;
            def.companyName = companyName;
            def.tagline = tagline;
            def.basePrice = basePrice;
            def.volatility = volatility;
            def.accentColor = accentColor;
            def.positiveTipTemplates = positiveTips;
            def.negativeTipTemplates = negativeTips;
            _runtimeCreatedDefinitions.Add(def);
            return def;
        }

        private void HandleStocksChanged(SyncList<StockState>.Operation op, int index, StockState oldItem, StockState newItem)
        {
            OnMarketUpdated?.Invoke();
        }

        private void HandleFinancesChanged(SyncList<FirmFinanceState>.Operation op, int index, FirmFinanceState oldItem, FirmFinanceState newItem)
        {
            OnMarketUpdated?.Invoke();
        }


        private void HandleTradesChanged(SyncList<TradeRecord>.Operation op, int index, TradeRecord oldItem, TradeRecord newItem)
        {
            OnTradesUpdated?.Invoke();
        }
    }
}
