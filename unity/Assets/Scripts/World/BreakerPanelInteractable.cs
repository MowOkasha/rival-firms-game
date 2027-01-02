using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// A firm's breaker. Both stand in the power room off the maintenance corridor.
    /// Saboteurs with Wire Cutters can cut power (killing lights and Desk PCs);
    /// IT or loyal staff can repair it to restore power.
    /// </summary>
    public class BreakerPanelInteractable : NetworkBehaviour, IKeyPuzzle
    {
        [Header("Breaker Configuration")]
        [SerializeField] public FirmId ownerFirm = FirmId.FirmA;
        [SerializeField] public Light[] firmLights;

        [Header("Synced State")]
        [SyncVar(hook = nameof(OnPowerStateChanged))]
        public bool isPowerCut;

        [SerializeField] public Renderer[] firmLightPanels = new Renderer[0];

        private float[] _originalIntensities;
        private MaterialPropertyBlock _panelBlock;
        private bool _lightsResolved;

        private void Start()
        {
            ResolveFirmLights();
            ApplyLightState(isPowerCut);
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            ResolveFirmLights();
            ApplyLightState(isPowerCut);
        }

        /// <summary>The power goes without anybody cutting it.</summary>
        [Server]
        public void ServerTrip()
        {
            if (isPowerCut)
            {
                return;
            }

            isPowerCut = true;
            FirmSystemsManager.Instance?.ServerSetPowerCut(ownerFirm, true);
            GameplaySfxManager.Instance?.RpcPlayBreakerPowerCut(transform.position);
        }

        // Bots need this long. A person is done as soon as they have typed every row.
        public const float FixSeconds = 10f;
        public const float FixSecondsForIT = 4f;

        public KeyPuzzleRules PuzzleFor(NetworkedPlayerController interactor)
        {
            return !isPowerCut ? default : HackSessionController.ActsAsIT(interactor)
                ? new KeyPuzzleRules("RESET THE BREAKER", 2, 4, 5f)
                : new KeyPuzzleRules("RESET THE BREAKER", 3, 6, 6f);
        }

        public float BotSeconds(NetworkedPlayerController interactor)
        {
            return !isPowerCut ? 0f : HackSessionController.ActsAsIT(interactor) ? FixSecondsForIT : FixSeconds;
        }

        public bool CanInteract(NetworkedPlayerController interactor)
        {
            if (interactor == null)
            {
                return false;
            }

            if (isPowerCut)
            {
                return true;
            }

            PlayerInventory inventory = interactor.GetComponent<PlayerInventory>();
            return inventory != null && inventory.visibleHandItem == ItemType.WireCutters;
        }

        public string GetInteractionPrompt(NetworkedPlayerController interactor)
        {
            if (isPowerCut)
            {
                if (HackSessionController.ActsAsIT(interactor))
                {
                    return $"Fix {FirmNames.Get(ownerFirm)}'s power (IT types less)";
                }

                return $"Fix {FirmNames.Get(ownerFirm)}'s power";
            }

            PlayerInventory inventory = interactor != null ? interactor.GetComponent<PlayerInventory>() : null;
            if (inventory != null && inventory.visibleHandItem == ItemType.WireCutters)
            {
                return $"Cut {FirmNames.Get(ownerFirm)}'s power";
            }

            return $"{FirmNames.Get(ownerFirm)}'s power. You need wire cutters";
        }

        [Server]
        public void ServerInteract(NetworkedPlayerController interactor)
        {
            if (interactor == null)
            {
                return;
            }

            if (!isPowerCut)
            {
                PlayerInventory inventory = interactor.GetComponent<PlayerInventory>();
                if (inventory == null || inventory.visibleHandItem != ItemType.WireCutters)
                {
                    return;
                }

                isPowerCut = true;
                if (FirmSystemsManager.Instance != null)
                {
                    FirmSystemsManager.Instance.ServerSetPowerCut(ownerFirm, true);
                }

                // After the lights go, so everyone knows whose lights they were.
                CaseFile.NoteNearby(ownerFirm, transform.position, "Was in the power room when our power went", 3);
                BotWitness.Saw(interactor, Deed.CutPower);
                if (MarketManager.Instance != null)
                {
                    MarketManager.Instance.ServerRecordDailyStat("breaker");
                    MeetingManager.RecordFail(ownerFirm, "Somebody cut our power. We sat in the dark.");
                }

                if (GameplaySfxManager.Instance != null)
                {
                    GameplaySfxManager.Instance.RpcPlayBreakerPowerCut(transform.position);
                }

                if (interactor.connectionToClient != null)
                {
                    interactor.TargetTradeFeedback(interactor.connectionToClient, true, $"{FirmNames.Get(ownerFirm)} is in the dark!");
                }
            }
            else
            {
                isPowerCut = false;
                PlayerTasks.Done(interactor, TaskId.FixSomething);
                if (FirmSystemsManager.Instance != null)
                {
                    FirmSystemsManager.Instance.ServerSetPowerCut(ownerFirm, false);
                }

                if (interactor.connectionToClient != null)
                {
                    interactor.TargetTradeFeedback(interactor.connectionToClient, true, $"{FirmNames.Get(ownerFirm)} has power again!");
                }

                if (interactor.role == FirmRole.Intern && DemotionPoachingManager.Instance != null)
                {
                    DemotionPoachingManager.Instance.ServerReinstatePlayer(interactor, "Heroic office redemption!", out _);
                }
            }
        }

        private void OnPowerStateChanged(bool oldValue, bool newValue)
        {
            ResolveFirmLights();
            ApplyLightState(newValue);
        }

        private void ResolveFirmLights()
        {
            if (_lightsResolved)
            {
                return;
            }

            if (firmLights == null || firmLights.Length == 0)
            {
                string groupName = ownerFirm == FirmId.FirmB ? "FirmB_Lights" : "FirmA_Lights";
                GameObject lightsRoot = GameObject.Find($"Lighting/{groupName}") ?? GameObject.Find(groupName);
                if (lightsRoot != null)
                {
                    firmLights = lightsRoot.GetComponentsInChildren<Light>(true);
                }
            }

            if (firmLights != null && firmLights.Length > 0)
            {
                _originalIntensities = new float[firmLights.Length];
                for (int i = 0; i < firmLights.Length; i++)
                {
                    _originalIntensities[i] = firmLights[i] != null ? firmLights[i].intensity : 1f;
                }
            }

            _lightsResolved = true;
        }

        private void ApplyLightState(bool powerCut)
        {
            _panelBlock ??= new MaterialPropertyBlock();
            _panelBlock.Clear();
            if (powerCut)
            {
                _panelBlock.SetColor("_BaseColor", new Color(0.16f, 0.16f, 0.15f));
                _panelBlock.SetColor("_EmissionColor", Color.black);
            }

            foreach (Renderer panel in firmLightPanels)
            {
                if (panel != null)
                {
                    panel.SetPropertyBlock(powerCut ? _panelBlock : null);
                }
            }

            if (firmLights == null)
            {
                return;
            }

            for (int i = 0; i < firmLights.Length; i++)
            {
                Light lightComp = firmLights[i];
                if (lightComp == null)
                {
                    continue;
                }

                lightComp.enabled = !powerCut;
                if (!powerCut && _originalIntensities != null && i < _originalIntensities.Length)
                {
                    lightComp.intensity = _originalIntensities[i];
                }
            }
        }
    }
}
