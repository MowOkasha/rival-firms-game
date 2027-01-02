using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>Stage 1: everyday office work, daily tasks and keeping the lights on.</summary>
    public partial class BotBrain
    {
        private readonly List<MarketEmail> _inbox = new List<MarketEmail>();
        private readonly HashSet<int> _read = new HashSet<int>();
        private readonly HashSet<int> _distrusted = new HashSet<int>();
        private readonly HashSet<int> _acted = new HashSet<int>();
        private readonly Dictionary<string, float> _paid = new Dictionary<string, float>();
        private readonly HashSet<TaskId> _skippedTasks = new HashSet<TaskId>();
        private PlayerTasks _tasks;
        private float _nextChat;
        private int _madeToday;

        private bool IsIT => HackSessionController.ActsAsIT(Me);

        private bool PowerOn => Systems == null || !Systems.IsPowerCut(Mine);

        private void AddWork()
        {
            _tasks = GetComponent<PlayerTasks>();

            Add("Fix the power", ActionKind.Fix,
                () => DuringWork && !PowerOn ? (IsMole ? 12f : Job == FirmRole.Intern ? 95f : Job == FirmRole.ITHacker ? 90f : 75f) - (MatesAlready("Fix the power") ? 35f : 0f) : 0f,
                FixPower, 1f, () => StationOf<BreakerPanelInteractable>(Mine).transform.position);

            Add("Put out the fire", ActionKind.Fix,
                () => DuringWork && BurningThing() != null ? (IsMole ? 10f : Job == FirmRole.Intern ? 95f : 80f) - (MatesAlready("Put out the fire") ? 35f : 0f) : 0f,
                PutOutFire, 1f, () => BurningThing()?.transform.position);

            Add("Fix a computer", ActionKind.Fix,
                () => DuringWork && BrokenDesk() != null && !IsMole ? (IsIT ? 82f : 52f) - (MatesAlready("Fix a computer") ? 40f : 0f) : 0f,
                FixComputer, 2f, () => BrokenDesk()?.transform.position);

            Add("Trade on a tip", ActionKind.Work, () =>
            {
                if (!CanTrade() || !TryGetTip(out _, out _, out _))
                {
                    return 0f;
                }

                return Job == FirmRole.Boss ? 60f : Job == FirmRole.ITHacker ? 50f : 70f;
            }, TradeOnTip, 2f, () => MyDesk()?.transform.position);

            Add("Trade without a tip", ActionKind.Work,
                () => Job != FirmRole.Boss && CanTrade() && TryPickQuietTrade(out _, out _) ? (Job == FirmRole.ITHacker ? 30f : 40f) : 0f,
                TradeQuietly, 16f, () => MyDesk()?.transform.position);

            Add("Read email", ActionKind.Work,
                () => DuringWork && PowerOn && Job != FirmRole.Intern && HasUnreadMail() ? 50f : 0f,
                ReadEmail, 4f, () => MyDesk()?.transform.position);

            Add("Scan emails", ActionKind.Work,
                () => DuringWork && PowerOn && IsIT && UnscannedMail().Any() ? (IsMole ? 15f : 65f) : 0f,
                ScanEmails, 3f, () => StationOf<ServerTerminalInteractable>(Mine).transform.position);

            Add("Watch the cameras", ActionKind.Work,
                () => DuringWork && PowerOn && Job == FirmRole.ITHacker ? 40f : 0f,
                WatchCameras, 32f, () => StationOf<SecurityMonitorInteractable>(Mine).transform.position);

            Add("Daily task", ActionKind.Work, () => DuringWork && NextTask() != TaskId.None ? 45f : 0f, DoTask, 2f);

            Add("Patrol", ActionKind.Work, () => DuringWork && Job == FirmRole.Intern ? 40f : 0f, Patrol, 2f);

            _coffee = Add("Get a coffee", ActionKind.Idle,
                () => DuringWork && Hand == ItemType.None && Burning<BreakroomFireInteractable>() == null ? 20f : 0f,
                GetCoffee, 75f, () => StationOf<CoffeeMachineInteractable>(Mine).transform.position);

            Add("Drink up", ActionKind.Idle, () => DuringWork && Hand == ItemType.CoffeeCup && IntruderInView() == null ? 48f : 0f, DrinkUp, 6f);

            Add("Wander and chat", ActionKind.Idle, () => 14f, Wander, 7f);
        }

        private void ResetWork()
        {
            _read.Clear();
            _distrusted.Clear();
            _acted.Clear();
            _paid.Clear();
            _skippedTasks.Clear();
        }

        private void NewDay()
        {
            _startWorkAt = Match.currentDay <= 1 ? Now + SpawnSpots.IntroSeconds - 1.5f : 0f;
            _skippedTasks.Clear();
            _madeToday = 0;
            NewDayOfBreakIns();
            _nextDirty = Now + Random.Range(25f, 60f);
            foreach (BotAction action in _actions)
            {
                action.ReadyAt = Now + Random.value * 3f;
            }
        }

        // ------------------------------------------------------------------
        // Repairs
        // ------------------------------------------------------------------

        private IEnumerator FixPower()
        {
            yield return Body.Use(StationOf<BreakerPanelInteractable>(Mine), hurry: true);
            // With the lights back on there is nothing left to do, whoever did it.
            _ok = PowerOn;
        }

        private DeskTerminalInteractable BrokenDesk()
        {
            return DeskTerminalInteractable.All
                .Where(d => d.ownerFirm == Mine && (d.trouble == DeskTrouble.Burnt || (d.trouble == DeskTrouble.Virus && IsIT)))
                .OrderBy(d => (d.transform.position - Body.Position).sqrMagnitude).FirstOrDefault();
        }

        private IEnumerator FixComputer()
        {
            DeskTerminalInteractable desk = BrokenDesk();
            if (desk != null)
            {
                yield return Body.Use(desk);
                _ok = desk.trouble == DeskTrouble.None;
            }
        }

        private static T Burning<T>(FirmId firm) where T : Component
        {
            T thing = StationOf<T>(firm);
            bool lit = thing is BreakroomFireInteractable kitchen ? kitchen.isOnFire : thing is PrinterInteractable printer && printer.isOnFire;
            return lit ? thing : null;
        }

        private T Burning<T>() where T : Component => Burning<T>(Mine);

        private Component BurningThing() => Systems != null ? Systems.FireIn(Mine) : null;

        private IEnumerator PutOutFire()
        {
            if (Hand != ItemType.FireExtinguisher)
            {
                WorldPickupItem bottle = NearestPickup(i => i == ItemType.FireExtinguisher, Mine) ?? NearestPickup(i => i == ItemType.FireExtinguisher, FirmId.None);
                if (bottle == null)
                {
                    yield break;
                }

                EmptyHand();
                yield return Body.Use(bottle, hurry: true, pause: 0.15f);
            }

            Component fire = BurningThing();
            if (fire == null || Hand != ItemType.FireExtinguisher)
            {
                _ok = fire == null;
                yield break;
            }

            yield return Body.GoTo(BotNav.StandPoint(fire), 0.8f, true);
            if (!Body.Arrived || fire == null)
            {
                yield break;
            }

            PlayerGadgets gadgets = GetComponent<PlayerGadgets>();
            Vector3 flames = ((IBurnable)fire).FirePoint;
            yield return Body.Face(flames);
            Body.LookAt(flames);
            yield return 0.2f;
            gadgets.ServerSpray(true);
            float giveUp = Now + 3.5f;
            while (((IBurnable)fire).IsBurning && Now < giveUp)
            {
                yield return 0.1f;
            }

            gadgets.ServerSpray(false);
            if (((IBurnable)fire).IsBurning)
            {
                ((IBurnable)fire).ServerPutOut(Me);
            }

            _ok = BurningThing() == null;
            yield return 0.5f;
            EmptyHand();
        }

        // ------------------------------------------------------------------
        // Trading
        // ------------------------------------------------------------------

        private float Cash => Market != null ? Market.GetFirmFinance(Mine).liquidCash : 0f;

        private bool CanTrade() => DuringWork && PowerOn && Market != null && Job != FirmRole.Intern;

        /// <summary>The Boss has their own desk. Everyone else takes the nearest free one and sticks with it.</summary>
        private DeskTerminalInteractable MyDesk()
        {
            if (Job == FirmRole.Boss)
            {
                DeskTerminalInteractable own = DesksOf(Mine, boss: true).FirstOrDefault(d => d.trouble == DeskTrouble.None);
                if (own != null)
                {
                    return own;
                }
            }

            if (_desk == null || BotSenses.RoomOf(_desk.transform.position) != Mine || SeatTaken(_desk) || _desk.trouble != DeskTrouble.None)
            {
                _desk = DesksOf(Mine, boss: false).Where(d => !SeatTaken(d) && d.trouble == DeskTrouble.None).OrderBy(d => BotManager.Instance.Brains.Count(b => b != this && b._desk == d))
                    .ThenBy(d => (d.transform.position - Body.Position).sqrMagnitude).FirstOrDefault();
            }

            return _desk;
        }

        private DeskTerminalInteractable _desk;

        private bool SeatTaken(Component desk)
        {
            Transform seat = BotNav.SeatOf(desk);
            return seat != null && Body.SomeoneIsIn(seat.position);
        }

        private IEnumerator SitAtMyDesk()
        {
            DeskTerminalInteractable desk = MyDesk();
            if (desk == null)
            {
                Body.Stop();
                yield break;
            }

            yield return Body.Sit(desk);
            _seated = Body.Arrived && Body.IsSitting;
        }

        private bool _seated;

        private bool IsMine(MarketEmail email) => email.targetFirm == Mine;

        private bool HasUnreadMail()
        {
            Market.ServerReadInbox(Me, _inbox);
            return _inbox.Any(e => IsMine(e) && !_read.Contains(e.emailId) && !MarketManager.LeaveLinkForPeople(e));
        }

        private IEnumerator ReadEmail()
        {
            _seated = false;
            yield return SitAtMyDesk();
            if (!_seated)
            {
                yield break;
            }

            PlayerTasks.Done(Me, TaskId.ReadEmail);
            yield return Random.Range(1f, 2f);
            Market.ServerReadInbox(Me, _inbox);
            foreach (MarketEmail email in _inbox.Where(e => IsMine(e) && !_read.Contains(e.emailId) && !MarketManager.LeaveLinkForPeople(e)).ToList())
            {
                yield return 0.5f + _skill.Reaction;
                _read.Add(email.emailId);
                if (MarketManager.SenderLooksOdd(email) && !email.isVerifiedByIT && Random.value < _skill.SpotFake)
                {
                    _distrusted.Add(email.emailId);
                    if (!IsMole)
                    {
                        Market.ServerFlagEmailForIT(Me, email.emailId);
                        if (AnyoneToTell())
                        {
                            Say(string.Format(BotLines.Pick(BotLines.FakeTip), email.relatedTicker));
                        }
                    }
                }
                else if (email.kind == EmailKind.Link && !email.linkOpened)
                {
                    // Looks fine to them. That doesn't mean it is.
                    Market.ServerOpenLink(Me, email.emailId, DeskTerminalInteractable.DeskOf(Me), out _);
                    if (MarketManager.SenderLooksOdd(email))
                    {
                        Say(BotLines.Pick("Why is my screen red?", "I won a prize! Wait. No.", "IT? IT! I did something."));
                        yield break;
                    }
                }
                else if (_tasks != null && WantsTask(TaskId.FlagEmail))
                {
                    Market.ServerFlagEmailForIT(Me, email.emailId);
                }
            }

            _ok = true;
        }

        /// <summary>The freshest email it has read, believes, and hasn't acted on.</summary>
        private bool TryGetTip(out MarketEmail tip, out bool up, out int stock)
        {
            tip = default;
            up = false;
            stock = -1;
            if (Market == null)
            {
                return false;
            }

            Market.ServerReadInbox(Me, _inbox);
            for (int i = _inbox.Count - 1; i >= 0; i--)
            {
                MarketEmail email = _inbox[i];
                if (email.direction == 0 || !_read.Contains(email.emailId) || _acted.Contains(email.emailId) || Now - email.timeSent > 55f)
                {
                    continue;
                }

                if (_distrusted.Contains(email.emailId) || (email.isVerifiedByIT && email.verifiedResultIsForged))
                {
                    continue;
                }

                up = email.direction > 0;
                stock = Market.GetStockIndex(email.relatedTicker);
                if (stock < 0 || (!CanTradeStock(stock, up) && !CanBet()))
                {
                    continue;
                }

                tip = email;
                return true;
            }

            return false;
        }

        private bool CanTradeStock(int stock, bool up)
        {
            return Job != FirmRole.Boss && (up ? Cash >= (Match.phaseTimeRemaining < 70f ? 9000f : 1500f) : Market.GetFirmFinance(Mine).GetShares(stock) > 0);
        }

        /// <summary>Only a Boss can. Bots stop borrowing well before the bank stops them.</summary>
        private bool CanBet()
        {
            return Job == FirmRole.Boss && Match.phaseTimeRemaining > 60f && Cash > -8000f && Market.OpenStakes(Mine) <= 0f;
        }

        private bool Bet(int stock, bool up, float stake)
        {
            return CanBet() && Market.ServerPlaceOption(Me, stock, up ? OptionKind.Call : OptionKind.Put, stake, out _);
        }

        private IEnumerator TradeOnTip()
        {
            _seated = false;
            yield return SitAtMyDesk();
            if (!_seated || !TryGetTip(out MarketEmail tip, out bool up, out int stock))
            {
                yield break;
            }

            yield return _skill.Reaction + Random.Range(0.4f, 1f);
            _acted.Add(tip.emailId);
            string ticker = Market.Stocks[stock].ticker;
            if (Job != FirmRole.ITHacker && AnyoneToTell() && Random.value < 0.5f)
            {
                Say(string.Format(BotLines.Pick(up ? BotLines.BuyTip : BotLines.SellTip), ticker));
                _hands.ServerPerformEmote(up ? HandEmoteType.NyseBuy : HandEmoteType.NyseSell);
            }

            if (Job == FirmRole.Boss)
            {
                // The surer the tip, the bigger the hole it can dig.
                _ok = Bet(stock, up, tip.isVerifiedByIT || Persona == Persona.Hothead ? MarketManager.BossOptionMaxStake : Random.value < 0.5f ? 15000f : 5000f);
                if (_ok)
                {
                    Say(BotLines.Pick("All in!", "Nobody tell the accountant.", "Fortune favours the loud!"));
                }

                yield break;
            }

            _ok = CanTradeStock(stock, up)
                && Trade(stock, up, up ? Mathf.Min(MarketManager.AnalystMaxTradeAmount, Cash * 0.5f) : MarketManager.AnalystMaxTradeAmount);
        }

        private bool Trade(int stock, bool buy, float dollars)
        {
            bool done = Market.ServerExecuteTrade(Me, stock, buy, dollars, out _);
            if (done)
            {
                _madeToday++;
                if (buy)
                {
                    _paid[Market.Stocks[stock].ticker] = Market.Stocks[stock].currentPrice;
                }
            }

            return done;
        }

        /// <summary>Cash in winners, raise money when broke, otherwise buy whatever looks cheap.</summary>
        private bool TryPickQuietTrade(out int stock, out bool buy)
        {
            FirmFinanceState books = Market.GetFirmFinance(Mine);
            stock = -1;
            buy = false;
            float best = 1.08f;
            // Crime costs money, so the till shouldn't be empty when the meeting starts.
            bool closing = Match.phaseTimeRemaining < 70f;
            float needed = closing ? 9000f : 3000f;
            for (int i = 0; i < Market.Stocks.Count; i++)
            {
                StockState s = Market.Stocks[i];
                float gain = s.currentPrice / Mathf.Max(0.01f, _paid.TryGetValue(s.ticker, out float paid) ? paid : s.basePrice);
                if (books.GetShares(i) > 0 && (gain > best || (books.liquidCash < needed && stock < 0)))
                {
                    stock = i;
                    best = Mathf.Max(best, gain);
                }
            }

            if (stock >= 0)
            {
                return true;
            }

            if (closing || books.liquidCash < 9000f)
            {
                return false;
            }

            buy = true;
            float cheapest = float.MaxValue;
            for (int i = 0; i < Market.Stocks.Count; i++)
            {
                float value = Market.Stocks[i].currentPrice / Mathf.Max(0.01f, Market.Stocks[i].basePrice) + Random.value * 0.15f;
                if (value < cheapest)
                {
                    cheapest = value;
                    stock = i;
                }
            }

            return stock >= 0;
        }

        private IEnumerator TradeQuietly()
        {
            _seated = false;
            yield return SitAtMyDesk();
            if (!_seated)
            {
                yield break;
            }

            yield return Random.Range(1.5f, 4f);
            _ok = CanTrade() && TryPickQuietTrade(out int stock, out bool buy) && Trade(stock, buy, Random.Range(2000f, 5000f));
        }

        // ------------------------------------------------------------------
        // IT
        // ------------------------------------------------------------------

        private IEnumerable<MarketEmail> UnscannedMail()
        {
            Market.ServerReadInbox(Me, _inbox);
            return _inbox.Where(e => IsMine(e) && (e.isInsiderTip || e.kind == EmailKind.Link) && !e.isVerifiedByIT && Now - e.timeSent < 50f
                && (e.isFlaggedForIT || !MarketManager.LeaveLinkForPeople(e)));
        }

        private IEnumerator ScanEmails()
        {
            ServerTerminalInteractable terminal = StationOf<ServerTerminalInteractable>(Mine);
            yield return Body.Sit(terminal);
            if (!Body.Arrived)
            {
                yield break;
            }

            PlayerTasks.Done(Me, TaskId.UseServerTerminal);
            foreach (MarketEmail email in UnscannedMail().OrderByDescending(e => e.isFlaggedForIT).ThenByDescending(e => e.timeSent).ToList())
            {
                yield return 1.2f + _skill.Reaction;
                _read.Add(email.emailId);
                _ok |= Market.ServerVerifyEmailByIT(Me, email.emailId, out _);
            }
        }

        private IEnumerator WatchCameras()
        {
            SecurityMonitorInteractable screens = StationOf<SecurityMonitorInteractable>(Mine);
            yield return Body.Sit(screens);
            if (!Body.Arrived)
            {
                yield break;
            }

            PlayerTasks.Done(Me, TaskId.CheckCameras);
            float end = Now + Random.Range(5f, 9f);
            while (Now < end && PowerOn)
            {
                yield return 1f + _skill.Reaction;
                Senses.CheckCameras();
            }

            _ok = true;
        }

        // ------------------------------------------------------------------
        // Daily tasks
        // ------------------------------------------------------------------

        private bool WantsTask(TaskId task)
        {
            for (int i = 0; i < _tasks.Count; i++)
            {
                if (_tasks.TaskAt(i) == task && !_tasks.IsDone(i))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The first task left that isn't already covered by doing the job.</summary>
        private TaskId NextTask()
        {
            if (_tasks == null)
            {
                return TaskId.None;
            }

            for (int i = 0; i < _tasks.Count; i++)
            {
                TaskId task = _tasks.TaskAt(i);
                if (_tasks.IsDone(i) || _skippedTasks.Contains(task))
                {
                    continue;
                }

                switch (task)
                {
                    case TaskId.DrinkCoffee when !CarryingGear:
                    case TaskId.PointAtSomething:
                    case TaskId.CloseBlinds:
                    case TaskId.Dance:
                    case TaskId.ThumbsUp:
                    case TaskId.GreetReception:
                    case TaskId.MoleOpenDoor when LockedBackDoor(Mine) != null:
                    case TaskId.CafeCoffee when !CarryingGear:
                    case TaskId.UseVending when Me.careerEarnings >= 500 && Hand == ItemType.None:
                        return task;
                    case TaskId.CheckCameras when PowerOn && Job != FirmRole.ITHacker:
                    case TaskId.UseServerTerminal when PowerOn:
                    case TaskId.ReadEmail when PowerOn:
                        return task;
                    case TaskId.ThrowSomething when !CarryingGear && ThrowTarget() != null:
                        return task;
                }
            }

            return TaskId.None;
        }

        private IEnumerator DoTask()
        {
            TaskId task = NextTask();
            switch (task)
            {
                case TaskId.DrinkCoffee:
                    yield return GetCoffee();
                    break;
                case TaskId.PointAtSomething:
                    Sighting someone = Senses.Visible.FirstOrDefault();
                    Vector3 at = someone != null ? someone.Who.HeadTransform.position : Body.Eye + transform.forward * 6f;
                    yield return Body.Face(at);
                    _hands.ServerPointAt(at);
                    yield return 1.6f;
                    break;
                case TaskId.Dance:
                case TaskId.ThumbsUp:
                    Body.StandUp();
                    _hands.ServerPerformEmote(task == TaskId.Dance ? HandEmoteType.Dance : HandEmoteType.ThumbsUp);
                    yield return 2f;
                    break;
                case TaskId.MoleOpenDoor:
                    yield return OpenBackDoor();
                    break;
                case TaskId.GreetReception:
                    yield return Body.Use(ReceptionOf(Mine));
                    break;
                case TaskId.CafeCoffee:
                    EmptyHand();
                    yield return Body.Use(Office.All<CoffeeMachineInteractable>().FirstOrDefault(m => m.ownerFirm == FirmId.None));
                    break;
                case TaskId.UseVending:
                    yield return Body.Use(ToolShelfItem.All.Where(t => t.IsPersonal && t.item == ItemType.Cigarettes && t.left > 0).OrderBy(t => (t.transform.position - Body.Position).sqrMagnitude).FirstOrDefault());
                    break;
                case TaskId.CloseBlinds:
                    BossBlinds blinds = StationOf<BossBlinds>(Mine);
                    yield return Body.Use(blinds);
                    break;
                case TaskId.CheckCameras:
                    yield return WatchCameras();
                    break;
                case TaskId.UseServerTerminal:
                    yield return Body.Sit(StationOf<ServerTerminalInteractable>(Mine));
                    if (Body.Arrived)
                    {
                        PlayerTasks.Done(Me, TaskId.UseServerTerminal);
                        yield return 2f;
                    }

                    break;
                case TaskId.ReadEmail:
                    yield return ReadEmail();
                    break;
                case TaskId.ThrowSomething:
                    yield return PlayfulThrow();
                    break;
            }

            _ok = task != TaskId.None && !WantsTask(task);
            if (!_ok)
            {
                _skippedTasks.Add(task);
            }
        }

        private BotAction _coffee;

        private IEnumerator PourCoffee()
        {
            EmptyHand();
            yield return Body.Use(StationOf<CoffeeMachineInteractable>(Mine));
            if (Hand == ItemType.CoffeeCup)
            {
                // One is enough for a while, even if something more important comes up before it is finished.
                _coffee.ReadyAt = Now + _coffee.Cooldown;
            }
        }

        private IEnumerator GetCoffee()
        {
            if (Hand != ItemType.CoffeeCup)
            {
                yield return PourCoffee();
            }

            if (Hand != ItemType.CoffeeCup)
            {
                yield break;
            }

            // Some people just like holding a cup. It is also handy for throwing.
            yield return Random.Range(0.8f, 2.5f);
            _bag.ServerUseHeldItem();
            yield return PlayerInventory.DrinkSeconds + 0.2f;
            _ok = true;
        }

        private IEnumerator DrinkUp()
        {
            yield return Random.Range(0.6f, 1.6f);
            _bag.ServerUseHeldItem();
            yield return PlayerInventory.DrinkSeconds + 0.2f;
            _ok = true;
        }

        /// <summary>Only ever a rival. Nobody likes coffee in the face from their own team.</summary>
        private NetworkedPlayerController ThrowTarget()
        {
            return Senses.Visible.Where(s => IsFoe(s) && !s.Down).OrderBy(s => (s.Position - Body.Position).sqrMagnitude).Select(s => s.Who).FirstOrDefault();
        }

        private IEnumerator PlayfulThrow()
        {
            if (Hand != ItemType.CoffeeCup)
            {
                yield return PourCoffee();
            }

            NetworkedPlayerController target = ThrowTarget();
            float end = Now + 10f;
            while (target == null && Now < end)
            {
                yield return Stroll();
                target = ThrowTarget();
            }

            if (target != null)
            {
                yield return ThrowAt(target);
            }
        }

        // ------------------------------------------------------------------
        // Walking about
        // ------------------------------------------------------------------

        private static readonly Vector3[] Haunts =
        {
            new Vector3(13f, 0f, -3f), new Vector3(9f, 0f, 1f), new Vector3(13f, 0f, 2f), new Vector3(10.5f, 0f, 6f), new Vector3(17f, 0f, 1f), new Vector3(37f, 0f, 1f), new Vector3(14f, 0f, -12f),
            new Vector3(22f, 0f, -5f), new Vector3(26f, 0f, -3f), new Vector3(30f, 0f, 2.5f), new Vector3(30.5f, 0f, 6f), new Vector3(32f, 0f, -3f), new Vector3(38f, 0f, 6f)
        };

        private IEnumerator Stroll()
        {
            Vector3 haunt = Haunts[Random.Range(0, Haunts.Length)];
            if (Mine == FirmId.FirmA)
            {
                haunt.x = -haunt.x;
            }
            else if (_phase == MatchPhase.Lobby && Random.value < 0.4f)
            {
                haunt = new Vector3(0f, 0f, -2f);
            }

            if (BotNav.RandomSpot(haunt, 2f, out Vector3 spot))
            {
                yield return Body.GoTo(spot, 0.6f);
            }
        }

        private IEnumerator Patrol()
        {
            HidingSpot cupboard = HidingSpot.All.Where(h => h.ownerFirm == Mine && BotSenses.RoomOf(h.transform.position) == Mine).OrderBy(_ => Random.value).FirstOrDefault();
            if (cupboard != null && Random.value < 0.2f)
            {
                yield return Body.Use(cupboard);
                _ok = Body.Arrived;
                yield break;
            }

            yield return Stroll();
            _ok = Body.Arrived;
            yield return Random.Range(0.5f, 1.5f);
        }

        private IEnumerator Wander()
        {
            Sighting friend = Senses.Visible.Where(s => s.Firm == Mine && !s.Down).OrderBy(_ => Random.value).FirstOrDefault();
            if (friend != null && Random.value < 0.5f)
            {
                yield return Body.GoTo(() => friend.Who != null ? friend.Who.transform.position : (Vector3?)null, 1.7f);
            }
            else
            {
                yield return Stroll();
            }

            _ok = true;
            Sighting listener = Senses.Visible.OrderBy(s => (s.Position - Body.Position).sqrMagnitude).FirstOrDefault();
            if (listener != null)
            {
                yield return Body.Face(listener.Who.HeadTransform.position);
                if (Now >= _nextChat)
                {
                    _nextChat = Now + Random.Range(18f, 45f);
                    Say(BotLines.Pick(_phase == MatchPhase.Lobby ? BotLines.Waiting : BotLines.Chat));
                    if (Random.value < 0.4f)
                    {
                        _hands.ServerPerformEmote(BotEmotes[Random.Range(0, BotEmotes.Length)]);
                    }
                }
            }

            yield return Random.Range(1.5f, 4f);
        }

        private static readonly HandEmoteType[] BotEmotes = { HandEmoteType.ThumbsUp, HandEmoteType.ThumbsDown, HandEmoteType.NyseMoon, HandEmoteType.NyseHold, HandEmoteType.Shhh };

        /// <summary>Somebody from its own team is close enough to hear.</summary>
        private bool AnyoneToTell()
        {
            return BotManager.Everyone.Any(p => p != null && p != Me && p.firmId == Mine && !p.isAway && (p.transform.position - Body.Position).sqrMagnitude < 90f);
        }
    }
}
