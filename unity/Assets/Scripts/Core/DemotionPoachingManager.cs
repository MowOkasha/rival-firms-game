using System;
using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Server-authoritative manager for Demotion (with loyal severance penalty),
    /// Redemption / Reinstatement, and changing firms. A Boss can send an offer, or an Intern can walk up and ask. Going
    /// back to spy for the old firm needs the old Boss to agree.
    /// </summary>
    public class DemotionPoachingManager : NetworkBehaviour
    {
        public const float LoyalSeveranceCost = 3000f;

        public static DemotionPoachingManager Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        // Server-only map of Intern netId -> Rival FirmId that sent a pending poach offer.
        private readonly Dictionary<uint, FirmId> _pendingPoachOffers = new Dictionary<uint, FirmId>();

        // Server-only: the job each Intern held before being demoted, so they get it back.
        private readonly Dictionary<uint, FirmRole> _roleBeforeDemotion = new Dictionary<uint, FirmRole>();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[DemotionPoachingManager] Multiple instances detected; keeping latest.", this);
            }

            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        [Server]
        public void ServerResetForNewMatch()
        {
            // Nobody starts a fresh match still demoted from the last one.
            foreach (NetworkIdentity identity in NetworkServer.spawned.Values)
            {
                if (identity != null
                    && identity.TryGetComponent(out NetworkedPlayerController player)
                    && player.role == FirmRole.Intern)
                {
                    player.role = ServerResolveReinstatedRole(player);
                }
            }

            _pendingPoachOffers.Clear();
            _roleBeforeDemotion.Clear();
            _asks.Clear();
            _mayAskAt.Clear();
        }

        [Server]
        public bool ServerDemotePlayer(NetworkedPlayerController boss, uint targetNetId, out string feedback)
        {
            feedback = string.Empty;

            if (boss == null || boss.role != FirmRole.Boss)
            {
                feedback = "Only the Firm Boss can demote employees.";
                return false;
            }

            if (boss.firmId != FirmId.FirmA && boss.firmId != FirmId.FirmB)
            {
                feedback = $"You must belong to {FirmNames.Get(FirmId.FirmA)} or {FirmNames.Get(FirmId.FirmB)}.";
                return false;
            }

            if (!TryFindPlayerByNetId(targetNetId, out NetworkedPlayerController target))
            {
                feedback = "Target employee not found.";
                return false;
            }

            if (target == boss || target.role == FirmRole.Boss)
            {
                feedback = "Cannot demote the Firm Boss.";
                return false;
            }

            if (target.firmId != boss.firmId)
            {
                feedback = "You can only demote employees in your own firm.";
                return false;
            }

            if (target.role == FirmRole.Intern)
            {
                feedback = $"{target.displayName} is already an Intern.";
                return false;
            }

            bool wasLoyal = ServerDemote(target, out bool severanceCharged);
            string targetLabel = string.IsNullOrWhiteSpace(target.displayName) ? "Employee" : target.displayName;
            if (wasLoyal)
            {
                feedback = severanceCharged
                    ? $"Demoted {targetLabel} to Intern. They were LOYAL — paid ${LoyalSeveranceCost:N0} severance penalty!"
                    : $"Demoted {targetLabel} to Intern. They were LOYAL (insufficient liquid cash for ${LoyalSeveranceCost:N0} severance penalty).";
            }
            else
            {
                feedback = $"Demoted {targetLabel} to Intern. Good instincts — no loyal severance penalty charged!";
            }

            return true;
        }

        /// <summary>Makes somebody an Intern. Firing a loyal employee costs severance. Returns whether they were loyal.</summary>
        [Server]
        public bool ServerDemote(NetworkedPlayerController target, out bool severanceCharged)
        {
            bool wasLoyal = SecretRoleManager.Instance == null
                || SecretRoleManager.Instance.ServerIsPlayerLoyalToCurrentFirm(target);

            severanceCharged = false;
            if (wasLoyal && MarketManager.Instance != null)
            {
                severanceCharged = MarketManager.Instance.ServerDeductLiquidCash(target.firmId, LoyalSeveranceCost);
            }

            _roleBeforeDemotion[target.netId] = target.role;
            target.role = FirmRole.Intern;

            if (target.TryGetComponent(out PlayerInventory inventory))
            {
                if (inventory.visibleHandItem != ItemType.None && inventory.visibleHandItem != ItemType.Broom)
                {
                    inventory.ServerForceDropVisibleHand(target.transform.forward);
                }

                inventory.visibleHandItem = ItemType.Broom;
            }

            if (MarketManager.Instance != null)
            {
                MarketManager.Instance.ServerRecordDailyStat("demotion");
                MarketManager.Instance.ServerRecordDrama($"{NameOf(target)} was demoted to Intern at {FormatFirm(target.firmId)}.");
            }

            if (target.connectionToClient != null)
            {
                target.TargetTradeFeedback(
                    target.connectionToClient,
                    false,
                    "You were demoted to Intern! Put out fires, fix breakers, free bonked colleagues or catch intruders for redemption, or go and ask the rival Boss for a job.");
            }

            return wasLoyal;
        }

        [Server]
        public bool ServerReinstatePlayer(NetworkedPlayerController target, string reason, out string feedback)
        {
            feedback = string.Empty;

            if (target == null)
            {
                feedback = "Target player not found.";
                return false;
            }

            if (target.role != FirmRole.Intern)
            {
                feedback = $"{target.displayName} is not currently an Intern.";
                return false;
            }

            FirmRole restoredRole = ServerResolveReinstatedRole(target);
            target.role = restoredRole;
            _roleBeforeDemotion.Remove(target.netId);
            _pendingPoachOffers.Remove(target.netId);

            if (target.TryGetComponent(out PlayerInventory inventory))
            {
                inventory.ServerConsumeVisibleHandItem(ItemType.Broom);
            }

            string cleanReason = string.IsNullOrWhiteSpace(reason) ? "Reinstated" : reason.Trim();
            string targetLabel = string.IsNullOrWhiteSpace(target.displayName) ? "Employee" : target.displayName;
            string roleLabel = restoredRole == FirmRole.ITHacker ? "IT/Hacker" : "Analyst";

            if (MarketManager.Instance != null)
            {
                MarketManager.Instance.ServerRecordDrama($"{targetLabel} got their job back at {FormatFirm(target.firmId)}.");
            }

            if (target.connectionToClient != null)
            {
                target.TargetTradeFeedback(
                    target.connectionToClient,
                    true,
                    $"Reinstated to {roleLabel}! ({cleanReason})");
            }

            feedback = $"Reinstated {targetLabel} to {roleLabel} ({cleanReason}).";
            return true;
        }

        /// <summary>
        /// Interns return to their old job. IT only comes back if nobody else in the firm holds it.
        /// </summary>
        [Server]
        private FirmRole ServerResolveReinstatedRole(NetworkedPlayerController target)
        {
            if (!_roleBeforeDemotion.TryGetValue(target.netId, out FirmRole previous) || previous != FirmRole.ITHacker)
            {
                return FirmRole.Analyst;
            }

            foreach (NetworkIdentity identity in NetworkServer.spawned.Values)
            {
                if (identity != null
                    && identity.TryGetComponent(out NetworkedPlayerController other)
                    && other != target
                    && other.firmId == target.firmId
                    && other.role == FirmRole.ITHacker)
                {
                    return FirmRole.Analyst;
                }
            }

            return FirmRole.ITHacker;
        }

        private static string NameOf(NetworkedPlayerController player)
        {
            return string.IsNullOrWhiteSpace(player.displayName) ? "An employee" : player.displayName;
        }

        [Server]
        public bool ServerSendPoachOffer(NetworkedPlayerController rivalBoss, uint targetInternNetId, out string feedback)
        {
            feedback = string.Empty;

            if (rivalBoss == null || rivalBoss.role != FirmRole.Boss)
            {
                feedback = "Only the Firm Boss can send Poach offers.";
                return false;
            }

            if (rivalBoss.firmId != FirmId.FirmA && rivalBoss.firmId != FirmId.FirmB)
            {
                feedback = "Invalid firm for Poach offer.";
                return false;
            }

            if (!TryFindPlayerByNetId(targetInternNetId, out NetworkedPlayerController target))
            {
                feedback = "Target Intern not found.";
                return false;
            }

            if (target.firmId == FirmId.None || target.firmId == rivalBoss.firmId)
            {
                feedback = "You can only poach an Intern from the opposing firm.";
                return false;
            }

            if (target.role != FirmRole.Intern)
            {
                feedback = "Only demoted Interns can be poached.";
                return false;
            }

            if (target.connectionToClient == null)
            {
                feedback = "Target Intern has no active client connection.";
                return false;
            }

            _pendingPoachOffers[target.netId] = rivalBoss.firmId;
            string bossName = string.IsNullOrWhiteSpace(rivalBoss.displayName) ? "Rival Boss" : rivalBoss.displayName;
            TargetReceivePoachOffer(target.connectionToClient, rivalBoss.firmId, bossName);

            string targetLabel = string.IsNullOrWhiteSpace(target.displayName) ? "Intern" : target.displayName;
            feedback = $"Sent Poach offer to {targetLabel}!";
            return true;
        }

        /// <summary>Who wants to hire this Intern, or None.</summary>
        [Server]
        public FirmId ServerPendingOfferFor(NetworkedPlayerController player)
        {
            return _pendingPoachOffers.TryGetValue(player.netId, out FirmId firm) ? firm : FirmId.None;
        }

        [Server]
        public void ServerResendOffer(NetworkedPlayerController player)
        {
            if (_pendingPoachOffers.TryGetValue(player.netId, out FirmId firm))
            {
                TargetReceivePoachOffer(player.connectionToClient, firm, FirmNames.Get(firm));
            }
        }

        [Server]
        public void ServerRespondToPoachOffer(NetworkedPlayerController intern, int choice)
        {
            if (intern == null)
            {
                return;
            }

            if (!_pendingPoachOffers.TryGetValue(intern.netId, out FirmId offeringFirm))
            {
                if (intern.connectionToClient != null)
                {
                    intern.TargetTradeFeedback(intern.connectionToClient, false, "No active poach offer to respond to.");
                }
                return;
            }

            _pendingPoachOffers.Remove(intern.netId);

            if (choice == 0)
            {
                if (intern.connectionToClient != null)
                {
                    intern.TargetTradeFeedback(intern.connectionToClient, true, "Declined the rival Poach offer. Earn back your Boss's trust!");
                }
                return;
            }

            ServerHire(intern, offeringFirm);
            ServerTeleportPlayerToFirmSpawn(intern, offeringFirm);
        }

        /// <summary>A new firm, a real job, and no more secrets. Becoming a spy is a separate talk with the old Boss.</summary>
        [Server]
        private void ServerHire(NetworkedPlayerController intern, FirmId newFirm)
        {
            FirmId oldFirm = intern.firmId;
            intern.firmId = newFirm;
            intern.hiredFrom = oldFirm;
            intern.role = FirmRole.Analyst;
            _roleBeforeDemotion.Remove(intern.netId);
            _pendingPoachOffers.Remove(intern.netId);
            if (intern.TryGetComponent(out PlayerInventory inventory))
            {
                inventory.ServerConsumeVisibleHandItem(ItemType.Broom);
            }

            SecretRoleManager.Instance?.ServerSetPlayerAllegiance(intern, isDoubleAgent: false, isDoubleDoubleAgent: false, trueFirm: newFirm, giveBurnerPhone: false);
            MarketManager.Instance?.ServerRecordDailyStat("poach");
            MarketManager.Instance?.ServerRecordDrama($"{NameOf(intern)} left {FormatFirm(oldFirm)} for {FormatFirm(newFirm)}.");
            intern.TargetTradeFeedback(intern.connectionToClient, true, $"Hired! You're an Analyst at {FormatFirm(newFirm)} now. Your old Boss might pay for a spy. Go and ask.");
        }

        // ------------------------------------------------------------------
        // Asking a Boss, face to face
        // ------------------------------------------------------------------

        public const float AskSeconds = 20f;
        private const double AskAgainAfter = 25d;

        private struct Ask
        {
            public uint Asker;
            public bool Deal;
            public double Until;
        }

        // Host only: one question at a time per Boss, and when each person may ask again.
        private readonly Dictionary<uint, Ask> _asks = new Dictionary<uint, Ask>();
        private readonly Dictionary<uint, double> _mayAskAt = new Dictionary<uint, double>();

        /// <summary>An Intern in front of the rival Boss.</summary>
        public static bool CanAskForJob(NetworkedPlayerController asker, NetworkedPlayerController boss)
        {
            return asker != null && boss != null && boss.role == FirmRole.Boss && asker.role == FirmRole.Intern
                && asker.firmId != FirmId.None && boss.firmId != FirmId.None && asker.firmId != boss.firmId;
        }

        /// <summary>Somebody who changed firms, in front of their old Boss.</summary>
        public static bool CanOfferToSpy(NetworkedPlayerController asker, NetworkedPlayerController boss)
        {
            return asker != null && boss != null && boss.role == FirmRole.Boss && asker.role != FirmRole.Intern && asker.role != FirmRole.Boss
                && asker.hiredFrom != FirmId.None && asker.hiredFrom == boss.firmId && asker.firmId != boss.firmId;
        }

        /// <summary>Whether this person is waiting for an answer.</summary>
        [Server]
        public bool ServerIsWaiting(NetworkedPlayerController asker)
        {
            foreach (Ask ask in _asks.Values)
            {
                if (ask.Asker == asker.netId)
                {
                    return true;
                }
            }

            return false;
        }

        [Server]
        public bool ServerAskBoss(NetworkedPlayerController asker, NetworkedPlayerController boss, bool deal)
        {
            string no = null;
            if (deal ? !CanOfferToSpy(asker, boss) : !CanAskForJob(asker, boss))
            {
                no = "This isn't the right Boss for that.";
            }
            else if (deal && SecretRoleManager.Instance != null && !SecretRoleManager.Instance.ServerIsPlayerLoyalToCurrentFirm(asker))
            {
                no = "You already work for them in secret.";
            }
            else if (_asks.ContainsKey(boss.netId))
            {
                no = "The Boss is already thinking about something.";
            }
            else if (_mayAskAt.TryGetValue(asker.netId, out double when) && NetworkTime.time < when)
            {
                no = $"Give it {Mathf.CeilToInt((float)(when - NetworkTime.time))} seconds before you ask again.";
            }

            if (no != null)
            {
                asker.TargetTradeFeedback(asker.connectionToClient, false, no);
                return false;
            }

            _asks[boss.netId] = new Ask { Asker = asker.netId, Deal = deal, Until = NetworkTime.time + AskSeconds };
            _mayAskAt[asker.netId] = NetworkTime.time + AskAgainAfter;
            asker.TargetTradeFeedback(asker.connectionToClient, true, deal ? "You offered to spy for them. Wait for an answer..." : "You asked for a job. Wait for an answer...");
            if (boss.Bot != null)
            {
                StartCoroutine(BotBossThinks(boss, asker, deal));
            }
            else
            {
                TargetShowAsk(boss.connectionToClient, NameOf(asker), asker.firmId, deal);
            }

            return true;
        }

        private System.Collections.IEnumerator BotBossThinks(NetworkedPlayerController boss, NetworkedPlayerController asker, bool deal)
        {
            yield return new WaitForSeconds(UnityEngine.Random.Range(1.2f, 2.5f));
            if (boss == null || asker == null)
            {
                yield break;
            }

            bool yes = UnityEngine.Random.value < (deal ? 0.8f : 0.7f);
            if (boss.TryGetComponent(out PlayerSpeech speech))
            {
                // Out loud, so nobody says the word "spy".
                speech.ServerSay(deal ? yes ? "We never had this talk." : "No. Get out." : yes ? "You start today." : "We're not hiring.");
            }

            ServerAnswerAsk(boss, yes);
        }

        [Server]
        public void ServerAnswerAsk(NetworkedPlayerController boss, bool yes)
        {
            if (boss == null || !_asks.TryGetValue(boss.netId, out Ask ask))
            {
                return;
            }

            _asks.Remove(boss.netId);
            if (!TryFindPlayerByNetId(ask.Asker, out NetworkedPlayerController asker) || (ask.Deal ? !CanOfferToSpy(asker, boss) : !CanAskForJob(asker, boss)))
            {
                boss.TargetTradeFeedback(boss.connectionToClient, false, "Too late. Things have changed.");
                return;
            }

            if (!yes)
            {
                asker.TargetTradeFeedback(asker.connectionToClient, false, ask.Deal ? "They don't want a spy." : "They said no. Ouch.");
                boss.TargetTradeFeedback(boss.connectionToClient, true, $"You turned {NameOf(asker)} down.");
                return;
            }

            if (!ask.Deal)
            {
                ServerHire(asker, boss.firmId);
                boss.TargetTradeFeedback(boss.connectionToClient, true, $"{NameOf(asker)} works for you now. Keep an eye on them.");
                return;
            }

            SecretRoleManager.Instance?.ServerSetPlayerAllegiance(asker, isDoubleAgent: true, isDoubleDoubleAgent: true, trueFirm: boss.firmId, giveBurnerPhone: true);
            asker.TargetTradeFeedback(asker.connectionToClient, true, $"Deal. You secretly work for {FormatFirm(boss.firmId)} again. B is your burner phone. Don't get caught.");
            boss.TargetTradeFeedback(boss.connectionToClient, true, $"{NameOf(asker)} is your spy at {FormatFirm(asker.firmId)}. Text them with B.");
        }

        private void Update()
        {
            if (!isServer || _asks.Count == 0)
            {
                return;
            }

            foreach (uint bossId in new List<uint>(_asks.Keys))
            {
                Ask ask = _asks[bossId];
                if (NetworkTime.time < ask.Until)
                {
                    continue;
                }

                _asks.Remove(bossId);
                if (TryFindPlayerByNetId(ask.Asker, out NetworkedPlayerController asker))
                {
                    asker.TargetTradeFeedback(asker.connectionToClient, false, "No answer. They looked straight through you.");
                }
            }
        }

        [TargetRpc]
        private void TargetShowAsk(NetworkConnectionToClient target, string who, FirmId firm, bool deal) => AskCard.Show(who, firm, deal);

        [TargetRpc]
        private void TargetReceivePoachOffer(NetworkConnectionToClient target, FirmId offeringFirm, string bossName)
        {
            if (PoachOfferUI.Instance != null)
            {
                PoachOfferUI.Instance.ShowOffer(offeringFirm, bossName);
            }
        }

        [Server]
        public void ServerTeleportPlayerToFirmSpawn(NetworkedPlayerController player, FirmId targetFirm)
        {
            if (player == null)
            {
                return;
            }

            Transform spawn = FindSpawnTransformForFirm(targetFirm);
            if (spawn == null)
            {
                return;
            }

            Vector3 pos = spawn.position;
            Quaternion rot = spawn.rotation;

            // Update server transform and command the owning client to safely teleport its CharacterController.
            if (player.TryGetComponent(out CharacterController cc))
            {
                cc.enabled = false;
                player.transform.SetPositionAndRotation(pos, rot);
                cc.enabled = true;
            }
            else
            {
                player.transform.SetPositionAndRotation(pos, rot);
            }

            if (player.connectionToClient != null)
            {
                player.ServerTeleport(pos, rot);
            }
        }

        private static Transform FindSpawnTransformForFirm(FirmId firm)
        {
            string prefix = firm == FirmId.FirmB ? "Spawn_FirmB_" : "Spawn_FirmA_";
            string tagMatch = firm == FirmId.FirmB ? "Spawn_FirmB" : "Spawn_FirmA";

            Transform[] allTransforms = FindObjectsByType<Transform>();
            for (int i = 0; i < allTransforms.Length; i++)
            {
                Transform t = allTransforms[i];
                if (t == null)
                {
                    continue;
                }

                if (t.name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(t.gameObject.tag, tagMatch, StringComparison.OrdinalIgnoreCase))
                {
                    return t;
                }
            }

            return null;
        }

        private static bool TryFindPlayerByNetId(uint netId, out NetworkedPlayerController player)
        {
            player = null;
            if (netId == 0)
            {
                return false;
            }

            if (NetworkServer.spawned.TryGetValue(netId, out NetworkIdentity identity) && identity != null)
            {
                player = identity.GetComponent<NetworkedPlayerController>();
                return player != null;
            }

            return false;
        }

        private static string FormatFirm(FirmId firm)
        {
            return firm == FirmId.None ? "Corporate" : FirmNames.Get(firm);
        }
    }
}
