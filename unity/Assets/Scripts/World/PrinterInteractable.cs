using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Office Printer in each firm's Room_PrinterCorner.
    /// Allows firm Analysts, IT, or Boss (not Interns) to "Cook the Books" by printing a forged
    /// $5,000 trade receipt onto the Performance Board (+$0 real cash, vulnerable to rival IT scandal audits).
    /// Also supports slapstick sabotage: jamming with Wire Cutters, igniting with a Lighter,
    /// extinguishing with a Fire Extinguisher (reinstating Interns!), and repairing paper jams.
    /// </summary>
    public class PrinterInteractable : NetworkBehaviour, IHoldInteractable
    {
        private static readonly int BaseColorPropertyId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorPropertyId = Shader.PropertyToID("_EmissionColor");

        [Header("Printer Configuration")]
        [SerializeField] public FirmId ownerFirm = FirmId.FirmA;
        [SerializeField] public GameObject fireVisualRoot;

        [Header("Synced Sabotage State")]
        [SyncVar]
        public bool isJammed;

        [SyncVar(hook = nameof(OnFireChanged))]
        public bool isOnFire;

        private Light _fireLight;
        private Transform[] _flameCubes;

        /// <summary>
        /// Local client timestamp of the last successful print action (used by WorldPropAnimator.PrinterVibrate).
        /// </summary>
        public float LastUsedTime { get; private set; } = -999f;

        private void Start()
        {
            EnsureFireVisual();
            ApplyFireVisual(isOnFire);
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            EnsureFireVisual();
            ApplyFireVisual(isOnFire);
        }

        private void Update()
        {
            if (!isOnFire || fireVisualRoot == null || !fireVisualRoot.activeSelf)
            {
                return;
            }

            float pulse = Mathf.Sin(Time.time * 12f) * 0.14f + Mathf.Cos(Time.time * 18f) * 0.08f;

            if (_flameCubes != null)
            {
                for (int i = 0; i < _flameCubes.Length; i++)
                {
                    Transform cube = _flameCubes[i];
                    if (cube == null)
                    {
                        continue;
                    }

                    float phase = Time.time * (11f + i * 2.4f) + i * 1.2f;
                    float yScale = 0.36f + Mathf.Abs(Mathf.Sin(phase)) * 0.30f;
                    float xzScale = 0.26f + Mathf.Sin(phase * 0.8f) * 0.05f;
                    cube.localScale = new Vector3(xzScale, yScale, xzScale);
                    cube.Rotate(Vector3.up, (50f + i * 22f) * Time.deltaTime, Space.Self);
                }
            }

            if (_fireLight != null)
            {
                _fireLight.intensity = 2.4f + pulse * 4.0f;
            }
        }

        public float HoldSeconds(NetworkedPlayerController interactor)
        {
            return isOnFire && FireVisual.Holds(interactor, ItemType.FireExtinguisher) ? FireVisual.PutOutSeconds : 0f;
        }

        public bool CanInteract(NetworkedPlayerController player)
        {
            if (player == null)
            {
                return false;
            }

            ItemType held = GetHeldItem(player);

            // Anyone can interact to extinguish or see fire warning, ignite with Lighter, jam with WireCutters, or clear a jam.
            if (isOnFire)
            {
                return true;
            }

            if (held == ItemType.Lighter)
            {
                return true;
            }

            if (isJammed)
            {
                return true;
            }

            if (held == ItemType.WireCutters)
            {
                return true;
            }

            // Standard Cook the Books rules
            if (ownerFirm != FirmId.None && player.EffectiveFirm != ownerFirm)
            {
                return false;
            }

            if (player.role == FirmRole.Intern || player.role == FirmRole.Unassigned)
            {
                return false;
            }

            bool isWorkday = MatchLoopManager.Instance != null
                && MatchLoopManager.Instance.currentPhase == MatchPhase.Workday;
            bool isConnectedForTesting = NetworkClient.isConnected || NetworkServer.active;

            return isWorkday || isConnectedForTesting;
        }

        public string GetInteractionPrompt(NetworkedPlayerController player)
        {
            ItemType held = GetHeldItem(player);

            if (isOnFire)
            {
                return held == ItemType.FireExtinguisher
                    ? "Extinguish Printer Fire"
                    : "Printer on Fire! (Need Fire Extinguisher)";
            }

            if (held == ItemType.Lighter)
            {
                return "Ignite Printer (Lighter)";
            }

            if (isJammed)
            {
                return "Repair Jammed Printer";
            }

            if (held == ItemType.WireCutters)
            {
                return "Jam Printer (Wire Cutters)";
            }

            return "Cook the Books (Print Fake Trade)";
        }

        [Server]
        public void ServerInteract(NetworkedPlayerController player)
        {
            if (player == null || !CanInteract(player))
            {
                return;
            }

            ItemType held = GetHeldItem(player);

            // 1. Extinguish fire (blocks everything else while burning)
            if (isOnFire)
            {
                if (held == ItemType.FireExtinguisher)
                {
                    isOnFire = false;
                    if (player.connectionToClient != null)
                    {
                        player.TargetTradeFeedback(player.connectionToClient, true, "Printer fire extinguished!");
                    }

                    if (player.role == FirmRole.Intern && DemotionPoachingManager.Instance != null)
                    {
                        DemotionPoachingManager.Instance.ServerReinstatePlayer(player, "Heroic printer fire rescue!", out _);
                    }
                }
                else if (player.connectionToClient != null)
                {
                    player.TargetTradeFeedback(player.connectionToClient, false, "Printer is on fire! Need a Fire Extinguisher!");
                }
                return;
            }

            // 2. Ignite printer with Lighter
            if (held == ItemType.Lighter)
            {
                isOnFire = true;
                BotWitness.Saw(player, Deed.StartedFire);
                if (MarketManager.Instance != null)
                {
                    MarketManager.Instance.ServerRecordDailyStat("fire");
                    MeetingManager.RecordFail(ownerFirm, "The printer was set on fire. Honestly, fair.");
                }

                if (GameplaySfxManager.Instance != null)
                {
                    GameplaySfxManager.Instance.RpcPlayFireAlarm(transform.position);
                }

                if (player.connectionToClient != null)
                {
                    player.TargetTradeFeedback(player.connectionToClient, true, $"Set the {ownerFirm} printer on fire!");
                }
                return;
            }

            // 3. Repair jammed printer (blocks Cooking the Books while jammed)
            if (isJammed)
            {
                isJammed = false;
                if (player.connectionToClient != null)
                {
                    player.TargetTradeFeedback(player.connectionToClient, true, "Cleared the paper jam and repaired the printer!");
                }
                return;
            }

            // 4. Jam working printer with Wire Cutters
            if (held == ItemType.WireCutters)
            {
                isJammed = true;
                if (player.connectionToClient != null)
                {
                    player.TargetTradeFeedback(player.connectionToClient, true, $"Jammed the {ownerFirm} printer with Wire Cutters!");
                }
                return;
            }

            // 5. Cook the Books (normal working printer)
            if (MarketManager.Instance == null)
            {
                if (player.connectionToClient != null)
                {
                    player.TargetTradeFeedback(player.connectionToClient, false, "Market system is not available.");
                }
                return;
            }

            bool ok = MarketManager.Instance.ServerCookTheBooks(player, out string feedback);

            if (ok && player.TryGetComponent(out PlayerInventory inventory))
            {
                if (inventory.visibleHandItem == ItemType.None)
                {
                    inventory.ServerTryPickup(ItemType.TradeReceipt);
                }
            }

            if (ok)
            {
                RpcNotifyPrinterUsed();
            }

            if (player.connectionToClient != null)
            {
                if (ok)
                {
                    TargetPlayPrinterWhir(player.connectionToClient);
                }

                player.TargetTradeFeedback(player.connectionToClient, ok, feedback);
            }
        }

        [ClientRpc]
        private void RpcNotifyPrinterUsed()
        {
            LastUsedTime = Time.time;
        }

        [TargetRpc]
        private void TargetPlayPrinterWhir(NetworkConnectionToClient target)
        {
            if (OfficeAmbienceAndFoleyManager.Instance != null)
            {
                OfficeAmbienceAndFoleyManager.Instance.PlayPrinterWhir();
            }
        }

        private static ItemType GetHeldItem(NetworkedPlayerController player)
        {
            if (player == null)
            {
                return ItemType.None;
            }

            PlayerInventory inventory = player.GetComponent<PlayerInventory>();
            return inventory != null ? inventory.visibleHandItem : ItemType.None;
        }

        private void OnFireChanged(bool oldValue, bool newValue)
        {
            EnsureFireVisual();
            ApplyFireVisual(newValue);
        }

        private void EnsureFireVisual()
        {
            if (fireVisualRoot != null)
            {
                if (_fireLight == null)
                {
                    _fireLight = fireVisualRoot.GetComponentInChildren<Light>(true);
                }
                return;
            }

            fireVisualRoot = new GameObject("PrinterFireVisual");
            fireVisualRoot.transform.SetParent(transform, false);
            fireVisualRoot.transform.localPosition = new Vector3(0f, 0.75f, 0f);

            Color[] flameColors =
            {
                new Color(1f, 0.24f, 0.05f, 1f),
                new Color(1f, 0.54f, 0.06f, 1f),
                new Color(1f, 0.80f, 0.16f, 1f)
            };

            Vector3[] offsets =
            {
                new Vector3(0f, 0.12f, 0f),
                new Vector3(-0.15f, 0.06f, 0.10f),
                new Vector3(0.15f, 0.08f, -0.09f)
            };

            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _flameCubes = new Transform[flameColors.Length];

            for (int i = 0; i < flameColors.Length; i++)
            {
                GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.name = $"PrinterFlame_{i}";
                cube.transform.SetParent(fireVisualRoot.transform, false);
                cube.transform.localPosition = offsets[i];
                cube.transform.localScale = new Vector3(0.28f, 0.44f, 0.28f);

                if (cube.TryGetComponent(out Collider col))
                {
                    Destroy(col);
                }

                if (shader != null && cube.TryGetComponent(out Renderer rend))
                {
                    Material mat = new Material(shader);
                    mat.SetColor(BaseColorPropertyId, flameColors[i]);
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor(EmissionColorPropertyId, flameColors[i] * 2.4f);
                    rend.material = mat;
                }

                _flameCubes[i] = cube.transform;
            }

            GameObject lightObj = new GameObject("PrinterFireLight");
            lightObj.transform.SetParent(fireVisualRoot.transform, false);
            lightObj.transform.localPosition = new Vector3(0f, 0.45f, 0f);
            _fireLight = lightObj.AddComponent<Light>();
            _fireLight.type = LightType.Point;
            _fireLight.color = new Color(1f, 0.45f, 0.12f, 1f);
            _fireLight.range = 5.5f;
            _fireLight.intensity = 2.4f;
        }

        private void ApplyFireVisual(bool active)
        {
            if (fireVisualRoot != null)
            {
                fireVisualRoot.SetActive(active);
            }
        }
    }
}
