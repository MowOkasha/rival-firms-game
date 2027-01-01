using System.Collections.Generic;
using System.Linq;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// What could be held against each person today. Everything in here is true, and most of it is innocent. Nobody can
    /// be voted out without at least one entry, so a vote is always about something that really happened.
    /// </summary>
    public static class CaseFile
    {
        public const int CluesPerPerson = 2;
        private const float NearMetres = 9f;

        // Host only. Goes to the firm's own meeting and nowhere else.
        private static readonly Dictionary<uint, List<(string clue, int weight)>> Notes = new Dictionary<uint, List<(string, int)>>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Notes.Clear();
        }

        public static void ServerNewDay() => Notes.Clear();

        public static void Note(NetworkedPlayerController who, string clue, int weight)
        {
            if (!NetworkServer.active || who == null || who.firmId == FirmId.None)
            {
                return;
            }

            if (!Notes.TryGetValue(who.netId, out List<(string clue, int weight)> list))
            {
                list = new List<(string, int)>();
                Notes[who.netId] = list;
            }

            if (list.All(n => n.clue != clue))
            {
                list.Add((clue, weight));
            }
        }

        /// <summary>Everybody from this firm who happened to be close by. The guilty one is usually among them.</summary>
        public static void NoteNearby(FirmId firm, Vector3 place, string clue, int weight)
        {
            if (!NetworkServer.active)
            {
                return;
            }

            foreach (NetworkIdentity identity in NetworkServer.spawned.Values)
            {
                if (identity != null && identity.TryGetComponent(out NetworkedPlayerController player) && player.firmId == firm && !player.isAway
                    && BotNav.Flat(player.transform.position - place).sqrMagnitude < NearMetres * NearMetres)
                {
                    Note(player, clue, weight);
                }
            }
        }

        public static string Against(uint netId)
        {
            return Notes.TryGetValue(netId, out List<(string clue, int weight)> list)
                ? string.Join(". ", list.OrderByDescending(n => n.weight).Take(CluesPerPerson).Select(n => n.clue)) + "."
                : string.Empty;
        }

        /// <summary>Turns something that just happened into a clue for the firm it happened to.</summary>
        public static void Saw(NetworkedPlayerController actor, Deed deed)
        {
            FirmId scene = OfficeZones.IsInsideOffice(FirmId.FirmA, actor.transform.position) ? FirmId.FirmA
                : OfficeZones.IsInsideOffice(FirmId.FirmB, actor.transform.position) ? FirmId.FirmB : FirmId.None;
            Vector3 place = actor.transform.position;
            switch (deed)
            {
                case Deed.CutPower:
                    NoteNearby(scene, place, "Was near the breaker when the power went", 3);
                    break;
                case Deed.StartedFire:
                    NoteNearby(scene, place, "Was right there when the fire started", 3);
                    if (scene == actor.firmId)
                    {
                        PlayerTasks.Done(actor, TaskId.MoleFire);
                    }

                    break;
                case Deed.SpikedCoffee:
                    NoteNearby(scene, place, "Was seen around the coffee machine", 2);
                    break;
                case Deed.PlantedEmail:
                    NoteNearby(scene, place, "Was close to the computer that got a fake email", 3);
                    break;
                case Deed.DraggedBody:
                    NoteNearby(scene, place, "Was close by when a body got dragged away", 3);
                    break;
                case Deed.UsedPhone:
                    NoteNearby(actor.firmId, place, "A strange phone buzzed near them", 2);
                    break;
                case Deed.CookedBooks:
                    Note(actor, "Spent time alone at the printer", 1);
                    break;
            }
        }
    }
}
