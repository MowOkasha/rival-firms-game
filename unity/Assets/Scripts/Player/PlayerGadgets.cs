using System.Collections.Generic;
using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RivalFirms
{
    /// <summary>
    /// Things you switch on or hold down: the lighter, the flashlight, night vision goggles and the fire extinguisher.
    /// Everybody sees the flame, the beam and the spray. Also plays the drinking and swinging animations for others.
    /// </summary>
    [DefaultExecutionOrder(60)]
    public class PlayerGadgets : NetworkBehaviour
    {
        /// <summary>Seconds of spray in a full extinguisher, and seconds until an empty one is full again.</summary>
        public const float TankSeconds = 10f;
        public const float RefillSeconds = 20f;
        private const float SprayReach = 4.2f;
        private const float SprayCone = 32f;
        private const float SecondsToPutOut = 1.2f;
        private const float Tick = 0.2f;

        [SyncVar] public bool lighterOn;
        [SyncVar] public bool flashlightOn;
        [SyncVar] public bool gogglesOn;
        [SyncVar] public bool spraying;

        /// <summary>1 is full.</summary>
        [SyncVar] public float tank = 1f;

        /// <summary>How far up or down the owner is looking. Only kept fresh while it matters to somebody else.</summary>
        [SyncVar] private float _aimPitch;
        private float _nextAim;

        private NetworkedPlayerController _player;
        private PlayerInventory _bag;
        private BonkIdentityController _bonk;
        private PlayerProceduralAnimator _animator;
        private float _nextTick;
        private bool _wantsSpray;
        private readonly Dictionary<Component, float> _soaked = new Dictionary<Component, float>();

        private FireVisual _flame;
        private Light _beam;
        private ParticleSystem _spray;
        private GameObject _worn;
        private AudioSource _hiss;

        private void Awake()
        {
            _player = GetComponent<NetworkedPlayerController>();
            _bag = GetComponent<PlayerInventory>();
            _bonk = GetComponent<BonkIdentityController>();
            _animator = GetComponent<PlayerProceduralAnimator>();
        }

        private ItemType Hand => _bag.visibleHandItem;

        /// <summary>Where this person really looks. Bodies only turn left and right over the network.</summary>
        private Quaternion Aim => isLocalPlayer || (isServer && _player.Bot != null) ? _player.HeadTransform.rotation : transform.rotation * Quaternion.Euler(_aimPitch, 0f, 0f);

        /// <summary>On your face they take up neither your hand nor your pocket.</summary>
        public bool HasGoggles => gogglesOn || _bag.Has(ItemType.NightVision);

        /// <summary>Carrying a light gives you away in a dark office.</summary>
        public bool IsGlowing => flashlightOn || lighterOn;

        // ------------------------------------------------------------------
        // The player's own keys
        // ------------------------------------------------------------------

        private void Update()
        {
            if (isServer && Time.time >= _nextTick)
            {
                _nextTick = Time.time + Tick;
                ServerTick();
            }

            if (isLocalPlayer)
            {
                ReadKeys();
            }
        }

        private void ReadKeys()
        {
            Mouse mouse = Mouse.current;
            Keyboard keyboard = Keyboard.current;
            bool free = _player.CanControlCharacter && !DayEventManager.InBattle && mouse != null && keyboard != null;
            bool wants = free && Hand == ItemType.FireExtinguisher && mouse.leftButton.isPressed;
            if ((wants || flashlightOn) && Time.unscaledTime >= _nextAim)
            {
                _nextAim = Time.unscaledTime + 0.08f;
                CmdAim(Mathf.DeltaAngle(0f, _player.HeadTransform.localEulerAngles.x));
            }

            if (wants != _wantsSpray)
            {
                _wantsSpray = wants;
                CmdSpray(wants);
            }

            if (!free)
            {
                return;
            }

            if (mouse.leftButton.wasPressedThisFrame && (Hand == ItemType.Lighter || Hand == ItemType.Flashlight || Hand == ItemType.NightVision))
            {
                CmdToggle(Hand);
            }
            else if (keyboard.nKey.wasPressedThisFrame && HasGoggles)
            {
                CmdToggle(ItemType.NightVision);
            }
        }

        [Command(channel = Channels.Unreliable)]
        private void CmdAim(float pitch)
        {
            _aimPitch = float.IsNaN(pitch) ? 0f : Mathf.Clamp(pitch, -85f, 85f);
        }

        [Command]
        private void CmdToggle(ItemType what) => ServerToggle(what);

        [Command]
        private void CmdSpray(bool on) => ServerSpray(on);

        // ------------------------------------------------------------------
        // Host
        // ------------------------------------------------------------------

        [Server]
        public void ServerToggle(ItemType what)
        {
            if (_bonk.isKnockedOut || !(what == ItemType.NightVision ? HasGoggles : _bag.Has(what)))
            {
                return;
            }

            switch (what)
            {
                case ItemType.Lighter:
                    lighterOn = !lighterOn && Hand == ItemType.Lighter;
                    break;
                case ItemType.Flashlight:
                    flashlightOn = !flashlightOn && Hand == ItemType.Flashlight;
                    break;
                case ItemType.NightVision:
                    if (gogglesOn)
                    {
                        ServerTakeOffGoggles();
                    }
                    else
                    {
                        _bag.ServerConsume(ItemType.NightVision);
                        gogglesOn = true;
                    }

                    break;
            }
        }

        /// <summary>Back into the hand, or the pocket, or onto the floor.</summary>
        [Server]
        public void ServerTakeOffGoggles()
        {
            if (!gogglesOn)
            {
                return;
            }

            gogglesOn = false;
            if (!_bag.ServerTryPickup(ItemType.NightVision))
            {
                _bag.ServerDropAt(ItemType.NightVision, transform.position + transform.forward * 0.7f + Vector3.up * 0.8f);
            }
        }

        /// <summary>A new match: nothing on, nothing kept.</summary>
        [Server]
        public void ServerReset()
        {
            lighterOn = flashlightOn = gogglesOn = spraying = false;
            tank = 1f;
        }

        [Server]
        public void ServerSpray(bool on)
        {
            spraying = on && Hand == ItemType.FireExtinguisher && tank > 0f && !_bonk.isKnockedOut;
        }

        [Server]
        private void ServerTick()
        {
            if (_player.Bot != null && (spraying || flashlightOn))
            {
                _aimPitch = Mathf.DeltaAngle(0f, _player.HeadTransform.localEulerAngles.x);
            }

            bool down = _bonk.isKnockedOut;
            lighterOn &= !down && Hand == ItemType.Lighter;
            flashlightOn &= !down && Hand == ItemType.Flashlight;
            spraying &= !down && Hand == ItemType.FireExtinguisher && tank > 0f;
            if (!spraying)
            {
                _soaked.Clear();
                if (tank < 1f)
                {
                    tank = Mathf.Min(1f, tank + Tick / RefillSeconds);
                }

                return;
            }

            tank = Mathf.Max(0f, tank - Tick / TankSeconds);
            Vector3 from = _player.HeadTransform.position;
            Vector3 aim = Aim * Vector3.forward;
            float reach = Physics.Raycast(from, aim, out RaycastHit wall, 2.6f, ~0, QueryTriggerInteraction.Ignore) && wall.collider.GetComponentInParent<NetworkedPlayerController>() == null ? wall.distance * 0.8f : 2.2f;
            SmokeScreen.Add(from + aim * reach);

            foreach (IBurnable thing in Burnables.All)
            {
                Vector3 to = thing.FirePoint - from;
                if (!thing.IsBurning || to.magnitude > SprayReach || Vector3.Angle(aim, to) > SprayCone)
                {
                    continue;
                }

                Component key = (Component)thing;
                _soaked.TryGetValue(key, out float wet);
                _soaked[key] = wet + Tick;
                if (_soaked[key] >= SecondsToPutOut)
                {
                    _soaked.Remove(key);
                    thing.ServerPutOut(_player);
                }
            }

            // A face full of foam.
            foreach (NetworkedPlayerController other in BotManager.Everyone)
            {
                if (other != null && other != _player && other.Bot != null)
                {
                    Vector3 to = other.HeadTransform.position - from;
                    if (to.magnitude < 3.2f && Vector3.Angle(aim, to) < 24f)
                    {
                        other.Bot.Blind(2f);
                    }
                }
            }
        }

        // ------------------------------------------------------------------
        // Gestures everybody sees
        // ------------------------------------------------------------------

        [Server]
        public void ServerShowDrink() => RpcDrink();

        [ClientRpc]
        private void RpcDrink() => _animator?.Drink();

        [Command]
        public void CmdShowSwing() => RpcSwing(true);

        /// <summary>For bots, whose swing starts on the host.</summary>
        [Server]
        public void ServerShowSwing() => RpcSwing(false);

        [ClientRpc]
        private void RpcSwing(bool ownerKnows)
        {
            if (!ownerKnows || !isLocalPlayer)
            {
                _animator?.Bonk();
            }
        }

        // ------------------------------------------------------------------
        // What it looks like
        // ------------------------------------------------------------------

        private void LateUpdate()
        {
            if (!isClient || _bag.handAnchor == null)
            {
                return;
            }

            Transform hand = _bag.handAnchor;
            if (lighterOn && _flame == null)
            {
                _flame = FireVisual.Create(hand, hand.position, 0.045f, smoke: false);
                _flame.transform.localPosition = new Vector3(0f, 0.068f, 0f);
                _flame.SetGlow(3.2f, 0.22f);
            }

            if (_flame != null)
            {
                _flame.gameObject.SetActive(lighterOn);
            }

            if (flashlightOn && _beam == null)
            {
                _beam = new GameObject("Beam").AddComponent<Light>();
                _beam.type = LightType.Spot;
                _beam.color = new Color(1f, 0.95f, 0.82f);
                _beam.range = 22f;
                _beam.spotAngle = 52f;
                _beam.innerSpotAngle = 24f;
                _beam.intensity = 42f;
                _beam.shadows = LightShadows.None;
                _beam.transform.SetParent(transform, false);
            }

            if (_beam != null)
            {
                _beam.enabled = flashlightOn;
                _beam.transform.SetPositionAndRotation(hand.position + Aim * Vector3.forward * 0.15f, Aim);
            }

            DrawSpray(hand);
            DrawGoggles();
            if (isLocalPlayer)
            {
                NightVisionView.Show(gogglesOn && !_player.IsSeenFromOutside);
            }
        }

        private void DrawSpray(Transform hand)
        {
            if (spraying && _spray == null)
            {
                _spray = Effects.Spray(transform);
                _hiss = Effects.Hiss(_spray.transform);
            }

            if (_spray == null)
            {
                return;
            }

            _spray.transform.SetPositionAndRotation(hand.position + Vector3.up * 0.14f + Aim * Vector3.forward * 0.1f, Aim);
            ParticleSystem.EmissionModule emission = _spray.emission;
            emission.enabled = spraying;
            _hiss.volume = Mathf.MoveTowards(_hiss.volume, spraying ? 0.55f : 0f, Time.deltaTime * 4f);
        }

        public static GameObject PutGogglesOn(Transform head)
        {
            GameObject worn = new GameObject("WornGoggles");
            worn.transform.SetParent(head, false);
            worn.transform.localPosition = new Vector3(0f, 0.212f, 0.200f);
            worn.transform.localScale = Vector3.one * 1.45f;
            ItemVisuals.Show(worn.transform, ItemType.NightVision);
            return worn;
        }

        private void DrawGoggles()
        {
            bool show = gogglesOn && _player.IsSeenFromOutside;
            if (show && _worn == null && _animator.Body != null)
            {
                _worn = PutGogglesOn(_animator.Body.head);
            }

            if (_worn != null)
            {
                _worn.SetActive(show);
            }
        }

        private void OnDestroy()
        {
            if (isLocalPlayer)
            {
                NightVisionView.Show(false);
            }
        }
    }
}
