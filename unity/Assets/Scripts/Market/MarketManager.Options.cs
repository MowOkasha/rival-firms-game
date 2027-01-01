using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Call and put options: bets made with borrowed money. Right, and the price move pays out several times over.
    /// Wrong or flat, and the whole stake is lost, even if that puts the firm in debt.
    /// </summary>
    public partial class MarketManager
    {
        public const float OptionSeconds = 90f;
        public const float OptionLeverage = 5f;

        /// <summary>A bet never pays back more than this many times the stake, so one lucky call can't end the match.</summary>
        public const float OptionMaxReturn = 2.5f;
        public const int MaxOpenBets = 2;
        public const float BossOptionMaxStake = 25000f;
        public const float FirmOptionLimit = 40000f;

        /// <summary>The bank stops lending when losing every open bet would leave a firm deeper in debt than this.</summary>
        public const float DebtLimit = 30000f;
        private const float OptionHeadlineProfit = 10000f;
        private const float LastBetsSeconds = 15f;

        public readonly SyncList<OptionBet> OptionBets = new SyncList<OptionBet>();
        private int _nextBetId = 1;

        public static string Money(float amount) => amount < 0f ? $"-${-amount:N0}" : $"${amount:N0}";

        public float OpenStakes(FirmId firm)
        {
            float total = 0f;
            foreach (OptionBet bet in OptionBets)
            {
                total += bet.firmId == firm ? bet.stake : 0f;
            }

            return total;
        }

        [Server]
        public bool ServerPlaceOption(NetworkedPlayerController player, int stockIndex, OptionKind kind, float stake, out string feedback)
        {
            MatchLoopManager match = MatchLoopManager.Instance;
            if (player == null || (kind != OptionKind.Call && kind != OptionKind.Put) || stockIndex < 0 || stockIndex >= Stocks.Count)
            {
                feedback = "Invalid bet.";
                return false;
            }

            if (match == null || match.currentPhase != MatchPhase.Workday)
            {
                feedback = "Market is closed. Bets can only be made during the Workday.";
                return false;
            }

            if (match.phaseTimeRemaining < LastBetsSeconds)
            {
                feedback = "Too late for new bets today.";
                return false;
            }

            if (player.role != FirmRole.Boss)
            {
                feedback = "Only the Boss can bet borrowed money.";
                return false;
            }

            if (float.IsNaN(stake) || stake < 1f || stake > BossOptionMaxStake)
            {
                feedback = $"The limit is ${BossOptionMaxStake:N0} per bet.";
                return false;
            }

            FirmId firm = player.firmId;
            int firmIndex = GetFirmIndex(firm);
            if (firmIndex < 0 || firmIndex >= FirmFinances.Count)
            {
                feedback = "You don't work for a firm.";
                return false;
            }

            int already = 0;
            foreach (OptionBet open in OptionBets)
            {
                already += open.firmId == firm ? 1 : 0;
            }

            if (already >= MaxOpenBets)
            {
                feedback = $"{MaxOpenBets} bets at a time. Wait for one to close.";
                return false;
            }

            float openStakes = OpenStakes(firm);
            if (openStakes + stake > FirmOptionLimit)
            {
                feedback = $"The firm already has ${openStakes:N0} riding on bets. The limit is ${FirmOptionLimit:N0}.";
                return false;
            }

            if (FirmFinances[firmIndex].liquidCash - openStakes - stake < -DebtLimit)
            {
                feedback = "The bank won't lend us any more. Sell some stocks first.";
                return false;
            }

            StockState stock = Stocks[stockIndex];
            string owner = player.displayName;
            owner = string.IsNullOrEmpty(owner) ? "Employee" : owner;
            OptionBets.Add(new OptionBet
            {
                betId = _nextBetId++,
                recordId = _nextTradeRecordId,
                firmId = firm,
                ownerNetId = player.netId,
                ownerName = owner,
                stockIndex = stockIndex,
                ticker = stock.ticker,
                kind = kind,
                stake = stake,
                startPrice = stock.currentPrice,
                closesAtClock = Mathf.Max(0f, match.phaseTimeRemaining - OptionSeconds)
            });
            TradeLog.Add(new TradeRecord
            {
                recordId = _nextTradeRecordId++,
                firmId = firm,
                playerName = owner,
                ticker = stock.ticker,
                isBuy = true,
                dollarAmount = stake,
                dayNumber = match.currentDay,
                isMegaBet = true,
                option = kind
            });

            feedback = $"{(kind == OptionKind.Call ? "CALL" : "PUT")} placed: ${stake:N0} that {stock.ticker} goes {(kind == OptionKind.Call ? "UP" : "DOWN")}.";
            if (GameplaySfxManager.Instance != null)
            {
                GameplaySfxManager.Instance.RpcPlayTradeChime(firm, true);
            }

            PlayerTasks.Done(player, TaskId.PlaceBet);
            return true;
        }

        /// <summary>Take the money and run, as long as there is any.</summary>
        [Server]
        public bool ServerCashOutOption(NetworkedPlayerController player, int betId, out string feedback)
        {
            int index = OptionBets.FindIndex(b => b.betId == betId);
            if (player == null || index < 0)
            {
                feedback = "That bet has already closed.";
                return false;
            }

            OptionBet bet = OptionBets[index];
            if (bet.firmId != player.firmId || player.role != FirmRole.Boss)
            {
                feedback = "Only your firm's Boss can do that.";
                return false;
            }

            if (bet.ValueAt(Stocks[bet.stockIndex].currentPrice) < 1f)
            {
                feedback = "It's worth nothing right now. Wait for the price to move.";
                return false;
            }

            feedback = $"Cashed out {bet.ticker}: {ServerCloseOption(index)}.";
            return true;
        }

        [Server]
        private void ServerCloseDueOptions(float clock)
        {
            for (int i = OptionBets.Count - 1; i >= 0; i--)
            {
                // Closing a bet can bankrupt a firm, which ends the match and clears the list.
                if (i < OptionBets.Count && clock <= OptionBets[i].closesAtClock)
                {
                    ServerCloseOption(i);
                }
            }
        }

        /// <summary>The closing bell settles everything still open.</summary>
        [Server]
        public void ServerCloseAllOptions()
        {
            ServerCloseDueOptions(-1f);
        }

        [Server]
        private string ServerCloseOption(int index)
        {
            OptionBet bet = OptionBets[index];
            OptionBets.RemoveAt(index);
            float profit = Mathf.Round(bet.ProfitAt(Stocks[bet.stockIndex].currentPrice));
            int firmIndex = GetFirmIndex(bet.firmId);
            FirmFinanceState finance = FirmFinances[firmIndex];
            finance.liquidCash += profit;
            RecalculateFirmTotals(ref finance);
            FirmFinances[firmIndex] = finance;

            int record = TradeLog.FindIndex(t => t.recordId == bet.recordId);
            if (record >= 0)
            {
                TradeRecord trade = TradeLog[record];
                trade.optionClosed = true;
                trade.optionProfit = profit;
                TradeLog[record] = trade;
            }

            string kind = bet.kind == OptionKind.Call ? "CALL" : "PUT";
            string result = profit >= 0f ? $"won ${profit:N0}" : $"lost ${-profit:N0}";
            foreach (NetworkIdentity identity in NetworkServer.spawned.Values)
            {
                if (identity != null && identity.connectionToClient != null
                    && identity.TryGetComponent(out NetworkedPlayerController colleague) && colleague.firmId == bet.firmId)
                {
                    colleague.TargetTradeFeedback(identity.connectionToClient, profit >= 0f, $"{bet.ownerName}'s {bet.ticker} {kind} {result}!");
                }
            }

            if (Mathf.Abs(profit) >= OptionHeadlineProfit)
            {
                RpcAnnounceHeadline($"{FirmNames.GetUpper(bet.firmId)} {(profit > 0f ? "WON" : "LOST")} ${Mathf.Abs(profit):N0} BETTING ON {bet.ticker}!");
            }

            ServerCheckEarlyWinConditions();
            return result;
        }
    }
}
