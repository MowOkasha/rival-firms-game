using System.Linq;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>A speech bubble over somebody's head, typed by a player or made up by a bot.</summary>
    public class PlayerSpeech : NetworkBehaviour
    {
        private SpeechBubble _bubble;

        [Server]
        public void ServerSay(string line)
        {
            RpcSay(line);
        }

        public const int MaxLength = 80;
        public const float HearingMetres = 15f;
        private double _nextLine;

        /// <summary>Something a player typed. Only sent to people close enough to hear it.</summary>
        [Server]
        public void ServerSayNearby(string line)
        {
            line = new string((line ?? string.Empty).Where(c => !char.IsControl(c) && c != '<' && c != '>').Take(MaxLength).ToArray()).Trim();
            if (line.Length == 0 || NetworkTime.time < _nextLine || (TryGetComponent(out BonkIdentityController bonk) && bonk.isKnockedOut))
            {
                return;
            }

            _nextLine = NetworkTime.time + 0.8d;
            foreach (NetworkConnectionToClient listener in NetworkServer.connections.Values)
            {
                if (listener != null && listener.isReady && listener.identity != null
                    && (listener.identity.transform.position - transform.position).sqrMagnitude < HearingMetres * HearingMetres)
                {
                    TargetHear(listener, line);
                }
            }
        }

        [TargetRpc]
        private void TargetHear(NetworkConnectionToClient listener, string line) => Show(line);

        [ClientRpc]
        private void RpcSay(string line) => Show(line);

        private void Show(string line)
        {
            // You don't see your own bubbles, unless you are being filmed.
            if (isLocalPlayer && NetworkedPlayerController.FilmCamera == null)
            {
                return;
            }

            if (_bubble == null)
            {
                _bubble = SpeechBubble.Create(transform);
            }

            _bubble.Show(line, 2.4f + line.Length * 0.055f);
        }

        private void LateUpdate()
        {
            if (_bubble != null && TryGetComponent(out NetworkedPlayerController player))
            {
                _bubble.SetHeight(player.isSeatedAtDesk ? 2.02f : 2.42f);
            }
        }
    }
}
