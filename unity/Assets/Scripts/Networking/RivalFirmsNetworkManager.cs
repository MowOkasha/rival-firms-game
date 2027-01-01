using System;
using System.Collections.Generic;
using kcp2k;
using Mirror;
#if !DISABLESTEAMWORKS
using Mirror.FizzySteam;
#endif
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Server-authoritative Mirror NetworkManager for Rival Firms.
    /// Balances joining players between Firm A and Firm B, assigns spawn points,
    /// and supports switching between local KcpTransport and FizzySteamworks.
    /// </summary>
    public class RivalFirmsNetworkManager : NetworkManager
    {
        [Header("Rival Firms — Spawn Points")]
        [SerializeField] private Transform[] firmASpawnPoints = Array.Empty<Transform>();
        [SerializeField] private Transform[] firmBSpawnPoints = Array.Empty<Transform>();

        [Header("Rival Firms — Transports")]
        [SerializeField] private KcpTransport localTransport;
#if !DISABLESTEAMWORKS
        [SerializeField] private FizzySteamworks steamTransport;
#endif

        private int _nextFirmASpawnIndex;
        private int _nextFirmBSpawnIndex;
        private bool _leaving;
        private bool _reachedHost;
        private bool _officeUsed;
        private bool _hostClosed;
        private bool _closing;

        // Seats of players who dropped out of a running match, by who they are. Host only.
        private const float BossWaitSeconds = 30f;
        private readonly Dictionary<string, NetworkedPlayerController> _awayPlayers = new Dictionary<string, NetworkedPlayerController>();
        private readonly Dictionary<int, string> _tickets = new Dictionary<int, string>();

        public bool IsUsingSteamTransport
        {
            get
            {
#if !DISABLESTEAMWORKS
                return steamTransport != null && transport == steamTransport;
#else
                return false;
#endif
            }
        }

        /// <summary>True from leaving a game until the office has been reloaded for the next one.</summary>
        public bool IsResetting { get; private set; }

        public override void Awake()
        {
            // Reloading the office brings a second copy of this object. The first one stays in charge.
            if (singleton != null && singleton != this)
            {
                gameObject.SetActive(false);
                Destroy(gameObject);
                return;
            }

            CacheTransports();

            // Default to local KcpTransport so solo localhost testing works immediately.
            if (transport == null && localTransport != null)
            {
                transport = localTransport;
            }

            base.Awake();
            if (GetComponent<RejoinService>() == null)
            {
                gameObject.AddComponent<RejoinService>();
            }

            if (GetComponent<BotManager>() == null)
            {
                gameObject.AddComponent<BotManager>();
            }

            Application.wantsToQuit += OnWantsToQuit;
        }

        public override void OnDestroy()
        {
            Application.wantsToQuit -= OnWantsToQuit;
            base.OnDestroy();
        }

        private void CacheTransports()
        {
            if (localTransport == null)
            {
                localTransport = GetComponent<KcpTransport>();
            }
#if !DISABLESTEAMWORKS
            if (steamTransport == null)
            {
                steamTransport = GetComponent<FizzySteamworks>();
            }
#endif
        }

        /// <summary>
        /// Switches the active Mirror transport to local KcpTransport for localhost/LAN play.
        /// Must be called while disconnected.
        /// </summary>
        public bool UseLocalTransport()
        {
            CacheTransports();
            if (localTransport == null)
            {
                Debug.LogError("[RivalFirmsNetworkManager] No KcpTransport found on NetworkManager GameObject.", this);
                return false;
            }

            if (NetworkServer.active || NetworkClient.active)
            {
                Debug.LogWarning("[RivalFirmsNetworkManager] Cannot switch transport while connected.", this);
                return false;
            }

            transport = localTransport;
            localTransport.enabled = true;
            Transport.active = localTransport;
            return true;
        }

        /// <summary>
        /// Switches the active Mirror transport to FizzySteamworks when Steam is initialized.
        /// Must be called while disconnected.
        /// </summary>
        public bool UseSteamTransport()
        {
#if !DISABLESTEAMWORKS
            CacheTransports();
            if (!SteamManager.Initialized)
            {
                Debug.LogWarning("[RivalFirmsNetworkManager] Steam is not initialized; cannot switch to FizzySteamworks.", this);
                return false;
            }

            if (steamTransport == null)
            {
                Debug.LogError("[RivalFirmsNetworkManager] No FizzySteamworks component found on NetworkManager GameObject.", this);
                return false;
            }

            if (NetworkServer.active || NetworkClient.active)
            {
                Debug.LogWarning("[RivalFirmsNetworkManager] Cannot switch transport while connected.", this);
                return false;
            }

            steamTransport.enabled = true;
            transport = steamTransport;
            Transport.active = steamTransport;
            return true;
#else
            Debug.LogWarning("[RivalFirmsNetworkManager] Steamworks is disabled on this platform.", this);
            return false;
#endif
        }

        /// <summary>Stops hosting, or disconnects, whichever applies.</summary>
        public void LeaveGame()
        {
            // Stays set until the disconnect arrives, so leaving on purpose isn't reported as a lost connection.
            _leaving = NetworkClient.active;
            if (NetworkServer.active && NetworkClient.active)
            {
                if (!_closing)
                {
                    StartCoroutine(CloseOffice(quit: false));
                }
            }
            else if (NetworkClient.active)
            {
                StopClient();
            }
            else if (NetworkServer.active)
            {
                StopServer();
            }
        }

        public override void OnStopServer()
        {
            BotManager.Instance?.ServerEnd();
            base.OnStopServer();
            _awayPlayers.Clear();
            _tickets.Clear();
            IsResetting = true;
        }

        public override void OnStopClient()
        {
            base.OnStopClient();
            // A failed attempt to connect leaves the office untouched.
            IsResetting |= _officeUsed;
            _officeUsed = false;
        }

        public override void LateUpdate()
        {
            base.LateUpdate();
            if (IsResetting && mode == NetworkManagerMode.Offline && !NetworkClient.active && !NetworkServer.active)
            {
                // Money, trades, items and doors all belong to the old match. A fresh office is the only clean start.
                firmASpawnPoints = Array.Empty<Transform>();
                firmBSpawnPoints = Array.Empty<Transform>();
                startPositions.Clear();
                UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
                IsResetting = false;
            }
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            _leaving = false;
            _reachedHost = false;
            _hostClosed = false;
            NetworkClient.RegisterHandler<OfficeClosingMessage>(_ => _hostClosed = true, false);
        }

        /// <summary>Tells everyone the office is closing, so nobody waits for it to come back, and then closes it.</summary>
        private System.Collections.IEnumerator CloseOffice(bool quit)
        {
            _closing = true;
            NetworkServer.SendToAll(new OfficeClosingMessage());
            yield return new WaitForSecondsRealtime(0.3f);
            StopHost();
            _closing = false;
            if (quit)
            {
                Application.Quit();
            }
        }

        private bool OnWantsToQuit()
        {
            if (!NetworkServer.active || !NetworkClient.active || NetworkServer.connections.Count - BotManager.BotCount < 2)
            {
                return true;
            }

            if (!_closing)
            {
                StartCoroutine(CloseOffice(quit: true));
            }

            return false;
        }

        public override void OnClientConnect()
        {
            if (!NetworkServer.active)
            {
                // Has to arrive before the request for a player.
                NetworkClient.Send(new SeatTicketMessage { ticket = RejoinService.Instance.TicketForThisConnection() });
            }

            base.OnClientConnect();
            _reachedHost = true;
            _officeUsed = true;
            if (!NetworkServer.active)
            {
                RejoinService.Instance.OnJoined();
            }

            if (SteamLobby.Instance != null)
            {
                SteamLobby.Instance.ClearStatus();
            }
        }

        public override void OnClientDisconnect()
        {
            base.OnClientDisconnect();
            RejoinService rejoin = RejoinService.Instance;
            if (!_leaving && !NetworkServer.active && rejoin != null && SteamLobby.Instance != null)
            {
                SteamLobby steam = SteamLobby.Instance;
                if (_hostClosed)
                {
                    rejoin.Forget();
                    steam.ReportConnectionLost("The host closed the office.");
                }
                else if (_reachedHost)
                {
                    steam.LeaveLobby();
                    if (!rejoin.OnDropped())
                    {
                        steam.ReportConnectionLost("The connection to the host was lost.");
                    }
                }
                else if (!rejoin.IsActive)
                {
                    steam.ReportConnectionLost("Couldn't reach that office. It may have closed.");
                }
            }

            _reachedHost = false;
            _leaving = false;
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            BotManager.Instance?.ServerBegin();
            _awayPlayers.Clear();
            _tickets.Clear();
            NetworkServer.RegisterHandler<SeatTicketMessage>(OnSeatTicket, false);
            _nextFirmASpawnIndex = 0;
            _nextFirmBSpawnIndex = 0;
            DiscoverSpawnPointsIfEmpty();
        }

        // ------------------------------------------------------------------
        // Keeping seats for players who drop out
        // ------------------------------------------------------------------

        private void OnSeatTicket(NetworkConnectionToClient conn, SeatTicketMessage message)
        {
            if (!string.IsNullOrEmpty(message.ticket) && message.ticket.Length <= 64)
            {
                _tickets[conn.connectionId] = message.ticket;
            }
        }

        /// <summary>Who this is. Steam vouches for the account. On a local network the player's own secret ticket does.</summary>
        private string IdentityOf(NetworkConnectionToClient conn)
        {
            if (conn is LocalConnectionToClient || conn is BotConnection)
            {
                return null;
            }

            if (IsUsingSteamTransport)
            {
                return string.IsNullOrEmpty(conn.address) ? null : "steam:" + conn.address;
            }

            return _tickets.TryGetValue(conn.connectionId, out string ticket) ? "ticket:" + ticket : null;
        }

        private static bool MatchIsRunning =>
            MatchLoopManager.Instance != null
            && (MatchLoopManager.Instance.currentPhase == MatchPhase.Workday || MatchLoopManager.Instance.currentPhase == MatchPhase.Boardroom);

        /// <summary>
        /// Leaves the character in the office, hidden, instead of removing it. Job, pay, items and secret role all stay
        /// on it, so there is nothing to copy when the player comes back.
        /// </summary>
        private bool TryKeepSeat(NetworkConnectionToClient conn)
        {
            string who = IdentityOf(conn);
            if (who == null
                || !MatchIsRunning
                || conn.identity == null
                || !conn.identity.TryGetComponent(out NetworkedPlayerController player))
            {
                return false;
            }

            NetworkServer.RemovePlayerForConnection(conn, RemovePlayerOptions.KeepActive);
            player.ServerSetAway(true);
            _awayPlayers[who] = player;
            Announce($"{player.displayName} lost connection. Their seat is kept until the match ends.", false);
            if (player.role == FirmRole.Boss)
            {
                StartCoroutine(ReplaceMissingBoss(player));
            }

            return true;
        }

        private bool TryReturnSeat(NetworkConnectionToClient conn)
        {
            string who = IdentityOf(conn);
            if (who == null)
            {
                return false;
            }

            // Back before the host noticed the old connection was dead: let go of that one first.
            foreach (NetworkConnectionToClient other in new List<NetworkConnectionToClient>(NetworkServer.connections.Values))
            {
                if (other != conn && other.identity != null && IdentityOf(other) == who)
                {
                    TryKeepSeat(other);
                    other.Disconnect();
                }
            }

            if (!_awayPlayers.TryGetValue(who, out NetworkedPlayerController player))
            {
                return false;
            }

            _awayPlayers.Remove(who);
            if (player == null)
            {
                return false;
            }

            player.ServerSetAway(false);
            if (player.TryGetComponent(out NetworkTransformBase movement))
            {
                movement.ResetState(); // positions now come from a new connection
            }

            NetworkServer.AddPlayerForConnection(conn, player.gameObject);
            player.ServerWelcomeBack();
            Announce($"{player.displayName} is back.", true);
            return true;
        }

        private System.Collections.IEnumerator ReplaceMissingBoss(NetworkedPlayerController boss)
        {
            yield return new WaitForSeconds(BossWaitSeconds);
            while (boss != null && boss.isAway && boss.role == FirmRole.Boss)
            {
                TryPromoteReplacementBoss(null, boss);
                yield return new WaitForSeconds(5f);
            }
        }

        /// <summary>A new match starts with only the people who are here.</summary>
        public void ServerForgetAwayPlayers()
        {
            foreach (NetworkedPlayerController player in _awayPlayers.Values)
            {
                if (player != null)
                {
                    NetworkServer.Destroy(player.gameObject);
                }
            }

            _awayPlayers.Clear();
        }

        private static void Announce(string message, bool good)
        {
            foreach (NetworkConnectionToClient conn in NetworkServer.connections.Values)
            {
                if (conn != null && conn.isReady && conn.identity != null && conn.identity.TryGetComponent(out NetworkedPlayerController player))
                {
                    player.TargetTradeFeedback(conn, good, message);
                }
            }
        }

        /// <summary>Everyone with a seat, including players who are away.</summary>
        private IEnumerable<NetworkedPlayerController> SeatedPlayers()
        {
            foreach (NetworkConnectionToClient conn in NetworkServer.connections.Values)
            {
                if (conn != null && conn.identity != null && conn.identity.TryGetComponent(out NetworkedPlayerController player))
                {
                    yield return player;
                }
            }

            foreach (NetworkedPlayerController player in _awayPlayers.Values)
            {
                if (player != null)
                {
                    yield return player;
                }
            }
        }

        public override void OnServerAddPlayer(NetworkConnectionToClient conn)
        {
            if (TryReturnSeat(conn))
            {
                return;
            }

            // Somebody real takes over a bot's seat, job and all.
            if (BotManager.Instance != null && BotManager.Instance.ServerTryGiveSeat(conn))
            {
                return;
            }

            DiscoverSpawnPointsIfEmpty();

            FirmId assignedFirm = PickBalancedFirm();
            FirmRole assignedRole = PickRoleForFirm(assignedFirm);

            Transform spawnPoint = null;
            if (MatchLoopManager.Instance != null && MatchLoopManager.Instance.currentPhase == MatchPhase.Boardroom)
            {
                int seatIndex = CountPlayersInFirm(assignedFirm);
                spawnPoint = MatchLoopManager.Instance.ServerGetBoardroomSeatForFirm(assignedFirm, seatIndex);
            }

            if (spawnPoint == null)
            {
                spawnPoint = GetNextSpawnPoint(assignedFirm);
            }

            Vector3 spawnPos = spawnPoint != null ? spawnPoint.position : Vector3.zero;
            Quaternion spawnRot = spawnPoint != null ? spawnPoint.rotation : Quaternion.identity;

            GameObject playerObj = Instantiate(playerPrefab, spawnPos, spawnRot);
            playerObj.name = $"{playerPrefab.name} [connId={conn.connectionId}, {assignedFirm}, {assignedRole}]";

            if (playerObj.TryGetComponent(out NetworkedPlayerController controller))
            {
                controller.firmId = assignedFirm;
                controller.role = assignedRole;
                controller.displayName = $"Employee {conn.connectionId}";
            }
            else
            {
                Debug.LogWarning("[RivalFirmsNetworkManager] Player prefab is missing NetworkedPlayerController.", playerObj);
            }

            NetworkServer.AddPlayerForConnection(conn, playerObj);
        }

        public override void OnServerDisconnect(NetworkConnectionToClient conn)
        {
            bool keptSeat = conn != null && TryKeepSeat(conn);
            if (!keptSeat &&
                conn != null &&
                conn.identity != null &&
                conn.identity.TryGetComponent(out NetworkedPlayerController disconnectingPlayer) &&
                disconnectingPlayer.role == FirmRole.Boss &&
                (disconnectingPlayer.firmId == FirmId.FirmA || disconnectingPlayer.firmId == FirmId.FirmB))
            {
                TryPromoteReplacementBoss(conn, disconnectingPlayer);
            }

            if (conn != null)
            {
                _tickets.Remove(conn.connectionId);
                if (MarketManager.Instance != null)
                {
                    MarketManager.Instance.ServerForgetConnection(conn.connectionId);
                }

                if (FirmSystemsManager.Instance != null)
                {
                    FirmSystemsManager.Instance.ServerForgetConnection(conn.connectionId);
                }
            }

            base.OnServerDisconnect(conn);
        }

        private void TryPromoteReplacementBoss(
            NetworkConnectionToClient disconnectingConn,
            NetworkedPlayerController disconnectingBoss)
        {
            FirmId firm = disconnectingBoss.firmId;
            NetworkedPlayerController loyalNonIntern = null;
            NetworkedPlayerController anyNonIntern = null;
            NetworkedPlayerController anyFirmMember = null;

            SecretRoleManager secretRoles = SecretRoleManager.Instance;

            // People first, then bots.
            List<NetworkConnectionToClient> candidates = new List<NetworkConnectionToClient>(NetworkServer.connections.Values);
            candidates.Sort((a, b) => (a is BotConnection).CompareTo(b is BotConnection));
            foreach (NetworkConnectionToClient otherConn in candidates)
            {
                if (otherConn == null || otherConn == disconnectingConn || otherConn.identity == null)
                {
                    continue;
                }

                if (!otherConn.identity.TryGetComponent(out NetworkedPlayerController candidate))
                {
                    continue;
                }

                if (candidate == disconnectingBoss || candidate.firmId != firm)
                {
                    continue;
                }

                if (anyFirmMember == null)
                {
                    anyFirmMember = candidate;
                }

                if (candidate.role != FirmRole.Intern)
                {
                    if (anyNonIntern == null)
                    {
                        anyNonIntern = candidate;
                    }

                    bool isLoyal = secretRoles == null || secretRoles.ServerIsPlayerLoyalToCurrentFirm(candidate);
                    if (isLoyal && loyalNonIntern == null)
                    {
                        loyalNonIntern = candidate;
                    }

                    // A person always beats a bot to the big chair.
                    if (loyalNonIntern != null || !(otherConn is BotConnection))
                    {
                        loyalNonIntern = loyalNonIntern != null ? loyalNonIntern : candidate;
                        break;
                    }
                }
            }

            NetworkedPlayerController promoted = loyalNonIntern != null
                ? loyalNonIntern
                : (anyNonIntern != null ? anyNonIntern : anyFirmMember);

            if (promoted == null)
            {
                return;
            }

            FirmRole oldJob = promoted.role;
            promoted.role = FirmRole.Boss;
            if (disconnectingBoss.isAway)
            {
                // They swap jobs, so the old Boss still has one to come back to.
                disconnectingBoss.role = oldJob == FirmRole.Intern ? FirmRole.Analyst : oldJob;
            }

            if (promoted.connectionToClient != null)
            {
                promoted.TargetTradeFeedback(
                    promoted.connectionToClient,
                    true,
                    "Your Boss disconnected! You have been promoted to BOSS!");
            }

            Debug.Log(
                $"[RivalFirmsNetworkManager] Boss '{disconnectingBoss.displayName}' disconnected from {firm}. Promoted '{promoted.displayName}' to Boss.",
                this);
        }

        private int CountPlayersInFirm(FirmId firm)
        {
            int count = 0;
            foreach (NetworkedPlayerController player in SeatedPlayers())
            {
                count += player.firmId == firm ? 1 : 0;
            }

            return count;
        }

        private FirmId PickBalancedFirm()
        {
            if (BotManager.BotCount > 0)
            {
                // Bots make room, so only people count.
                return BotManager.PeopleIn(FirmId.FirmA) <= BotManager.PeopleIn(FirmId.FirmB) ? FirmId.FirmA : FirmId.FirmB;
            }

            return CountPlayersInFirm(FirmId.FirmA) <= CountPlayersInFirm(FirmId.FirmB) ? FirmId.FirmA : FirmId.FirmB;
        }

        private FirmRole PickRoleForFirm(FirmId firm)
        {
            bool hasBoss = false;
            int it = 0;
            int staff = 1;
            foreach (NetworkedPlayerController player in SeatedPlayers())
            {
                hasBoss |= player.firmId == firm && player.role == FirmRole.Boss;
                it += player.firmId == firm && player.role == FirmRole.ITHacker ? 1 : 0;
                staff += player.firmId == firm ? 1 : 0;
            }

            return !hasBoss ? FirmRole.Boss : it < NetworkedPlayerController.ITNeeded(staff) ? FirmRole.ITHacker : FirmRole.Analyst;
        }

        private Transform GetNextSpawnPoint(FirmId firm)
        {
            if (firm == FirmId.FirmA && firmASpawnPoints != null && firmASpawnPoints.Length > 0)
            {
                Transform chosen = firmASpawnPoints[_nextFirmASpawnIndex % firmASpawnPoints.Length];
                _nextFirmASpawnIndex++;
                if (chosen != null)
                {
                    return chosen;
                }
            }
            else if (firm == FirmId.FirmB && firmBSpawnPoints != null && firmBSpawnPoints.Length > 0)
            {
                Transform chosen = firmBSpawnPoints[_nextFirmBSpawnIndex % firmBSpawnPoints.Length];
                _nextFirmBSpawnIndex++;
                if (chosen != null)
                {
                    return chosen;
                }
            }

            return GetStartPosition();
        }

        private void DiscoverSpawnPointsIfEmpty()
        {
            bool needA = firmASpawnPoints == null || firmASpawnPoints.Length == 0;
            bool needB = firmBSpawnPoints == null || firmBSpawnPoints.Length == 0;

            if (!needA && !needB)
            {
                return;
            }

            List<Transform> foundA = needA ? new List<Transform>() : null;
            List<Transform> foundB = needB ? new List<Transform>() : null;

            Transform[] allTransforms = FindObjectsByType<Transform>();
            for (int i = 0; i < allTransforms.Length; i++)
            {
                Transform t = allTransforms[i];
                if (t == null)
                {
                    continue;
                }

                string objName = t.name;
                string objTag = t.gameObject.tag;

                if (needA && (objName.StartsWith("Spawn_FirmA_", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(objTag, "Spawn_FirmA", StringComparison.OrdinalIgnoreCase)))
                {
                    foundA.Add(t);
                }
                else if (needB && (objName.StartsWith("Spawn_FirmB_", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(objTag, "Spawn_FirmB", StringComparison.OrdinalIgnoreCase)))
                {
                    foundB.Add(t);
                }
            }

            if (needA && foundA.Count > 0)
            {
                foundA.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
                firmASpawnPoints = foundA.ToArray();
            }

            if (needB && foundB.Count > 0)
            {
                foundB.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
                firmBSpawnPoints = foundB.ToArray();
            }
        }
    }
}
