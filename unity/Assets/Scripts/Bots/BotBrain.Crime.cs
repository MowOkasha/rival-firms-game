using System.Collections;
using System.Linq;
using Mirror;
using UnityEngine;
using UnityEngine.AI;

namespace RivalFirms
{
    /// <summary>Stage 2: sabotage, bonking, disguises and hacking, and catching the people who do it.</summary>
    public partial class BotBrain
    {
        private NavMeshPath _probe;
        private float _nextDirty;
        private float _heatUntil;
        private float _enteredAt = -1f;
        private float _nextProbe;
        private Component _probed;
        private bool _probeResult;
        private bool _gearSpent;
        private float _nextAlarm;
        private bool _darkNoticed;
        private bool _fireNoticed;
        private int _slapsInARow;
        private float _slapWindow;

        private bool Hot => Now < _heatUntil;

        private bool InRivalOffice => OfficeZones.IsInsideOffice(Theirs, Body.Position);

        /// <summary>A mole with the kit turns it on the firm that bought it.</summary>
        private FirmId Target => IsMole ? Mine : Theirs;

        private bool Plotting => DuringWork && IsSaboteur && !Hot && Systems.IsSaboteurKitClaimed(Mine) && Match.phaseTimeRemaining > 18f && (!IsMole || Now > _nextDirty);

        private bool DressedAsRival => _bag.disguisedAsFirm == Theirs && _bag.HasPersistentStolenIdentity;

        private void AddCrime()
        {
            _probe = new NavMeshPath();

            Add("Collect the kit", ActionKind.Crime,
                () => DuringWork && IsSaboteur && !Systems.IsSaboteurKitClaimed(Mine) ? 80f : 0f,
                CollectKit, 2f, () => StationOf<SaboteurLockerInteractable>(Mine).transform.position);

            Add("Get more gear", ActionKind.Crime,
                () => Plotting && !CarryingGear && !InRivalOffice && SpareGear() != null ? 72f : 0f,
                GrabGear, 2f, () => SpareGear()?.transform.position, () => Mine);

            Add("Get into the rival office", ActionKind.Crime,
                () => Plotting && !IsMole && CarryingGear && (Hand != ItemType.BonkMallet || Pocket != ItemType.None) && !InRivalOffice && !CanReach(StationOf<BreakerPanelInteractable>(Theirs)) && Cash > 5000f ? 65f : 0f,
                BribeReception, 8f, () => ReceptionOf(Theirs)?.transform.position);

            Add("Cut the power", ActionKind.Crime,
                () => Plotting && Has(ItemType.WireCutters) && !Systems.IsPowerCut(Target) && CanReach(StationOf<BreakerPanelInteractable>(Target)) ? 75f + Together() : 0f,
                () => UseGearOn(ItemType.WireCutters, StationOf<BreakerPanelInteractable>(Target), () => Systems.IsPowerCut(Target)),
                50f, () => StationOf<BreakerPanelInteractable>(Target).transform.position, () => Target);

            Add("Plant a fake email", ActionKind.Crime,
                () => Plotting && !IsMole && Has(ItemType.FakeEmailUsb) && !Systems.IsPowerCut(Theirs) && CanReach(RivalDesk()) ? 70f : 0f,
                () => UseGearOn(ItemType.FakeEmailUsb, RivalDesk(), () => !Has(ItemType.FakeEmailUsb)),
                10f, () => RivalDesk()?.transform.position, () => Target);

            Add("Start a fire", ActionKind.Crime,
                () => Plotting && Has(ItemType.Lighter) && Burning<BreakroomFireInteractable>(Target) == null && CanReach(StationOf<BreakroomFireInteractable>(Target)) ? 60f + Together() : 0f,
                () => UseGearOn(ItemType.Lighter, StationOf<BreakroomFireInteractable>(Target), () => Burning<BreakroomFireInteractable>(Target) != null),
                60f, () => StationOf<BreakroomFireInteractable>(Target).transform.position, () => Target);

            Add("Spike the coffee", ActionKind.Crime,
                () => Plotting && Has(ItemType.CoffeeSpiker) && CanReach(StationOf<CoffeeMachineInteractable>(Target)) ? 55f : 0f,
                () => UseGearOn(ItemType.CoffeeSpiker, StationOf<CoffeeMachineInteractable>(Target), () => !Has(ItemType.CoffeeSpiker)),
                40f, () => StationOf<CoffeeMachineInteractable>(Target).transform.position, () => Target);

            Add("Bonk somebody", ActionKind.Crime,
                () => Plotting && Has(ItemType.BonkMallet) && !DressedAsRival && LonelyRival() is Sighting alone ? 85f - (BotManager.WasBonkedToday(alone.Who) ? 60f : 0f) : 0f,
                Bonk, 6f, () => LonelyRival()?.Position);

            Add("Go hunting", ActionKind.Crime,
                () => Plotting && !IsMole && Has(ItemType.BonkMallet) && !DressedAsRival ? 67f : 0f,
                Hunt, 5f);

            Add("Trade as the victim", ActionKind.Crime,
                () => DuringWork && !IsMole && DressedAsRival && !Hot && Now > _nextDirty && !Systems.IsPowerCut(Theirs) && CanReach(RivalDesk()) ? 80f : 0f,
                TradeAsVictim, 8f, () => RivalDesk()?.transform.position, () => Theirs);

            Add("Frame the victim", ActionKind.Crime,
                () => DuringWork && !IsMole && DressedAsRival && !Hot && CanReach(StationOf<PrinterInteractable>(Theirs)) ? 74f : 0f,
                () => CookAt(StationOf<PrinterInteractable>(Theirs)), 45f, () => StationOf<PrinterInteractable>(Theirs).transform.position, () => Theirs);

            Add("Escape", ActionKind.Flee,
                () => DuringWork && InRivalOffice ? (Hot ? 95f : _gearSpent || Match.phaseTimeRemaining < 12f || Now - _enteredAt > 55f ? 66f : 0f) : 0f,
                Escape, 2f);

            Add("Cook the books", ActionKind.Crime,
                () => DuringWork && !IsMole && Job == FirmRole.Analyst && !Hot && Match.phaseTimeRemaining < 110f && PrinterFree(Mine) && !CaughtCooking() && (_madeToday < 2 || Persona == Persona.Sneaky) ? 25f + (_madeToday < 2 ? 30f : 0f) : 0f,
                () => CookAt(StationOf<PrinterInteractable>(Mine)), 170f, () => StationOf<PrinterInteractable>(Mine).transform.position, () => Mine);

            Add("Kick out the hacker", ActionKind.Fight,
                () => DuringWork && PowerOn && Job == FirmRole.ITHacker && Systems.HasIntrusionAlert(Mine) ? (IsMole ? 10f : 95f) : 0f,
                KickHacker, 2f, () => StationOf<ServerTerminalInteractable>(Mine).transform.position);

            Add("Hack the rivals", ActionKind.Crime,
                () => DuringWork && !IsMole && PowerOn && Job == FirmRole.ITHacker && Match.phaseTimeRemaining > 25f ? 60f + Together() : 0f,
                Hack, 38f, () => StationOf<ServerTerminalInteractable>(Mine).transform.position);

            Add("Slap an intruder", ActionKind.Fight,
                () => DuringWork && Job == FirmRole.Boss && SlapTarget() != null ? 90f : 0f,
                () => Slap(SlapTarget), 2f, () => SlapTarget()?.Position);

            Add("Motivate someone", ActionKind.Fight,
                () => DuringWork && Job == FirmRole.Boss && !SlappedEnough && MotivationTarget() != null ? 30f + (WantsTask(TaskId.SlapSomeone) ? 16f : 0f) : 0f,
                () => Slap(MotivationTarget), 28f, () => MotivationTarget()?.Position);

            Add("Throw something at the intruder", ActionKind.Fight,
                () => DuringWork && ThrownBest(Hand) && IntruderInView() != null ? 62f : 0f,
                () => ThrowAt(IntruderInView()?.Who), 3f);

            Add("Find something to throw", ActionKind.Fight,
                () => DuringWork && !IsMole && Job != FirmRole.Boss && Hand == ItemType.None && IntruderInView() != null && NearestPickup(ThrownBest, Mine) != null ? 56f : 0f,
                GrabWeapon, 8f, () => NearestPickup(ThrownBest, Mine)?.transform.position);

            Add("Check an ID", ActionKind.Fight,
                () => DuringWork && Job == FirmRole.Intern && IdTarget() != null ? (IsShady(IdTarget()) ? 85f : 55f) : 0f,
                CheckId, 9f, () => IdTarget()?.Position);

            Add("Rescue a teammate", ActionKind.Fix,
                () => DuringWork && FallenMate() != null ? (IsMole ? 20f : 85f) - (MatesAlready("Rescue a teammate") ? 30f : 0f) : 0f,
                Rescue, 2f, () => FallenMate()?.Position);

            Add("Run from danger", ActionKind.Flee,
                () => DuringWork && Threat() != null ? 80f : 0f,
                RunAway, 3f);

            Add("Hand out the camera", ActionKind.Work,
                () => DuringWork && Job == FirmRole.Boss && Now > _nextCamera && CameraHolder() != null ? 55f : 0f,
                HandOutCamera, 30f, () => CameraHolder()?.Position);

            Add("Take evidence", ActionKind.Fight,
                () => DuringWork && Has(ItemType.SpyCamera) && PhotoTarget() != null ? 78f : 0f,
                TakePhoto, 6f);

            Add("Hand in the photos", ActionKind.Work,
                () => DuringWork && Job != FirmRole.Boss && EvidencePhotoManager.Instance != null && Has(ItemType.SpyCamera) && EvidencePhotoManager.Instance.CountUnsubmittedPhotosForFirm(Mine) > 0 && BossOf(Mine) != null ? 64f : 0f,
                HandInPhotos, 5f, () => BossOf(Mine)?.transform.position);

            // Moles only.
            Add("Make a bad trade", ActionKind.Crime,
                () => IsMole && !Hot && Now > _nextDirty && CanTrade() && _read.Count > 0 && Cash > 2500f ? 55f : 0f,
                BadTrade, 30f, () => MyDesk()?.transform.position);

            Add("Unlock the back door", ActionKind.Crime,
                () => IsMole && DuringWork && !Hot && Now > _nextDirty && Match.phaseTimeRemaining > 40f && LockedBackDoor(Mine) != null ? 57f : 0f,
                OpenBackDoor, 90f, () => LockedBackDoor(Mine)?.transform.position, () => Mine);
        }

        private void ResetCrime()
        {
            _heatUntil = 0f;
            _enteredAt = -1f;
            _gearSpent = false;
            _nextCamera = Now + Random.Range(15f, 50f);
            _slapsInARow = 0;
        }

        /// <summary>Called by the game when this bot does something, so it can judge whether it was seen.</summary>
        public void DidSomething(Deed deed)
        {
            if (deed == Deed.Slapped || deed == Deed.Threw)
            {
                return;
            }

            if (IsMole)
            {
                _nextDirty = Now + 60f;
            }

            FirmId room = BotSenses.RoomOf(Body.Position);
            if (Senses.Visible.Any(s => s.Who.firmId == room && !s.Down))
            {
                // Somebody was right there. Act normal, or run.
                _heatUntil = Now + (IsMole ? 30f : 14f);
            }
        }

        // ------------------------------------------------------------------
        // Getting places
        // ------------------------------------------------------------------

        private bool CanReach(Component thing)
        {
            if (thing == null)
            {
                return false;
            }

            if (_probed != thing || Now > _nextProbe)
            {
                _probed = thing;
                _nextProbe = Now + 1.5f;
                _probeResult = BotNav.TryPath(Me, BotNav.StandPoint(thing), _probe);
            }

            return _probeResult;
        }

        /// <summary>A rival PC that nobody is using, as far as it can see.</summary>
        private DeskTerminalInteractable RivalDesk()
        {
            return DesksOf(Theirs, boss: false).OrderBy(d => SeatTaken(d)).ThenBy(d => (d.transform.position - Body.Position).sqrMagnitude).FirstOrDefault();
        }

        private static SecretaryInteractable ReceptionOf(FirmId firm) => StationOf<SecretaryInteractable>(firm);

        private static OfficeDoor LockedBackDoor(FirmId firm) => BotNav.Doors.FirstOrDefault(d => d != null && d.isLocked && d.backdoorAlarmFirm == firm);

        private static NetworkedPlayerController BossOf(FirmId firm) => BotManager.Everyone.FirstOrDefault(p => p != null && p.firmId == firm && p.role == FirmRole.Boss && !p.isAway);

        private IEnumerator BribeReception()
        {
            yield return Body.Use(ReceptionOf(Theirs));
            _ok = _bag.HasValidVisitorPassFor(Theirs);
        }

        private IEnumerator Escape()
        {
            Vector3 home = new Vector3(Mine == FirmId.FirmA ? -12f : 12f, 0f, 1.5f);
            _ok = false;
            yield return Body.GoTo(() => home, 2f, hurry: Hot || !DressedAsRival);
            if (!Body.Arrived)
            {
                // The front door won't open without a badge, but the back one always does from inside.
                yield return Body.GoTo(new Vector3(0f, 0f, 12f), 1.5f, hurry: true);
            }

            _ok = !InRivalOffice;
            _gearSpent = false;
        }

        // ------------------------------------------------------------------
        // Sabotage
        // ------------------------------------------------------------------

        private bool CarryingGear => BotSenses.IsContraband(Hand) || BotSenses.IsContraband(Pocket);

        private WorldPickupItem SpareGear() => NearestPickup(BotSenses.IsContraband, Mine);

        /// <summary>Two crimes at once are harder to deal with than one.</summary>
        private float Together()
        {
            if (_skill.Teamwork <= 0f)
            {
                return 0f;
            }

            bool partner = BotManager.Instance.Brains.Any(b => b != this && b.Mine == Mine && !b.IsMole && b._doing != null
                && (b.Doing == "Hack the rivals" || b.Doing == "Cut the power" || b.Doing == "Start a fire" || b.Doing == "Plant a fake email"));
            return partner ? 20f * _skill.Teamwork : 0f;
        }

        private IEnumerator CollectKit()
        {
            EmptyHand();
            yield return Body.Use(StationOf<SaboteurLockerInteractable>(Mine));
            yield return 0.6f;
            _ok = Systems.IsSaboteurKitClaimed(Mine);
            if (_ok && Random.value < 0.45f)
            {
                // Some days call for cutters, some for a mallet.
                WorldPickupItem mallet = NearestPickup(i => i == ItemType.BonkMallet, Mine);
                if (mallet != null)
                {
                    _bag.ServerForceDropVisibleHand(transform.forward);
                    yield return Body.Use(mallet);
                }
            }
        }

        private IEnumerator GrabGear()
        {
            WorldPickupItem gear = SpareGear();
            if (gear == null)
            {
                yield break;
            }

            EmptyHand();
            yield return Body.Use(gear);
            _ok = CarryingGear;
            _gearSpent = false;
        }

        private IEnumerator UseGearOn(ItemType gear, Component thing, System.Func<bool> worked)
        {
            if (thing == null)
            {
                yield break;
            }

            // Cutters stay in hand, because they also open the back door. Everything else stays hidden until it's needed.
            yield return Body.GoTo(BotNav.StandPoint(thing), 0.5f, hurry: false);
            if (!Body.Arrived || !TakeInHand(gear))
            {
                yield break;
            }

            yield return Body.Face(thing.transform.position);
            yield return 0.3f + _skill.Reaction * 0.5f;
            Me.ServerTryInteract(thing.GetComponentInParent<NetworkIdentity>());
            _ok = worked();
            if (_ok)
            {
                // One use each, then get rid of the evidence.
                if (Hand == gear)
                {
                    bool needForExit = gear == ItemType.WireCutters && InRivalOffice;
                    if (!needForExit)
                    {
                        _bag.ServerConsumeVisibleHandItem(gear);
                    }
                }

                _gearSpent = !CarryingGear || (Hand == ItemType.WireCutters && Pocket == ItemType.None);
            }
        }

        private Sighting LonelyRival()
        {
            return Senses.Visible
                .Where(s => s.Firm == Theirs && !s.Down)
                .Where(s => s.Who.firmId == Theirs && Senses.Recent(4f).All(o => o == s || o.Firm != Theirs || o.Down || (o.Position - s.Position).sqrMagnitude > 81f))
                .OrderBy(s => (s.Position - Body.Position).sqrMagnitude)
                .FirstOrDefault();
        }

        private IEnumerator Bonk()
        {
            Sighting victim = LonelyRival();
            if (victim == null || !TakeInHand(ItemType.BonkMallet))
            {
                yield break;
            }

            NetworkedPlayerController who = victim.Who;
            // From behind, if there is room to get behind.
            yield return Body.GoTo(() => who != null ? who.transform.position - who.transform.forward * 0.9f : (Vector3?)null, 1.1f, hurry: true, giveUp: 9f);
            if (who == null || BotNav.Flat(who.transform.position - Body.Position).magnitude > 2.4f)
            {
                yield break;
            }

            yield return Body.Face(who.transform.position + Vector3.up * 1.2f);
            Body.LookAt(who.transform.position + Vector3.up * 1.2f);
            yield return 0.1f;
            GetComponent<PlayerProceduralAnimator>()?.TriggerActionSwing();
            _bonk.ServerAttemptBonk();
            _ok = DressedAsRival;
            if (_ok)
            {
                _nextDirty = Mathf.Min(_nextDirty, Now);
                _bag.ServerForceDropVisibleHand(transform.forward);
            }
        }

        /// <summary>Hangs around reception and the café, where people wander off on their own.</summary>
        private IEnumerator Hunt()
        {
            if (BotNav.RandomSpot(new Vector3(0f, 0f, Random.Range(-6f, 5f)), 3f, out Vector3 spot))
            {
                yield return Body.GoTo(spot, 0.8f);
            }

            yield return Body.Face(new Vector3(Theirs == FirmId.FirmA ? -7f : 7f, 1.4f, -2f));
            yield return Random.Range(2f, 4f);
            _ok = true;
        }

        private IEnumerator TradeAsVictim()
        {
            DeskTerminalInteractable desk = RivalDesk();
            if (desk == null)
            {
                yield break;
            }

            yield return Body.Sit(desk);
            if (!Body.Arrived)
            {
                yield break;
            }

            for (int i = 0; i < 2 && DressedAsRival; i++)
            {
                yield return Random.Range(1.5f, 3f);
                _ok |= WorstTrade(Theirs);
            }

            _nextDirty = Now + 20f;
        }

        /// <summary>Sells what is climbing and buys what is expensive, with somebody else's money.</summary>
        private bool WorstTrade(FirmId firm)
        {
            FirmFinanceState books = Market.GetFirmFinance(firm);
            int worst = -1;
            bool buy = books.liquidCash > 2500f;
            float extreme = float.MinValue;
            for (int i = 0; i < Market.Stocks.Count; i++)
            {
                StockState s = Market.Stocks[i];
                float value = s.currentPrice / Mathf.Max(0.01f, s.basePrice);
                if (!buy && books.GetShares(i) <= 0)
                {
                    continue;
                }

                float score = buy ? value : -value;
                if (score > extreme)
                {
                    extreme = score;
                    worst = i;
                }
            }

            return worst >= 0 && Market.ServerExecuteTrade(Me, worst, buy, Mathf.Min(5000f, buy ? books.liquidCash * 0.9f : 5000f), false, out _);
        }

        /// <summary>The firm's forgeries have already made the news once. Nobody is that stupid twice.</summary>
        private bool CaughtCooking() => Market.TradeLog.Any(t => t.firmId == Mine && t.isScandalLeaked);

        private static bool PrinterFree(FirmId firm)
        {
            PrinterInteractable printer = StationOf<PrinterInteractable>(firm);
            return printer != null && !printer.isOnFire && !printer.isJammed;
        }

        private IEnumerator CookAt(PrinterInteractable printer)
        {
            if (Hand == ItemType.Lighter || Hand == ItemType.WireCutters)
            {
                EmptyHand();
            }

            int before = Market.TradeLog.Count;
            yield return Body.Use(printer);
            _ok = Market.TradeLog.Count > before;
            _madeToday += _ok ? 1 : 0;
        }

        // ------------------------------------------------------------------
        // Hacking
        // ------------------------------------------------------------------

        private IEnumerator KickHacker()
        {
            yield return Body.Sit(StationOf<ServerTerminalInteractable>(Mine));
            if (!Body.Arrived)
            {
                yield break;
            }

            yield return 0.3f + _skill.Reaction;
            if (Systems.HasIntrusionAlert(Mine))
            {
                Systems.ServerTraceAndKickHacker(Mine);
                Say(BotLines.Pick("Gotcha! Get out of our network!", "Hacker kicked. I am the firewall."));
            }

            _ok = true;
        }

        private IEnumerator Hack()
        {
            HackSessionController hack = GetComponent<HackSessionController>();
            yield return Body.Sit(StationOf<ServerTerminalInteractable>(Mine));
            if (!Body.Arrived)
            {
                yield break;
            }

            hack.ServerStartBreach();
            float end = Now + 14f;
            while (hack.ServerBreachedFirm == FirmId.None && hack.ServerIsBusy && Now < end)
            {
                yield return 0.7f + _skill.Reaction;
                // It can see which code matches. Picking the right button under pressure is the hard part.
                hack.ServerCalibrate(Random.value < _skill.HackAccuracy == hack.ServerCorrectIsLeft);
            }

            if (hack.ServerBreachedFirm == FirmId.None)
            {
                hack.ServerEndSession();
                yield break;
            }

            _ok = true;
            float inside = Now;
            float greed = Mathf.Lerp(13f, 5f, _skill.HackAccuracy) + Random.Range(0f, 2f);
            yield return 1f + _skill.Reaction;
            Market.ServerReadInbox(Me, _inbox);
            foreach (MarketEmail email in _inbox)
            {
                if (email.targetFirm == Theirs)
                {
                    _read.Add(email.emailId);
                }
            }

            if (Random.value < 0.15f + 0.25f * _skill.Teamwork)
            {
                hack.ServerAuditBooks();
            }

            while (hack.ServerBreachedFirm != FirmId.None && Now - inside < greed)
            {
                yield return 0.5f;
            }

            hack.ServerEndSession();
        }

        // ------------------------------------------------------------------
        // Catching people
        // ------------------------------------------------------------------

        private Sighting IntruderInView() => Senses.Visible.Where(s => Senses.IsIntruder(s) && !s.Down).OrderBy(s => (s.Position - Body.Position).sqrMagnitude).FirstOrDefault();

        /// <summary>Anybody wrong in the office, or a colleague holding something they shouldn't.</summary>
        private Sighting SlapTarget()
        {
            return Senses.Recent(6f)
                .Where(s => !s.Down && !(IsMole && s.Firm != Mine))
                .Where(s => Senses.IsIntruder(s) || (s.InView && s.Firm == Mine && BotSenses.IsContraband(s.Holding) && Systems.GetAssignedSaboteurNetId(Mine) != s.Who.netId))
                .OrderBy(s => (s.Position - Body.Position).sqrMagnitude)
                .FirstOrDefault();
        }

        private bool SlappedEnough => _slapsInARow >= 2 && Now < _slapWindow;

        private Sighting MotivationTarget()
        {
            return Senses.Visible.Where(s => s.Firm == Mine && !s.Down && s.Who.role != FirmRole.Boss && (s.Position - Body.Position).sqrMagnitude < 50f)
                .OrderByDescending(s => s.Who.isBot).ThenBy(s => (s.Position - Body.Position).sqrMagnitude).FirstOrDefault();
        }

        private IEnumerator Slap(System.Func<Sighting> pick)
        {
            Sighting target = pick();
            if (target == null)
            {
                yield break;
            }

            if (Hand == ItemType.SpyCamera || Hand == ItemType.BonkMallet)
            {
                EmptyHand();
            }

            NetworkedPlayerController who = target.Who;
            bool chase = Senses.IsIntruder(target);
            yield return Body.GoTo(() => who != null ? (target.InView ? who.transform.position : target.Position) : (Vector3?)null, 1.5f, hurry: chase, giveUp: 12f);
            if (who == null || BotNav.Flat(who.transform.position - Body.Position).magnitude > 2.6f)
            {
                yield break;
            }

            yield return Body.Face(who.transform.position + Vector3.up * 1.2f);
            Body.LookAt(who.transform.position + Vector3.up * 1.2f);
            yield return 0.12f;
            GetComponent<PlayerProceduralAnimator>()?.TriggerActionSwing();
            GetComponent<SlapController>().ServerAttemptSlap();
            if (Now > _slapWindow)
            {
                _slapsInARow = 0;
            }

            _slapsInARow++;
            _slapWindow = Now + 30f;
            target.Impostor = false;
            _ok = true;
        }

        private static bool ThrownBest(ItemType item) => item == ItemType.Wrench || item == ItemType.FireExtinguisher || item == ItemType.CoffeeCup;

        private IEnumerator GrabWeapon()
        {
            WorldPickupItem weapon = NearestPickup(ThrownBest, Mine);
            if (weapon != null)
            {
                yield return Body.Use(weapon, hurry: true, pause: 0.1f);
                _ok = ThrownBest(Hand);
            }
        }

        private IEnumerator ThrowAt(NetworkedPlayerController who)
        {
            if (who == null)
            {
                yield break;
            }

            if (BotNav.Flat(who.transform.position - Body.Position).magnitude > 7f)
            {
                yield return Body.GoTo(() => who != null ? who.transform.position : (Vector3?)null, 6f, hurry: true, giveUp: 6f);
            }

            if (who == null)
            {
                yield break;
            }

            Body.StandUp();
            yield return Body.Face(who.transform.position + Vector3.up * 1.2f);
            Vector3 before = who.transform.position;
            yield return 0.15f;
            if (who == null)
            {
                yield break;
            }

            // Lead a moving target, and lob a little further for a longer throw.
            Vector3 speed = (who.transform.position - before) / 0.15f;
            Vector3 chest = who.transform.position + Vector3.up * (who.isSeatedAtDesk ? 0.9f : 1.25f);
            float flight = Vector3.Distance(chest, Body.Eye) / 13f;
            Vector3 aim = chest + Vector3.ClampMagnitude(speed, 7f) * flight + Vector3.up * (7.5f * flight * flight - 1.6f * flight + 0.1f) - Body.Eye;
            aim = Quaternion.Euler(Random.Range(-_skill.AimError, _skill.AimError) * 0.5f, Random.Range(-_skill.AimError, _skill.AimError), 0f) * aim;
            _ok = GetComponent<ThrowController>().ServerThrow(aim.normalized);
            yield return 0.5f;
        }

        private bool IsShady(Sighting s) => s.Impostor || (s.Firm != Mine) || BotSenses.IsContraband(s.Holding) || Senses.SuspicionOf(s.Face) > 40f;

        private Sighting IdTarget()
        {
            return Senses.Visible.Where(s => !s.Down && OfficeZones.IsInsideOffice(Mine, s.Position) && (s.Position - Body.Position).sqrMagnitude < 100f)
                .OrderByDescending(IsShady).ThenBy(s => (s.Position - Body.Position).sqrMagnitude).FirstOrDefault();
        }

        private IEnumerator CheckId()
        {
            Sighting target = IdTarget();
            if (target == null)
            {
                yield break;
            }

            NetworkedPlayerController who = target.Who;
            yield return Body.GoTo(() => who != null ? who.transform.position : (Vector3?)null, 1.6f, hurry: IsShady(target), giveUp: 10f);
            if (!Body.Arrived || who == null)
            {
                yield break;
            }

            yield return Body.Face(who.transform.position);
            Say(BotLines.Pick("ID, please.", "Badge check!", "Papers!"));
            yield return 0.5f;
            Me.ServerTryInteract(who.netIdentity);
            _ok = true;
        }

        private Sighting FallenMate()
        {
            return Senses.Recent(_skill.Memory).Where(s => s.Down && s.Who.firmId == Mine && s.Who.TryGetComponent(out BonkIdentityController b) && b.isKnockedOut && b.KnockoutTimeRemaining > 5f)
                .OrderBy(s => (s.Position - Body.Position).sqrMagnitude).FirstOrDefault();
        }

        private IEnumerator Rescue()
        {
            Sighting mate = FallenMate();
            if (mate == null)
            {
                yield break;
            }

            Say(string.Format(BotLines.Pick(BotLines.Body), mate.Who.displayName));
            NetworkedPlayerController who = mate.Who;
            yield return Body.GoTo(() => who != null ? who.transform.position : (Vector3?)null, 1.3f, hurry: true);
            if (!Body.Arrived || who == null)
            {
                mate.Down = false;
                yield break;
            }

            yield return Body.Face(who.transform.position);
            yield return 0.3f;
            Me.ServerTryInteract(who.netIdentity);
            _ok = true;
            mate.Down = false;
        }

        /// <summary>A rival with something heavy, close by and facing this way, with no friends around.</summary>
        private Sighting Threat()
        {
            if (IsMole || Job == FirmRole.Boss || Senses.Visible.Any(s => s.Firm == Mine && !s.Down))
            {
                return null;
            }

            return Senses.Visible.FirstOrDefault(s => s.Firm != Mine && !s.Down
                && (s.Holding == ItemType.BonkMallet || s.Holding == ItemType.Wrench)
                && (s.Position - Body.Position).sqrMagnitude < 42f
                && Vector3.Dot(s.Who.transform.forward, (Body.Position - s.Position).normalized) > 0.5f);
        }

        private IEnumerator RunAway()
        {
            Sighting danger = Threat();
            if (danger == null)
            {
                yield break;
            }

            Say(BotLines.Pick("Put the hammer down!", "Nope nope nope!", "I'm not paid enough for this!"));
            Vector3 best = Body.Position;
            float far = 0f;
            for (int i = 0; i < 6; i++)
            {
                Vector3 haunt = Haunts[Random.Range(0, Haunts.Length)];
                haunt.x *= Mine == FirmId.FirmA ? -1f : 1f;
                float gap = (haunt - danger.Position).sqrMagnitude;
                if (gap > far)
                {
                    far = gap;
                    best = haunt;
                }
            }

            yield return Body.GoTo(() => best, 1.5f, hurry: true, giveUp: 7f);
            _ok = true;
        }

        // ------------------------------------------------------------------
        // Photos
        // ------------------------------------------------------------------

        private float _nextCamera;

        private Sighting CameraHolder()
        {
            return Senses.Visible.Where(s => s.Firm == Mine && !s.Down && s.Who.role != FirmRole.Boss && s.Holding == ItemType.None)
                .OrderBy(s => Senses.SuspicionOf(s.Face)).FirstOrDefault();
        }

        private IEnumerator HandOutCamera()
        {
            Sighting lucky = CameraHolder();
            if (lucky == null)
            {
                yield break;
            }

            NetworkedPlayerController who = lucky.Who;
            yield return Body.GoTo(() => who != null ? who.transform.position : (Vector3?)null, 1.7f, giveUp: 12f);
            if (!Body.Arrived || who == null)
            {
                yield break;
            }

            yield return Body.Face(who.transform.position);
            _ok = EvidencePhotoManager.Instance != null && EvidencePhotoManager.Instance.ServerGiveSpyCamera(Me, who.netId, out _);
            _nextCamera = Now + 130f;
            if (_ok)
            {
                Say($"{who.displayName}, take this camera. Catch someone.");
            }
        }

        private Sighting PhotoTarget()
        {
            return Senses.Visible.Where(s => !s.Down && (Senses.IsIntruder(s) || (s.Firm == Mine && BotSenses.IsContraband(s.Holding) && !IsMole && Systems.GetAssignedSaboteurNetId(Mine) != s.Who.netId)))
                .OrderBy(s => (s.Position - Body.Position).sqrMagnitude).FirstOrDefault();
        }

        private IEnumerator TakePhoto()
        {
            Sighting target = PhotoTarget();
            if (target == null || !TakeInHand(ItemType.SpyCamera))
            {
                yield break;
            }

            yield return Body.Face(target.Who.HeadTransform.position);
            Body.LookAt(target.Who.HeadTransform.position);
            yield return 0.25f;
            GetComponent<EvidenceCameraController>().ServerSnapEvidencePhoto();
            _ok = true;
        }

        private IEnumerator HandInPhotos()
        {
            NetworkedPlayerController boss = BossOf(Mine);
            yield return Body.GoTo(() => boss != null ? boss.transform.position : (Vector3?)null, 2f);
            if (Body.Arrived)
            {
                yield return Body.Face(boss.transform.position);
                GetComponent<EvidenceCameraController>().ServerSubmitEvidencePhotos();
                Say(BotLines.Pick("Boss, look at this!", "I got a photo. It's juicy."));
                _ok = true;
            }
        }

        // ------------------------------------------------------------------
        // The mole's quiet work
        // ------------------------------------------------------------------

        private IEnumerator BadTrade()
        {
            _seated = false;
            yield return SitAtMyDesk();
            if (!_seated)
            {
                yield break;
            }

            yield return Random.Range(1.5f, 3f);
            if (TryGetTip(out MarketEmail tip, out bool up, out int stock))
            {
                // Exactly the wrong way round.
                _acted.Add(tip.emailId);
                _ok = Market.ServerExecuteTrade(Me, stock, !up, 5000f, false, out _);
            }

            if (!_ok)
            {
                _ok = WorstTrade(Mine);
            }

            _nextDirty = Now + 60f;
        }

        private IEnumerator OpenBackDoor()
        {
            OfficeDoor door = LockedBackDoor(Mine);
            if (door == null)
            {
                yield break;
            }

            Vector3 inside = door.LeafBounds.center + door.transform.forward * 1f;
            yield return Body.GoTo(inside, 0.6f);
            if (Body.Arrived)
            {
                yield return Body.Face(door.LeafBounds.center);
                Me.ServerTryInteract(door.netIdentity);
                _ok = !door.isLocked;
                _nextDirty = Now + 60f;
            }
        }
    }
}
