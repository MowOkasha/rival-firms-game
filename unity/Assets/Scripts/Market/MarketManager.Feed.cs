using System.Linq;
using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>One bar of the chart.</summary>
    public struct Candle
    {
        public float open;
        public float high;
        public float low;
        public float close;
    }

    /// <summary>
    /// Where prices come from. Every stock drifts up and down around a fair value, which is the dips and peaks people
    /// trade. Tips, reports and news push the fair value itself, over several candles and after a small head fake.
    /// </summary>
    public partial class MarketManager
    {
        public const float CandleSeconds = 5f;
        public const int MaxCandles = 40;
        public const float Commission = 0.10f;
        public const int TimingBonus = 100;
        private const float SuspiciousLoss = 400f;
        private const float PriceTickSeconds = 1f;
        private const float MoveSeconds = 18f;
        private const float HeadFakeSeconds = 5f;
        private const float MaxWobble = 0.30f;
        private const float ScamChance = 0.22f;
        private const int RangeSamples = 50;
        private const double TimingCooldown = 12d;

        private struct PendingEvent
        {
            public int stock;
            public float delta;
            public float wait;
        }

        private struct PriceMove
        {
            public int stock;
            public float delta;
            public float elapsed;
        }

        private readonly List<PendingEvent> _pendingEvents = new List<PendingEvent>();
        private readonly List<PriceMove> _moves = new List<PriceMove>();
        private readonly Dictionary<int, (float delta, FirmId firm)> _reports = new Dictionary<int, (float, FirmId)>();
        private readonly Dictionary<(uint player, int stock), (int shares, float cost)> _lots = new Dictionary<(uint, int), (int, float)>();
        private readonly Dictionary<uint, double> _nextTimingBonus = new Dictionary<uint, double>();
        private readonly List<FirmId> _turns = new List<FirmId>();
        private readonly List<Queue<float>> _range = new List<Queue<float>>();
        private float[] _fair = new float[0];
        private float[] _wobble = new float[0];
        private float[] _drift = new float[0];
        private float _priceTimer;

        [Server]
        private void ServerResetFeed()
        {
            _pendingEvents.Clear();
            _moves.Clear();
            _reports.Clear();
            _lots.Clear();
            _nextTimingBonus.Clear();
            _turns.Clear();
            _range.Clear();
            _fair = new float[0];
            _priceTimer = PriceTickSeconds;
            _revealUntil.Clear();
            _sentRival.Clear();
            RpcClearCharts();
            RpcForgetRival();
        }

        // ------------------------------------------------------------------
        // Prices
        // ------------------------------------------------------------------

        [Server]
        private void ServerTickPrices(float dt)
        {
            _priceTimer -= dt;
            if (_priceTimer > 0f || Stocks.Count == 0)
            {
                return;
            }

            _priceTimer += PriceTickSeconds;
            if (_fair.Length != Stocks.Count)
            {
                _fair = new float[Stocks.Count];
                _wobble = new float[Stocks.Count];
                _drift = new float[Stocks.Count];
                for (int i = 0; i < Stocks.Count; i++)
                {
                    _fair[i] = Stocks[i].currentPrice;
                    _range.Add(new Queue<float>());
                }
            }

            for (int m = _moves.Count - 1; m >= 0; m--)
            {
                PriceMove move = _moves[m];
                float before = Progress(move.elapsed);
                move.elapsed += PriceTickSeconds;
                float after = Progress(move.elapsed);
                _fair[move.stock] *= (1f + move.delta * after) / (1f + move.delta * before);
                if (move.elapsed >= MoveSeconds)
                {
                    _moves.RemoveAt(m);
                }
                else
                {
                    _moves[m] = move;
                }
            }

            for (int i = 0; i < Stocks.Count; i++)
            {
                StockState stock = Stocks[i];
                float volatility = stockDefinitions != null && i < stockDefinitions.Length && stockDefinitions[i] != null ? stockDefinitions[i].volatility : 0.03f;
                volatility *= DayEventManager.Is(DayEvent.MarketMadness) ? 2.6f : 1f;
                _drift[i] = _drift[i] * 0.9f + Random.Range(-1f, 1f) * volatility * 0.2f;
                _wobble[i] = Mathf.Clamp(_wobble[i] * 0.93f + _drift[i], -MaxWobble, MaxWobble);
                _fair[i] = Mathf.Lerp(_fair[i], stock.basePrice, 0.0015f);
                float price = Mathf.Max(MinStockPrice, _fair[i] * (1f + _wobble[i]));
                stock.previousPrice = stock.currentPrice;
                stock.currentPrice = Mathf.Round(price * 100f) / 100f;
                Stocks[i] = stock;
                _range[i].Enqueue(stock.currentPrice);
                if (_range[i].Count > RangeSamples)
                {
                    _range[i].Dequeue();
                }
            }

            ServerRecalculateAllFirms();
            ServerCheckEarlyWinConditions();
        }

        /// <summary>A little the wrong way first, then all the way.</summary>
        private static float Progress(float seconds)
        {
            return seconds < HeadFakeSeconds
                ? -0.15f * Mathf.Sin(seconds / HeadFakeSeconds * Mathf.PI * 0.5f)
                : Mathf.Lerp(-0.15f, 1f, Mathf.SmoothStep(0f, 1f, (seconds - HeadFakeSeconds) / (MoveSeconds - HeadFakeSeconds)));
        }

        // ------------------------------------------------------------------
        // Tips, links and news
        // ------------------------------------------------------------------

        /// <summary>Whose turn it is to hear something secret. Random, but even over a day.</summary>
        private FirmId NextListener()
        {
            if (_turns.Count == 0)
            {
                _turns.AddRange(new[] { FirmId.FirmA, FirmId.FirmB, FirmId.FirmA, FirmId.FirmB });
            }

            int pick = Random.Range(0, _turns.Count);
            FirmId firm = _turns[pick];
            _turns.RemoveAt(pick);
            return firm;
        }

        [Server]
        public void ServerScheduleEvent()
        {
            if (Stocks.Count == 0)
            {
                return;
            }

            float roll = Random.value;
            EmailKind kind = roll < 0.55f ? EmailKind.Tip : roll < 0.80f ? EmailKind.Link : EmailKind.News;
            int stock = Random.Range(0, Stocks.Count);
            float size = Random.Range(minEventSwingPercent, maxEventSwingPercent);
            ServerAnnounceEvent(kind, stock, Random.value < 0.5f ? -size : size, NextListener());
            if (Random.value < ScamChance)
            {
                ServerSendScam(Random.value < 0.5f ? FirmId.FirmA : FirmId.FirmB);
            }
        }

        [Server]
        public int ServerAnnounceEvent(EmailKind kind, int stockIndex, float delta, FirmId listener)
        {
            StockState stock = Stocks[stockIndex];
            StockDefinition definition = stockDefinitions != null && stockIndex < stockDefinitions.Length ? stockDefinitions[stockIndex] : null;
            bool up = delta > 0f;
            _pendingEvents.Add(new PendingEvent
            {
                stock = stockIndex,
                delta = delta,
                wait = kind == EmailKind.News ? Random.Range(15f, 25f) : Random.Range(minTipLeadTime, maxTipLeadTime)
            });

            MarketEmail email = new MarketEmail
            {
                relatedTicker = stock.ticker,
                kind = kind,
                direction = (sbyte)(up ? 1 : -1)
            };
            switch (kind)
            {
                case EmailKind.News:
                    email.sender = "desk@streetnews.com";
                    email.subject = $"[NEWS] {stock.companyName} {(up ? "jumps on good news" : "in trouble")}";
                    email.body = string.Format(
                        up ? NewsUp[Random.Range(0, NewsUp.Length)] : NewsDown[Random.Range(0, NewsDown.Length)], stock.companyName, stock.ticker)
                        + " Everybody is reading this right now.";
                    ServerSendMail(email, FirmId.FirmA);
                    ServerSendMail(email, FirmId.FirmB);
                    break;
                case EmailKind.Link:
                    email.direction = 0;
                    email.sender = $"reports@{LegitDomain(stock.ticker)}";
                    email.link = $"{LegitDomain(stock.ticker)}/report";
                    email.subject = $"[REPORT] Private numbers from {stock.companyName}";
                    email.body = $"You asked about {stock.companyName} ({stock.ticker}). The full report is on our website. Please don't share the link.";
                    int id = ServerSendMail(email, listener);
                    _reports[id] = (delta, listener);
                    return id;
                default:
                    email.isInsiderTip = true;
                    email.sender = BuildLegitSender(stock.ticker);
                    email.subject = up ? $"[INSIDER] {stock.ticker} surge imminent" : $"[INSIDER] {stock.ticker} crash warning";
                    email.body = BuildTipBody(definition, stock, up);
                    return ServerSendMail(email, listener);
            }

            return 0;
        }

        /// <summary>A link that looks almost right. Nobody has to send these. They just arrive.</summary>
        [Server]
        public int ServerSendScam(FirmId firm)
        {
            StockState stock = Stocks[Random.Range(0, Stocks.Count)];
            string domain = ScamDomain(stock.ticker);
            _serverForgedEmailIds.Add(_nextEmailId);
            return ServerSendMail(
                new MarketEmail
                {
                    relatedTicker = stock.ticker,
                    kind = EmailKind.Link,
                    sender = $"reports@{domain}",
                    link = $"{domain}/rep0rt",
                    subject = $"[REPORT] Private numbers from {stock.companyName}",
                    body = $"You asked about {stock.companyName} ({stock.ticker}). The full report are on our website. Click fast, please don't share the link."
                },
                firm);
        }

        [Server]
        private int ServerSendMail(MarketEmail email, FirmId firm)
        {
            email.emailId = _nextEmailId++;
            email.targetFirm = firm;
            email.daySent = MatchLoopManager.Instance != null ? MatchLoopManager.Instance.currentDay : 1;
            email.timeSent = Time.time;
            ServerDeliverEmail(email);
            if (GameplaySfxManager.Instance != null)
            {
                GameplaySfxManager.Instance.RpcPlayEmailDing(firm);
            }

            return email.emailId;
        }

        [Server]
        private void ServerRunEvents(float dt)
        {
            for (int i = _pendingEvents.Count - 1; i >= 0; i--)
            {
                PendingEvent next = _pendingEvents[i];
                next.wait -= dt;
                if (next.wait > 0f)
                {
                    _pendingEvents[i] = next;
                    continue;
                }

                _pendingEvents.RemoveAt(i);
                _moves.Add(new PriceMove { stock = next.stock, delta = next.delta });
                StockState stock = Stocks[next.stock];
                stock.lastEventDeltaPercent = next.delta * 100f;
                Stocks[next.stock] = stock;
            }
        }

        /// <summary>Bots let people have first go at a link. After this they click it themselves, while the tip is still worth something.</summary>
        public const float LinkGraceSeconds = 30f;

        /// <summary>A fresh link that a person in the firm could still click.</summary>
        [Server]
        public static bool LeaveLinkForPeople(MarketEmail email)
        {
            return email.kind == EmailKind.Link && !email.linkOpened && Time.time - email.timeSent < LinkGraceSeconds
                && BotManager.Everyone.Any(p => p != null && !p.isBot && !p.isAway && p.firmId == email.targetFirm && p.role != FirmRole.Intern);
        }

        /// <summary>What a stock will do next, for somebody who overheard it.</summary>
        [Server]
        public bool ServerPeekNextMove(out string company, out bool up)
        {
            company = string.Empty;
            up = false;
            if (_pendingEvents.Count == 0)
            {
                return false;
            }

            PendingEvent next = _pendingEvents.OrderBy(e => e.wait).First();
            company = Stocks[next.stock].companyName;
            up = next.delta > 0f;
            return true;
        }

        /// <summary>Opening a link at a desk. A real one tells the whole firm what is coming. A fake one kills the computer.</summary>
        [Server]
        public bool ServerOpenLink(NetworkedPlayerController player, int emailId, DeskTerminalInteractable desk, out string feedback)
        {
            int index = _serverEmails.FindIndex(e => e.emailId == emailId);
            if (player == null || index < 0 || _serverEmails[index].kind != EmailKind.Link || _serverEmails[index].targetFirm != player.EffectiveFirm
                || player.role == FirmRole.Intern || desk == null)
            {
                feedback = "That link doesn't open.";
                return false;
            }

            MarketEmail email = _serverEmails[index];
            if (_serverForgedEmailIds.Contains(emailId))
            {
                email.linkOpened = true;
                email.openedBy = player.EffectiveDisplayName;
                email.isVerifiedByIT = true;
                email.verifiedResultIsForged = true;
                _serverEmails[index] = email;
                ServerPushEmail(email);
                desk.ServerBreak(DeskTrouble.Virus);
                MeetingManager.RecordFail(desk.ownerFirm, $"{player.EffectiveDisplayName} clicked a strange link. The computer screamed.");
                CaseFile.Note(player, "Opened a fake link", 2);
                PlayerTasks.Done(player, TaskId.MoleVirus);
                ServerRecordDrama($"{player.EffectiveDisplayName} got a virus from a fake report.");
                feedback = "VIRUS! Get IT to restart this computer.";
                return false;
            }

            if (!email.linkOpened && _reports.TryGetValue(emailId, out (float delta, FirmId firm) report))
            {
                bool up = report.delta > 0f;
                email.linkOpened = true;
                email.openedBy = player.EffectiveDisplayName;
                email.direction = (sbyte)(up ? 1 : -1);
                email.body += $"\n\nREPORT: {email.relatedTicker} is about to {(up ? "SURGE" : "CRASH")}. Nobody else has seen this.";
                _serverEmails[index] = email;
                ServerPushEmail(email);
            }

            PlayerTasks.Done(player, TaskId.OpenReport);
            feedback = $"Real report. {email.relatedTicker} is about to {(email.direction > 0 ? "surge" : "crash")}!";
            return true;
        }

        private static string LegitDomain(string ticker) => $"{(string.IsNullOrEmpty(ticker) ? "market" : ticker.ToLowerInvariant())}-wire.com";

        private static string ScamDomain(string ticker)
        {
            return ticker switch
            {
                "BEAN" => "bean-w1re.com",
                "ASBS" => "asbs-wire.co",
                "HONK" => "h0nk-wire.com",
                "MEAT" => "meat-wlre.com",
                "BOOM" => "boom-wire.biz",
                _ => "market-w1re.biz"
            };
        }

        private static readonly string[] NewsUp =
        {
            "{0} ({1}) beat every forecast this quarter.", "A celebrity was seen enjoying {0} ({1}).", "{0} ({1}) won a large government contract.", "Analysts call {0} ({1}) \"fine, actually\"."
        };

        private static readonly string[] NewsDown =
        {
            "{0} ({1}) is being investigated.", "The boss of {0} ({1}) has left the country.", "{0} ({1}) recalled everything it ever made.", "A viral video shows what {0} ({1}) really does."
        };

        // ------------------------------------------------------------------
        // Trading skill: who bought what, and how well they timed it
        // ------------------------------------------------------------------

        [Server]
        private string ServerNoteBuy(NetworkedPlayerController player, int stock, int shares, float price)
        {
            (uint, int) key = (player.netId, stock);
            _lots.TryGetValue(key, out (int shares, float cost) lot);
            lot = (lot.shares + shares, lot.cost + shares * price);
            _lots[key] = lot;
            ServerSendLot(player, stock, lot);
            return ServerTimingBonus(player, stock, price, buying: true, shares * price);
        }

        [Server]
        private string ServerNoteSell(NetworkedPlayerController player, int stock, int shares, float price)
        {
            (uint, int) key = (player.netId, stock);
            if (!_lots.TryGetValue(key, out (int shares, float cost) lot) || lot.shares <= 0)
            {
                return ServerTimingBonus(player, stock, price, buying: false, shares * price);
            }

            int own = Mathf.Min(shares, lot.shares);
            float average = lot.cost / lot.shares;
            float profit = (price - average) * own;
            lot = (lot.shares - own, lot.cost - average * own);
            _lots[key] = lot;
            ServerSendLot(player, stock, lot);
            string note = string.Empty;
            if (profit <= -SuspiciousLoss)
            {
                CaseFile.Note(player, $"Lost ${-profit:N0} on {Stocks[stock].ticker}", 1);
                PlayerTasks.Done(player, TaskId.MoleLoseMoney);
            }

            if (profit >= 1f)
            {
                int cut = Mathf.CeilToInt(profit * Commission);
                player.careerEarnings += cut;
                PlayerTasks.Done(player, TaskId.SellProfit);
                note = $" Profit ${profit:N0}, you keep ${cut:N0}.";
            }

            return note + ServerTimingBonus(player, stock, price, buying: false, shares * price);
        }

        /// <summary>A small personal reward for buying near the bottom or selling near the top of the last 50 seconds.</summary>
        [Server]
        private string ServerTimingBonus(NetworkedPlayerController player, int stock, float price, bool buying, float amount)
        {
            if (stock >= _range.Count || _range[stock].Count < 15 || amount < 900f)
            {
                return string.Empty;
            }

            float low = Mathf.Min(_range[stock].ToArray());
            float high = Mathf.Max(_range[stock].ToArray());
            float place = (price - low) / Mathf.Max(0.01f, high - low);
            if (high / low < 1.04f || (buying ? place > 0.2f : place < 0.8f)
                || (_nextTimingBonus.TryGetValue(player.netId, out double ready) && NetworkTime.time < ready))
            {
                return string.Empty;
            }

            _nextTimingBonus[player.netId] = NetworkTime.time + TimingCooldown;
            player.careerEarnings += TimingBonus;
            if (buying)
            {
                PlayerTasks.Done(player, TaskId.BuyTheDip);
            }

            return buying ? $" BOUGHT THE DIP! +${TimingBonus}" : $" SOLD THE TOP! +${TimingBonus}";
        }

        [Server]
        private void ServerSendLot(NetworkedPlayerController player, int stock, (int shares, float cost) lot)
        {
            if (player.connectionToClient != null)
            {
                TargetLot(player.connectionToClient, stock, lot.shares, lot.shares > 0 ? lot.cost / lot.shares : 0f);
            }
        }

        // ------------------------------------------------------------------
        // Charts. Every client builds its own from the prices it receives.
        // ------------------------------------------------------------------

        private readonly List<List<Candle>> _charts = new List<List<Candle>>();
        private readonly Dictionary<int, (int shares, float average)> _myLots = new Dictionary<int, (int, float)>();
        private float _candleEnds;

        public IReadOnlyList<Candle> ChartOf(int stock) => stock >= 0 && stock < _charts.Count ? _charts[stock] : (IReadOnlyList<Candle>)System.Array.Empty<Candle>();

        /// <summary>What the local player bought themselves, and at what average price.</summary>
        public (int shares, float average) MyLot(int stock) => _myLots.TryGetValue(stock, out (int shares, float average) lot) ? lot : (0, 0f);

        private void LateUpdate()
        {
            MatchLoopManager match = MatchLoopManager.Instance;
            if (!NetworkClient.active || match == null || match.currentPhase != MatchPhase.Workday || Stocks.Count == 0)
            {
                return;
            }

            bool fresh = Time.time >= _candleEnds;
            if (fresh)
            {
                _candleEnds = Time.time + CandleSeconds;
            }

            while (_charts.Count < Stocks.Count)
            {
                _charts.Add(new List<Candle>());
            }

            for (int i = 0; i < Stocks.Count; i++)
            {
                List<Candle> chart = _charts[i];
                float price = Stocks[i].currentPrice;
                if (fresh || chart.Count == 0)
                {
                    float open = chart.Count > 0 ? chart[chart.Count - 1].close : price;
                    chart.Add(new Candle { open = open, high = Mathf.Max(open, price), low = Mathf.Min(open, price), close = price });
                    if (chart.Count > MaxCandles)
                    {
                        chart.RemoveAt(0);
                    }

                    continue;
                }

                Candle candle = chart[chart.Count - 1];
                candle.close = price;
                candle.high = Mathf.Max(candle.high, price);
                candle.low = Mathf.Min(candle.low, price);
                chart[chart.Count - 1] = candle;
            }
        }

        [ClientRpc]
        private void RpcClearCharts()
        {
            _charts.Clear();
            _myLots.Clear();
        }

        [TargetRpc]
        private void TargetLot(NetworkConnectionToClient target, int stock, int shares, float average)
        {
            _myLots[stock] = (shares, average);
        }
    }
}
