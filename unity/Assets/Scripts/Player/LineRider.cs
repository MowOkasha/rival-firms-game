using System.Collections;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Being carried along a fixed path: down a zip line, back up it, or through a window. People move themselves, so
    /// their own computer does it; the host does it for bots. Getting knocked out on the way means falling off.
    /// </summary>
    public class LineRider : NetworkBehaviour
    {
        /// <summary>Hanging from a cable, so everybody sees the arms go up.</summary>
        [SyncVar] public bool hanging;

        private NetworkedPlayerController _player;
        private BonkIdentityController _bonk;
        private CharacterController _feet;
        private double _serverBusyUntil;

        public bool IsRiding { get; private set; }

        /// <summary>Host: still on the way, going by how long it should take.</summary>
        public bool ServerIsRiding => NetworkTime.time < _serverBusyUntil;

        private void Awake()
        {
            _player = GetComponent<NetworkedPlayerController>();
            _bonk = GetComponent<BonkIdentityController>();
            _feet = GetComponent<CharacterController>();
        }

        [Server]
        public bool ServerRide(Vector3[] path, float seconds, bool onCable)
        {
            if (ServerIsRiding || _bonk.isKnockedOut || path.Length < 2)
            {
                return false;
            }

            if (_bonk.DraggingNetId != 0u)
            {
                _bonk.ServerLetGo();
            }

            _serverBusyUntil = NetworkTime.time + seconds + 0.25f;
            hanging = onCable;
            if (_player.Bot != null)
            {
                _player.Bot.StandUp();
                _player.Bot.Stop();
                StartCoroutine(Ride(path, seconds, onCable));
            }
            else if (connectionToClient != null)
            {
                TargetRide(connectionToClient, path, seconds, onCable);
            }

            return true;
        }

        [TargetRpc]
        private void TargetRide(NetworkConnectionToClient target, Vector3[] path, float seconds, bool onCable) => StartCoroutine(Ride(path, seconds, onCable));

        private void Update()
        {
            if (isServer && hanging && (!ServerIsRiding || _bonk.isKnockedOut))
            {
                hanging = false;
            }
        }

        private IEnumerator Ride(Vector3[] path, float seconds, bool onCable)
        {
            IsRiding = true;
            _feet.enabled = false;
            float total = 0f;
            for (int i = 1; i < path.Length; i++)
            {
                total += Vector3.Distance(path[i - 1], path[i]);
            }

            // Steps up to the start instead of jumping there.
            Vector3 from = transform.position;
            for (float t = 0f; t < 1f && !_bonk.isKnockedOut; t += Time.deltaTime / 0.18f)
            {
                transform.position = Vector3.Lerp(from, path[0], t);
                yield return null;
            }

            Vector3 last = transform.position;
            for (float t = 0f; t < 1f && !_bonk.isKnockedOut; t += Time.deltaTime / seconds)
            {
                if ((transform.position - last).sqrMagnitude > 1f)
                {
                    break; // Somebody teleported us home.
                }

                // Down a cable you pick up speed. Anything else is a steady climb.
                float gone = total * (onCable && path[0].y > path[path.Length - 1].y ? t * t * (1.6f - 0.6f * t) : t);
                transform.position = last = Along(path, gone);
                if (isLocalPlayer && onCable)
                {
                    _player.AddCameraTrauma(0.35f * Time.deltaTime);
                }

                yield return null;
            }

            if (!_bonk.isKnockedOut && (transform.position - last).sqrMagnitude <= 1f)
            {
                transform.position = path[path.Length - 1];
                if (isLocalPlayer && onCable)
                {
                    _player.AddCameraTrauma(0.25f);
                }
            }

            _feet.enabled = !_player.isAway;
            IsRiding = false;
        }

        private static Vector3 Along(Vector3[] path, float distance)
        {
            for (int i = 1; i < path.Length; i++)
            {
                float piece = Vector3.Distance(path[i - 1], path[i]);
                if (distance <= piece)
                {
                    return Vector3.Lerp(path[i - 1], path[i], distance / Mathf.Max(0.001f, piece));
                }

                distance -= piece;
            }

            return path[path.Length - 1];
        }
    }
}
