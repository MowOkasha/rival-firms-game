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
}
