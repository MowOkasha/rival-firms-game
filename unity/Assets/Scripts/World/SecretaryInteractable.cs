using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Bribeable Reception Secretary (either firm-specific when guardedFirm is set, or neutral lobby).
    /// Own-firm employees get a friendly greeting; opposing-firm players can pay a $2,000 bribe
    /// from firm liquid cash for a 60-second Visitor Pass into the guarded firm's office.
    /// </summary>
    public class SecretaryInteractable : NetworkBehaviour, IMultiInteractable
    {
        public const float BribeCost = 2000f;
        public const float VisitorPassDuration = 60f;

        [Header("Firm Reception Configuration")]
        [Tooltip("If set to FirmA or FirmB, this secretary guards that specific firm's reception.")]
        [SerializeField] public FirmId guardedFirm = FirmId.None;

        // Host only: when somebody paid to get past.
        private readonly List<double> _bribes = new List<double>();

        /// <summary>What a receptionist admits to their own firm. Never who, only that it happened.</summary>
        [Server]
        private string ServerReport()
        {
            _bribes.RemoveAll(t => NetworkTime.time - t > 150d);
            if (_bribes.Count == 0)
            {
                return new[] { "All quiet. Nobody paid me. I mean, nobody came.", "Nothing to report. Love your shoes.", "Quiet day. Suspiciously quiet." }[Random.Range(0, 3)];
            }

            double ago = NetworkTime.time - _bribes[_bribes.Count - 1];
            return $"Somebody from the other firm came through {(ago < 60d ? "just now" : "a minute or two ago")}. I may have helped.";
        }

        [TargetRpc]
        private void TargetSay(NetworkConnectionToClient target, string line)
        {
            if (TryGetComponent(out AmbientOfficeNpc npc))
            {
                npc.Say(line);
            }
        }

        private const int Main = 1;
        private const int Chat = 2;
        public const int VisitBoss = 3;
        private const float InterviewPassSeconds = 90f;

        /// <summary>Interns looking for a job, and people who used to work here, get in free.</summary>
        private bool MayVisitBoss(NetworkedPlayerController player)
        {
            return guardedFirm != FirmId.None && player.firmId != guardedFirm && (player.role == FirmRole.Intern || (player.hiredFrom == guardedFirm && player.role != FirmRole.Boss));
        }

        public void AddChoices(NetworkedPlayerController player, List<Choice> choices)
        {
            if (MayVisitBoss(player))
            {
                choices.Add(new Choice(VisitBoss, player.role == FirmRole.Intern ? "I'm here for a job interview" : "I left my jacket here"));
            }

            choices.Add(new Choice(Main, player.firmId == guardedFirm ? "Who came by today?" : $"Bribe for a visitor pass (${BribeCost:N0})"));
            choices.Add(new Choice(Chat, "Small talk"));
        }

        [Server]
        public void ServerChoose(NetworkedPlayerController player, int id)
        {
            if (id == Main)
            {
                ServerInteract(player);
                return;
            }

            if (id == VisitBoss && MayVisitBoss(player))
            {
                player.GetComponent<PlayerInventory>().ServerGrantVisitorPass(guardedFirm, InterviewPassSeconds);
                player.TargetTradeFeedback(player.connectionToClient, true, $"Visitor pass for {InterviewPassSeconds:0} seconds. The Boss's office is at the far end.");
                if (player.connectionToClient != null)
                {
                    TargetSay(player.connectionToClient, player.role == FirmRole.Intern ? "Another one? Far end. Don't touch anything." : "Sure, your 'jacket'. Be quick.");
                }

                return;
            }

            if (player.firmId == guardedFirm)
            {
                PlayerTasks.Done(player, TaskId.GreetReception);
            }

            if (player.connectionToClient != null)
            {
                TargetSay(player.connectionToClient, new[] { "I've read all your mail. Nice mail.", "The phone rang once. I was scared.", "You have a lovely face for a visitor badge.", "I get paid the same either way, darling." }[Random.Range(0, 4)]);
            }
        }

        public bool CanInteract(NetworkedPlayerController player)
        {
            return player != null && player.firmId != FirmId.None;
        }

        public string GetInteractionPrompt(NetworkedPlayerController player)
        {
            if (player == null || player.firmId == FirmId.None)
            {
                return guardedFirm != FirmId.None
                    ? $"{FirmNames.Get(guardedFirm)} Secretary"
                    : "Lobby Secretary";
            }

            if (guardedFirm != FirmId.None)
            {
                string firmName = FirmNames.Get(guardedFirm);
                if (player.firmId == guardedFirm)
                {
                    return "Ask reception who came by";
                }

                PlayerInventory firmInv = player.GetComponent<PlayerInventory>();
                if (firmInv != null && firmInv.HasValidVisitorPassFor(guardedFirm))
                {
                    return $"{firmName} Secretary (Visitor Pass Active)";
                }

                return $"Bribe {firmName} Secretary ($2,000 for 60s Visitor Pass)";
            }

            FirmId rivalFirm = player.firmId == FirmId.FirmA ? FirmId.FirmB : FirmId.FirmA;
            PlayerInventory inventory = player.GetComponent<PlayerInventory>();
            if (inventory != null && inventory.HasValidVisitorPassFor(rivalFirm))
            {
                return "Lobby Secretary (Visitor Pass Active)";
            }

            return $"Bribe Secretary ($2,000 for 60s {FirmNames.Get(rivalFirm)} Visitor Keycard)";
        }

        [Server]
        public void ServerInteract(NetworkedPlayerController player)
        {
            if (player == null || player.firmId == FirmId.None)
            {
                return;
            }

            if (guardedFirm != FirmId.None && player.firmId == guardedFirm)
            {
                PlayerTasks.Done(player, TaskId.GreetReception);
                if (player.connectionToClient != null)
                {
                    TargetSay(player.connectionToClient, ServerReport());
                }

                return;
            }

            FirmId targetFirm = guardedFirm != FirmId.None
                ? guardedFirm
                : (player.firmId == FirmId.FirmA ? FirmId.FirmB : FirmId.FirmA);

            PlayerInventory inventory = player.GetComponent<PlayerInventory>();
            if (inventory == null)
            {
                return;
            }

            if (inventory.HasValidVisitorPassFor(targetFirm))
            {
                if (player.connectionToClient != null)
                {
                    player.TargetTradeFeedback(
                        player.connectionToClient,
                        false,
                        $"You already have an active Visitor Pass for {FirmNames.Get(targetFirm)}.");
                }
                return;
            }

            if (MarketManager.Instance == null)
            {
                if (player.connectionToClient != null)
                {
                    player.TargetTradeFeedback(
                        player.connectionToClient,
                        false,
                        "Firm accounts are currently unavailable.");
                }
                return;
            }

            bool paid = MarketManager.Instance.ServerDeductLiquidCash(player.firmId, BribeCost);
            if (!paid)
            {
                if (player.connectionToClient != null)
                {
                    player.TargetTradeFeedback(
                        player.connectionToClient,
                        false,
                        $"Insufficient liquid cash to bribe Secretary (need ${BribeCost:N0}).");
                }
                return;
            }

            inventory.ServerGrantVisitorPass(targetFirm, VisitorPassDuration);

            // Also give the physical VisitorPass item if pocket or hand has room.
            if (inventory.visibleHandItem != ItemType.VisitorPass &&
                inventory.ServerGetHiddenPocketItem() != ItemType.VisitorPass)
            {
                inventory.ServerTryPickup(ItemType.VisitorPass);
            }

            MarketManager.Instance.ServerRecordDailyStat("bribe");
            _bribes.Add(NetworkTime.time);
            if (player.connectionToClient != null)
            {
                TargetSay(player.connectionToClient, "I never saw you. Sixty seconds, darling.");
            }

            if (player.connectionToClient != null)
            {
                player.TargetTradeFeedback(
                    player.connectionToClient,
                    true,
                    $"Bribed {FirmNames.Get(targetFirm)} Secretary (-$2k)! You have a 60s Visitor Pass for {FirmNames.Get(targetFirm)}.");
            }
        }
    }
}
