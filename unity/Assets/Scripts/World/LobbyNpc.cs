using System.Collections.Generic;
using System.Linq;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>The regulars in the lobby. Each has one thing to offer, and only whoever asks hears the answer.</summary>
    [RequireComponent(typeof(AmbientOfficeNpc))]
    public class LobbyNpc : NetworkBehaviour, IMultiInteractable
    {
        public enum Job : byte
        {
            Barista = 0,

            /// <summary>Sells what people have against a colleague.</summary>
            Snitch = 1,

            /// <summary>Sells a rough idea of what the rivals are worth.</summary>
            Gossip = 2,

            /// <summary>A free stock tip. Right most of the time.</summary>
            FinanceBro = 3,

            /// <summary>Hands out something he shouldn't have.</summary>
            Dealer = 4
        }

        public const int SnitchPrice = 300;
        public const int GossipPrice = 400;
        private const float TipIsRight = 0.7f;
        private const double Pause = 1.5d;

        [SerializeField] public Job job;

        // Host only: who has already had theirs today.
        private readonly Dictionary<uint, int> _served = new Dictionary<uint, int>();
        private readonly Dictionary<uint, double> _next = new Dictionary<uint, double>();
        private AmbientOfficeNpc _npc;

        private static readonly ItemType[] Junk = { ItemType.Lighter, ItemType.Cigarettes, ItemType.Wrench };

        private void Awake() => _npc = GetComponent<AmbientOfficeNpc>();

        private string Name => _npc != null ? _npc.npcName : "them";

        public bool CanInteract(NetworkedPlayerController player) => player != null && player.firmId != FirmId.None;

        private const int Service = 1;
        private const int Chat = 2;
        private const int Point = 3;

        public void AddChoices(NetworkedPlayerController player, List<Choice> choices)
        {
            choices.Add(new Choice(Service, job switch
            {
                Job.Barista => "Order a coffee",
                Job.Snitch => $"Dirt on a colleague (${SnitchPrice})",
                Job.Gossip => $"What are the rivals worth? (${GossipPrice})",
                Job.FinanceBro => "Ask for a stock tip",
                _ => "What's in the bag?"
            }));
            choices.Add(new Choice(Chat, "Small talk"));
            choices.Add(new Choice(Point, "Seen any rivals?"));
        }

        [Server]
        public void ServerChoose(NetworkedPlayerController player, int id)
        {
            if (id == Service)
            {
                ServerInteract(player);
            }
            else if (player.connectionToClient != null)
            {
                TargetSay(player.connectionToClient, id == Chat ? SmallTalk() : ServerWhoCameBy(player));
            }
        }

        private string SmallTalk()
        {
            return job switch
            {
                Job.Barista => Pick("I have a degree in finance. I make foam.", "People say I'm bitter. That's the beans.", "Decaf is a personality test. You passed."),
                Job.Snitch => Pick("My door is always open. I can hear everything.", "We're a family here. I have files on my family too.", "Smile. It's in your contract."),
                Job.Gossip => Pick("I've been on this chair since 1998.", "You look tired. Everyone's saying it.", "Somebody stole my yogurt. I know who."),
                Job.FinanceBro => Pick("I don't have a job. I have a mindset.", "Sleep is a bear market, bro.", "I lost everything twice. That's called experience."),
                _ => Pick("I've been an intern for six years.", "Are you my new boss? Please be nice.", "I'm not paid. I'm exposed.")
            };
        }

        /// <summary>Counts people from the other firm in the lobby. No names, because they can't tell either.</summary>
        [Server]
        private static string ServerWhoCameBy(NetworkedPlayerController player)
        {
            int count = BotManager.Everyone.Count(p => p != null && !p.isAway && p != player && p.firmId != player.firmId && OfficeZones.IsInNeutralZone(p.transform.position));
            return count == 0 ? Pick("No suits but yours.", "Just you and me.") : count == 1 ? "One of them is here right now. Don't look." : $"{count} of them are in this room. Act normal.";
        }

        public string GetInteractionPrompt(NetworkedPlayerController player)
        {
            return job switch
            {
                Job.Barista => $"Get a coffee from {Name}",
                Job.Snitch => $"Ask {Name} about your colleagues (${SnitchPrice} of your own pay)",
                Job.Gossip => $"Ask {Name} what the rivals are worth (${GossipPrice} of your own pay)",
                Job.FinanceBro => $"Ask {Name} for a stock tip",
                _ => $"Ask {Name} what's in the bag"
            };
        }

        [Server]
        public void ServerInteract(NetworkedPlayerController player)
        {
            if (!CanInteract(player) || (_next.TryGetValue(player.netId, out double next) && NetworkTime.time < next))
            {
                return;
            }

            _next[player.netId] = NetworkTime.time + Pause;
            string line = ServerAnswer(player);
            if (player.connectionToClient != null)
            {
                TargetSay(player.connectionToClient, line);
            }
        }

        private static string Pick(params string[] lines) => lines[Random.Range(0, lines.Length)];

        [Server]
        public string ServerAnswer(NetworkedPlayerController player)
        {
            MatchLoopManager match = MatchLoopManager.Instance;
            if (match == null || match.currentPhase != MatchPhase.Workday)
            {
                return Pick("Shouldn't you be working?", "Come back when the day starts.", "I'm on my break.");
            }

            bool hadTheirs = _served.TryGetValue(player.netId, out int day) && day == match.currentDay;
            string answer;
            switch (job)
            {
                case Job.Barista:
                    if (!player.TryGetComponent(out PlayerInventory cup) || !cup.ServerTryPickup(ItemType.CoffeeCup))
                    {
                        return "You need a free hand, pal.";
                    }

                    PlayerTasks.Done(player, TaskId.CafeCoffee);
                    return Pick("One oat flat white. It's just milk.", "Careful, it's hot. Legally I have to say that.", "I spelled your name wrong. On purpose.");

                case Job.Snitch:
                    if (hadTheirs)
                    {
                        return Pick("That's all I know today.", "I've said too much. And I'd do it again.");
                    }

                    List<string> dirt = BotManager.Everyone
                        .Where(p => p != null && p != player && p.firmId == player.firmId && CaseFile.Against(p.netId).Length > 0)
                        .Select(p => $"{p.displayName}? {CaseFile.Against(p.netId)}").ToList();
                    if (dirt.Count == 0)
                    {
                        return "Nobody at your firm has done anything yet. Boring. Keep your money.";
                    }

                    if (!Charge(player, SnitchPrice))
                    {
                        return $"Talk is ${SnitchPrice}. Your own money.";
                    }

                    answer = dirt[Random.Range(0, dirt.Count)];
                    break;

                case Job.Gossip:
                    if (hadTheirs)
                    {
                        return Pick("Ask me tomorrow, sweetie.", "I don't repeat gossip. So listen the first time.");
                    }

                    if (MarketManager.Instance == null || !Charge(player, GossipPrice))
                    {
                        return $"Gossip costs ${GossipPrice}, sweetie. Your own money.";
                    }

                    FirmId rivals = player.firmId == FirmId.FirmA ? FirmId.FirmB : FirmId.FirmA;
                    float rough = Mathf.Round(MarketManager.Instance.GetFirmFinance(rivals).netWorth / 20000f) * 20f;
                    answer = $"{FirmNames.Get(rivals)}? Somewhere around ${rough:0}k. You didn't hear it from me.";
                    break;

                case Job.FinanceBro:
                    if (hadTheirs)
                    {
                        return Pick("One tip a day, bro. I have a brand.", "Bro. Patience is an asset class.");
                    }

                    if (MarketManager.Instance == null || !MarketManager.Instance.ServerPeekNextMove(out string company, out bool up))
                    {
                        return "Market's asleep, bro. Ask me in a minute.";
                    }

                    up = Random.value < TipIsRight ? up : !up;
                    answer = up ? $"{company} is going to the MOON, bro. Trust me." : $"{company} is COOKED, bro. Get out.";
                    break;

                default:
                    if (hadTheirs)
                    {
                        return Pick("I'm all out. Please don't tell my boss.", "The bag is empty. Like me.");
                    }

                    ItemType item = Junk[Random.Range(0, Junk.Length)];
                    if (!player.TryGetComponent(out PlayerInventory bag) || !bag.ServerTryPickup(item))
                    {
                        return "Your hands are full. So is my bag.";
                    }

                    answer = $"Here, take my {ItemMetadata.GetDisplayName(item).ToLowerInvariant()}. I found it. Don't ask.";
                    break;
            }

            _served[player.netId] = match.currentDay;
            return answer;
        }

        /// <summary>Called each morning, so a new match on the same day number starts fresh too.</summary>
        [Server]
        public static void ServerNewDay()
        {
            foreach (LobbyNpc npc in FindObjectsByType<LobbyNpc>())
            {
                npc._served.Clear();
            }
        }

        [Server]
        private static bool Charge(NetworkedPlayerController player, int price)
        {
            if (player.careerEarnings < price)
            {
                return false;
            }

            player.careerEarnings -= price;
            return true;
        }

        [TargetRpc]
        private void TargetSay(NetworkConnectionToClient target, string line) => _npc.Say(line);
    }
}
