using System.Collections;
using System.Linq;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>Getting in without a door, robbing the safe, the taser, and fetching friends who got tased.</summary>
    public partial class BotBrain
    {
        private int _safeTries;
        private int _fetchTries;
        private bool _likesHeights;

        private ItemType OurBag => OfficeSafe.BagOf(Mine);

        private ItemType TheirBag => OfficeSafe.BagOf(Theirs);

        private bool IsDoing(string name) => _doing != null && _doing.Name == name;

        /// <summary>Lying tased in the rivals' office.</summary>
        private bool InTheirHands(NetworkedPlayerController mate)
        {
            return mate.TryGetComponent(out BonkIdentityController body) && body.isTased && OfficeZones.IsInsideOffice(Theirs, mate.transform.position);
        }

        private void NewDayOfBreakIns()
        {
            _safeTries = 0;
            _fetchTries = 0;
            _likesHeights = Random.value < 0.5f;
        }

        private void AddBreakIns()
        {
            Add("Rob the safe", ActionKind.Crime,
                () => DuringWork && !IsMole && Job != FirmRole.Boss && Job != FirmRole.Intern && !Hot && (IsSaboteur || Persona == Persona.Sneaky) && !ItemMetadata.IsLoot(Hand)
                    && !DayEventManager.Is(DayEvent.OpenDay) && Match.phaseTimeRemaining > (IsDoing("Rob the safe") ? 25f : 100f)
                    && OfficeSafe.Of(Theirs) is OfficeSafe safe && !safe.isEmpty && (_safeTries < 2 || IsDoing("Rob the safe")) ? IsSaboteur ? 74f : 62f : 0f,
                RobSafe, 45f, null, () => Theirs);

            Add("Run home with the money", ActionKind.Flee, () => DuringWork && Hand == TheirBag ? 140f : 0f, CarryHome, 0.5f);

            Add("Pick up the loot", ActionKind.Crime,
                () => DuringWork && !IsMole && Hand != TheirBag && OfficeSafe.Of(Theirs) is OfficeSafe safe && safe.bagIsOut && LooseBag(TheirBag) is WorldPickupItem bag && CanReach(bag) ? 86f : 0f,
                () => GrabBag(TheirBag), 3f);

            Add("Get our money back", ActionKind.Fight,
                () => DuringWork && !IsMole && OfficeSafe.Of(Mine) is OfficeSafe safe && safe.bagIsOut && LooseBag(OurBag) is WorldPickupItem bag && CanReach(bag) ? 92f - (MatesAlready("Get our money back") ? 30f : 0f) : 0f,
                () => GrabBag(OurBag), 2f);

            Add("Tase the intruder", ActionKind.Fight,
                () => DuringWork && !IsMole && Has(ItemType.Taser) && GetComponent<TaserController>().Charge >= 1f && OfficeZones.IsInsideOffice(Mine, Body.Position) && IntruderInView() != null ? 94f : 0f,
                Tase, 1f);

            Add("Chase the thief", ActionKind.Fight,
                () => DuringWork && !IsMole && OfficeSafe.Of(Mine) is OfficeSafe safe && safe.bagIsOut && OfficeZones.IsInsideOffice(Mine, safe.bagAt) && IntruderInView() == null
                    ? (Job == FirmRole.Boss ? 72f : 78f) - (BotNav.Flat(safe.bagAt - Body.Position).magnitude > 24f ? 25f : 0f) : 0f,
                ChaseThief, 1f);

            Add("Fetch a tased friend", ActionKind.Fix,
                () => DuringWork && Match.phaseTimeRemaining > 20f && (_fetchTries < 2 || IsDoing("Fetch a tased friend")) && TasedMate() != null
                    ? (IsMole ? 15f : 84f) - (MatesAlready("Fetch a tased friend") ? 40f : 0f) - (BotManager.Everyone.Count(p => p != null && p.firmId == Mine && InTheirHands(p)) > 1 ? 30f : 0f) : 0f,
                FetchMate, 12f);
        }

        // ------------------------------------------------------------------
        // Window or ceiling
        // ------------------------------------------------------------------

        private IEnumerator BreakIn()
        {
            CeilingHatch hatch = CeilingHatch.Of(Theirs);
            FireEscapeWindow window = FireEscapeWindow.Of(Theirs);
            LineRider rider = GetComponent<LineRider>();
            if (hatch == null || window == null)
            {
                yield break;
            }

            if (_likesHeights)
            {
                yield return Body.GoTo(() => hatch.top, 0.6f, hurry: true, giveUp: 60f);
                if (!Body.Arrived)
                {
                    yield break;
                }

                yield return Body.Face(hatch.bottom);
                if (!hatch.isOpen)
                {
                    yield return hatch.HoldSeconds(Me);
                    Me.ServerTryInteract(hatch.netIdentity);
                    yield return 0.4f;
                }

                Me.ServerTryInteract(hatch.netIdentity);
            }
            else
            {
                yield return Body.GoTo(() => window.outside, 0.6f, hurry: true, giveUp: 60f);
                if (!Body.Arrived)
                {
                    yield break;
                }

                yield return Body.Face(window.sill);
                yield return window.HoldSeconds(Me);
                Me.ServerTryInteract(window.netIdentity);
            }

            while (rider.ServerIsRiding)
            {
                yield return 0.1f;
            }
        }

        private IEnumerator RobSafe()
        {
            _safeTries++;
            OfficeSafe safe = OfficeSafe.Of(Theirs);
            if (!InRivalOffice && !CanReach(safe))
            {
                yield return BreakIn();
                if (!InRivalOffice)
                {
                    yield break;
                }
            }

            yield return Body.Use(safe);
            _ok = Hand == TheirBag;
            if (_ok)
            {
                Say(BotLines.Pick("Yoink.", "Jackpot!", "I'm borrowing this."));
            }
        }

        private IEnumerator CarryHome()
        {
            Vector3 home = new Vector3(Mine == FirmId.FirmA ? -12f : 12f, 0f, 1.5f);
            yield return Body.GoTo(() => home, 1.5f, hurry: true, giveUp: 45f);
            if (!Body.Arrived && InRivalOffice && FireEscapeWindow.Of(Theirs) is FireEscapeWindow window)
            {
                yield return Body.GoTo(() => window.inside, 0.6f, hurry: true);
                yield return window.HoldSeconds(Me);
                Me.ServerTryInteract(window.netIdentity);
                yield return FireEscapeWindow.ClimbSeconds + 0.4f;
            }

            _ok = Hand != TheirBag;
        }

        private static float _bagsLookedAt = -1f;
        private static WorldPickupItem[] _bags = new WorldPickupItem[0];

        private static WorldPickupItem LooseBag(ItemType bag)
        {
            if (Mathf.Abs(Now - _bagsLookedAt) > 0.5f)
            {
                _bagsLookedAt = Now;
                _bags = FindObjectsByType<WorldPickupItem>().Where(p => ItemMetadata.IsLoot(p.itemType)).ToArray();
            }

            return _bags.FirstOrDefault(b => b != null && b.itemType == bag);
        }

        private IEnumerator GrabBag(ItemType which)
        {
            WorldPickupItem bag = LooseBag(which);
            if (bag == null)
            {
                yield break;
            }

            EmptyHand();
            yield return Body.Use(bag, hurry: true, pause: 0.1f);
            _ok = bag == null || Hand == which;
        }

        // ------------------------------------------------------------------
        // Defending
        // ------------------------------------------------------------------

        private IEnumerator ChaseThief()
        {
            OfficeSafe safe = OfficeSafe.Of(Mine);
            yield return Body.GoTo(() => safe.bagIsOut && IntruderInView() == null ? safe.bagAt : (Vector3?)null, 2f, hurry: true, giveUp: 8f);
            _ok = true;
        }

        private IEnumerator Tase()
        {
            Sighting target = IntruderInView();
            if (target == null || !TakeInHand(ItemType.Taser))
            {
                yield break;
            }

            NetworkedPlayerController who = target.Who;
            if (BotNav.Flat(who.transform.position - Body.Position).magnitude > TaserController.Reach - 1.5f)
            {
                yield return Body.GoTo(() => who != null && !BotSenses.IsDark(who.transform.position) ? who.transform.position : (Vector3?)null, TaserController.Reach - 2.5f, hurry: true, giveUp: 5f);
            }

            if (who == null || !OfficeZones.IsInsideOffice(Mine, Body.Position))
            {
                yield break;
            }

            Body.StandUp();
            yield return Body.Face(who.transform.position + Vector3.up * 1.2f);
            Body.LookAt(who.transform.position + Vector3.up * 1.2f);
            yield return 0.12f + _skill.Reaction * 0.4f;
            if (who == null)
            {
                yield break;
            }

            Vector3 aim = who.transform.position + Vector3.up * 1.15f - Body.Eye;
            aim = Quaternion.Euler(Random.Range(-_skill.AimError, _skill.AimError) * 0.5f, Random.Range(-_skill.AimError, _skill.AimError), 0f) * aim;

            // Never through a teammate.
            if (Physics.SphereCast(Body.Eye + aim.normalized * 0.6f, 0.2f, aim, out RaycastHit first, aim.magnitude, ~0, QueryTriggerInteraction.Ignore)
                && first.collider.GetComponentInParent<NetworkedPlayerController>() is NetworkedPlayerController inTheWay && inTheWay.firmId == Mine)
            {
                yield break;
            }

            _ok = GetComponent<TaserController>().ServerFire(aim);
            if (_ok)
            {
                Say(BotLines.Pick("Stay down!", "Bzzt!", "Not in my office!"));
            }
        }

        // ------------------------------------------------------------------
        // Friends
        // ------------------------------------------------------------------

        private NetworkedPlayerController TasedMate()
        {
            return BotManager.Everyone.Where(p => p != null && p != Me && p.firmId == Mine && !p.isAway && InTheirHands(p) && !p.GetComponent<BonkIdentityController>().IsHidden)
                .OrderBy(p => (p.transform.position - Body.Position).sqrMagnitude).FirstOrDefault();
        }

        private IEnumerator FetchMate()
        {
            _fetchTries++;
            NetworkedPlayerController mate = TasedMate();
            if (mate == null)
            {
                yield break;
            }

            Say($"Hang on, {mate.displayName}. I'm coming!");
            if (!InRivalOffice && !BotNav.TryPath(Me, mate.transform.position, _probe))
            {
                yield return BreakIn();
                if (!InRivalOffice)
                {
                    yield break;
                }
            }

            yield return Body.GoTo(() => mate != null ? mate.transform.position : (Vector3?)null, 1.3f, hurry: true, giveUp: 40f);
            if (!Body.Arrived || mate == null)
            {
                yield break;
            }

            yield return Body.Face(mate.transform.position);
            yield return 0.3f;
            Me.ServerTryInteract(mate.netIdentity);
            _ok = !mate.GetComponent<BonkIdentityController>().isKnockedOut;
        }
    }
}
