using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    public enum DeskTrouble : byte
    {
        None = 0,

        /// <summary>Somebody opened a fake link. Only IT can restart it.</summary>
        Virus = 1,

        /// <summary>A fire reached it. Anyone can swap it for a new one, which costs money.</summary>
        Burnt = 2
    }

    /// <summary>
    /// Interactive Desk PC or Boss Main Terminal.
    /// Validates firm membership and Boss-only access on the server, then opens
    /// the local DeskTerminalUI on the interacting client via TargetRpc.
    /// </summary>
    public class DeskTerminalInteractable : NetworkBehaviour, IHoldInteractable
    {
        [Header("Terminal Configuration")]
        [SerializeField] public FirmId ownerFirm = FirmId.FirmA;
        [SerializeField] public bool isBossTerminal;
        [SerializeField] public string terminalLabel = "Analyst Desk PC";

        public const float RestartSeconds = 8f;
        public const float ReplaceSeconds = 6f;
        public const float ReplacementCost = 1000f;

        private static readonly List<DeskTerminalInteractable> Desks = new List<DeskTerminalInteractable>();

        [SyncVar] public DeskTrouble trouble;

        public static IReadOnlyList<DeskTerminalInteractable> All => Desks;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Desks.Clear();
        }

        private void OnEnable()
        {
            Desks.Add(this);
            if (monitorScreen != null)
            {
                monitorScreen.desk = this;
            }
        }

        private void OnDisable()
        {
            Desks.Remove(this);
        }

        /// <summary>The desk this player is sitting at, or null.</summary>
        public static DeskTerminalInteractable DeskOf(NetworkedPlayerController player)
        {
            DeskTerminalInteractable best = null;
            float nearest = 1.7f * 1.7f;
            foreach (DeskTerminalInteractable desk in Desks)
            {
                Vector3 gap = desk.transform.position - player.transform.position;
                gap.y = 0f;
                if (player.isSeatedAtDesk && gap.sqrMagnitude < nearest)
                {
                    nearest = gap.sqrMagnitude;
                    best = desk;
                }
            }

            return best;
        }

        [Server]
        public void ServerBreak(DeskTrouble what)
        {
            trouble = what;
        }

        public float HoldSeconds(NetworkedPlayerController interactor)
        {
            return trouble == DeskTrouble.Virus ? RestartSeconds : trouble == DeskTrouble.Burnt ? ReplaceSeconds : 0f;
        }

        [Server]
        private void ServerRepair(NetworkedPlayerController fixer)
        {
            bool virus = trouble == DeskTrouble.Virus;
            if (!virus)
            {
                MarketManager.Instance?.ServerChargeRepair(ownerFirm, ReplacementCost);
            }

            trouble = DeskTrouble.None;
            PlayerTasks.Done(fixer, TaskId.FixSomething);
            fixer.TargetTradeFeedback(fixer.connectionToClient, true, virus ? "Turned it off and on again. Genius." : $"New computer installed (-${ReplacementCost:N0}).");
        }

        [Header("Seated Mode Targets (Optional)")]
        [SerializeField] public Transform seatPoint;
        [SerializeField] public Transform monitorLookTarget;
        [SerializeField] public MonitorScreen monitorScreen;

        /// <summary>
        /// Computes the chair seat position, facing rotation, and monitor look target for Seated Computer Mode.
        /// Uses seatPoint/monitorLookTarget if assigned, otherwise computes a clean chair pose 0.78m in front of the desk.
        /// </summary>
        public void GetSeatPose(out Vector3 seatPos, out Quaternion seatRot, out Vector3 monitorPos)
        {
            monitorPos = monitorLookTarget != null
                ? monitorLookTarget.position
                : transform.position + Vector3.up * (transform.position.y < 0.5f ? 1.15f : 0.2f);

            if (seatPoint != null)
            {
                seatPos = seatPoint.position;
                seatRot = seatPoint.rotation;
                return;
            }

            Vector3 flatForward = transform.forward;
            flatForward.y = 0f;
            if (flatForward.sqrMagnitude < 0.0001f)
            {
                flatForward = Vector3.forward;
            }
            flatForward.Normalize();

            float floorY = NetworkedPlayerController.LocalPlayer != null
                ? NetworkedPlayerController.LocalPlayer.transform.position.y
                : transform.position.y;

            seatPos = new Vector3(
                transform.position.x + flatForward.x * 0.78f,
                floorY,
                transform.position.z + flatForward.z * 0.78f);

            Vector3 lookDir = monitorPos - seatPos;
            lookDir.y = 0f;
            seatRot = lookDir.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(lookDir.normalized, Vector3.up)
                : Quaternion.LookRotation(-flatForward, Vector3.up);
        }

        public bool CanInteract(NetworkedPlayerController interactor)
        {
            if (interactor == null)
            {
                return false;
            }

            if (trouble == DeskTrouble.Virus)
            {
                return interactor.firmId == ownerFirm && HackSessionController.ActsAsIT(interactor);
            }

            if (trouble == DeskTrouble.Burnt)
            {
                return interactor.firmId == ownerFirm;
            }

            if (IsRivalWithFakeUsb(interactor))
            {
                return true;
            }

            if (isBossTerminal)
            {
                if (ownerFirm != FirmId.None && interactor.firmId != ownerFirm)
                {
                    return false;
                }

                return interactor.role == FirmRole.Boss;
            }

            if (ownerFirm != FirmId.None && interactor.EffectiveFirm != ownerFirm)
            {
                return false;
            }

            return true;
        }

        public string GetInteractionPrompt(NetworkedPlayerController interactor)
        {
            bool powerCut = FirmSystemsManager.Instance != null && FirmSystemsManager.Instance.IsPowerCut(ownerFirm);
            if (powerCut)
            {
                return "PC Offline (Power Cut!)";
            }

            if (trouble != DeskTrouble.None)
            {
                return trouble == DeskTrouble.Virus ? "Hold: restart the computer" : $"Hold: replace the burnt computer (${ReplacementCost:N0})";
            }

            if (IsRivalWithFakeUsb(interactor))
            {
                return "Inject Fake-Email USB";
            }

            if (isBossTerminal)
            {
                if (interactor != null && ownerFirm != FirmId.None && interactor.firmId != ownerFirm)
                {
                    return "Rival Boss Terminal";
                }

                if (interactor == null || interactor.role != FirmRole.Boss)
                {
                    return "Boss Terminal (Boss Only)";
                }

                return "Use Boss Main Terminal";
            }

            if (interactor != null && ownerFirm != FirmId.None && interactor.EffectiveFirm != ownerFirm)
            {
                return "Rival Firm PC";
            }

            string label = string.IsNullOrWhiteSpace(terminalLabel) ? "Analyst Desk PC" : terminalLabel.Trim();
            return $"Use {label}";
        }

        [Server]
        public void ServerInteract(NetworkedPlayerController interactor)
        {
            if (interactor == null || interactor.connectionToClient == null)
            {
                return;
            }

            if (!CanInteract(interactor))
            {
                return;
            }

            if (trouble != DeskTrouble.None)
            {
                ServerRepair(interactor);
                return;
            }

            if (FirmSystemsManager.Instance != null && FirmSystemsManager.Instance.IsPowerCut(ownerFirm))
            {
                interactor.TargetTradeFeedback(interactor.connectionToClient, false, "PC Offline (Power Cut!) — Repair the Breaker Panel.");
                return;
            }

            if (IsRivalWithFakeUsb(interactor))
            {
                if (MarketManager.Instance == null || MarketManager.Instance.Stocks.Count == 0)
                {
                    interactor.TargetTradeFeedback(interactor.connectionToClient, false, "Market feed unavailable.");
                    return;
                }

                int stockIndex = Random.Range(0, MarketManager.Instance.Stocks.Count);
                bool fakeSurge = Random.value >= 0.5f;

                bool injected = MarketManager.Instance.ServerInjectForgedEmail(
                    ownerFirm,
                    stockIndex,
                    fakeSurge,
                    out string feedback);

                if (injected)
                {
                    BotWitness.Saw(interactor, Deed.PlantedEmail);
                    PlayerInventory inventory = interactor.GetComponent<PlayerInventory>();
                    if (inventory != null)
                    {
                        inventory.ServerConsumeVisibleHandItem(ItemType.FakeEmailUsb);
                    }
                }

                interactor.TargetTradeFeedback(interactor.connectionToClient, injected, feedback);
                return;
            }

            FirmId resolvedFirm = ownerFirm != FirmId.None ? ownerFirm : interactor.EffectiveFirm;
            TargetOpenTerminal(interactor.connectionToClient, isBossTerminal, resolvedFirm);
        }

        private bool IsRivalWithFakeUsb(NetworkedPlayerController interactor)
        {
            if (interactor == null || ownerFirm == FirmId.None || interactor.firmId == ownerFirm)
            {
                return false;
            }

            PlayerInventory inventory = interactor.GetComponent<PlayerInventory>();
            return inventory != null && inventory.visibleHandItem == ItemType.FakeEmailUsb;
        }

        [TargetRpc]
        private void TargetOpenTerminal(NetworkConnectionToClient target, bool bossTerminal, FirmId firm)
        {
            NetworkedPlayerController localPlayer = NetworkedPlayerController.LocalPlayer;
            if (localPlayer != null)
            {
                GetSeatPose(out Vector3 seatPos, out Quaternion seatRot, out Vector3 monitorPos);
                localPlayer.EnterSeatedComputerMode(seatPos, seatRot, monitorPos, monitorScreen, () =>
                {
                    if (DeskTerminalUI.Instance != null)
                    {
                        DeskTerminalUI.Instance.Close(false);
                    }
                });
            }

            if (DeskTerminalUI.Instance != null)
            {
                DeskTerminalUI.Instance.Open(bossTerminal, firm, monitorScreen);
            }
        }
    }
}
