using System.Collections.Generic;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>Everything bots say. {0} is always a person's name.</summary>
    public static class BotLines
    {
        public static readonly string[] Chat =
        {
            "Is it Friday?", "I love spreadsheets. Help me.", "Who keeps taking my stapler?", "Let's circle back.", "Per my last email.",
            "I have no idea what we sell.", "My therapist says hi.", "Is the coffee free?", "I'm in back to back meetings.", "Buy low, cry high.",
            "I put HONK in my pension.", "Synergy!", "I faked my CV. Kidding. Mostly.", "This tie is a clip-on.", "Do we get dental?",
            "Reply all. Always reply all.", "I peaked in middle management.", "My chair squeaks in B flat.", "Who ate my yoghurt?", "I'm only here for the pens.",
            "Let's take this offline.", "I thought this was a bakery.", "The printer knows what it did.", "I have a degree in this. Somewhere.", "Smile. They're watching."
        };

        public static readonly string[] Waiting = { "Are we starting soon?", "I ironed my shirt for this.", "Nice office.", "So, what do you do?", "First day. Be gentle." };
        public static readonly string[] Intruder = { "Hey! You don't work here!", "Intruder! Somebody stop them!", "Wrong office, pal!", "Security! Oh wait, that's us." };
        public static readonly string[] Impostor = { "That's not {0}! {0} is over there!", "Two {0}s? One of you is lying!", "Nice suit. It's {0}'s suit!" };
        public static readonly string[] Body = { "{0} is down! Help!", "Somebody bonked {0}!", "{0}? Why are you in your underwear?" };
        public static readonly string[] Dark = { "Who turned off the lights?!", "I can't see my losses!", "The breaker! Somebody cut it!" };
        public static readonly string[] Fire = { "FIRE! Save the coffee!", "Something's burning!", "That's not my cooking!" };
        public static readonly string[] Denial = { "Me? I was at my desk!", "That's slander.", "I want a lawyer.", "You're just jealous of my numbers.", "Wow. After everything I did for this firm." };
        public static readonly string[] Ow = { "Ow! HR!", "Yes Boss! Working!", "I felt that in my pension." };
        public static readonly string[] Hired = { "My first crime! I won't let you down.", "I've trained my whole life for this.", "What's the dental plan for criminals?" };
        public static readonly string[] Fired = { "{0}, clean out your desk.", "{0}, you're an Intern now.", "{0}, here's your broom." };
        public static readonly string[] Star = { "I want to thank my spreadsheet.", "It should have been me.", "Clap, everyone. Clap." };
        public static readonly string[] Won = { "Drinks on the company!", "I'm buying a boat.", "Is this going on my CV?", "I did nothing and I'd do it again." };
        public static readonly string[] Lost = { "I blame marketing.", "We have marketing?", "At least I kept the stapler.", "My mum was right.", "Are you hiring?" };
        public static readonly string[] Poor = { "We're doomed.", "Can we sell the chairs?", "I blame the weather." };
        public static readonly string[] Rich = { "Bonus time!", "I'm a genius.", "Told you so." };
        public static readonly string[] BuyTip = { "{0} is going up. Buy it!", "Get {0} now!", "My gut says {0}." };
        public static readonly string[] SellTip = { "Dump {0}!", "{0} is about to sink.", "Sell {0}. Trust me." };
        public static readonly string[] FakeTip = { "That {0} email is fake. Don't touch it.", "The {0} tip is a scam. Look at the spelling." };
        public static readonly string[] Phone = { "They don't suspect a thing.", "Our breaker is unguarded.", "I'm sitting in their chair right now.", "Their coffee is awful. Extract me.", "I made them buy high. You're welcome.", "Send someone. The back door is open." };
        public static readonly string[] BossPhone = { "Good. Keep smiling.", "Make them buy the wrong stock.", "Cut their lights when nobody's looking.", "Your bonus is in the plant pot." };

        public static string Accusation(Deed reason, string name, FirmId firm)
        {
            string line = reason switch
            {
                Deed.CutPower => Pick("I saw {0} cut the power!", "{0} was at the breaker with cutters!"),
                Deed.StartedFire => Pick("{0} started the fire. I saw it!", "{0} has a lighter and no manners."),
                Deed.SpikedCoffee => Pick("{0} put something in the coffee!", "Don't drink it. {0} touched it."),
                Deed.PlantedEmail => Pick("{0} plugged something into a PC!", "{0} planted that email!"),
                Deed.Bonked => Pick("{0} bonked somebody!", "{0} has a mallet and I've seen it swing."),
                Deed.RobbedSafe => Pick("{0} emptied the safe!", "{0} walked off with a bag of money!"),
                Deed.DraggedBody => Pick("{0} was dragging somebody!", "Ask {0} what's in the cupboard."),
                Deed.UsedPhone => Pick("{0} was whispering to a second phone.", "Who does {0} keep texting?"),
                Deed.HeldContraband => Pick("Why was {0} holding that?", "{0} is carrying something they shouldn't."),
                Deed.CookedBooks => Pick("{0} spends a lot of time at the printer.", "{0}'s numbers smell funny."),
                Deed.NearTrouble => Pick("{0} was right there when it happened.", "Funny how {0} is always nearby."),
                _ => Pick("I don't trust {0}.", "It's {0}. Look at that face.", "Has anyone actually seen {0} work?", "{0} has been weird all day.")
            };
            return string.Format(line, name);
        }

        private static readonly Queue<string> Recent = new Queue<string>();

        /// <summary>A random line, avoiding ones somebody used a moment ago.</summary>
        public static string Pick(params string[] options)
        {
            string line = options[Random.Range(0, options.Length)];
            for (int i = 0; i < 8 && Recent.Contains(line); i++)
            {
                line = options[Random.Range(0, options.Length)];
            }

            Recent.Enqueue(line);
            if (Recent.Count > 12)
            {
                Recent.Dequeue();
            }

            return line;
        }
    }
}
