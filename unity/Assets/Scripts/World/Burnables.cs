using System.Collections.Generic;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>Anything that can be set on fire and put out again.</summary>
    public interface IBurnable
    {
        bool IsBurning { get; }

        /// <summary>None for the lobby.</summary>
        FirmId BurnFirm { get; }

        Vector3 FirePoint { get; }

        /// <summary>Somebody put it out.</summary>
        void ServerPutOut(NetworkedPlayerController hero);

        /// <summary>The sprinklers, or a new match, put it out.</summary>
        void ServerDouse();
    }

    public static class Burnables
    {
        private static readonly List<IBurnable> Things = new List<IBurnable>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Things.Clear();

        public static IReadOnlyList<IBurnable> All => Things;

        public static void Add(IBurnable thing)
        {
            if (!Things.Contains(thing))
            {
                Things.Add(thing);
            }
        }

        public static void Remove(IBurnable thing) => Things.Remove(thing);

        /// <summary>Something burning in this firm's office, or in the lobby for None.</summary>
        public static IBurnable FireIn(FirmId firm)
        {
            foreach (IBurnable thing in Things)
            {
                if (thing.IsBurning && thing.BurnFirm == firm)
                {
                    return thing;
                }
            }

            return null;
        }
    }
}
