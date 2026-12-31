using System;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>Sent by a joining player before anything else, so the host can give them their old seat back.</summary>
    public struct SeatTicketMessage : NetworkMessage
    {
        public string ticket;
    }

    /// <summary>Sent by the host just before closing, so players don't keep trying to reconnect.</summary>
    public struct OfficeClosingMessage : NetworkMessage
    {
    }

    /// <summary>
    /// Gets a player back into the game they were in. After a dropped connection it keeps trying by itself.
    /// After leaving, or closing the game, the home screen offers a Rejoin button.
    /// The host's half, which keeps the seat, is in <see cref="RivalFirmsNetworkManager"/>.
    /// </summary>
    public class RejoinService : MonoBehaviour
    {
        private const string PrefKey = "RF_LastGame";
        private const float AfterDropSeconds = 90f;
        private const float ByHandSeconds = 35f;
        private const float AttemptSeconds = 12f;
        private const float PauseSeconds = 2f;
        private const long OfferForSeconds = 60 * 60;

        [Serializable]
        private class LastGame
        {
            public bool steam;
            public string address;
            public string lobbyId;
            public string ticket;
            public string version;
            public long lastSeen;
        }

        public static RejoinService Instance { get; private set; }

        private RivalFirmsNetworkManager _network;
        private LastGame _game;
        private string _nextTicket;
        private float _deadline;
        private float _attemptStarted;
        private float _nextAttempt;
        private float _nextSave;

        /// <summary>Trying to get back in right now.</summary>
        public bool IsActive { get; private set; }

        /// <summary>True when the connection dropped, false when the player pressed Rejoin.</summary>
        public bool AfterDrop { get; private set; }

        public int SecondsLeft => Mathf.Max(0, Mathf.CeilToInt(_deadline - Time.unscaledTime));

        /// <summary>There is a recent game to offer on the home screen.</summary>
        public bool CanRejoin =>
            _game != null
            && _game.version == Application.version
            && Now - _game.lastSeen < OfferForSeconds
            && (!_game.steam || (SteamLobby.Instance != null && SteamLobby.Instance.IsSteamAvailable));

        private static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            Instance = this;
            _network = GetComponent<RivalFirmsNetworkManager>();
            string saved = PlayerPrefs.GetString(PrefKey, string.Empty);
            if (!string.IsNullOrEmpty(saved))
            {
                _game = JsonUtility.FromJson<LastGame>(saved);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>The ticket for the connection being made: the old one when rejoining, otherwise a new one.</summary>
        public string TicketForThisConnection()
        {
            _nextTicket = IsActive && _game != null ? _game.ticket : Guid.NewGuid().ToString("N");
            return _nextTicket;
        }

        /// <summary>Connected to somebody else's office.</summary>
        public void OnJoined()
        {
            string lobby = _game != null && IsActive ? _game.lobbyId : string.Empty;
            SteamLobby steam = SteamLobby.Instance;
            if (steam != null && steam.IsInLobby)
            {
                lobby = steam.CurrentLobbyIdString;
            }

            _game = new LastGame
            {
                steam = _network.IsUsingSteamTransport,
                address = _network.networkAddress,
                lobbyId = lobby,
                ticket = _nextTicket,
                version = Application.version
            };
            Save();

            if (IsActive)
            {
                IsActive = false;
                if (_game.steam && steam != null && !steam.IsInLobby)
                {
                    steam.ReturnToLobby(lobby);
                }
            }
        }

        /// <summary>The connection was lost without anyone leaving. Returns false when there is nothing to go back to.</summary>
        public bool OnDropped()
        {
            if (_game == null)
            {
                return false;
            }

            Save();
            Begin(AfterDropSeconds, afterDrop: true);
            return true;
        }

        public void RejoinNow()
        {
            if (CanRejoin && !IsActive)
            {
                Begin(ByHandSeconds, afterDrop: false);
            }
        }

        public void Stop()
        {
            IsActive = false;
        }

        /// <summary>The game is over for good, so stop offering it.</summary>
        public void Forget()
        {
            IsActive = false;
            _game = null;
            PlayerPrefs.DeleteKey(PrefKey);
            PlayerPrefs.Save();
        }

        private void Begin(float seconds, bool afterDrop)
        {
            IsActive = true;
            AfterDrop = afterDrop;
            _deadline = Time.unscaledTime + seconds;
            _nextAttempt = Time.unscaledTime + (afterDrop ? 1f : 0f);
            if (SteamLobby.Instance != null)
            {
                SteamLobby.Instance.ClearStatus();
            }
        }

        private void Save()
        {
            _game.lastSeen = Now;
            PlayerPrefs.SetString(PrefKey, JsonUtility.ToJson(_game));
            PlayerPrefs.Save();
        }

        private void Update()
        {
            if (NetworkClient.isConnected && !NetworkServer.active && _game != null && Time.unscaledTime >= _nextSave)
            {
                // Keeps the offer fresh even if the game is closed or crashes.
                _nextSave = Time.unscaledTime + 30f;
                Save();
            }

            if (!IsActive || NetworkClient.isConnected || _network.IsResetting)
            {
                return;
            }

            float now = Time.unscaledTime;
            if (now >= _deadline)
            {
                GiveUp();
                return;
            }

            if (NetworkClient.active)
            {
                if (now - _attemptStarted > AttemptSeconds)
                {
                    _network.StopClient();
                    _nextAttempt = now + PauseSeconds;
                }

                return;
            }

            if (now < _nextAttempt)
            {
                return;
            }

            _attemptStarted = now;
            _nextAttempt = now + PauseSeconds;
            if (_game.steam ? _network.UseSteamTransport() : _network.UseLocalTransport())
            {
                _network.networkAddress = _game.address;
                _network.StartClient();
            }
        }

        private void GiveUp()
        {
            bool dropped = AfterDrop;
            IsActive = false;
            if (NetworkClient.active)
            {
                _network.StopClient();
            }

            if (SteamLobby.Instance != null)
            {
                SteamLobby.Instance.ReportProblem(dropped
                    ? "Couldn't get back in. Check your internet, then press Rejoin."
                    : "Couldn't reach that game. It may have ended.");
            }

            if (!dropped)
            {
                Forget();
            }
        }
    }
}
