using System.Collections;
using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RivalFirms
{
    /// <summary>How much something hurts when it hits you.</summary>
    public enum ThrowWeight
    {
        Light = 0,
        Medium = 1,
        Heavy = 2,
        Messy = 3
    }

    /// <summary>
    /// Right click throws whatever is in your hand. The host flies the item and decides what it hits; everyone else
    /// draws the same arc. Heavy things knock people out for a few seconds and coffee covers their screen.
    /// </summary>
    public class ThrowController : NetworkBehaviour
    {
        public const float KnockoutSeconds = 3f;
        public const float SplatSeconds = 4.5f;

        private const float Speed = 13f;
        private const float Lift = 1.6f;
        private const float Gravity = -15f;
        private const float Radius = 0.14f;
        private const float Step = 0.02f;
        private const float MaxFlight = 3f;
        private const float Cooldown = 0.7f;
        private const float SafeAfterKnockout = 4f;

        private NetworkedPlayerController _player;
        private PlayerInventory _inventory;
        private BonkIdentityController _bonk;
        private double _serverNextThrow;
        private double _serverSafeUntil;
        private ThrownVisual _flying;

        public static ThrowWeight WeightOf(ItemType item)
        {
            return item switch
            {
                ItemType.Wrench => ThrowWeight.Heavy,
                ItemType.FireExtinguisher => ThrowWeight.Heavy,
                ItemType.BonkMallet => ThrowWeight.Heavy,
                ItemType.CoffeeCup => ThrowWeight.Messy,
                ItemType.WireCutters => ThrowWeight.Medium,
                ItemType.Broom => ThrowWeight.Medium,
                ItemType.SpyCamera => ThrowWeight.Medium,
                _ => ThrowWeight.Light
            };
        }

        private static bool MeetingInProgress => MatchLoopManager.Instance != null && MatchLoopManager.Instance.currentPhase == MatchPhase.Boardroom;

        private void Awake()
        {
            _player = GetComponent<NetworkedPlayerController>();
            _inventory = GetComponent<PlayerInventory>();
            _bonk = GetComponent<BonkIdentityController>();
        }

        private void Update()
        {
            if (!isLocalPlayer
                || Mouse.current == null
                || !Mouse.current.rightButton.wasPressedThisFrame
                || !_player.CanControlCharacter
                || _inventory.visibleHandItem == ItemType.None)
            {
                return;
            }

            CmdThrow(_player.HeadTransform.forward);
        }

        [Command]
        private void CmdThrow(Vector3 direction)
        {
            ServerThrow(direction);
        }

        [Server]
        public bool ServerThrow(Vector3 direction)
        {
            ItemType item = _inventory.visibleHandItem;
            if (item == ItemType.None
                || DayEventManager.InBattle
                || _bonk.isKnockedOut
                || (_player.isSeatedAtDesk && !MeetingInProgress)
                || NetworkTime.time < _serverNextThrow
                || float.IsNaN(direction.sqrMagnitude)
                || direction.sqrMagnitude < 0.5f)
            {
                return false;
            }

            _serverNextThrow = NetworkTime.time + Cooldown;
            _inventory.ServerTakeHandItem();
            direction.Normalize();
            Vector3 from = _player.HeadTransform.position + direction * 0.35f + Vector3.down * 0.12f;
            Vector3 velocity = direction * Speed + Vector3.up * Lift;
            RpcFly(item, from, velocity);
            StartCoroutine(ServerFly(item, from, velocity));
            return true;
        }

        /// <summary>What a bot throws goes past its own teammates.</summary>
        private bool FliesPast(Collider thing)
        {
            return _player.isBot && thing.GetComponentInParent<NetworkedPlayerController>() is NetworkedPlayerController mate && mate.firmId == _player.firmId;
        }

        private IEnumerator ServerFly(ItemType item, Vector3 position, Vector3 velocity)
        {
            float time = 0f;
            float behind = 0f;
            RaycastHit[] hits = new RaycastHit[12];
            while (time < MaxFlight)
            {
                behind += Time.deltaTime;
                while (behind >= Step)
                {
                    behind -= Step;
                    time += Step;
                    velocity.y += Gravity * Step;
                    Vector3 move = velocity * Step;
                    int count = Physics.SphereCastNonAlloc(position, Radius, move.normalized, hits, move.magnitude, ~0, QueryTriggerInteraction.Ignore);
                    int nearest = -1;
                    for (int i = 0; i < count; i++)
                    {
                        if (!hits[i].transform.IsChildOf(transform) && !FliesPast(hits[i].collider) && (nearest < 0 || hits[i].distance < hits[nearest].distance))
                        {
                            nearest = i;
                        }
                    }

                    if (nearest >= 0)
                    {
                        RaycastHit hit = hits[nearest];
                        // A sweep that starts inside something reports no contact point.
                        Vector3 point = hit.distance <= 0f ? position : hit.point;
                        Vector3 normal = hit.distance <= 0f ? -move.normalized : hit.normal;
                        ServerLand(item, point, normal, hit.collider.GetComponentInParent<NetworkedPlayerController>(), velocity);
                        yield break;
                    }

                    position += move;
                }

                yield return null;
            }

            ServerLand(item, position, Vector3.up, null, velocity);
        }

        [Server]
        private void ServerLand(ItemType item, Vector3 point, Vector3 normal, NetworkedPlayerController victim, Vector3 velocity)
        {
            RpcLand(item, point, normal, victim != null);
            if (item != ItemType.CoffeeCup)
            {
                // Not into the wall it hit.
                _inventory.ServerDropAt(item, point + normal * 0.25f);
            }

            if (victim == null || victim.isAway)
            {
                return;
            }

            BotWitness.Saw(_player, Deed.Threw, victim);
            PlayerTasks.Done(_player, TaskId.ThrowSomething);
            Vector3 push = velocity;
            push.y = 0f;
            push = push.normalized;
            ThrowWeight weight = WeightOf(item);
            string thrower = string.IsNullOrWhiteSpace(_player.EffectiveDisplayName) ? "Someone" : _player.EffectiveDisplayName;
            string thing = ItemMetadata.GetDisplayName(item).ToLowerInvariant();
            if (victim.connectionToClient != null && victim.TryGetComponent(out ThrowController theirs))
            {
                Vector3 shove = push * (weight == ThrowWeight.Light ? 1.5f : weight == ThrowWeight.Medium ? 5f : 6.5f);
                victim.Bot?.Push(shove);
                if (weight == ThrowWeight.Messy)
                {
                    victim.Bot?.Blind(SplatSeconds);
                }

                theirs.TargetHit(victim.connectionToClient, weight, shove);
                victim.TargetTradeFeedback(victim.connectionToClient, false, weight == ThrowWeight.Messy ? $"{thrower} threw coffee in your face!" : $"{thrower} hit you with a {thing}!");
            }

            if (_player.connectionToClient != null)
            {
                _player.TargetTradeFeedback(_player.connectionToClient, true, weight == ThrowWeight.Heavy ? $"Knocked out {victim.EffectiveDisplayName}!" : $"Hit {victim.EffectiveDisplayName}!");
            }

            if (weight == ThrowWeight.Heavy && victim.TryGetComponent(out ThrowController target) && victim.TryGetComponent(out BonkIdentityController bonk))
            {
                // A short pause after waking up, so nobody can be kept on the floor.
                if (!bonk.isKnockedOut && NetworkTime.time >= target._serverSafeUntil)
                {
                    target._serverSafeUntil = NetworkTime.time + KnockoutSeconds + SafeAfterKnockout;
                    bonk.ServerDaze(KnockoutSeconds);
                    if (_player.firmId != victim.firmId)
                    {
                        MeetingManager.RecordFail(victim.firmId, $"{victim.displayName} was knocked out by a flying {thing}.");
                    }
                }
            }
        }

        // ------------------------------------------------------------------
        // What everyone sees
        // ------------------------------------------------------------------

        [ClientRpc]
        private void RpcFly(ItemType item, Vector3 from, Vector3 velocity)
        {
            if (TryGetComponent(out PlayerProceduralAnimator body))
            {
                body.TriggerActionSwing();
            }

            _flying = ThrownVisual.Launch(item, from, velocity, Gravity, MaxFlight);
        }

        [ClientRpc]
        private void RpcLand(ItemType item, Vector3 point, Vector3 normal, bool hitSomeone)
        {
            if (_flying != null)
            {
                Destroy(_flying.gameObject);
            }

            ThrownVisual.PlayImpact(WeightOf(item), point, hitSomeone);
            if (item == ItemType.CoffeeCup && !hitSomeone)
            {
                CoffeeStain.Place(point, normal);
            }
        }

        [TargetRpc]
        private void TargetHit(NetworkConnectionToClient target, ThrowWeight weight, Vector3 push)
        {
            _player.ApplyExternalImpulse(push + Vector3.up * (weight == ThrowWeight.Light ? 0f : 1.5f));
            _player.AddCameraTrauma(weight == ThrowWeight.Light ? 0.2f : weight == ThrowWeight.Heavy ? 0.9f : 0.5f);
            if (weight == ThrowWeight.Messy)
            {
                CoffeeSplatOverlay.Show(SplatSeconds);
            }
        }
    }
}
