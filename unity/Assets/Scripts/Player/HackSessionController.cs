using Mirror;
using UnityEngine;

namespace RivalFirms
{
    public enum HackPhase : byte
    {
        Idle = 0,
        Breaching = 1,
        Connected = 2
    }

    /// <summary>
    /// Server-authoritative network breach run from a firm's IT terminal.
    /// The server owns progress, calibration answers, the stealth window and the intrusion alert,
    /// so a client can only read the rival inbox or audit their books after a breach that really succeeded.
    /// The owning client keeps a display-only copy.
    /// </summary>
    public class HackSessionController : NetworkBehaviour
    {
        private const float BaseBreachSeconds = 6f;
        private const float FirewallBreachSeconds = 11f;
        private const float BaseStealthSeconds = 15f;
        private const float FirewallStealthSeconds = 8f;
        private const float CalibrationBoost = 0.25f;
        private const float CalibrationMissPenalty = 0.10f;
        private const float CalibrationCooldown = 0.25f;
        private const float MaxTerminalDistance = 4f;

        private static readonly string[] HexCodes =
        {
            "0x7F", "0xA4", "0x3C", "0xE9", "0x5B", "0x92", "0xD1", "0x4E", "0xC8", "0x1A"
        };

        // Server state
        private HackPhase _serverPhase;
        private float _serverProgress;
        private float _serverStealthRemaining;
        private bool _serverAlertSent;
        private bool _serverCorrectIsLeft;
        private double _serverNextCalibration;
        private FirmId _serverTarget = FirmId.None;
        private ServerTerminalInteractable _serverTerminal;
        private NetworkedPlayerController _player;

        // Owning client display state
        public HackPhase Phase { get; private set; }
        public float Progress { get; private set; }
        public float StealthRemaining { get; private set; }
        public bool AlertSent { get; private set; }
        public string TargetCode { get; private set; } = string.Empty;
        public string LeftCode { get; private set; } = string.Empty;
        public string RightCode { get; private set; } = string.Empty;
        private float _localBreachSeconds = BaseBreachSeconds;

        /// <summary>Server: the firm whose network this player is currently inside, or None.</summary>
        public FirmId ServerBreachedFirm => _serverPhase == HackPhase.Connected ? _serverTarget : FirmId.None;

        /// <summary>Server: breaking in, or already inside.</summary>
        public bool ServerIsBusy => _serverPhase != HackPhase.Idle;

        /// <summary>Server: which of the two codes on this player's own screen matches.</summary>
        public bool ServerCorrectIsLeft => _serverCorrectIsLeft;

        private void Awake()
        {
            _player = GetComponent<NetworkedPlayerController>();
        }

        private void Update()
        {
            if (isServer)
            {
                ServerTick(Time.deltaTime);
            }

            if (isLocalPlayer)
            {
                if (Phase == HackPhase.Breaching)
                {
                    // Hold just short of done; only the server can finish the breach.
                    Progress = Mathf.Min(0.99f, Progress + Time.deltaTime / _localBreachSeconds);
                }
                else if (Phase == HackPhase.Connected)
                {
                    StealthRemaining = Mathf.Max(0f, StealthRemaining - Time.deltaTime);
                }
            }
        }

        [Server]
        private void ServerTick(float dt)
        {
            if (_serverPhase == HackPhase.Idle)
            {
                return;
            }

            if (!ServerCanHackFrom(_serverTerminal))
            {
                ServerEndSession();
                return;
            }

            if (_serverPhase == HackPhase.Breaching)
            {
                _serverProgress += dt / BreachSeconds(_serverTarget);
                if (_serverProgress >= 1f)
                {
                    ServerConnect();
                }
            }
            else if (!_serverAlertSent)
            {
                _serverStealthRemaining -= dt;
                if (_serverStealthRemaining <= 0f)
                {
                    ServerRaiseAlert();
                    ServerPushState();
                    _player.TargetTradeFeedback(connectionToClient, false, "Stayed connected too long! Rival IT has been alerted.");
                }
            }
        }

        [Command]
        public void CmdStartBreach()
        {
            ServerStartBreach();
        }

        [Server]
        public void ServerStartBreach()
        {
            if (_serverPhase != HackPhase.Idle)
            {
                return;
            }

            ServerTerminalInteractable terminal = FindOwnTerminal();
            if (!ServerCanHackFrom(terminal))
            {
                _player.TargetTradeFeedback(connectionToClient, false, "You must be at your firm's powered IT terminal to hack.");
                return;
            }

            _serverTerminal = terminal;
            _serverTarget = _player.firmId == FirmId.FirmA ? FirmId.FirmB : FirmId.FirmA;
            _serverPhase = HackPhase.Breaching;
            _serverProgress = 0f;
            _serverAlertSent = false;
            ServerRollCalibration();
        }

        [Command]
        public void CmdCalibrate(bool pickedLeft)
        {
            ServerCalibrate(pickedLeft);
        }

        [Server]
        public void ServerCalibrate(bool pickedLeft)
        {
            if (_serverPhase != HackPhase.Breaching || NetworkTime.time < _serverNextCalibration)
            {
                return;
            }

            _serverNextCalibration = NetworkTime.time + CalibrationCooldown;
            if (pickedLeft == _serverCorrectIsLeft)
            {
                _serverProgress += CalibrationBoost;
                if (_serverProgress >= 1f)
                {
                    ServerConnect();
                    return;
                }

                _player.TargetTradeFeedback(connectionToClient, true, "Packet aligned! +25% breach progress.");
            }
            else
            {
                _serverProgress = Mathf.Max(0f, _serverProgress - CalibrationMissPenalty);
                ServerRaiseAlert();
                _player.TargetTradeFeedback(connectionToClient, false, "Calibration mismatch! Rival IT has been alerted.");
            }

            ServerRollCalibration();
        }

        [Command]
        public void CmdDisconnect()
        {
            ServerEndSession();
        }

        [Command]
        public void CmdAuditBooks()
        {
            ServerAuditBooks();
        }

        [Server]
        public void ServerAuditBooks()
        {
            if (MarketManager.Instance == null)
            {
                return;
            }

            if (ServerBreachedFirm == FirmId.None)
            {
                _player.TargetTradeFeedback(connectionToClient, false, "You must breach the rival network before auditing their books.");
                return;
            }

            bool leaked = MarketManager.Instance.ServerAuditAndLeakScandal(_player, _serverTarget, out string feedback);
            _player.TargetTradeFeedback(connectionToClient, leaked, feedback);
        }

        [Server]
        public void ServerEndSession()
        {
            if (_serverPhase == HackPhase.Idle)
            {
                return;
            }

            _serverPhase = HackPhase.Idle;
            _serverTarget = FirmId.None;
            _serverTerminal = null;
            ServerPushState();

            // Take the rival inbox away again.
            if (MarketManager.Instance != null)
            {
                MarketManager.Instance.ServerRefreshInboxAccess();
            }
        }

        [Server]
        private void ServerConnect()
        {
            _serverPhase = HackPhase.Connected;
            PlayerTasks.Done(_player, TaskId.HackRival);
            MeetingManager.RecordFail(_serverTarget, "The rivals read our email. All of it.");
            _serverProgress = 1f;
            _serverStealthRemaining = HasFirewall(_serverTarget) ? FirewallStealthSeconds : BaseStealthSeconds;
            ServerPushState();
            if (MarketManager.Instance != null)
            {
                MarketManager.Instance.ServerRefreshInboxAccess();
            }

            _player.TargetTradeFeedback(connectionToClient, true, $"Breach successful! Viewing {FirmNames.Get(_serverTarget)}'s live inbox.");
        }

        [Server]
        private void ServerRaiseAlert()
        {
            if (_serverPhase == HackPhase.Connected)
            {
                _serverAlertSent = true;
            }

            if (FirmSystemsManager.Instance != null)
            {
                FirmSystemsManager.Instance.ServerTriggerIntrusionAlert(_serverTarget, netId);
            }
        }

        [Server]
        private void ServerRollCalibration()
        {
            int answer = Random.Range(0, HexCodes.Length);
            int decoy = (answer + Random.Range(1, HexCodes.Length)) % HexCodes.Length;
            _serverCorrectIsLeft = Random.value >= 0.5f;
            ServerPushState();
            TargetSetCalibration(
                connectionToClient,
                HexCodes[answer],
                HexCodes[_serverCorrectIsLeft ? answer : decoy],
                HexCodes[_serverCorrectIsLeft ? decoy : answer]);
        }

        [Server]
        private void ServerPushState()
        {
            if (connectionToClient != null)
            {
                TargetSetState(
                    connectionToClient,
                    _serverPhase,
                    Mathf.Clamp01(_serverProgress),
                    BreachSeconds(_serverTarget),
                    _serverStealthRemaining,
                    _serverAlertSent);
            }
        }

        [Server]
        private bool ServerCanHackFrom(ServerTerminalInteractable terminal)
        {
            if (terminal == null || _player == null || connectionToClient == null)
            {
                return false;
            }

            if (_player.role != FirmRole.ITHacker && _player.role != FirmRole.Boss)
            {
                return false;
            }

            if (terminal.ownerFirm != _player.firmId)
            {
                return false;
            }

            if (TryGetComponent(out BonkIdentityController bonk) && bonk.isKnockedOut)
            {
                return false;
            }

            if (FirmSystemsManager.Instance != null && FirmSystemsManager.Instance.IsPowerCut(terminal.ownerFirm))
            {
                return false;
            }

            Vector3 offset = terminal.transform.position - transform.position;
            offset.y = 0f;
            return offset.sqrMagnitude <= MaxTerminalDistance * MaxTerminalDistance;
        }

        private ServerTerminalInteractable FindOwnTerminal()
        {
            foreach (ServerTerminalInteractable terminal in FindObjectsByType<ServerTerminalInteractable>())
            {
                if (terminal.ownerFirm == _player.firmId)
                {
                    return terminal;
                }
            }

            return null;
        }

        private static bool HasFirewall(FirmId firm)
        {
            return FirmSystemsManager.Instance != null && FirmSystemsManager.Instance.HasFirewall(firm);
        }

        private static float BreachSeconds(FirmId firm)
        {
            return HasFirewall(firm) ? FirewallBreachSeconds : BaseBreachSeconds;
        }

        [TargetRpc]
        private void TargetSetState(
            NetworkConnectionToClient target,
            HackPhase phase,
            float progress,
            float breachSeconds,
            float stealthRemaining,
            bool alertSent)
        {
            Phase = phase;
            Progress = progress;
            _localBreachSeconds = Mathf.Max(0.1f, breachSeconds);
            StealthRemaining = stealthRemaining;
            AlertSent = alertSent;
        }

        [TargetRpc]
        private void TargetSetCalibration(NetworkConnectionToClient target, string answer, string left, string right)
        {
            TargetCode = answer;
            LeftCode = left;
            RightCode = right;
        }
    }
}
