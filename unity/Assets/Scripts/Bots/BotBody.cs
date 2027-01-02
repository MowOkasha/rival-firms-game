using System.Collections;
using System.Collections.Generic;
using Mirror;
using UnityEngine;
using UnityEngine.AI;

namespace RivalFirms
{
    /// <summary>A bot's legs, neck and hands: walking, opening doors, sitting, turning and being shoved around.</summary>
    public class BotBody : MonoBehaviour
    {
        private const float Gravity = -18f;
        private const float WalkSpeed = 3.9f;
        private const float HurrySpeed = 6.5f;
        private const float TurnSpeed = 420f;

        private static readonly List<BotBody> All = new List<BotBody>();

        private readonly List<Vector3> _corners = new List<Vector3>();
        private NavMeshPath _path;
        private CharacterController _controller;
        private BonkIdentityController _bonk;
        private LineRider _rider;
        private PlayerInventory _bag;
        private int _corner;
        private bool _walking;
        private bool _hurry;
        private Vector3 _goal;
        private float _fall;
        private Vector3 _push;
        private Vector3 _velocity;
        private Vector3 _standAt;
        private bool _sitting;
        private Vector3? _look;
        private float _pitch;
        private float _nextDoorTry;
        private OfficeDoor _openedDoor;
        private Vector3 _progressAt;
        private float _progressCheck;
        private int _stuck;
        private float _sidestepUntil;
        private Vector3 _sidestep;
        private float _blindUntil;

        public NetworkedPlayerController Player { get; private set; }

        /// <summary>Whether the last walk ended where it was meant to.</summary>
        public bool Arrived { get; private set; }

        public bool IsSitting => _sitting;

        public bool IsBlind => Time.time < _blindUntil;

        public bool IsDown => _bonk.isKnockedOut;

        public Vector3 Position => transform.position;

        public Vector3 Eye => Player.HeadTransform.position;

        private void Awake()
        {
            Player = GetComponent<NetworkedPlayerController>();
            _controller = GetComponent<CharacterController>();
            _bag = GetComponent<PlayerInventory>();
            _bonk = GetComponent<BonkIdentityController>();
            _rider = GetComponent<LineRider>();
            _path = new NavMeshPath();
            _standAt = transform.position;
            foreach (BotBody other in All)
            {
                // Two bots never get wedged against each other in a doorway.
                Physics.IgnoreCollision(_controller, other._controller, true);
            }

            All.Add(this);
        }

        private void OnDestroy()
        {
            All.Remove(this);
        }

        /// <summary>Hands the character to a person, standing somewhere sensible.</summary>
        public void Release()
        {
            StandUp();
            foreach (BotBody other in All)
            {
                if (other != this)
                {
                    Physics.IgnoreCollision(_controller, other._controller, false);
                }
            }

            _controller.enabled = true;
            Player.HeadTransform.localRotation = Quaternion.identity;
        }

        // ------------------------------------------------------------------
        // Things done to it
        // ------------------------------------------------------------------

        public void Teleport(Vector3 position, Quaternion rotation)
        {
            _sitting = false;
            Player.isSeatedAtDesk = false;
            Stop();
            Put(position, rotation);
            _controller.enabled = true;
        }

        public void SitAt(Vector3 position, Quaternion rotation)
        {
            if (!_sitting)
            {
                _standAt = BotNav.OnFloor(position, 1.5f, out Vector3 floor) ? floor + Vector3.up * 0.08f : position;
            }

            Stop();
            _sitting = true;
            Player.isSeatedAtDesk = true;
            Put(position, rotation);
        }

        public void StandUp()
        {
            if (!_sitting)
            {
                return;
            }

            _sitting = false;
            Player.isSeatedAtDesk = false;
            Put(_standAt, transform.rotation);
            _controller.enabled = true;
        }

        private void Put(Vector3 position, Quaternion rotation)
        {
            _controller.enabled = false;
            _push = Vector3.zero;
            _velocity = Vector3.zero;
            _fall = 0f;
            transform.SetPositionAndRotation(position, rotation);
        }

        public void Push(Vector3 impulse)
        {
            _push += BotNav.Flat(impulse);
            _fall = Mathf.Max(_fall, impulse.y);
        }

        public void Blind(float seconds)
        {
            _blindUntil = Time.time + seconds;
        }

        // ------------------------------------------------------------------
        // Things it does. All of these run inside the brain's current action.
        // ------------------------------------------------------------------

        public void Stop()
        {
            _walking = false;
            _corners.Clear();
        }

        public void LookAt(Vector3? point)
        {
            _look = point;
        }

        /// <summary>Walks to a place that may be moving. Gives up after a while or when there is no way there.</summary>
        public IEnumerator GoTo(System.Func<Vector3?> where, float reach, bool hurry = false, float giveUp = 28f)
        {
            Arrived = false;
            StandUp();
            LookAt(null);
            _hurry = hurry;
            _stuck = 0;
            float end = Time.time + giveUp;
            float nextPath = 0f;
            while (Time.time < end)
            {
                Vector3? target = where();
                if (!target.HasValue)
                {
                    break;
                }

                if (BotNav.Flat(target.Value - Position).magnitude <= reach && Mathf.Abs(target.Value.y - Position.y) < 2.4f)
                {
                    Arrived = true;
                    break;
                }

                if (Time.time >= nextPath)
                {
                    nextPath = Time.time + 0.7f;
                    if (!_walking || (target.Value - _goal).sqrMagnitude > 0.2f || _stuck > 2)
                    {
                        if (!BotNav.TryPath(Player, target.Value, _path))
                        {
                            break;
                        }

                        _goal = target.Value;
                        _corners.Clear();
                        _corners.AddRange(_path.corners);
                        _corner = Mathf.Min(1, _corners.Count - 1);
                        _walking = true;
                        _progressAt = Position;
                        _progressCheck = Time.time + 1f;
                    }
                }

                if (_stuck > 6)
                {
                    break;
                }

                yield return null;
            }

            Stop();
        }

        public IEnumerator GoTo(Vector3 where, float reach = 0.45f, bool hurry = false)
        {
            return GoTo(() => where, reach, hurry);
        }

        /// <summary>Walks up to something and uses it the way a player pressing E would.</summary>
        public IEnumerator Use(Component thing, bool hurry = false, float pause = 0.35f)
        {
            yield return GoTo(BotNav.StandPoint(thing), 0.5f, hurry);
            if (!Arrived || thing == null)
            {
                Arrived = false;
                yield break;
            }

            yield return Face(thing.transform.position);
            if (thing == null)
            {
                Arrived = false;
                yield break;
            }

            IHoldInteractable slow = thing.GetComponentInParent<IHoldInteractable>();
            yield return pause + (slow != null ? slow.HoldSeconds(Player) : thing.GetComponentInParent<IKeyPuzzle>() is IKeyPuzzle puzzle ? puzzle.BotSeconds(Player) : 0f);
            if (thing != null && BotNav.Flat(BotNav.StandPoint(thing) - Position).magnitude < 2f)
            {
                Player.ServerTryInteract(thing.GetComponentInParent<NetworkIdentity>());
            }
        }

        public IEnumerator Face(Vector3 point)
        {
            LookAt(point);
            float end = Time.time + 0.8f;
            while (Time.time < end && Vector3.Angle(transform.forward, BotNav.Flat(point - Position)) > 8f)
            {
                yield return null;
            }
        }

        /// <summary>Sits at a desk, unless it is already sitting there.</summary>
        public IEnumerator Sit(Component desk)
        {
            Transform seat = BotNav.SeatOf(desk);
            Arrived = false;
            if (seat == null)
            {
                yield return GoTo(BotNav.StandPoint(desk));
                yield break;
            }

            if (_sitting && BotNav.Flat(seat.position - Position).magnitude < 0.3f)
            {
                Arrived = true;
                yield break;
            }

            yield return GoTo(seat.position, 1.05f);
            if (!Arrived || SomeoneIsIn(seat.position))
            {
                Arrived = false;
                yield break;
            }

            SitAt(new Vector3(seat.position.x, transform.position.y, seat.position.z), Quaternion.Euler(0f, seat.eulerAngles.y, 0f));
            LookAt(null);
            yield return 0.4f;
        }

        public bool SomeoneIsIn(Vector3 seat)
        {
            foreach (NetworkedPlayerController other in BotManager.Everyone)
            {
                if (other != null && other != Player && !other.isAway && other.isSeatedAtDesk && BotNav.Flat(other.transform.position - seat).magnitude < 0.5f)
                {
                    return true;
                }
            }

            return false;
        }

        // ------------------------------------------------------------------
        // Every frame
        // ------------------------------------------------------------------

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_sitting && !Player.isSeatedAtDesk)
            {
                // Something knocked it out of the chair, or the meeting ended.
                StandUp();
            }

            if (_rider != null && _rider.IsRiding)
            {
                _fall = 0f;
                return;
            }

            Turn(dt);
            if (_sitting)
            {
                return;
            }

            if (!_controller.enabled)
            {
                _controller.enabled = !Player.isAway && !_bonk.IsHidden;
                return;
            }

            Vector3 wish = _walking && !IsDown ? Steer() : Vector3.zero;
            _velocity = Vector3.MoveTowards(_velocity, wish, (DayEventManager.Is(DayEvent.WetFloor) ? 7f : 26f) * dt);
            _push = Vector3.Lerp(_push, Vector3.zero, dt * 6.5f);
            _fall = _controller.isGrounded && _fall < 0f ? -2f : _fall + Gravity * dt;
            _controller.Move((_velocity + _push + Vector3.up * _fall) * dt);
            CloseDoorBehind();
        }

        private Vector3 Steer()
        {
            while (_corner < _corners.Count - 1 && BotNav.Flat(_corners[_corner] - Position).magnitude < 0.28f)
            {
                _corner++;
            }

            if (_corner >= _corners.Count)
            {
                return Vector3.zero;
            }

            Vector3 to = BotNav.Flat(_corners[_corner] - Position);
            Vector3 dir = to.sqrMagnitude > 0.0004f ? to.normalized : Vector3.zero;
            if (WaitForDoor(dir, to.magnitude))
            {
                return Vector3.zero;
            }

            WatchProgress(dir);
            if (Time.time < _sidestepUntil)
            {
                dir = (dir * 0.35f + _sidestep).normalized;
            }

            foreach (NetworkedPlayerController other in BotManager.Everyone)
            {
                if (other == null || other == Player || other.isAway)
                {
                    continue;
                }

                Vector3 away = BotNav.Flat(Position - other.transform.position);
                float gap = away.magnitude;
                if (gap < 1.15f && gap > 0.01f && Vector3.Dot(dir, -away) > 0f)
                {
                    Vector3 side = Vector3.Cross(Vector3.up, dir) * (Vector3.Dot(Vector3.Cross(Vector3.up, dir), away) >= 0f ? 1f : -1f);
                    dir = (dir + side * (1.15f - gap)).normalized;
                }
            }

            float speed = (_hurry ? HurrySpeed : WalkSpeed) * Mathf.Max(0.1f, Player.speedMultiplier) * (IsBlind ? 0.45f : 1f) * (_bonk.DraggingNetId != 0u ? BonkIdentityController.DragSpeed : 1f) * (ItemMetadata.IsLoot(_bag.visibleHandItem) ? OfficeSafe.CarrySpeed : 1f) * DayEventManager.SpeedFactor;
            return dir * speed;
        }

        /// <summary>Opens a closed door in the way. True while it has to wait.</summary>
        private bool WaitForDoor(Vector3 dir, float stretch)
        {
            foreach (OfficeDoor door in BotNav.Doors)
            {
                if (door == null || door.isOpen)
                {
                    continue;
                }

                Bounds leaf = door.LeafBounds;
                leaf.Expand(new Vector3(0.2f, 1f, 0.2f));
                Vector3 chest = Position + Vector3.up;
                if (BotNav.Flat(leaf.ClosestPoint(chest) - chest).magnitude > 1.25f
                    || !leaf.IntersectRay(new Ray(chest - dir * 0.3f, dir), out float distance)
                    || distance > stretch + 1f)
                {
                    continue;
                }

                if (Time.time >= _nextDoorTry)
                {
                    _nextDoorTry = Time.time + 0.7f;
                    Player.ServerTryInteract(door.netIdentity);
                    if (door.isOpen)
                    {
                        _openedDoor = door;
                    }
                }

                _progressCheck = Time.time + 1f;
                return !door.isOpen;
            }

            return false;
        }

        /// <summary>Polite, and it keeps the office secure: shuts what it opened, unless somebody is right behind.</summary>
        private void CloseDoorBehind()
        {
            if (_openedDoor == null)
            {
                return;
            }

            float gap = BotNav.Flat(_openedDoor.LeafBounds.center - Position).magnitude;
            if (gap > 3.2f || !_openedDoor.isOpen)
            {
                _openedDoor = null;
                return;
            }

            if (gap < 1.7f || Vector3.Dot(_velocity, _openedDoor.LeafBounds.center - Position) > 0f)
            {
                return;
            }

            foreach (NetworkedPlayerController other in BotManager.Everyone)
            {
                if (other != null && other != Player && BotNav.Flat(other.transform.position - _openedDoor.LeafBounds.center).magnitude < 2f)
                {
                    return;
                }
            }

            Player.ServerTryInteract(_openedDoor.netIdentity);
            _openedDoor = null;
        }

        private void WatchProgress(Vector3 dir)
        {
            if (Time.time < _progressCheck)
            {
                return;
            }

            _progressCheck = Time.time + 0.9f;
            if (BotNav.Flat(Position - _progressAt).magnitude < 0.5f)
            {
                _stuck++;
                _sidestep = Vector3.Cross(Vector3.up, dir) * (Random.value < 0.5f ? 1f : -1f) - dir * 0.2f;
                _sidestepUntil = Time.time + 0.45f;
            }
            else if (_stuck > 0)
            {
                _stuck--;
            }

            _progressAt = Position;
        }

        private void Turn(float dt)
        {
            if (IsDown)
            {
                return;
            }

            Vector3 facing = _look.HasValue ? BotNav.Flat(_look.Value - Position) : _sitting ? Vector3.zero : _velocity;
            if (facing.sqrMagnitude > 0.05f)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(facing), TurnSpeed * dt);
            }

            float wanted = 0f;
            if (_look.HasValue)
            {
                Vector3 to = _look.Value - Eye;
                wanted = -Mathf.Atan2(to.y, BotNav.Flat(to).magnitude) * Mathf.Rad2Deg;
            }

            _pitch = Mathf.MoveTowards(_pitch, Mathf.Clamp(wanted, -60f, 60f), TurnSpeed * dt);
            if (Player.HeadTransform != transform)
            {
                Player.HeadTransform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            }
        }
    }
}
