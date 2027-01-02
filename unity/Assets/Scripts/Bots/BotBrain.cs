using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Mirror;
using UnityEngine;
using Random = UnityEngine.Random;

namespace RivalFirms
{
    /// <summary>One thing a bot could be doing: how much it wants to, where, and the steps.</summary>
    public sealed class BotAction
    {
        public string Name;
        public ActionKind Kind;

        /// <summary>Points from the bot plan (docs/10-bots.md). Zero means it isn't an option right now.</summary>
        public Func<float> Score;
        public Func<IEnumerator> Steps;
        public Func<Vector3?> Place;
        public float Cooldown = 3f;

        /// <summary>Looks bad if this firm's people are watching.</summary>
        public Func<FirmId> HideFrom;
        public float ReadyAt;
        public float FailedAt = -999f;
    }

    /// <summary>
    /// Decides what a bot does. Every half second it scores everything it could do and goes with the best, unless what
    /// it is already doing is nearly as good. No AI service is involved: this is only arithmetic.
    /// </summary>
    public partial class BotBrain : MonoBehaviour
    {
        private const float ThinkEvery = 0.5f;
        private const float SwitchMargin = 10f;

        private readonly List<BotAction> _actions = new List<BotAction>();
        private readonly Stack<IEnumerator> _steps = new Stack<IEnumerator>();
        private BotAction _doing;
        private float _doingScore;
        private float _wakeAt;
        private float _nextThink;
        private bool _ok;
        private bool _inMeeting;
        private bool _inBattle;
        private float _startWorkAt;
        private SkillInfo _skill;
        private MatchPhase _phase = MatchPhase.Lobby;

        public NetworkedPlayerController Me { get; private set; }
        public BotBody Body { get; private set; }
        public BotSenses Senses { get; private set; }
        public Persona Persona { get; private set; }
        public string Doing => _inMeeting ? "Meeting" : _doing != null ? _doing.Name : "-";
        public float DoingScore => _doingScore;

        /// <summary>How many times it finished or gave up on each thing. For tests and tuning.</summary>
        public readonly Dictionary<string, (int done, int failed)> Tally = new Dictionary<string, (int, int)>();

        private PlayerInventory _bag;
        private PlayerSpeech _speech;
        private HandEmoteController _hands;
        private BonkIdentityController _bonk;

        private static MarketManager Market => MarketManager.Instance;
        private static FirmSystemsManager Systems => FirmSystemsManager.Instance;
        private static MatchLoopManager Match => MatchLoopManager.Instance;
        private static float Now => Time.time;
        private FirmId Mine => Me.firmId;
        private FirmId Theirs => Me.firmId == FirmId.FirmA ? FirmId.FirmB : FirmId.FirmA;
        private FirmRole Job => Me.role;

        /// <summary>Its own secret, which it is allowed to know.</summary>
        private bool IsMole => SecretRoleManager.Instance != null
            && SecretRoleManager.Instance.ServerTryGetAllegiance(Me.netId, out SecretAllegiance secret)
            && secret.trueAllegianceFirm != FirmId.None
            && secret.trueAllegianceFirm != Mine;

        private bool IsSaboteur => Systems != null && Systems.IsSaboteurAssigned(Mine) && Systems.GetAssignedSaboteurNetId(Mine) == Me.netId;

        private void Awake()
        {
            Me = GetComponent<NetworkedPlayerController>();
            Body = GetComponent<BotBody>();
            Senses = GetComponent<BotSenses>();
            _bag = GetComponent<PlayerInventory>();
            _speech = GetComponent<PlayerSpeech>();
            _hands = GetComponent<HandEmoteController>();
            _bonk = GetComponent<BonkIdentityController>();
            Persona = (Persona)Random.Range(0, 5);
            _nextThink = Now + Random.value * ThinkEvery;
            _nextChat = Now + Random.Range(4f, 20f);
            AddWork();
            AddCrime();
            AddSocial();
        }

        public void SetSkill(BotSkill skill)
        {
            _skill = SkillInfo.Of(skill);
            Senses.Skill = _skill;
        }

        /// <summary>A new match: nobody remembers the last one.</summary>
        public void StartAfresh()
        {
            Drop(false);
            Senses.Forget();
            ResetWork();
            ResetCrime();
            ResetSocial();
            foreach (BotAction action in _actions)
            {
                action.ReadyAt = Now + Random.value * 2f;
                action.FailedAt = -999f;
            }
        }

        /// <summary>Lets go of the character so a person can have it.</summary>
        public void Retire()
        {
            Drop(false);
            Body.Release();
            enabled = false;
            Destroy(this);
            Destroy(Senses);
            Destroy(Body);
        }

        private void Update()
        {
            if (Match == null || !NetworkServer.active)
            {
                return;
            }

            if (Match.currentPhase != _phase)
            {
                _phase = Match.currentPhase;
                _inMeeting = false;
                Drop(false);
                if (_phase == MatchPhase.Workday)
                {
                    NewDay();
                }
            }

            if (Body.IsDown)
            {
                Drop(false);
                return;
            }

            if (DayEventManager.InBattle)
            {
                if (!_inBattle)
                {
                    Drop(false);
                    _inBattle = true;
                    Begin(Battle());
                }

                Step();
                return;
            }

            if (_inBattle)
            {
                _inBattle = false;
                Drop(false);
            }

            if (_phase == MatchPhase.Workday && Now < _startWorkAt)
            {
                return; // People are still reading who they are.
            }

            if (_phase == MatchPhase.MatchOver)
            {
                if (!_inMeeting)
                {
                    _inMeeting = true;
                    Begin(AfterTheMatch());
                }

                Step();
                return;
            }

            React();
            if (_phase == MatchPhase.Boardroom)
            {
                if (!_inMeeting || _steps.Count == 0)
                {
                    _inMeeting = true;
                    Begin(Meeting());
                }
            }
            else if (Now >= _nextThink)
            {
                _nextThink = Now + ThinkEvery;
                Think();
            }

            Step();
        }

        // ------------------------------------------------------------------
        // Choosing
        // ------------------------------------------------------------------

        private void Think()
        {
            BotAction best = null;
            float bestScore = 0f;
            List<(BotAction action, float score)> options = new List<(BotAction, float)>();
            foreach (BotAction action in _actions)
            {
                float score = Worth(action);
                if (score <= 0f)
                {
                    continue;
                }

                options.Add((action, score));
                if (score > bestScore)
                {
                    best = action;
                    bestScore = score;
                }
            }

            if (_doing != null)
            {
                // Finishing something is worth more than starting something similar.
                float current = Mathf.Max(Worth(_doing), _doingScore - 20f);
                if (best == null || best == _doing || bestScore < current + SwitchMargin)
                {
                    return;
                }
            }
            else if (options.Count > 1 && Random.value < _skill.Blunder)
            {
                // Everybody has a dumb idea sometimes.
                (best, bestScore) = options.OrderByDescending(o => o.score).Take(4).OrderBy(_ => Random.value).First();
            }

            if (best == null)
            {
                return;
            }

            Drop(false);
            _doing = best;
            _doingScore = bestScore;
            _ok = false;
            Begin(best.Steps());
        }

        private float Worth(BotAction action)
        {
            if (Now < action.ReadyAt)
            {
                return 0f;
            }

            float score = action.Score();
            if (score <= 0f)
            {
                return 0f;
            }

            score += Personas.Lean(Persona, action.Kind);
            if (action.HideFrom != null)
            {
                FirmId eyes = action.HideFrom();
                foreach (Sighting seen in Senses.Visible)
                {
                    if (seen.Who.firmId == eyes && !seen.Down)
                    {
                        // Once it has made up its mind, a passer-by only makes it nervous.
                        score -= action == _doing && !InRivalOffice ? 12f : eyes == Mine ? 30f : _bag.disguisedAsFirm == eyes ? 20f : 50f;
                        break;
                    }
                }
            }

            if (!IsMole && Plotting && CarryingGear && (action.Kind == ActionKind.Work || action.Kind == ActionKind.Idle))
            {
                // On a mission. The emails can wait.
                score -= 28f;
            }

            if (Now - action.FailedAt < 30f)
            {
                score -= 25f;
            }

            Vector3? place = action.Place?.Invoke();
            if (place.HasValue)
            {
                score -= Mathf.Min(15f, BotNav.Flat(place.Value - Body.Position).magnitude * 0.35f);
            }

            return Mathf.Max(0f, score);
        }

        // ------------------------------------------------------------------
        // Carrying out steps. A step can wait a frame (null), some seconds (a number) or for more steps.
        // ------------------------------------------------------------------

        private void Begin(IEnumerator steps)
        {
            _steps.Clear();
            _steps.Push(steps);
            _wakeAt = 0f;
        }

        private void Step()
        {
            // Several instant steps may run in one frame, but never forever.
            for (int i = 0; i < 12 && _steps.Count > 0 && Now >= _wakeAt; i++)
            {
                IEnumerator top = _steps.Peek();
                if (!top.MoveNext())
                {
                    if (_steps.Count > 0 && _steps.Peek() == top)
                    {
                        _steps.Pop();
                    }

                    if (_steps.Count == 0 && _doing != null)
                    {
                        Drop(true);
                    }

                    continue;
                }

                switch (top.Current)
                {
                    case IEnumerator more:
                        _steps.Push(more);
                        break;
                    case float seconds:
                        _wakeAt = Now + seconds;
                        return;
                    default:
                        return;
                }
            }
        }

        private void Drop(bool finished)
        {
            if (_doing != null)
            {
                Tally.TryGetValue(_doing.Name, out (int done, int failed) tally);
                bool good = finished && _ok;
                Tally[_doing.Name] = good ? (tally.done + 1, tally.failed) : (tally.done, tally.failed + 1);
                if (finished)
                {
                    _doing.ReadyAt = Now + _doing.Cooldown * Random.Range(0.8f, 1.25f);
                    if (!_ok)
                    {
                        _doing.FailedAt = Now;
                    }
                }
            }

            _doing = null;
            _doingScore = 0f;
            _steps.Clear();
            _wakeAt = 0f;
            Body.Stop();
            Body.LookAt(null);
        }

        private BotAction Add(string name, ActionKind kind, Func<float> score, Func<IEnumerator> steps, float cooldown = 3f, Func<Vector3?> place = null, Func<FirmId> hideFrom = null)
        {
            BotAction action = new BotAction { Name = name, Kind = kind, Score = score, Steps = steps, Cooldown = cooldown, Place = place, HideFrom = hideFrom };
            _actions.Add(action);
            return action;
        }

        // ------------------------------------------------------------------
        // Small helpers shared by every kind of action
        // ------------------------------------------------------------------

        private bool DuringWork => _phase == MatchPhase.Workday;

        private ItemType Hand => _bag.visibleHandItem;

        private ItemType Pocket => _bag.ServerGetHiddenPocketItem();

        private bool Has(ItemType item) => Hand == item || Pocket == item;

        /// <summary>Gets something from the pocket into the hand. False if it isn't there or won't swap.</summary>
        private bool TakeInHand(ItemType item)
        {
            if (Hand != item && Pocket == item)
            {
                _bag.ServerSwapHandAndPocket();
                if (Hand != item)
                {
                    _bag.ServerForceDropVisibleHand(transform.forward);
                    _bag.ServerSwapHandAndPocket();
                }
            }

            return Hand == item;
        }

        private void EmptyHand()
        {
            if (Hand == ItemType.None)
            {
                return;
            }

            if (Pocket == ItemType.None && ItemMetadata.FitsInHiddenPocket(Hand))
            {
                _bag.ServerSwapHandAndPocket();
            }
            else
            {
                _bag.ServerForceDropVisibleHand(transform.forward);
            }
        }

        /// <summary>Stations don't move, so each is looked up once.</summary>
        private static class Office
        {
            private static readonly Dictionary<Type, Component[]> Found = new Dictionary<Type, Component[]>();

            public static IEnumerable<T> All<T>() where T : Component
            {
                if (!Found.TryGetValue(typeof(T), out Component[] things) || things.Length == 0 || things[0] == null)
                {
                    things = FindObjectsByType<T>().Cast<Component>().ToArray();
                    Found[typeof(T)] = things;
                }

                return things.Cast<T>();
            }
        }

        private static T StationOf<T>(FirmId firm) where T : Component
        {
            float side = firm == FirmId.FirmA ? -1f : 1f;
            return Office.All<T>().FirstOrDefault(t => t != null && t.transform.position.x * side > 0f);
        }

        private static IEnumerable<DeskTerminalInteractable> DesksOf(FirmId firm, bool boss)
        {
            float side = firm == FirmId.FirmA ? -1f : 1f;
            return Office.All<DeskTerminalInteractable>().Where(d => d != null && d.isBossTerminal == boss && d.transform.position.x * side > 0f);
        }

        private WorldPickupItem NearestPickup(Func<ItemType, bool> wanted, FirmId room)
        {
            return FindObjectsByType<WorldPickupItem>()
                .Where(p => wanted(p.itemType) && (room == FirmId.None || BotSenses.RoomOf(p.transform.position) == room))
                .OrderBy(p => (p.transform.position - Body.Position).sqrMagnitude)
                .FirstOrDefault();
        }

        private bool MatesAlready(string doing)
        {
            return BotManager.Instance.Brains.Any(b => b != this && b.Mine == Mine && b._doing != null && b._doing.Name == doing);
        }

        private void Say(string line)
        {
            if (_speech != null && Now >= _nextWord)
            {
                _nextWord = Now + 2.2f;
                _speech.ServerSay(line);
                BotManager.Log($"{Me.displayName}: \"{line}\"");
            }
        }

        private float _nextWord;
    }
}
