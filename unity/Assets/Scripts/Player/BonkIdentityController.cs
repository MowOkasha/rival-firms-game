using System.Collections;
using System.Collections.Generic;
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
    public class BonkIdentityController : NetworkBehaviour, IMultiInteractable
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

        /// <summary>Hit by a taser in somebody else's office: no getting up without help.</summary>
        [SyncVar] public bool isTased;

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

        // ------------------------------------------------------------------
        // Dragging and hiding
        // ------------------------------------------------------------------

        public const float DragSpeed = 0.55f;
        public const float ExtraSleepWhenHidden = 30f;
        private const float DragReach = 2.1f;
        private const float RopeLength = 1.25f;
        private const float RopeSnaps = 3.2f;

        /// <summary>Who is pulling this person along, or 0.</summary>
        [SyncVar] public uint draggedByNetId;

        /// <summary>Who this person is pulling along, or 0.</summary>
        [SyncVar] private uint _draggingNetId;

        /// <summary>The cupboard this person is stuffed into, or 0.</summary>
        [SyncVar] public uint hiddenInNetId;

        public uint DraggingNetId => _draggingNetId;

        public bool IsHidden => hiddenInNetId != 0u;

        private static NetworkedPlayerController PlayerWith(uint netId)
        {
            return netId != 0u && (NetworkServer.active ? NetworkServer.spawned : NetworkClient.spawned).TryGetValue(netId, out NetworkIdentity identity) && identity != null
                ? identity.GetComponent<NetworkedPlayerController>() : null;
        }

        /// <summary>The nearest person lying within arm's reach.</summary>
        public NetworkedPlayerController BodyInReach()
        {
            NetworkedPlayerController best = null;
            float nearest = DragReach * DragReach;
            foreach (NetworkIdentity identity in (NetworkServer.active ? NetworkServer.spawned : NetworkClient.spawned).Values)
            {
                if (identity == null || identity.netId == netId || !identity.TryGetComponent(out BonkIdentityController other) || !other.isKnockedOut || other.IsHidden || other.draggedByNetId != 0u)
                {
                    continue;
                }

                float gap = BotNav.Flat(identity.transform.position - transform.position).sqrMagnitude;
                if (gap < nearest)
                {
                    nearest = gap;
                    best = identity.GetComponent<NetworkedPlayerController>();
                }
            }

            return best;
        }

        [Command]
        private void CmdToggleDrag() => ServerToggleDrag();

        /// <summary>Grabs whoever is lying in reach, or lets go.</summary>
        [Server]
        public void ServerToggleDrag()
        {
            if (_draggingNetId != 0u)
            {
                ServerLetGo();
                return;
            }

            NetworkedPlayerController body = isKnockedOut || (_player != null && _player.isSeatedAtDesk) ? null : BodyInReach();
            if (body == null)
            {
                return;
            }

            _draggingNetId = body.netId;
            body.GetComponent<BonkIdentityController>().draggedByNetId = netId;
            BotWitness.Saw(_player, Deed.DraggedBody, body);
        }

        [Server]
        public void ServerLetGo()
        {
            NetworkedPlayerController body = PlayerWith(_draggingNetId);
            if (body != null)
            {
                body.GetComponent<BonkIdentityController>().draggedByNetId = 0u;
            }

            _draggingNetId = 0u;
        }

        /// <summary>Into the cupboard. They sleep longer in the dark.</summary>
        [Server]
        public void ServerHideIn(HidingSpot spot)
        {
            PlayerWith(draggedByNetId)?.GetComponent<BonkIdentityController>().ServerLetGo();
            hiddenInNetId = spot.netId;
            spot.insideNetId = netId;
            knockoutEndsAt += ExtraSleepWhenHidden;
            _player.ServerTeleport(spot.transform.position + Vector3.up * 0.06f, spot.transform.rotation);
        }

        /// <summary>Falls out of the front of the cupboard.</summary>
        [Server]
        public void ServerLeaveHiding()
        {
            HidingSpot spot = hiddenInNetId != 0u && NetworkServer.spawned.TryGetValue(hiddenInNetId, out NetworkIdentity identity) && identity != null ? identity.GetComponent<HidingSpot>() : null;
            hiddenInNetId = 0u;
            if (spot != null)
            {
                spot.insideNetId = 0u;
                _player.ServerTeleport(spot.InFront, spot.transform.rotation);
            }
        }

        [Server]
        private void ServerTickDrag()
        {
            if (_draggingNetId != 0u)
            {
                NetworkedPlayerController body = PlayerWith(_draggingNetId);
                if (body == null || isKnockedOut || _player.isSeatedAtDesk || _player.isAway || !body.GetComponent<BonkIdentityController>().isKnockedOut
                    || BotNav.Flat(body.transform.position - transform.position).magnitude > RopeSnaps)
                {
                    ServerLetGo();
                }
            }

            if (draggedByNetId != 0u && PlayerWith(draggedByNetId) == null)
            {
                draggedByNetId = 0u;
            }

            if (!isKnockedOut && IsHidden)
            {
                ServerLeaveHiding();
            }
        }

        private bool _wasHidden;

        /// <summary>
        /// Runs wherever this character's movement is decided: on its own player's computer, or on the host for a bot.
        /// The body trails behind like something on a short rope, head first.
        /// </summary>
        private void FollowDragger()
        {
            bool mine = _player != null && (_player.Bot != null ? isServer : isLocalPlayer);
            if (!mine || !TryGetComponent(out CharacterController feet))
            {
                return;
            }

            if (IsHidden)
            {
                feet.enabled = false;
                _wasHidden = true;
                return;
            }

            if (_wasHidden)
            {
                _wasHidden = false;
                feet.enabled = !_player.isAway;
            }

            NetworkedPlayerController dragger = isKnockedOut ? PlayerWith(draggedByNetId) : null;
            if (dragger == null || !feet.enabled)
            {
                return;
            }

            Vector3 rope = BotNav.Flat(transform.position - dragger.transform.position);
            if (rope.sqrMagnitude < 0.01f)
            {
                rope = -dragger.transform.forward;
            }

            if (rope.magnitude > RopeLength)
            {
                feet.Move(dragger.transform.position + rope.normalized * RopeLength - transform.position);
            }

            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(rope.normalized), 1f - Mathf.Exp(-9f * Time.deltaTime));
        }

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
                ServerTickDrag();
            }

            FollowDragger();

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

            if (Keyboard.current != null && Keyboard.current.vKey.wasPressedThisFrame && !DayEventManager.InBattle)
            {
                CmdToggleDrag();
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
                _localNextBonkTime = Time.unscaledTime + Cooldown;
                StartCoroutine(SwingThenHit());
            }
        }

        /// <summary>From the start of the swing until the mallet lands.</summary>
        public const float SwingSeconds = 0.20f;

        private IEnumerator SwingThenHit()
        {
            _proceduralAnimator?.Bonk();
            if (TryGetComponent(out PlayerGadgets gadgets))
            {
                gadgets.CmdShowSwing();
            }

            yield return new WaitForSeconds(SwingSeconds);
            CmdAttemptBonk();
        }

        [Server]
        private void ServerTickBonkState()
        {
            // Option A Auto-Wake: victim wakes up in their undershirt (hasSuitStolen stays true),
            // and the bonker keeps the stolen disguise until blown by Boss slap or Workday end.
            if (isTased && isKnockedOut && knockoutEndsAt - NetworkTime.time > AloneSeconds && !HasHelp())
            {
                knockoutEndsAt = NetworkTime.time + AloneSeconds;
            }

            if (isKnockedOut && NetworkTime.time >= knockoutEndsAt)
            {
                isTased = false;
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

        /// <summary>How long a tased person lies there once nobody at their firm is left to help.</summary>
        public const float AloneSeconds = 30f;
        private const float UntilTheBell = 36000f;

        /// <summary>Somebody at their firm who could still come and help.</summary>
        private bool HasHelp()
        {
            foreach (NetworkedPlayerController mate in BotManager.Everyone)
            {
                if (mate != null && mate != _player && mate.firmId == _player.firmId && !mate.isAway && mate.TryGetComponent(out BonkIdentityController legs) && !legs.isKnockedOut)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Down until a friend comes, or until the closing bell. No suit is stolen, but any disguise is over.</summary>
        [Server]
        public void ServerTase(NetworkedPlayerController by)
        {
            ServerLetGo();
            isTased = true;
            isKnockedOut = true;
            knockoutEndsAt = NetworkTime.time + UntilTheBell;
            bonkerNetId = 0;
            _player.isSeatedAtDesk = false;
            if (_inventory.disguisedAsFirm != FirmId.None)
            {
                _inventory.ServerBlowDisguise();
            }

            _inventory.ServerForceDropVisibleHand(by != null ? by.transform.position - transform.position : transform.forward);
            if (_player.connectionToClient != null)
            {
                TargetOnBonked(_player.connectionToClient);
            }
        }

        /// <summary>Knocked down for a moment by a thrown object. Nobody takes their suit.</summary>
        [Server]
        public void ServerDaze(float seconds, bool keepItem = false)
        {
            isKnockedOut = true;
            knockoutEndsAt = NetworkTime.time + seconds;
            bonkerNetId = 0;
            if (_player != null && _player.isSeatedAtDesk)
            {
                _player.isSeatedAtDesk = false;
            }

            if (_inventory != null && !keepItem)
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
            ServerLetGo();
            ServerLeaveHiding();
            draggedByNetId = 0u;
            isTased = false;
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

        private static bool Foam => DayEventManager.InBattle;

        private static float Cooldown => Foam ? 0.75f : BonkCooldown;

        [Command]
        private void CmdAttemptBonk()
        {
            ServerAttemptBonk();
        }

        [Server]
        public void ServerAttemptBonk()
        {
            if (_player == null || _inventory == null || isKnockedOut || (Foam && !DayEventManager.BattleIsOn))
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

            _serverNextBonkTime = NetworkTime.time + Cooldown;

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
                if ((candidate.firmId == FirmId.None || _player.firmId == FirmId.None || candidate.firmId == _player.firmId))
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

            if (Foam)
            {
                Vector3 push = closestTarget.transform.position - transform.position;
                push.y = 0f;
                DayEventManager.Instance.ServerKnockOutOfBattle(_player, closestTarget, push.normalized);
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
            PlayProceduralBonkSound(bonkPosition);
        }

        // ------------------------------------------------------------------
        // Early Colleague Rescue (IInteractable)
        // ------------------------------------------------------------------

        private const double IdCheckCooldown = 8d;
        private const double StaffIdCheckCooldown = 20d;
        public const int WrongAccusationFee = 250;
        private double _serverNextIdCheck;

        public bool CanInteract(NetworkedPlayerController other)
        {
            return CanRescue(other) || CanBeHanded(other) || CanBeGiven(other) || CanCheckId(other) || CanWhisperPoach(other) || CanBeDragged(other) || CanBeAsked(other) || CanBeForgiven(other);
        }

        private const int Free = 1;
        private const int Give = 2;
        private const int Offer = 3;
        private const int CheckId = 4;
        private const int Drag = 5;
        public const int AskJob = 6;
        public const int AskSpy = 7;
        private const int Mercy = 8;

        /// <summary>The Boss can take one of their own Interns back.</summary>
        private bool CanBeForgiven(NetworkedPlayerController boss)
        {
            EnsurePlayer();
            return !isKnockedOut && IsMatchRunning() && boss != null && _player != null && boss != _player && boss.role == FirmRole.Boss && _player.role == FirmRole.Intern && boss.firmId == _player.firmId;
        }

        /// <summary>This is a Boss, and the other one has something to ask them.</summary>
        private bool CanBeAsked(NetworkedPlayerController other)
        {
            EnsurePlayer();
            return !isKnockedOut && IsMatchRunning() && (DemotionPoachingManager.CanAskForJob(other, _player) || DemotionPoachingManager.CanOfferToSpy(other, _player));
        }

        public void AddChoices(NetworkedPlayerController other, List<Choice> choices)
        {
            if (CanRescue(other))
            {
                choices.Add(new Choice(Free, "Wake them up"));
            }

            if (CanBeAsked(other))
            {
                choices.Add(other.role == FirmRole.Intern ? new Choice(AskJob, "Ask for a job") : new Choice(AskSpy, "Offer to be their Double Agent"));
            }

            if (CanBeHanded(other) || CanBeGiven(other))
            {
                choices.Add(new Choice(Give, $"Give them the {ItemMetadata.GetDisplayName(other.GetComponent<PlayerInventory>().visibleHandItem).ToLowerInvariant()}"));
            }

            if (CanWhisperPoach(other))
            {
                choices.Add(new Choice(Offer, "Whisper a job offer"));
            }

            if (CanCheckId(other))
            {
                choices.Add(new Choice(CheckId, other.role == FirmRole.Intern ? "Check their ID" : $"Check their ID (${WrongAccusationFee} if you're wrong)"));
            }

            // After the ID check, so a quick tap never undoes a vote by accident.
            if (CanBeForgiven(other))
            {
                choices.Add(new Choice(Mercy, "Give them their job back"));
            }

            if (CanBeDragged(other))
            {
                choices.Add(new Choice(Drag, "Drag them away"));
            }
        }

        [Server]
        public void ServerChoose(NetworkedPlayerController other, int id)
        {
            switch (id)
            {
                case Free when CanRescue(other):
                    ServerRescue(other);
                    break;
                case Give when CanBeHanded(other) || CanBeGiven(other):
                    ServerHandOver(other);
                    break;
                case Offer when CanWhisperPoach(other) && DemotionPoachingManager.Instance != null:
                    bool sent = DemotionPoachingManager.Instance.ServerSendPoachOffer(other, netId, out string feedback);
                    other.TargetTradeFeedback(other.connectionToClient, sent, feedback);
                    break;
                case CheckId when CanCheckId(other):
                    other.GetComponent<BonkIdentityController>().ServerCheckIdOf(this);
                    break;
                case AskJob when CanBeAsked(other):
                case AskSpy when CanBeAsked(other):
                    DemotionPoachingManager.Instance?.ServerAskBoss(other, _player, id == AskSpy);
                    break;
                case Mercy when CanBeForgiven(other) && DemotionPoachingManager.Instance != null:
                    bool back = DemotionPoachingManager.Instance.ServerReinstatePlayer(_player, "The Boss changed their mind", out string result);
                    other.TargetTradeFeedback(other.connectionToClient, back, result);
                    break;
                case Drag when CanBeDragged(other):
                    other.GetComponent<BonkIdentityController>().ServerToggleDrag();
                    break;
            }
        }

        private bool CanBeDragged(NetworkedPlayerController other)
        {
            return isKnockedOut && !IsHidden && draggedByNetId == 0u && other != null && other.netId != netId
                && other.TryGetComponent(out BonkIdentityController arms) && arms._draggingNetId == 0u;
        }

        /// <summary>Colleagues can hand each other anything harmless.</summary>
        private bool CanBeGiven(NetworkedPlayerController giver)
        {
            EnsurePlayer();
            return !isKnockedOut && giver != null && _player != null && giver != _player && giver.firmId == _player.firmId && giver.firmId != FirmId.None
                && _inventory.visibleHandItem == ItemType.None
                && giver.TryGetComponent(out PlayerInventory bag) && bag.visibleHandItem != ItemType.None && !ItemMetadata.IsSabotageTool(bag.visibleHandItem);
        }

        private bool CanRescue(NetworkedPlayerController rescuer)
        {
            if (!isKnockedOut || IsHidden || rescuer == null || rescuer.netId == netId)
            {
                return false;
            }

            EnsurePlayer();
            return _player != null
                && _player.firmId != FirmId.None
                && rescuer.firmId == _player.firmId;
        }

        /// <summary>
        /// Everyone can ask for an ID inside their own office. The prompt is the same for everyone, so it never gives
        /// a disguise away.
        /// </summary>
        private bool CanCheckId(NetworkedPlayerController asker)
        {
            return !isKnockedOut
                && asker != null
                && asker.netId != netId
                && asker.firmId != FirmId.None
                && IsMatchRunning()
                && OfficeZones.IsInsideOffice(asker.firmId, transform.position);
        }

        /// <summary>The Boss is holding something from the closet, and this is somebody who may have it.</summary>
        private bool CanBeHanded(NetworkedPlayerController boss)
        {
            EnsurePlayer();
            if (isKnockedOut || boss == null || _player == null || boss == _player || boss.role != FirmRole.Boss || boss.firmId != _player.firmId
                || !boss.TryGetComponent(out PlayerInventory bag))
            {
                return false;
            }

            return bag.visibleHandItem == ItemType.SpyCamera
                || ((ItemMetadata.IsSabotageTool(bag.visibleHandItem) || bag.visibleHandItem == ItemType.Lighter)
                    && FirmSystemsManager.Instance != null && FirmSystemsManager.Instance.GetAssignedSaboteurNetId(boss.firmId) == netId);
        }

        [Server]
        private void ServerHandOver(NetworkedPlayerController boss)
        {
            PlayerInventory from = boss.GetComponent<PlayerInventory>();
            ItemType item = from.visibleHandItem;
            string label = ItemMetadata.GetDisplayName(item);
            if (!GetComponent<PlayerInventory>().ServerTryPickup(item))
            {
                boss.TargetTradeFeedback(boss.connectionToClient, false, $"{_player.displayName}'s hands are full.");
                return;
            }

            from.ServerConsumeVisibleHandItem(item);
            boss.TargetTradeFeedback(boss.connectionToClient, true, $"Gave {_player.displayName} the {label}.");
            if (_player.connectionToClient != null)
            {
                _player.TargetTradeFeedback(_player.connectionToClient, true, boss.role == FirmRole.Boss ? $"The Boss gave you: {label}. Make us proud." : $"{boss.displayName} gave you: {label}.");
            }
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
                return isTased ? "Wake them up" : "Wake them up (fines the rivals $6k if it was a Saboteur)";
            }

            if (CanBeHanded(other))
            {
                return $"Hand over the {ItemMetadata.GetDisplayName(other.GetComponent<PlayerInventory>().visibleHandItem)}";
            }

            if (CanWhisperPoach(other))
            {
                return "Whisper a job offer";
            }

            if (!CanCheckId(other))
            {
                return CanBeDragged(other) ? "Drag them away" : CanBeForgiven(other) ? "Give them their job back" : $"Give them the {ItemMetadata.GetDisplayName(other.GetComponent<PlayerInventory>().visibleHandItem)}";
            }

            return other.role == FirmRole.Intern ? "Check ID (catch an intruder to get your job back)" : $"Ask for ID (${WrongAccusationFee} apology if they belong here)";
        }

        [Server]
        public void ServerInteract(NetworkedPlayerController other)
        {
            if (CanRescue(other))
            {
                ServerRescue(other);
            }
            else if (CanBeHanded(other))
            {
                ServerHandOver(other);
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
            else if (CanBeGiven(other))
            {
                ServerHandOver(other);
            }
            else if (CanBeDragged(other) && !other.isBot)
            {
                other.GetComponent<BonkIdentityController>().ServerToggleDrag();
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

            _serverNextIdCheck = NetworkTime.time + (_player.role == FirmRole.Intern ? IdCheckCooldown : StaffIdCheckCooldown);

            bool isRival = suspectPlayer.firmId != FirmId.None && suspectPlayer.firmId != _player.firmId;
            bool isDisguised = suspectInventory.disguisedAsFirm != FirmId.None;
            bool holdsSabotageGear = ItemMetadata.IsSabotageTool(suspectInventory.visibleHandItem) || ItemMetadata.IsLoot(suspectInventory.visibleHandItem);
            if (!isRival)
            {
                // Bothering your own people costs you, and pays them.
                int fee = _player.role == FirmRole.Intern ? 0 : Mathf.Min(WrongAccusationFee, Mathf.Max(0, _player.careerEarnings));
                _player.careerEarnings -= fee;
                suspectPlayer.careerEarnings += fee;
                string asker = string.IsNullOrWhiteSpace(_player.displayName) ? "Somebody" : _player.displayName;
                _player.TargetTradeFeedback(_player.connectionToClient, false, fee > 0 ? $"They work here. HR makes you pay them ${fee}." : "They work here. Awkward.");
                if (suspectPlayer.connectionToClient != null)
                {
                    suspectPlayer.TargetTradeFeedback(suspectPlayer.connectionToClient, true, fee > 0 ? $"{asker} didn't believe you work here. HR gave you ${fee} of their pay." : $"{asker} checked your ID.");
                }

                return;
            }

            if (DayEventManager.Is(DayEvent.OpenDay))
            {
                _player.TargetTradeFeedback(_player.connectionToClient, false, "A rival! But it's Open Day. They may stay. Smile.");
                return;
            }

            if (!isDisguised && !holdsSabotageGear && suspectInventory.HasValidVisitorPassFor(_player.firmId))
            {
                _player.TargetTradeFeedback(_player.connectionToClient, false, "A rival, but their visitor pass is real. Keep an eye on them.");
                return;
            }

            string internName = string.IsNullOrWhiteSpace(_player.displayName) ? "Somebody" : _player.displayName;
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
                suspectPlayer.TargetTradeFeedback(suspectPlayer.connectionToClient, false, $"Busted by {internName}! You were thrown out of the building.");
            }

            if (DemotionPoachingManager.Instance != null)
            {
                DemotionPoachingManager.Instance.ServerTeleportPlayerToFirmSpawn(suspectPlayer, suspectPlayer.firmId);
                DemotionPoachingManager.Instance.ServerReinstatePlayer(_player, "Caught an intruder!", out _);
            }
        }

        [Server]
        public void ServerRescue(NetworkedPlayerController rescuer)
        {
            PlayerWith(draggedByNetId)?.GetComponent<BonkIdentityController>().ServerLetGo();
            ServerLeaveHiding();
            uint offenderNetId = bonkerNetId;
            bool wasTased = isTased;
            isTased = false;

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
            if ((offenderNetId != 0 || wasTased) && rescuer.role == FirmRole.Intern && DemotionPoachingManager.Instance != null)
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
            UiTheme.BeginZoom();

            Color prevColor = GUI.color;

            if (isKnockedOut && !DayEventManager.BattleIsOver && !DayEventManager.RoundIsOver)
            {
                // Semi-transparent dizzy vignette backdrop.
                float pulse = 0.04f * Mathf.Sin(Time.unscaledTime * 2.5f);
                GUI.color = new Color(0.06f, 0.04f, 0.10f, 0.56f + pulse);
                GUI.DrawTexture(new Rect(0f, 0f, UiTheme.W, UiTheme.H), _overlayTexture);

                // Subtle warm-amber inner border accent.
                float border = 14f;
                GUI.color = new Color(0.88f, 0.58f, 0.16f, 0.28f);
                GUI.DrawTexture(new Rect(0f, 0f, UiTheme.W, border), _overlayTexture);
                GUI.DrawTexture(new Rect(0f, UiTheme.H - border, UiTheme.W, border), _overlayTexture);
                GUI.DrawTexture(new Rect(0f, border, border, UiTheme.H - border * 2f), _overlayTexture);
                GUI.DrawTexture(new Rect(UiTheme.W - border, border, border, UiTheme.H - border * 2f), _overlayTexture);

                GUI.color = Color.white;

                float bannerWidth = Mathf.Min(700f, UiTheme.W - 48f);
                float bannerHeight = 136f;
                Rect bannerRect = new Rect(
                    (UiTheme.W - bannerWidth) * 0.5f,
                    (UiTheme.H - bannerHeight) * 0.5f,
                    bannerWidth,
                    bannerHeight);

                GUI.Box(bannerRect, GUIContent.none, _bannerBoxStyle);

                int secondsLeft = Mathf.CeilToInt(KnockoutTimeRemaining);
                Rect titleRect = new Rect(bannerRect.x + 20f, bannerRect.y + 16f, bannerRect.width - 40f, 34f);
                Rect bodyRect = new Rect(bannerRect.x + 20f, bannerRect.y + 54f, bannerRect.width - 40f, 68f);

                bool battle = DayEventManager.InBattle;
                GUI.Label(titleRect, battle ? "YOU'RE OUT!" : isTased ? "TASED!" : hasSuitStolen ? "BONKED!" : "DOWN YOU GO", _bannerTitleStyle);
                GUI.Label(
                    bodyRect,
                    battle ? "Enjoy the floor. Your team fights on without you."
                        : isTased ? secondsLeft > AloneSeconds ? "You're out until a friend comes and wakes you up. They know where you are." : $"Nobody is left to help you. Back on your feet in {secondsLeft}."
                        : hasSuitStolen ? $"Somebody took your suit and keycard. You wake up in {secondsLeft} seconds, or sooner if a colleague helps you."
                        : $"Back on your feet in {secondsLeft}.",
                    _bannerBodyStyle);
            }

            // Brief initial blackout/dizzy flash (single smooth fade-out, WCAG 2.3.1 safe).
            if (_blackoutFlashTimer > 0.001f)
            {
                float t = _blackoutFlashTimer / BlackoutFlashDuration;
                float alpha = t * t * 0.72f;
                GUI.color = new Color(0.02f, 0.01f, 0.04f, alpha);
                GUI.DrawTexture(new Rect(0f, 0f, UiTheme.W, UiTheme.H), _overlayTexture);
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
