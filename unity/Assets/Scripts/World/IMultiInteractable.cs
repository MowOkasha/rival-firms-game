using System.Collections.Generic;

namespace RivalFirms
{
    /// <summary>One thing you can do with something, as shown on the wheel.</summary>
    public struct Choice
    {
        public int Id;
        public string Label;

        public Choice(int id, string label)
        {
            Id = id;
            Label = label;
        }
    }

    /// <summary>
    /// Something with more than one use. Tapping E does the first choice; holding E opens a wheel with all of them.
    /// </summary>
    public interface IMultiInteractable : IInteractable
    {
        /// <summary>Everything this player could do right now, the most likely first.</summary>
        void AddChoices(NetworkedPlayerController player, List<Choice> choices);

        /// <summary>Host only. Called with an id that <see cref="AddChoices"/> offers this player at this moment.</summary>
        void ServerChoose(NetworkedPlayerController player, int id);
    }
}
