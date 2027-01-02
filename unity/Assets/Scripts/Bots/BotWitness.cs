using Mirror;

namespace RivalFirms
{
    public enum Deed
    {
        None,
        CutPower,
        StartedFire,
        SpikedCoffee,
        PlantedEmail,
        CookedBooks,
        Bonked,
        Threw,
        Slapped,
        UsedPhone,
        HeldContraband,
        Trespassed,
        NearTrouble,
        WasAccused,
        DraggedBody,
        RobbedSafe
    }

    /// <summary>
    /// The game reports a deed here as it happens. Only bots who could actually see it at that moment remember it, and
    /// they remember the face they saw, so a stolen suit still gets the wrong person blamed.
    /// </summary>
    public static class BotWitness
    {
        public static void Saw(NetworkedPlayerController actor, Deed deed, NetworkedPlayerController victim = null)
        {
            if (!NetworkServer.active || actor == null || BotManager.Instance == null)
            {
                return;
            }

            CaseFile.Saw(actor, deed);
            BotManager.Log($"* {actor.displayName} ({actor.firmId}) {deed}{(victim != null ? " " + victim.displayName : string.Empty)}");
            if (deed == Deed.Bonked && victim != null)
            {
                BotManager.NoteBonk(victim);
            }

            foreach (BotBrain bot in BotManager.Instance.Brains)
            {
                if (bot.Me != actor)
                {
                    bot.Senses.Witness(actor, deed, victim);
                }
            }

            if (actor.Bot != null && actor.TryGetComponent(out BotBrain self))
            {
                self.DidSomething(deed);
            }
        }

        /// <summary>Who somebody looks like right now.</summary>
        public static uint FaceOf(NetworkedPlayerController player)
        {
            return player.TryGetComponent(out PlayerInventory inventory) && inventory.disguisedVictimNetId != 0u ? inventory.disguisedVictimNetId : player.netId;
        }
    }
}
