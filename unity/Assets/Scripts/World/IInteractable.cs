namespace RivalFirms
{
    /// <summary>
    /// Contract for world objects that a player can interact with via server-validated commands.
    /// </summary>
    public interface IInteractable
    {
        /// <summary>
        /// Returns whether the given player is currently allowed to interact with this object.
        /// </summary>
        bool CanInteract(NetworkedPlayerController interactor);

        /// <summary>
        /// Returns the short UI prompt shown when the local player looks at this object.
        /// </summary>
        string GetInteractionPrompt(NetworkedPlayerController interactor);

        /// <summary>
        /// Executes the authoritative interaction on the server.
        /// </summary>
        void ServerInteract(NetworkedPlayerController interactor);
    }

    /// <summary>Something that takes a while. The player has to keep holding E and keep looking at it.</summary>
    public interface IHoldInteractable : IInteractable
    {
        /// <summary>Seconds this player would need right now, or 0 if one press is enough.</summary>
        float HoldSeconds(NetworkedPlayerController interactor);
    }

    /// <summary>A row of arrows to type, a few times over.</summary>
    public readonly struct KeyPuzzleRules
    {
        public readonly string Title;
        public readonly int Rows;
        public readonly int Keys;
        public readonly float SecondsPerRow;

        public KeyPuzzleRules(string title, int rows, int keys, float secondsPerRow)
        {
            Title = title;
            Rows = rows;
            Keys = keys;
            SecondsPerRow = secondsPerRow;
        }
    }

    /// <summary>Something that only works after typing arrows correctly. Hands that are quick and careful finish sooner.</summary>
    public interface IKeyPuzzle : IInteractable
    {
        /// <summary>No rows means a plain press is enough right now.</summary>
        KeyPuzzleRules PuzzleFor(NetworkedPlayerController player);

        /// <summary>Bots don't type. They need this long instead.</summary>
        float BotSeconds(NetworkedPlayerController player);
    }
}
