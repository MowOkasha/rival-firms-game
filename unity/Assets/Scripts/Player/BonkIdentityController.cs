using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RivalFirms
{
    /// <summary>
    /// Saboteur Bonk & Identity Theft (Option A) controller.
    /// - Holding a Bonk Mallet allows bonking an opposing-firm employee to knock them out for 60s
    ///   and steal their suit & keycard (persistent disguise until blown by Boss slap or early rescue).
    /// - If the 60s timer expires on its own, the victim wakes up in a pale undershirt while the
    ///   saboteur keeps the stolen disguise.
    /// - If a same-firm colleague rescues the bonked victim early via [E], the saboteur's disguise
    ///   is blown, their firm is fined $6,000, and an Intern rescuer is redeemed to Analyst.
    /// </summary>
    [RequireComponent(typeof(NetworkedPlayerController))]
    [RequireComponent(typeof(PlayerInventory))]
    public class BonkIdentityController : NetworkBehaviour, IInteractable
    {
        public const float KnockoutDuration = 60f;
        public const float BailoutFineAmount = 6000f;
        public const float BonkRange = 2.6f;
        public const float BonkCooldown = 2.0f;

        private const float BonkRadius = 0.5f;
        private const float BonkCameraTrauma = 0.75f;
        private const float BlackoutFlashDuration = 0.65f;

        private static readonly int BaseColorPropertyId = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColorPropertyId = Shader.PropertyToID("_Color");
        private static readonly Color UndershirtColor = new Color(0.84f, 0.85f, 0.87f, 1f);

        private static AudioClip _proceduralBonkClip;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            if (_proceduralBonkClip != null)
            {
                Destroy(_proceduralBonkClip);
                _proceduralBonkClip = null;
            }
        }

        [Header("Bonk & Stolen Identity State")]
        [SyncVar(hook = nameof(OnKnockedOutChanged))]
        public bool isKnockedOut;

        [SyncVar]
        public double knockoutEndsAt;

        [SyncVar(hook = nameof(OnSuitStolenChanged))]
        public bool hasSuitStolen;

        // Server-only: syncing this would tell every client who is wearing the stolen suit.
        [System.NonSerialized] public uint bonkerNetId;

        [SerializeField] private LayerMask bonkTargetMask = ~0;

        private NetworkedPlayerController _player;
        private PlayerInventory _inventory;
        private PlayerProceduralAnimator _proceduralAnimator;

        private Transform _bodyTransform;
        private Vector3 _bodyRestLocalPos;
        private Quaternion _bodyRestLocalRot;
        private bool _bodyRestCached;

        private Transform _badgeTorsoTransform;
        private Renderer _badgeTorsoRenderer;
        private Vector3 _badgeRestLocalPos;
        private Quaternion _badgeRestLocalRot;
        private bool _badgeRestCached;
        private MaterialPropertyBlock _propertyBlock;

        private double _serverNextBonkTime;
        private float _localNextBonkTime;
        private MatchPhase _lastObservedPhase = MatchPhase.Lobby;

        private float _blackoutFlashTimer;
        private Texture2D _overlayTexture;
        private Texture2D _bannerBgTexture;
        private GUIStyle _bannerBoxStyle;
        private GUIStyle _bannerTitleStyle;
        private GUIStyle _bannerBodyStyle;

        /// <summary>
        /// Remaining seconds until this knocked-out player wakes up on their own, or 0 if awake.
        /// </summary>
        public float KnockoutTimeRemaining =>
            isKnockedOut ? Mathf.Max(0f, (float)(knockoutEndsAt - NetworkTime.time)) : 0f;

        private void Awake()
        {
            _player = GetComponent<NetworkedPlayerController>();
            _inventory = GetComponent<PlayerInventory>();
            _proceduralAnimator = GetComponent<PlayerProceduralAnimator>();
            _propertyBlock = new MaterialPropertyBlock();
            CacheVisualReferences();
        }

        private void Start()
        {
            ApplyKnockedOutVisual(isKnockedOut);
            ApplySuitStolenVisual(hasSuitStolen);
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            CacheVisualReferences();
            ApplyKnockedOutVisual(isKnockedOut);
            ApplySuitStolenVisual(hasSuitStolen);
        }

        private void OnDestroy()
        {
            if (_overlayTexture != null)
            {
                Destroy(_overlayTexture);
                _overlayTexture = null;
            }

            if (_bannerBgTexture != null)
            {
                Destroy(_bannerBgTexture);
                _bannerBgTexture = null;
            }
        }

        private void Update()
        {
            if (isServer)
            {
                ServerTickBonkState();
            }

            if (!isLocalPlayer)
            {
                return;
            }

            if (_blackoutFlashTimer > 0f)
            {
                _blackoutFlashTimer = Mathf.Max(0f, _blackoutFlashTimer - Time.unscaledDeltaTime);
            }

            if (_player == null || _inventory == null || !_player.CanControlCharacter)
            {
                return;
            }

            if (_inventory.visibleHandItem != ItemType.BonkMallet)
            {
                return;
            }

            bool bonkPressed =
                (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame) ||
                (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);

            if (bonkPressed && Time.unscaledTime >= _localNextBonkTime)
            {
                _localNextBonkTime = Time.unscaledTime + BonkCooldown;
                if (_proceduralAnimator != null)
                {
                    _proceduralAnimator.TriggerActionSwing();
                }
                CmdAttemptBonk();
            }
        }

        [Server]
        private void ServerTickBonkState()
        {
            // Option A Auto-Wake: victim wakes up in their undershirt (hasSuitStolen stays true),
            // and the bonker keeps the stolen disguise until blown by Boss slap or Workday end.
            if (isKnockedOut && NetworkTime.time >= knockoutEndsAt)
            {
                isKnockedOut = false;
                knockoutEndsAt = 0d;

                if (hasSuitStolen && _player != null && _player.connectionToClient != null)
                {
                    _player.TargetTradeFeedback(
                        _player.connectionToClient,
                        false,
                        "You woke up in your undershirt! A saboteur is still wearing your suit & keycard.");
                }
            }

            // Clear lingering knockout/undershirt/stolen-identity state when a Workday ends.
            if (MatchLoopManager.Instance != null)
            {
                MatchPhase currentPhase = MatchLoopManager.Instance.currentPhase;
                if (_lastObservedPhase == MatchPhase.Workday && currentPhase != MatchPhase.Workday)
                {
                    ServerResetBonkState();
                }

                _lastObservedPhase = currentPhase;
            }
        }

        /// <summary>Knocked down for a moment by a thrown object. Nobody takes their suit.</summary>
        [Server]
        public void ServerDaze(float seconds)
        {
            isKnockedOut = true;
            knockoutEndsAt = NetworkTime.time + seconds;
            bonkerNetId = 0;
            if (_player != null && _player.isSeatedAtDesk)
            {
                _player.isSeatedAtDesk = false;
            }

            if (_inventory != null)
            {
                _inventory.ServerForceDropVisibleHand(transform.forward);
            }

            if (_player != null && _player.connectionToClient != null)
            {
                TargetOnBonked(_player.connectionToClient);
            }

            RpcPlayBonkEffect(transform.position);
        }

        [Server]
        public void ServerResetBonkState()
        {
            isKnockedOut = false;
            knockoutEndsAt = 0d;
            hasSuitStolen = false;
            bonkerNetId = 0;

            if (_inventory != null && _inventory.HasPersistentStolenIdentity)
            {
                _inventory.ServerBlowDisguise();
            }
        }

        // ------------------------------------------------------------------
        // Bonk Command & Feedback RPCs
        // ------------------------------------------------------------------

        [Command]
        private void CmdAttemptBonk()
        {
            ServerAttemptBonk();
        }

        [Server]
        public void ServerAttemptBonk()
        {
            if (_player == null || _inventory == null || isKnockedOut)
            {
                return;
            }

            if (_inventory.visibleHandItem != ItemType.BonkMallet)
            {
                return;
            }

            if (NetworkTime.time < _serverNextBonkTime)
            {
                return;
            }

            _serverNextBonkTime = NetworkTime.time + BonkCooldown;

            Transform head = _player.HeadTransform;
            Ray ray = new Ray(head.position, head.forward);
            RaycastHit[] hits = Physics.SphereCastAll(
                ray,
                BonkRadius,
                BonkRange,
                bonkTargetMask,
                QueryTriggerInteraction.Ignore);

            NetworkedPlayerController closestTarget = null;
            BonkIdentityController closestBonk = null;
            float closestDist = float.MaxValue;

            for (int i = 0; i < hits.Length; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.collider == null)
                {
                    continue;
                }

                NetworkedPlayerController candidate = hit.collider.GetComponentInParent<NetworkedPlayerController>();
                if (candidate == null || candidate == _player)
                {
                    continue;
                }

                // Only opposing-firm employees can be bonked.
                if (candidate.firmId == FirmId.None || _player.firmId == FirmId.None || candidate.firmId == _player.firmId)
                {
                    continue;
                }

                if (!candidate.TryGetComponent(out BonkIdentityController candidateBonk) || candidateBonk.isKnockedOut)
                {
                    continue;
                }

                if (hit.distance < closestDist)
                {
                    closestDist = hit.distance;
                    closestTarget = candidate;
                    closestBonk = candidateBonk;
                }
            }

            if (closestTarget == null || closestBonk == null)
            {
                return;
            }

            // If this bonker previously stole someone else's suit, restore that earlier victim's suit.
            if (_inventory.disguisedVictimNetId != 0 && _inventory.disguisedVictimNetId != closestTarget.netId)
            {
                if (NetworkServer.spawned.TryGetValue(_inventory.disguisedVictimNetId, out NetworkIdentity prevVictimId)
                    && prevVictimId != null
                    && prevVictimId.TryGetComponent(out BonkIdentityController prevVictimBonk))
                {
                    prevVictimBonk.hasSuitStolen = false;
                }
            }

            // Knock target out and mark their suit stolen.
            closestBonk.isKnockedOut = true;
            closestBonk.knockoutEndsAt = NetworkTime.time + KnockoutDuration;
            closestBonk.hasSuitStolen = true;
            closestBonk.bonkerNetId = netId;
            BotWitness.Saw(_player, Deed.Bonked, closestTarget);
            MeetingManager.RecordFail(closestTarget.firmId, $"{closestTarget.displayName} got bonked and robbed of their suit.");

            // Drop target's Visible Hand item onto the floor.
            Vector3 dropDir = closestTarget.transform.position - transform.position;
            dropDir.y = 0f;
            if (dropDir.sqrMagnitude < 0.001f)
            {
                dropDir = head.forward;
                dropDir.y = 0f;
            }
            dropDir.Normalize();

            if (closestTarget.TryGetComponent(out PlayerInventory targetInventory))
            {
                targetInventory.ServerForceDropVisibleHand(dropDir);
            }

            // Apply persistent stolen-identity disguise to the bonker (Option A).
            _inventory.ServerApplyStolenIdentity(closestTarget.firmId, closestTarget.displayName, closestTarget.netId);

            if (connectionToClient != null)
            {
                string victimLabel = string.IsNullOrWhiteSpace(closestTarget.displayName) ? "rival" : closestTarget.displayName;
                _player.TargetTradeFeedback(
                    connectionToClient,
                    true,
                    $"BONK! Stole {victimLabel}'s suit & keycard! Avoid their Boss and don't let colleagues find them!");
            }

            if (closestTarget.connectionToClient != null)
            {
                closestBonk.TargetOnBonked(closestTarget.connectionToClient);
            }

            RpcPlayBonkEffect(closestTarget.transform.position);
        }

        [TargetRpc]
        private void TargetOnBonked(NetworkConnectionToClient target)
        {
            if (_player == null)
            {
                _player = GetComponent<NetworkedPlayerController>();
            }

            if (_player != null)
            {
                _player.AddCameraTrauma(BonkCameraTrauma);
            }

            _blackoutFlashTimer = BlackoutFlashDuration;
        }

        [ClientRpc]
        private void RpcPlayBonkEffect(Vector3 bonkPosition)
        {
            if (!isLocalPlayer && _proceduralAnimator != null)
            {
                _proceduralAnimator.TriggerActionSwing();
            }

            PlayProceduralBonkSound(bonkPosition);
        }

        // ------------------------------------------------------------------
        // Early Colleague Rescue (IInteractable)
        // ------------------------------------------------------------------

        private const double IdCheckCooldown = 8d;
        private double _serverNextIdCheck;

        public bool CanInteract(NetworkedPlayerController other)
        {
            return CanRescue(other) || CanCheckId(other) || CanWhisperPoach(other);
        }

        private bool CanRescue(NetworkedPlayerController rescuer)
        {
            if (!isKnockedOut || rescuer == null || rescuer.netId == netId)
            {
                return false;
            }

            EnsurePlayer();
            return _player != null
                && _player.firmId != FirmId.None
                && rescuer.firmId == _player.firmId;
        }

        /// <summary>
        /// Interns can check anyone's ID inside their own office. The prompt is the same for everyone,
        /// so it never gives a disguise away.
        /// </summary>
        private bool CanCheckId(NetworkedPlayerController intern)
        {
            return !isKnockedOut
                && intern != null
                && intern.netId != netId
                && intern.role == FirmRole.Intern
                && IsMatchRunning()
                && OfficeZones.IsInsideOffice(intern.firmId, transform.position);
        }

        /// <summary>A Boss can quietly poach a rival Intern face to face in the lobby or café.</summary>
        private bool CanWhisperPoach(NetworkedPlayerController boss)
        {
            EnsurePlayer();
            return !isKnockedOut
                && boss != null
                && _player != null
                && boss.role == FirmRole.Boss
                && _player.role == FirmRole.Intern
                && _player.firmId != FirmId.None
                && boss.firmId != _player.firmId
                && IsMatchRunning()
                && OfficeZones.IsInNeutralZone(transform.position);
        }

        private static bool IsMatchRunning()
        {
            return MatchLoopManager.Instance != null
                && (MatchLoopManager.Instance.currentPhase == MatchPhase.Workday
                    || MatchLoopManager.Instance.currentPhase == MatchPhase.Boardroom);
        }

        private void EnsurePlayer()
        {
            if (_player == null)
            {
                _player = GetComponent<NetworkedPlayerController>();
            }
        }

        public string GetInteractionPrompt(NetworkedPlayerController other)
        {
            if (CanRescue(other))
            {
                return "Free Bonked Colleague (Blows Saboteur Cover & Fines Rival $6k!)";
            }

            return CanWhisperPoach(other) ? "Whisper a Poach Offer" : "Check ID (Catch an Intruder to Get Your Job Back)";
        }

        [Server]
        public void ServerInteract(NetworkedPlayerController other)
        {
            if (CanRescue(other))
            {
                ServerRescue(other);
            }
            else if (CanWhisperPoach(other))
            {
                if (DemotionPoachingManager.Instance != null)
                {
                    bool sent = DemotionPoachingManager.Instance.ServerSendPoachOffer(other, netId, out string feedback);
                    other.TargetTradeFeedback(other.connectionToClient, sent, feedback);
                }
            }
            else if (CanCheckId(other) && other.TryGetComponent(out BonkIdentityController checker))
            {
                checker.ServerCheckIdOf(this);
            }
        }

        [Server]
        private void ServerCheckIdOf(BonkIdentityController suspect)
        {
            PlayerTasks.Done(_player, TaskId.CheckId);
            EnsurePlayer();
            suspect.EnsurePlayer();
            NetworkedPlayerController suspectPlayer = suspect._player;
            PlayerInventory suspectInventory = suspect.GetComponent<PlayerInventory>();
            if (_player == null || suspectPlayer == null || suspectInventory == null)
            {
                return;
            }

            if (NetworkTime.time < _serverNextIdCheck)
            {
                _player.TargetTradeFeedback(_player.connectionToClient, false, "Give it a few seconds before checking another ID.");
                return;
            }

            _serverNextIdCheck = NetworkTime.time + IdCheckCooldown;

            bool isRival = suspectPlayer.firmId != FirmId.None && suspectPlayer.firmId != _player.firmId;
            bool isDisguised = suspectInventory.disguisedAsFirm != FirmId.None;
            bool holdsSabotageGear = IsSabotageGear(suspectInventory.visibleHandItem);
            if (!isRival || (!isDisguised && !holdsSabotageGear))
            {
                _player.TargetTradeFeedback(_player.connectionToClient, false, "Their ID checks out. Awkward.");
                return;
            }

            string internName = string.IsNullOrWhiteSpace(_player.displayName) ? "An intern" : _player.displayName;
            string suspectName = string.IsNullOrWhiteSpace(suspectPlayer.displayName) ? "a saboteur" : suspectPlayer.displayName;

            if (holdsSabotageGear)
            {
                Vector3 away = suspect.transform.position - transform.position;
                suspectInventory.ServerForceDropVisibleHand(away);
            }

            if (isDisguised)
            {
                suspectInventory.ServerBlowDisguise();
            }

            if (MarketManager.Instance != null)
            {
                MarketManager.Instance.ServerRecordDrama($"{internName} caught {suspectName} sneaking around {FirmNames.Get(_player.firmId)}.");
                MarketManager.Instance.ServerAnnounceHeadline($"INTRUDER! {internName.ToUpperInvariant()} CAUGHT {suspectName.ToUpperInvariant()}!");
            }

            if (suspectPlayer.connectionToClient != null)
            {
                suspectPlayer.TargetTradeFeedback(suspectPlayer.connectionToClient, false, "Busted by an Intern! You were thrown out of the building.");
            }

            if (DemotionPoachingManager.Instance != null)
            {
                DemotionPoachingManager.Instance.ServerTeleportPlayerToFirmSpawn(suspectPlayer, suspectPlayer.firmId);
                DemotionPoachingManager.Instance.ServerReinstatePlayer(_player, "Caught an intruder!", out _);
            }
        }

        private static bool IsSabotageGear(ItemType item)
        {
            return item == ItemType.WireCutters
                || item == ItemType.FakeEmailUsb
                || item == ItemType.Lighter
                || item == ItemType.BonkMallet
                || item == ItemType.CoffeeSpiker;
        }

        [Server]
        private void ServerRescue(NetworkedPlayerController rescuer)
        {
            uint offenderNetId = bonkerNetId;

            // Wake victim immediately and restore their suit.
            isKnockedOut = false;
            knockoutEndsAt = 0d;
            hasSuitStolen = false;
            bonkerNetId = 0;

            bool finedRival = false;
            if (offenderNetId != 0
                && NetworkServer.spawned.TryGetValue(offenderNetId, out NetworkIdentity bonkerIdentity)
                && bonkerIdentity != null)
            {
                if (bonkerIdentity.TryGetComponent(out PlayerInventory bonkerInv))
                {
                    bonkerInv.ServerBlowDisguise();
                }

                if (bonkerIdentity.TryGetComponent(out NetworkedPlayerController bonker))
                {
                    if (MarketManager.Instance != null)
                    {
                        MarketManager.Instance.ServerChargeBailoutFine(
                            bonker.firmId,
                            BailoutFineAmount,
                            bonker.displayName);
                        finedRival = true;
                    }

                    if (bonker.connectionToClient != null)
                    {
                        bonker.TargetTradeFeedback(
                            bonker.connectionToClient,
                            false,
                            $"COVER BLOWN! A colleague freed your victim — your firm was fined ${BailoutFineAmount:N0}!");
                    }
                }
            }

            if (_player != null && _player.connectionToClient != null)
            {
                string rescuerLabel = string.IsNullOrWhiteSpace(rescuer.displayName) ? "A colleague" : rescuer.displayName;
                _player.TargetTradeFeedback(
                    _player.connectionToClient,
                    true,
                    offenderNetId != 0 ? $"{rescuerLabel} freed you and recovered your suit! The saboteur's cover is blown." : $"{rescuerLabel} helped you up.");
            }

            if (rescuer.connectionToClient != null)
            {
                string fineMsg = finedRival
                    ? $" Rival firm fined ${BailoutFineAmount:N0}!"
                    : string.Empty;
                rescuer.TargetTradeFeedback(
                    rescuer.connectionToClient,
                    true,
                    offenderNetId != 0 ? $"Freed bonked colleague and blew the saboteur's disguise!{fineMsg}" : "Helped a colleague up.");
            }

            // Intern Redemption!
            if (offenderNetId != 0 && rescuer.role == FirmRole.Intern && DemotionPoachingManager.Instance != null)
            {
                DemotionPoachingManager.Instance.ServerReinstatePlayer(
                    rescuer,
                    "Rescued a bonked colleague!",
                    out _);
            }
        }

        // ------------------------------------------------------------------
        // Visual State Hooks
        // ------------------------------------------------------------------

        private void OnKnockedOutChanged(bool oldValue, bool newValue)
        {
            ApplyKnockedOutVisual(newValue);
        }

        private void OnSuitStolenChanged(bool oldValue, bool newValue)
        {
            ApplySuitStolenVisual(newValue);
        }

        private void CacheVisualReferences()
        {
            if (_bodyTransform == null)
            {
                _bodyTransform = transform.Find("Body");
                if (_bodyTransform != null && !_bodyRestCached)
                {
                    _bodyRestLocalPos = _bodyTransform.localPosition;
                    _bodyRestLocalRot = _bodyTransform.localRotation;
                    _bodyRestCached = true;
                }
            }

            if (_badgeTorsoTransform == null)
            {
                _badgeTorsoTransform = transform.Find("BadgeTorso")
                    ?? transform.Find("Torso")
                    ?? transform.Find("Badge");
                if (_badgeTorsoTransform != null)
                {
                    _badgeTorsoRenderer = _badgeTorsoTransform.GetComponent<Renderer>();
                    if (!_badgeRestCached)
                    {
                        _badgeRestLocalPos = _badgeTorsoTransform.localPosition;
                        _badgeRestLocalRot = _badgeTorsoTransform.localRotation;
                        _badgeRestCached = true;
                    }
                }
            }
        }

        private void ApplyKnockedOutVisual(bool knockedOut)
        {
            CacheVisualReferences();

            if (_bodyTransform != null && _bodyRestCached)
            {
                if (knockedOut)
                {
                    _bodyTransform.localPosition = new Vector3(_bodyRestLocalPos.x, 0.35f, _bodyRestLocalPos.z);
                    _bodyTransform.localRotation = Quaternion.Euler(85f, 0f, 0f);
                }
                else
                {
                    _bodyTransform.localPosition = _bodyRestLocalPos;
                    _bodyTransform.localRotation = _bodyRestLocalRot;
                }
            }

            if (_badgeTorsoTransform != null && _badgeRestCached)
            {
                if (knockedOut)
                {
                    _badgeTorsoTransform.localPosition = new Vector3(_badgeRestLocalPos.x, 0.38f, _badgeRestLocalPos.z + 0.15f);
                    _badgeTorsoTransform.localRotation = Quaternion.Euler(85f, 0f, 0f);
                }
                else
                {
                    _badgeTorsoTransform.localPosition = _badgeRestLocalPos;
                    _badgeTorsoTransform.localRotation = _badgeRestLocalRot;
                }
            }
        }

        private void ApplySuitStolenVisual(bool suitStolen)
        {
            CacheVisualReferences();

            if (suitStolen)
            {
                if (_badgeTorsoRenderer != null)
                {
                    if (_propertyBlock == null)
                    {
                        _propertyBlock = new MaterialPropertyBlock();
                    }

                    _badgeTorsoRenderer.GetPropertyBlock(_propertyBlock);
                    _propertyBlock.SetColor(BaseColorPropertyId, UndershirtColor);
                    _propertyBlock.SetColor(LegacyColorPropertyId, UndershirtColor);
                    _badgeTorsoRenderer.SetPropertyBlock(_propertyBlock);
                }
            }
            else
            {
                if (_player == null)
                {
                    _player = GetComponent<NetworkedPlayerController>();
                }

                if (_player != null)
                {
                    _player.RefreshFirmVisualColor();
                }
            }
        }

        // ------------------------------------------------------------------
        // Local Bonked Overlay (OnGUI)
        // ------------------------------------------------------------------

        private void OnGUI()
        {
            if (!isLocalPlayer)
            {
                return;
            }

            if (!isKnockedOut && _blackoutFlashTimer <= 0.001f)
            {
                return;
            }

            EnsureGuiResources();

            Color prevColor = GUI.color;

            if (isKnockedOut)
            {
                // Semi-transparent dizzy vignette backdrop.
                float pulse = 0.04f * Mathf.Sin(Time.unscaledTime * 2.5f);
                GUI.color = new Color(0.06f, 0.04f, 0.10f, 0.56f + pulse);
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), _overlayTexture);

                // Subtle warm-amber inner border accent.
                float border = 14f;
                GUI.color = new Color(0.88f, 0.58f, 0.16f, 0.28f);
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, border), _overlayTexture);
                GUI.DrawTexture(new Rect(0f, Screen.height - border, Screen.width, border), _overlayTexture);
                GUI.DrawTexture(new Rect(0f, border, border, Screen.height - border * 2f), _overlayTexture);
                GUI.DrawTexture(new Rect(Screen.width - border, border, border, Screen.height - border * 2f), _overlayTexture);

                GUI.color = Color.white;

                float bannerWidth = Mathf.Min(700f, Screen.width - 48f);
                float bannerHeight = 136f;
                Rect bannerRect = new Rect(
                    (Screen.width - bannerWidth) * 0.5f,
                    (Screen.height - bannerHeight) * 0.5f,
                    bannerWidth,
                    bannerHeight);

                GUI.Box(bannerRect, GUIContent.none, _bannerBoxStyle);

                int secondsLeft = Mathf.CeilToInt(KnockoutTimeRemaining);
                Rect titleRect = new Rect(bannerRect.x + 20f, bannerRect.y + 16f, bannerRect.width - 40f, 34f);
                Rect bodyRect = new Rect(bannerRect.x + 20f, bannerRect.y + 54f, bannerRect.width - 40f, 68f);

                GUI.Label(titleRect, "BONKED!", _bannerTitleStyle);
                GUI.Label(
                    bodyRect,
                    $"BONKED! Your suit & keycard were stolen! Waking up in {secondsLeft}s (or wait for a colleague to press [E] to free you & fine the rival firm $6k)",
                    _bannerBodyStyle);
            }

            // Brief initial blackout/dizzy flash (single smooth fade-out, WCAG 2.3.1 safe).
            if (_blackoutFlashTimer > 0.001f)
            {
                float t = _blackoutFlashTimer / BlackoutFlashDuration;
                float alpha = t * t * 0.72f;
                GUI.color = new Color(0.02f, 0.01f, 0.04f, alpha);
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), _overlayTexture);
            }

            GUI.color = prevColor;
        }

        private void EnsureGuiResources()
        {
            if (_overlayTexture == null)
            {
                _overlayTexture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                _overlayTexture.SetPixel(0, 0, Color.white);
                _overlayTexture.Apply();
            }

            if (_bannerBoxStyle == null)
            {
                _bannerBoxStyle = new GUIStyle(GUI.skin.box);
                _bannerBgTexture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                _bannerBgTexture.SetPixel(0, 0, new Color(0.09f, 0.09f, 0.13f, 0.92f));
                _bannerBgTexture.Apply();
                _bannerBoxStyle.normal.background = _bannerBgTexture;
            }

            if (_bannerTitleStyle == null)
            {
                _bannerTitleStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 26,
                    fontStyle = FontStyle.Bold
                };
                _bannerTitleStyle.normal.textColor = new Color(1f, 0.78f, 0.28f, 1f);
            }

            if (_bannerBodyStyle == null)
            {
                _bannerBodyStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 15,
                    wordWrap = true
                };
                _bannerBodyStyle.normal.textColor = new Color(0.95f, 0.96f, 0.98f, 1f);
            }
        }

        // ------------------------------------------------------------------
        // Procedural Hollow Cartoon BONK! Audio
        // ------------------------------------------------------------------

        private static void PlayProceduralBonkSound(Vector3 position)
        {
            AudioClip clip = GetOrCreateBonkClip();
            if (clip == null)
            {
                return;
            }

            GameObject audioObj = new GameObject("BonkSFX");
            audioObj.transform.position = position;
            AudioSource source = audioObj.AddComponent<AudioSource>();
            source.clip = clip;
            source.spatialBlend = 1f;
            source.minDistance = 2.5f;
            source.maxDistance = 22f;
            source.volume = 0.95f;
            source.pitch = Random.Range(0.94f, 1.06f);
            source.Play();
            Destroy(audioObj, clip.length + 0.05f);
        }

        private static AudioClip GetOrCreateBonkClip()
        {
            if (_proceduralBonkClip != null)
            {
                return _proceduralBonkClip;
            }

            const int sampleRate = 22050;
            const float duration = 0.26f;
            int sampleCount = Mathf.CeilToInt(sampleRate * duration);
            float[] samples = new float[sampleCount];

            // Hollow cartoon wooden mallet *BONK!*: rapid downward pitch bend + woody overtone + knock transient.
            float phase1 = 0f;
            float phase2 = 0f;
            uint rng = 0xB04C1337u;

            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)sampleRate;
                float env = Mathf.Exp(-t * 14f);
                float knockEnv = Mathf.Exp(-t * 85f);

                // Pitch glides from ~520 Hz down to ~230 Hz for a hollow cartoon coconut/mallet bonk.
                float freq1 = 230f + 290f * Mathf.Exp(-t * 24f);
                float freq2 = freq1 * 1.92f;

                phase1 += 2f * Mathf.PI * freq1 / sampleRate;
                phase2 += 2f * Mathf.PI * freq2 / sampleRate;

                rng = rng * 1664525u + 1013904223u;
                float noise = ((rng & 0xFFFFu) / 32767.5f) - 1f;

                float body = Mathf.Sin(phase1) * env * 0.78f;
                float hollow = Mathf.Sin(phase2) * Mathf.Exp(-t * 22f) * 0.28f;
                float knock = noise * knockEnv * 0.45f;

                samples[i] = Mathf.Clamp(body + hollow + knock, -1f, 1f);
            }

            _proceduralBonkClip = AudioClip.Create("ProceduralCartoonBonk", sampleCount, 1, sampleRate, false);
            _proceduralBonkClip.SetData(samples, 0);
            return _proceduralBonkClip;
        }
    }
}
