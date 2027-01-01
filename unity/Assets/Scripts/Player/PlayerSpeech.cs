using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>A speech bubble over somebody's head, for characters who can't use voice chat.</summary>
    public class PlayerSpeech : NetworkBehaviour
    {
        private SpeechBubble _bubble;

        [Server]
        public void ServerSay(string line)
        {
            RpcSay(line);
        }

        [ClientRpc]
        private void RpcSay(string line)
        {
            if (isLocalPlayer)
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
