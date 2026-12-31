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
                StopHost();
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
            base.OnStopServer();
            IsResetting = true;
        }

        public override void OnStopClient()
        {
            base.OnStopClient();
            IsResetting = true;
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
        }

        public override void OnClientConnect()
        {
            base.OnClientConnect();
            _reachedHost = true;
            if (SteamLobby.Instance != null)
            {
                SteamLobby.Instance.ClearStatus();
            }
        }

        public override void OnClientDisconnect()
        {
            base.OnClientDisconnect();
            if (!_leaving && !NetworkServer.active && SteamLobby.Instance != null)
            {
                SteamLobby.Instance.ReportConnectionLost(_reachedHost);
            }

            _reachedHost = false;
            _leaving = false;
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            _nextFirmASpawnIndex = 0;
            _nextFirmBSpawnIndex = 0;
            DiscoverSpawnPointsIfEmpty();
        }

        public override void OnServerAddPlayer(NetworkConnectionToClient conn)
        {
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
            if (conn != null &&
                conn.identity != null &&
                conn.identity.TryGetComponent(out NetworkedPlayerController disconnectingPlayer) &&
                disconnectingPlayer.role == FirmRole.Boss &&
                (disconnectingPlayer.firmId == FirmId.FirmA || disconnectingPlayer.firmId == FirmId.FirmB))
            {
                TryPromoteReplacementBoss(conn, disconnectingPlayer);
            }

            if (conn != null)
            {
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

            foreach (NetworkConnectionToClient otherConn in NetworkServer.connections.Values)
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

            promoted.role = FirmRole.Boss;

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

            foreach (NetworkConnectionToClient connection in NetworkServer.connections.Values)
            {
                if (connection == null || connection.identity == null)
                {
                    continue;
                }

                if (connection.identity.TryGetComponent(out NetworkedPlayerController player) && player.firmId == firm)
                {
                    count++;
                }
            }

            return count;
        }

        private FirmId PickBalancedFirm()
        {
            int firmACount = 0;
            int firmBCount = 0;

            foreach (NetworkConnectionToClient connection in NetworkServer.connections.Values)
            {
                if (connection == null || connection.identity == null)
                {
                    continue;
                }

                if (!connection.identity.TryGetComponent(out NetworkedPlayerController player))
                {
                    continue;
                }

                if (player.firmId == FirmId.FirmA)
                {
                    firmACount++;
                }
                else if (player.firmId == FirmId.FirmB)
                {
                    firmBCount++;
                }
            }

            return firmACount <= firmBCount ? FirmId.FirmA : FirmId.FirmB;
        }

        private FirmRole PickRoleForFirm(FirmId firm)
        {
            int existingCount = 0;

            foreach (NetworkConnectionToClient connection in NetworkServer.connections.Values)
            {
                if (connection == null || connection.identity == null)
                {
                    continue;
                }

                if (!connection.identity.TryGetComponent(out NetworkedPlayerController player))
                {
                    continue;
                }

                if (player.firmId == firm)
                {
                    existingCount++;
                }
            }

            return existingCount switch
            {
                0 => FirmRole.Boss,
                1 => FirmRole.ITHacker,
                _ => FirmRole.Analyst
            };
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
