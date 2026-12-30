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
}
