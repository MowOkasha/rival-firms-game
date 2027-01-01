namespace RivalFirms
{
    public enum BotSkill
    {
        Easy,
        Normal,
        Hard
    }

    /// <summary>
    /// What difficulty changes: how fast and how well a bot thinks. It never changes the rules, and no level lets a bot
    /// know something it hasn't seen or heard.
    /// </summary>
    public readonly struct SkillInfo
    {
        /// <summary>Seconds of looking before it registers what it sees.</summary>
        public readonly float Reaction;

        /// <summary>Seconds until it forgets a sighting.</summary>
        public readonly float Memory;

        /// <summary>How often it picks something other than its best idea.</summary>
        public readonly float Blunder;

        /// <summary>How often it times its plans with other bots on its team.</summary>
        public readonly float Teamwork;

        /// <summary>How often it notices a misspelled sender.</summary>
        public readonly float SpotFake;

        /// <summary>How often it picks the right code while hacking.</summary>
        public readonly float HackAccuracy;

        /// <summary>Degrees its throws can be off by.</summary>
        public readonly float AimError;

        private SkillInfo(float reaction, float memory, float blunder, float teamwork, float spotFake, float hackAccuracy, float aimError)
        {
            Reaction = reaction;
            Memory = memory;
            Blunder = blunder;
            Teamwork = teamwork;
            SpotFake = spotFake;
            HackAccuracy = hackAccuracy;
            AimError = aimError;
        }

        public static SkillInfo Of(BotSkill skill)
        {
            return skill switch
            {
                BotSkill.Easy => new SkillInfo(1.5f, 20f, 0.30f, 0f, 0.25f, 0.60f, 9f),
                BotSkill.Hard => new SkillInfo(0.35f, 180f, 0.03f, 1f, 0.90f, 0.95f, 2f),
                _ => new SkillInfo(0.8f, 60f, 0.12f, 0.5f, 0.60f, 0.80f, 5f)
            };
        }
    }

    public enum Persona
    {
        Steady,
        Sneaky,
        Coward,
        Hothead,
        Lazy
    }

    /// <summary>What kind of thing an action is, so a personality can lean towards it or away from it.</summary>
    public enum ActionKind
    {
        Work,
        Fix,
        Crime,
        Fight,
        Flee,
        Social,
        Idle
    }

    public static class Personas
    {
        public static float Lean(Persona persona, ActionKind kind)
        {
            return (persona, kind) switch
            {
                (Persona.Sneaky, ActionKind.Crime) => 15f,
                (Persona.Sneaky, ActionKind.Work) => -5f,
                (Persona.Sneaky, ActionKind.Fight) => -5f,
                (Persona.Coward, ActionKind.Flee) => 15f,
                (Persona.Coward, ActionKind.Fight) => -15f,
                (Persona.Coward, ActionKind.Crime) => -10f,
                (Persona.Hothead, ActionKind.Fight) => 15f,
                (Persona.Hothead, ActionKind.Flee) => -15f,
                (Persona.Hothead, ActionKind.Crime) => 5f,
                (Persona.Lazy, ActionKind.Idle) => 12f,
                (Persona.Lazy, ActionKind.Work) => -10f,
                (Persona.Lazy, ActionKind.Fix) => -15f,
                (Persona.Steady, ActionKind.Work) => 5f,
                _ => 0f
            };
        }
    }
}
