using System;
using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Server-only secret allegiance record for a player.
    /// STRICT SECURITY: Never replicate this struct in a public [SyncVar] or SyncList.
    /// </summary>
    public struct SecretAllegiance
    {
        public bool isDoubleAgent;
        public bool isDoubleDoubleAgent;
        public FirmId trueAllegianceFirm;
        public bool burnerSilentMode;
    }

    /// <summary>
    /// Local-client-only encrypted Burner Phone message entry populated exclusively via [TargetRpc].
    /// </summary>
    public struct BurnerMessageEntry
    {
        public string senderLabel;
        public string text;
        public string timeLabel;
        public bool isFromSelf;
    }

    /// <summary>
    /// Server-authoritative manager for hidden Double Agent / Double-Double Agent role assignment
    /// and encrypted Burner Phone private comms.
    ///
    /// STRICT HIDDEN-STATE SECURITY:
    /// - Zero public [SyncVar]s and zero public SyncLists are used for live allegiance or messages.
    /// - Allegiance lives exclusively in <see cref="_serverAllegiances"/> on the server.
    /// - <see cref="PostMatchRevealLines"/> remains strictly empty during Lobby, Workday, and Boardroom,
    ///   and is populated ONLY when transitioning into <see cref="MatchPhase.MatchOver"/>.
    /// - Private role briefings and Burner Phone messages are delivered ONLY via [TargetRpc].
    /// - Audible vibration tells are broadcast spatially via [ClientRpc] only when not in Silent Mode.
    /// </summary>
    public class SecretRoleManager : NetworkBehaviour
    {
        public const int MaxBurnerMessageLength = 140;
        private const int MaxLocalMessages = 60;
        private const float VibrateAudioMaxDistance = 6f;
        private const float VibrateAudioVolume = 0.28f;

        private static AudioClip _proceduralVibrateClip;

        public static SecretRoleManager Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            if (_proceduralVibrateClip != null)
            {
                Destroy(_proceduralVibrateClip);
                _proceduralVibrateClip = null;
            }
        }

        // STRICT SERVER-ONLY STORAGE: Never synced to clients except individually via [TargetRpc].
        private readonly Dictionary<uint, SecretAllegiance> _serverAllegiances = new Dictionary<uint, SecretAllegiance>();

        /// <summary>
        /// End-of-quarter secret role reveal lines.
        /// SECURITY RULE: Strictly empty during Lobby, Workday, and Boardroom; populated ONLY at MatchOver.
        /// </summary>
        public readonly SyncList<string> PostMatchRevealLines = new SyncList<string>();

        // Local-client-only cached state (populated ONLY via [TargetRpc] for the local player).
        public bool LocalIsDoubleAgent { get; private set; }
        public bool LocalIsDoubleDoubleAgent { get; private set; }
        public FirmId LocalTrueAllegianceFirm { get; private set; } = FirmId.None;
        public bool LocalBurnerSilent { get; private set; }

        public bool LocalHasBurnerAccess =>
            LocalIsDoubleAgent ||
            LocalIsDoubleDoubleAgent ||
            (NetworkedPlayerController.LocalPlayer != null &&
             NetworkedPlayerController.LocalPlayer.role == FirmRole.Boss);

        public readonly List<BurnerMessageEntry> LocalMessages = new List<BurnerMessageEntry>();

        public event Action OnBurnerStateChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[SecretRoleManager] Multiple SecretRoleManager instances detected; keeping latest.", this);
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

        public override void OnStartServer()
        {
            base.OnStartServer();
            PostMatchRevealLines.Clear();
        }

        public override void OnStopClient()
        {
            base.OnStopClient();
            ResetLocalState();
        }

        public override void OnStopServer()
        {
            base.OnStopServer();
            _serverAllegiances.Clear();
        }

        // ------------------------------------------------------------------
        // Server Role Assignment & Allegiance Queries
        // ------------------------------------------------------------------

        /// <summary>
        /// Assigns hidden Double Agents at match start per docs/06-economy-and-rules.md:
        /// - Total players &lt;= 6: 50% chance per firm to pick 1 random non-Boss employee.
        /// - Total players &gt;= 8 (and &gt; 6): 1 guaranteed random non-Boss employee per firm.
        /// Grants every Double Agent a Burner Phone and privately notifies all players via [TargetRpc].
        /// </summary>
        [Server]
        public void ServerAssignSecretRolesForMatch()
        {
            _serverAllegiances.Clear();
            PostMatchRevealLines.Clear();

            List<NetworkedPlayerController> allPlayers = new List<NetworkedPlayerController>();
            List<NetworkedPlayerController> firmACandidates = new List<NetworkedPlayerController>();
            List<NetworkedPlayerController> firmBCandidates = new List<NetworkedPlayerController>();
            int totalFirmPlayers = 0;

            foreach (NetworkIdentity identity in NetworkServer.spawned.Values)
            {
                if (identity == null)
                {
                    continue;
                }

                if (!identity.TryGetComponent(out NetworkedPlayerController player))
                {
                    continue;
                }

                allPlayers.Add(player);

                if (player.firmId == FirmId.FirmA)
                {
                    totalFirmPlayers++;
                    if (player.role != FirmRole.Boss)
                    {
                        firmACandidates.Add(player);
                    }
                }
                else if (player.firmId == FirmId.FirmB)
                {
                    totalFirmPlayers++;
                    if (player.role != FirmRole.Boss)
                    {
                        firmBCandidates.Add(player);
                    }
                }
            }

            // Initialize loyal baseline for every active player.
            for (int i = 0; i < allPlayers.Count; i++)
            {
                NetworkedPlayerController player = allPlayers[i];
                _serverAllegiances[player.netId] = new SecretAllegiance
                {
                    isDoubleAgent = false,
                    isDoubleDoubleAgent = false,
                    trueAllegianceFirm = player.firmId,
                    burnerSilentMode = false
                };
            }

            bool guaranteedPerFirm = totalFirmPlayers >= 8 || totalFirmPlayers > 6;

            TryAssignDoubleAgentForFirm(firmACandidates, FirmId.FirmB, guaranteedPerFirm);
            TryAssignDoubleAgentForFirm(firmBCandidates, FirmId.FirmA, guaranteedPerFirm);

            // Privately notify each player of their own secret role and clear prior match burner history.
            for (int i = 0; i < allPlayers.Count; i++)
            {
                NetworkedPlayerController player = allPlayers[i];
                if (player.connectionToClient == null)
                {
                    continue;
                }

                SecretAllegiance allegiance = _serverAllegiances[player.netId];
                TargetClearBurnerMessages(player.connectionToClient);
                TargetNotifySecretRole(
                    player.connectionToClient,
                    allegiance.isDoubleAgent,
                    allegiance.isDoubleDoubleAgent,
                    allegiance.trueAllegianceFirm,
                    allegiance.burnerSilentMode);
            }
        }

        [Server]
        private void TryAssignDoubleAgentForFirm(
            List<NetworkedPlayerController> nonBossCandidates,
            FirmId rivalFirm,
            bool guaranteed)
        {
            if (nonBossCandidates.Count == 0)
            {
                return;
            }

            bool shouldAssign = guaranteed || UnityEngine.Random.value < 0.5f;
            if (!shouldAssign)
            {
                return;
            }

            int chosenIndex = UnityEngine.Random.Range(0, nonBossCandidates.Count);
            NetworkedPlayerController agent = nonBossCandidates[chosenIndex];

            _serverAllegiances[agent.netId] = new SecretAllegiance
            {
                isDoubleAgent = true,
                isDoubleDoubleAgent = false,
                trueAllegianceFirm = rivalFirm,
                burnerSilentMode = false
            };

            ServerEnsureBurnerPhone(agent);
        }

        /// <summary>
        /// Directly updates a player's secret allegiance on the server and privately notifies them via [TargetRpc].
        /// Used by DemotionPoachingManager (Deep Cover Double-Double Agent / Real Defection) and Host dev tools.
        /// </summary>
        [Server]
        public void ServerSetPlayerAllegiance(
            NetworkedPlayerController player,
            bool isDoubleAgent,
            bool isDoubleDoubleAgent,
            FirmId trueFirm,
            bool giveBurnerPhone)
        {
            if (player == null)
            {
                return;
            }

            bool existingSilentMode = _serverAllegiances.TryGetValue(player.netId, out SecretAllegiance existing)
                && existing.burnerSilentMode;

            SecretAllegiance updated = new SecretAllegiance
            {
                isDoubleAgent = isDoubleAgent,
                isDoubleDoubleAgent = isDoubleDoubleAgent,
                trueAllegianceFirm = trueFirm,
                burnerSilentMode = existingSilentMode
            };

            _serverAllegiances[player.netId] = updated;

            if (giveBurnerPhone)
            {
                ServerEnsureBurnerPhone(player);
            }

            if (player.connectionToClient != null)
            {
                TargetNotifySecretRole(
                    player.connectionToClient,
                    updated.isDoubleAgent,
                    updated.isDoubleDoubleAgent,
                    updated.trueAllegianceFirm,
                    updated.burnerSilentMode);
            }
        }

        [Server]
        public void ServerResendRole(NetworkedPlayerController player)
        {
            if (_serverAllegiances.TryGetValue(player.netId, out SecretAllegiance allegiance))
            {
                TargetNotifySecretRole(
                    player.connectionToClient,
                    allegiance.isDoubleAgent,
                    allegiance.isDoubleDoubleAgent,
                    allegiance.trueAllegianceFirm,
                    allegiance.burnerSilentMode);
            }
        }

        /// <summary>
        /// Returns true if the player's true allegiance matches their current firm (or they have no secret entry).
        /// Used by DemotionPoachingManager to decide whether firing/demoting them incurs severance pay.
        /// </summary>
        [Server]
        public bool ServerIsPlayerLoyalToCurrentFirm(NetworkedPlayerController player)
        {
            if (player == null)
            {
                return true;
            }

            if (!_serverAllegiances.TryGetValue(player.netId, out SecretAllegiance allegiance))
            {
                return true;
            }

            if (allegiance.trueAllegianceFirm == FirmId.None)
            {
                return true;
            }

            return allegiance.trueAllegianceFirm == player.firmId;
        }

        /// <summary>
        /// Server-only lookup for a player's secret allegiance record.
        /// </summary>
        [Server]
        public bool ServerTryGetAllegiance(uint playerNetId, out SecretAllegiance allegiance)
        {
            return _serverAllegiances.TryGetValue(playerNetId, out allegiance);
        }

        /// <summary>Secretly works for the other firm, and hasn't been turned into an Intern for it.</summary>
        [Server]
        public bool ServerIsUncaughtMole(NetworkedPlayerController player, out FirmId realFirm)
        {
            realFirm = _serverAllegiances.TryGetValue(player.netId, out SecretAllegiance secret) ? secret.trueAllegianceFirm : FirmId.None;
            return realFirm != FirmId.None && realFirm != player.firmId && player.role != FirmRole.Intern;
        }

        /// <summary>Starts a reveal line that is good news for a mole. Drawn in red.</summary>
        public const char GotAwayMark = '!';

        /// <summary>
        /// Populates <see cref="PostMatchRevealLines"/> at MatchOver so all players see
        /// who the covert agents and book-cookers were during the Fiscal Quarter.
        /// Must ONLY be called when transitioning into <see cref="MatchPhase.MatchOver"/>.
        /// </summary>
        [Server]
        public void ServerPopulatePostMatchReveal()
        {
            PostMatchRevealLines.Clear();

            bool anyCovertAgent = false;

            foreach (NetworkIdentity identity in NetworkServer.spawned.Values)
            {
                if (identity == null || !identity.TryGetComponent(out NetworkedPlayerController player))
                {
                    continue;
                }

                if (!_serverAllegiances.TryGetValue(player.netId, out SecretAllegiance allegiance))
                {
                    continue;
                }

                string playerName = string.IsNullOrWhiteSpace(player.displayName)
                    ? $"Employee #{player.netId}"
                    : player.displayName;
                string firmLabel = FormatFirmName(player.firmId);
                string trueFirmLabel = FormatFirmName(allegiance.trueAllegianceFirm);

                if (allegiance.trueAllegianceFirm != FirmId.None && allegiance.trueAllegianceFirm != player.firmId)
                {
                    string spy = allegiance.isDoubleDoubleAgent ? "a Double-Double Agent" : "the Double Agent";
                    PostMatchRevealLines.Add(player.role == FirmRole.Intern
                        ? $"{playerName} at {firmLabel} was {spy} for {trueFirmLabel}. Caught, and holding a broom."
                        : $"{GotAwayMark}{playerName} at {firmLabel} was {spy} for {trueFirmLabel}, and got away with it.");
                    anyCovertAgent = true;
                }
            }

            if (!anyCovertAgent)
            {
                PostMatchRevealLines.Add("No Double Agents were active this quarter — pure corporate paranoia!");
            }

            if (MarketManager.Instance != null)
            {
                List<string> forgedNames = MarketManager.Instance.ServerGetForgerNames();
                if (forgedNames.Count > 0)
                {
                    PostMatchRevealLines.Add($"Cooked the Books: {string.Join(", ", forgedNames)}");
                }
            }

            NetworkedPlayerController topEarner = null;
            foreach (NetworkIdentity identity in NetworkServer.spawned.Values)
            {
                if (identity != null
                    && identity.TryGetComponent(out NetworkedPlayerController player)
                    && player.careerEarnings > (topEarner != null ? topEarner.careerEarnings : 0))
                {
                    topEarner = player;
                }
            }

            if (topEarner != null)
            {
                PostMatchRevealLines.Add($"Top Earner: {topEarner.displayName} took home ${topEarner.careerEarnings:N0}");
            }
        }

        private static string FormatFirmName(FirmId firm)
        {
            return firm == FirmId.None ? "Unassigned" : FirmNames.Get(firm);
        }

        // ------------------------------------------------------------------
        // Server Burner Phone Logic
        // ------------------------------------------------------------------

        [Server]
        public void ServerToggleBurnerSilent(NetworkedPlayerController player)
        {
            if (player == null)
            {
                return;
            }

            if (!ServerHasBurnerAccess(player, out SecretAllegiance allegiance))
            {
                return;
            }

            allegiance.burnerSilentMode = !allegiance.burnerSilentMode;
            _serverAllegiances[player.netId] = allegiance;

            if (player.connectionToClient != null)
            {
                TargetSyncBurnerSilent(player.connectionToClient, allegiance.burnerSilentMode);
            }
        }

        [Server]
        public void ServerSendBurnerMessage(NetworkedPlayerController sender, string messageText)
        {
            if (sender == null)
            {
                return;
            }

            string sanitized = SanitizeMessage(messageText);
            if (string.IsNullOrEmpty(sanitized))
            {
                return;
            }

            if (!ServerHasBurnerAccess(sender, out SecretAllegiance senderAllegiance))
            {
                return;
            }

            bool senderIsCovert = senderAllegiance.isDoubleAgent || senderAllegiance.isDoubleDoubleAgent;
            bool senderIsBoss = sender.role == FirmRole.Boss;

            string senderLabel = BuildSenderLabel(sender, senderIsCovert, senderAllegiance);

            // Collect valid recipients without duplicates.
            List<NetworkedPlayerController> recipients = new List<NetworkedPlayerController>();
            HashSet<uint> recipientNetIds = new HashSet<uint>();

            foreach (NetworkIdentity identity in NetworkServer.spawned.Values)
            {
                if (identity == null || !identity.TryGetComponent(out NetworkedPlayerController candidate))
                {
                    continue;
                }

                if (candidate.netId == sender.netId)
                {
                    continue;
                }

                bool isValidRecipient = false;

                if (senderIsCovert &&
                    candidate.role == FirmRole.Boss &&
                    candidate.firmId != FirmId.None &&
                    candidate.firmId == senderAllegiance.trueAllegianceFirm)
                {
                    isValidRecipient = true;
                }

                if (!isValidRecipient &&
                    senderIsBoss &&
                    sender.firmId != FirmId.None &&
                    _serverAllegiances.TryGetValue(candidate.netId, out SecretAllegiance candAllegiance) &&
                    (candAllegiance.isDoubleAgent || candAllegiance.isDoubleDoubleAgent) &&
                    candAllegiance.trueAllegianceFirm == sender.firmId)
                {
                    isValidRecipient = true;
                }

                if (isValidRecipient && recipientNetIds.Add(candidate.netId))
                {
                    recipients.Add(candidate);
                }
            }

            BotWitness.Saw(sender, Deed.UsedPhone);

            // Echo to sender via private TargetRpc.
            if (sender.connectionToClient != null)
            {
                TargetReceiveBurnerMessage(sender.connectionToClient, senderLabel, sanitized, true);
            }

            // Deliver to each valid recipient via private TargetRpc and trigger spatial audio tell if unmuted.
            for (int i = 0; i < recipients.Count; i++)
            {
                NetworkedPlayerController recipient = recipients[i];
                if (recipient.connectionToClient != null)
                {
                    TargetReceiveBurnerMessage(recipient.connectionToClient, senderLabel, sanitized, false);
                }

                bool recipientSilent = _serverAllegiances.TryGetValue(recipient.netId, out SecretAllegiance recAllegiance)
                    && recAllegiance.burnerSilentMode;

                if (!recipientSilent)
                {
                    RpcPlayBurnerVibrateAt(recipient.transform.position);
                }
            }

            // Solo dev testing convenience: when a single Host tester is testing Boss+DA alone,
            // play the spatial vibrate tell if unmuted so the audio tell can be verified solo.
            if (recipients.Count == 0 &&
                NetworkServer.connections.Count == 1 &&
                senderIsCovert &&
                !senderAllegiance.burnerSilentMode)
            {
                RpcPlayBurnerVibrateAt(sender.transform.position);
            }
        }

        // ------------------------------------------------------------------
        // Client -> Server Commands
        // ------------------------------------------------------------------

        [Command(requiresAuthority = false)]
        public void CmdToggleBurnerSilent(NetworkConnectionToClient sender = null)
        {
            NetworkedPlayerController player = ResolveSenderPlayer(sender);
            if (player == null)
            {
                return;
            }

            ServerToggleBurnerSilent(player);
        }

        [Command(requiresAuthority = false)]
        public void CmdSendBurnerMessage(string messageText, NetworkConnectionToClient sender = null)
        {
            NetworkedPlayerController player = ResolveSenderPlayer(sender);
            if (player == null)
            {
                return;
            }

            ServerSendBurnerMessage(player, messageText);
            PlayerTasks.Done(player, TaskId.TextRivalBoss);
        }

        // ------------------------------------------------------------------
        // Private TargetRpcs & Spatial Audio Tell ClientRpc
        // ------------------------------------------------------------------

        [TargetRpc]
        private void TargetNotifySecretRole(
            NetworkConnectionToClient target,
            bool isDoubleAgent,
            bool isDoubleDoubleAgent,
            FirmId trueAllegianceFirm,
            bool silentMode)
        {
            LocalIsDoubleAgent = isDoubleAgent;
            LocalIsDoubleDoubleAgent = isDoubleDoubleAgent;
            LocalTrueAllegianceFirm = trueAllegianceFirm;
            LocalBurnerSilent = silentMode;
            OnBurnerStateChanged?.Invoke();
        }

        [TargetRpc]
        private void TargetSyncBurnerSilent(NetworkConnectionToClient target, bool silentMode)
        {
            LocalBurnerSilent = silentMode;
            OnBurnerStateChanged?.Invoke();
        }

        [TargetRpc]
        private void TargetReceiveBurnerMessage(
            NetworkConnectionToClient target,
            string senderLabel,
            string messageText,
            bool isFromSelf)
        {
            if (LocalMessages.Count >= MaxLocalMessages)
            {
                LocalMessages.RemoveAt(0);
            }

            LocalMessages.Add(new BurnerMessageEntry
            {
                senderLabel = senderLabel ?? "UNKNOWN",
                text = messageText ?? string.Empty,
                timeLabel = DateTime.Now.ToString("HH:mm:ss"),
                isFromSelf = isFromSelf
            });

            OnBurnerStateChanged?.Invoke();
        }

        [TargetRpc]
        private void TargetClearBurnerMessages(NetworkConnectionToClient target)
        {
            LocalMessages.Clear();
            OnBurnerStateChanged?.Invoke();
        }

        [ClientRpc]
        private void RpcPlayBurnerVibrateAt(Vector3 worldPosition)
        {
            PlayProceduralVibrateSound(worldPosition);
        }

        // ------------------------------------------------------------------
        // Helpers & Procedural 3D Vibrate Audio
        // ------------------------------------------------------------------

        [Server]
        private bool ServerHasBurnerAccess(NetworkedPlayerController player, out SecretAllegiance allegiance)
        {
            if (!_serverAllegiances.TryGetValue(player.netId, out allegiance))
            {
                allegiance = new SecretAllegiance
                {
                    isDoubleAgent = false,
                    isDoubleDoubleAgent = false,
                    trueAllegianceFirm = player.firmId,
                    burnerSilentMode = false
                };
            }

            return allegiance.isDoubleAgent ||
                   allegiance.isDoubleDoubleAgent ||
                   player.role == FirmRole.Boss;
        }

        [Server]
        private static void ServerEnsureBurnerPhone(NetworkedPlayerController player)
        {
            if (player == null || !player.TryGetComponent(out PlayerInventory inventory))
            {
                return;
            }

            if (inventory.visibleHandItem == ItemType.BurnerPhone ||
                inventory.ServerGetHiddenPocketItem() == ItemType.BurnerPhone)
            {
                return;
            }

            // Never straight into the hand, where the whole office would see it.
            inventory.ServerSlipInPocket(ItemType.BurnerPhone);
        }

        [Server]
        private static NetworkedPlayerController ResolveSenderPlayer(NetworkConnectionToClient sender)
        {
            NetworkConnectionToClient conn = sender ?? NetworkServer.localConnection;
            if (conn == null || conn.identity == null)
            {
                return null;
            }

            return conn.identity.GetComponent<NetworkedPlayerController>();
        }

        private static string SanitizeMessage(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return string.Empty;
            }

            string cleaned = raw.Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ').Trim();
            if (cleaned.Length > MaxBurnerMessageLength)
            {
                cleaned = cleaned.Substring(0, MaxBurnerMessageLength).TrimEnd();
            }

            return cleaned;
        }

        private static string BuildSenderLabel(
            NetworkedPlayerController sender,
            bool isCovert,
            SecretAllegiance allegiance)
        {
            if (isCovert)
            {
                string tag = allegiance.isDoubleDoubleAgent ? "DOUBLE-DOUBLE" : "AGENT";
                string name = string.IsNullOrWhiteSpace(sender.displayName)
                    ? $"Employee #{sender.netId}"
                    : sender.displayName;
                return $"{tag} ({name})";
            }

            string firmTag = sender.firmId == FirmId.None ? "HANDLER" : FirmNames.GetUpper(sender.firmId);
            return $"{firmTag} BOSS";
        }

        private void ResetLocalState()
        {
            LocalIsDoubleAgent = false;
            LocalIsDoubleDoubleAgent = false;
            LocalTrueAllegianceFirm = FirmId.None;
            LocalBurnerSilent = false;
            LocalMessages.Clear();
            OnBurnerStateChanged?.Invoke();
        }

        private static void PlayProceduralVibrateSound(Vector3 position)
        {
            AudioClip clip = GetOrCreateVibrateClip();
            if (clip == null)
            {
                return;
            }

            GameObject audioObj = new GameObject("BurnerVibrateSFX");
            audioObj.transform.position = position;

            AudioSource source = audioObj.AddComponent<AudioSource>();
            source.clip = clip;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 0.8f;
            source.maxDistance = VibrateAudioMaxDistance;
            source.volume = VibrateAudioVolume;
            source.Play();

            Destroy(audioObj, clip.length + 0.05f);
        }

        private static AudioClip GetOrCreateVibrateClip()
        {
            if (_proceduralVibrateClip != null)
            {
                return _proceduralVibrateClip;
            }

            const int sampleRate = 22050;
            const float duration = 0.38f;
            int sampleCount = Mathf.CeilToInt(sampleRate * duration);
            float[] samples = new float[sampleCount];

            // Subtle double-pulse phone vibration motor buzz (0.00-0.14s, pause, 0.22-0.36s).
            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)sampleRate;
                float env = 0f;

                if (t >= 0.0f && t <= 0.14f)
                {
                    float u = t / 0.14f;
                    env = Mathf.Sin(u * Mathf.PI);
                }
                else if (t >= 0.22f && t <= 0.36f)
                {
                    float u = (t - 0.22f) / 0.14f;
                    env = Mathf.Sin(u * Mathf.PI);
                }

                float motor = Mathf.Sin(2f * Mathf.PI * 145f * t) * 0.65f
                            + Mathf.Sin(2f * Mathf.PI * 290f * t) * 0.25f;
                float rumble = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 28f * t);
                samples[i] = Mathf.Clamp(motor * rumble * env * 0.85f, -1f, 1f);
            }

            _proceduralVibrateClip = AudioClip.Create("ProceduralBurnerVibrate", sampleCount, 1, sampleRate, false);
            _proceduralVibrateClip.SetData(samples, 0);
            return _proceduralVibrateClip;
        }
    }
}
