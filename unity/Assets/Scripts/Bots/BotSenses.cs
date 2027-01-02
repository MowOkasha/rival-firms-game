using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>Somebody a bot has seen: where, when, and who they seemed to be.</summary>
    public sealed class Sighting
    {
        public NetworkedPlayerController Who;
        public uint Face;
        public string Name;
        public FirmId Firm;
        public ItemType Holding;
        public Vector3 Position;
        public float FirstSeen;
        public float LastSeen = -999f;
        public bool InView;

        /// <summary>It has had time to register what it is looking at.</summary>
        public bool Noticed;

        /// <summary>Wearing a face that the bot has just seen on somebody else.</summary>
        public bool Impostor;

        public bool Down;
    }

    /// <summary>Eyes, ears and memory. Everything a bot decides comes from here or from things any player can look up.</summary>
    public class BotSenses : MonoBehaviour
    {
        private const float Tick = 0.2f;
        private const float SightRange = 15f;
        private const float DarkRange = 7f;
        private const float FieldOfView = 75f;

        private readonly Dictionary<uint, Sighting> _seen = new Dictionary<uint, Sighting>();
        private readonly Dictionary<uint, float> _suspicion = new Dictionary<uint, float>();
        private readonly Dictionary<uint, (Deed deed, float time)> _reasons = new Dictionary<uint, (Deed, float)>();
        private readonly RaycastHit[] _hits = new RaycastHit[24];
        private NetworkedPlayerController _me;
        private BotBody _body;
        private float _nextTick;

        public SkillInfo Skill { get; set; }

        public IEnumerable<Sighting> Visible => _seen.Values.Where(s => s.InView && s.Noticed && s.Who != null);

        /// <summary>People it saw recently enough to go looking for.</summary>
        public IEnumerable<Sighting> Recent(float seconds) => _seen.Values.Where(s => s.Noticed && s.Who != null && Time.time - s.LastSeen < seconds);

        private FirmId Mine => _me.firmId;

        private void Awake()
        {
            _me = GetComponent<NetworkedPlayerController>();
            _body = GetComponent<BotBody>();
            _nextTick = Time.time + Random.value * Tick;
        }

        public void Forget()
        {
            _seen.Clear();
            _suspicion.Clear();
            _reasons.Clear();
        }

        private void Update()
        {
            if (Time.time < _nextTick)
            {
                return;
            }

            _nextTick = Time.time + Tick;
            bool dark = IsDark(transform.position);
            foreach (Sighting seen in _seen.Values)
            {
                // Whoever it was chasing melts into the dark.
                if (seen.Noticed && seen.Who != null && IsDark(seen.Position) && IsHiddenByDark(seen.Who))
                {
                    seen.InView = false;
                    seen.Noticed = false;
                    seen.Impostor = false;
                }
            }

            foreach (NetworkedPlayerController other in BotManager.Everyone)
            {
                if (other != null && other != _me)
                {
                    Look(other, dark ? DarkRange : SightRange);
                }
            }

            foreach (uint face in _suspicion.Keys.ToList())
            {
                // Grudges fade as the memory does.
                _suspicion[face] = Mathf.Max(0f, _suspicion[face] - 30f / Skill.Memory * Tick);
            }
        }

        private void Look(NetworkedPlayerController other, float range)
        {
            if (!_seen.TryGetValue(other.netId, out Sighting seen))
            {
                seen = new Sighting { Who = other };
                _seen[other.netId] = seen;
            }

            bool inView = !other.isAway && !_body.IsDown && !_body.IsBlind && CanSee(other, range);
            if (!inView)
            {
                seen.InView = false;
                if (Time.time - seen.LastSeen > Skill.Memory)
                {
                    seen.Noticed = false;
                    seen.Impostor = false;
                }

                return;
            }

            if (!seen.InView)
            {
                seen.FirstSeen = Time.time;
            }

            seen.InView = true;
            seen.LastSeen = Time.time;
            seen.Position = other.transform.position;
            seen.Noticed |= Time.time - seen.FirstSeen >= Skill.Reaction;
            if (!seen.Noticed)
            {
                return;
            }

            uint face = BotWitness.FaceOf(other);
            seen.Impostor &= seen.Face == face;
            seen.Face = face;
            seen.Name = other.EffectiveDisplayName;
            seen.Firm = other.EffectiveFirm;
            seen.Holding = other.TryGetComponent(out PlayerInventory inventory) ? inventory.visibleHandItem : ItemType.None;
            seen.Down = other.TryGetComponent(out BonkIdentityController bonk) && bonk.isKnockedOut;

            // Two people with one name: whoever isn't lying in their underwear is the fake.
            if (face == other.netId)
            {
                bool robbed = bonk != null && bonk.hasSuitStolen;
                foreach (Sighting twin in _seen.Values)
                {
                    if (twin != seen && twin.Noticed && twin.Face == face && (robbed || Time.time - twin.LastSeen < 8f))
                    {
                        twin.Impostor = true;
                    }
                }
            }
            else if (_seen.TryGetValue(face, out Sighting real) && real.Noticed && Time.time - real.LastSeen < 8f && real.Face == face)
            {
                seen.Impostor = true;
            }

            if (seen.Firm == Mine && IsContraband(seen.Holding) && !IsExpectedToCarry(other))
            {
                Suspect(face, 9f * Tick, Deed.HeldContraband, 60f);
            }
        }

        /// <summary>The team's own Saboteur is meant to have the kit, and everybody saw the vote.</summary>
        private bool IsExpectedToCarry(NetworkedPlayerController other)
        {
            return FirmSystemsManager.Instance != null && FirmSystemsManager.Instance.GetAssignedSaboteurNetId(Mine) == other.netId;
        }

        /// <summary>An office without power. Nobody standing in one can be made out, however close they are.</summary>
        public static bool IsDark(Vector3 position)
        {
            FirmId room = RoomOf(position);
            return room != FirmId.None && FirmSystemsManager.Instance != null && FirmSystemsManager.Instance.IsPowerCut(room);
        }

        /// <summary>In the dark and not carrying a light. A lit lighter or a flashlight gives anybody away.</summary>
        private static bool IsHiddenByDark(NetworkedPlayerController other)
        {
            return IsDark(other.transform.position) && !(other.TryGetComponent(out PlayerGadgets gadgets) && gadgets.IsGlowing);
        }

        public bool CanSee(NetworkedPlayerController other, float range)
        {
            if (IsHiddenByDark(other))
            {
                return false;
            }

            Vector3 eye = _body.Eye;
            Vector3 chest = other.transform.position + Vector3.up * (other.isSeatedAtDesk ? 0.95f : 1.25f);
            Vector3 to = chest - eye;
            if (to.magnitude > range)
            {
                return false;
            }

            if (to.magnitude > 2.2f && Vector3.Angle(BotNav.Flat(transform.forward), BotNav.Flat(to)) > FieldOfView)
            {
                return false;
            }

            return HasLine(eye, chest) || HasLine(eye, other.HeadTransform.position);
        }

        /// <summary>Nothing solid between two points. People don't count.</summary>
        public bool HasLine(Vector3 from, Vector3 to)
        {
            if (SmokeScreen.Blocks(from, to))
            {
                return false;
            }

            Vector3 way = to - from;
            int count = Physics.RaycastNonAlloc(from, way.normalized, _hits, way.magnitude, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (_hits[i].collider.GetComponentInParent<NetworkedPlayerController>() == null)
                {
                    return false;
                }
            }

            return true;
        }

        // ------------------------------------------------------------------
        // Suspicion
        // ------------------------------------------------------------------

        public float SuspicionOf(uint face) => _suspicion.TryGetValue(face, out float value) ? value : 0f;

        public Deed ReasonFor(uint face) => _reasons.TryGetValue(face, out (Deed deed, float time) reason) ? reason.deed : Deed.None;

        public void Suspect(uint face, float amount, Deed reason, float cap = 100f)
        {
            float now = SuspicionOf(face);
            if (face == _me.netId || (now >= cap && amount > 0f))
            {
                return;
            }

            _suspicion[face] = Mathf.Clamp(now + amount, 0f, cap);
            if (reason != Deed.WasAccused || ReasonFor(face) == Deed.None)
            {
                _reasons[face] = (reason, Time.time);
            }
        }

        /// <summary>The colleague it trusts least, if it distrusts anyone at all.</summary>
        public bool TryGetPrimeSuspect(float atLeast, out NetworkedPlayerController suspect, out float level)
        {
            suspect = null;
            level = atLeast;
            foreach (NetworkedPlayerController other in BotManager.Everyone)
            {
                if (other != null && other != _me && other.firmId == Mine && !other.isAway && SuspicionOf(other.netId) >= level)
                {
                    suspect = other;
                    level = SuspicionOf(other.netId);
                }
            }

            return suspect != null;
        }

        /// <summary>Something happened. Only counts if it was looking.</summary>
        public void Witness(NetworkedPlayerController actor, Deed deed, NetworkedPlayerController victim)
        {
            if (_body.IsDown || _body.IsBlind || !CanSee(actor, SightRange))
            {
                return;
            }

            uint face = BotWitness.FaceOf(actor);
            if (_seen.TryGetValue(actor.netId, out Sighting seen))
            {
                seen.Noticed = true;
                seen.Face = face;
                seen.Name = actor.EffectiveDisplayName;
                seen.Firm = actor.EffectiveFirm;
                seen.Position = actor.transform.position;
                seen.LastSeen = Time.time;
            }

            bool againstUs = RoomOf(actor.transform.position) == Mine || (victim != null && victim.firmId == Mine)
                || (deed == Deed.CutPower && FirmSystemsManager.Instance != null && FirmSystemsManager.Instance.IsPowerCut(Mine));
            if (!againstUs && deed != Deed.UsedPhone)
            {
                return;
            }

            switch (deed)
            {
                case Deed.CutPower:
                case Deed.StartedFire:
                case Deed.SpikedCoffee:
                case Deed.PlantedEmail:
                    Suspect(face, 70f, deed);
                    break;
                case Deed.DraggedBody:
                case Deed.Bonked:
                case Deed.RobbedSafe:
                    Suspect(face, 80f, deed);
                    break;
                case Deed.UsedPhone when actor.role != FirmRole.Boss:
                    Suspect(face, 45f, deed);
                    break;
                case Deed.CookedBooks:
                    Suspect(face, 18f, deed, 50f);
                    break;
                case Deed.Threw when victim == _me:
                    Suspect(face, 12f, deed, 40f);
                    break;
            }
        }

        /// <summary>The lights went out or something caught fire. Whoever was just seen near it looks bad.</summary>
        public void TroubleAt(Vector3 place)
        {
            foreach (Sighting seen in Recent(14f))
            {
                if (seen.Firm == Mine && BotNav.Flat(seen.Position - place).magnitude < 5f)
                {
                    Suspect(seen.Face, 24f, Deed.NearTrouble, 75f);
                }
            }
        }

        /// <summary>The camera wall shows everybody in the office, but not what they are thinking.</summary>
        public void CheckCameras()
        {
            if (FirmSystemsManager.Instance != null && FirmSystemsManager.Instance.IsPowerCut(Mine))
            {
                return;
            }

            foreach (NetworkedPlayerController other in BotManager.Everyone)
            {
                if (other == null || other == _me || other.isAway || !OfficeZones.IsInsideOffice(Mine, other.transform.position))
                {
                    continue;
                }

                if (!_seen.TryGetValue(other.netId, out Sighting seen))
                {
                    seen = new Sighting { Who = other };
                    _seen[other.netId] = seen;
                }

                seen.Noticed = true;
                seen.LastSeen = Time.time;
                seen.Position = other.transform.position;
                seen.Face = BotWitness.FaceOf(other);
                seen.Name = other.EffectiveDisplayName;
                seen.Firm = other.EffectiveFirm;
                seen.Holding = other.TryGetComponent(out PlayerInventory inventory) ? inventory.visibleHandItem : ItemType.None;
                seen.Down = other.TryGetComponent(out BonkIdentityController bonk) && bonk.isKnockedOut;
            }
        }

        /// <summary>A teammate shouted about an intruder.</summary>
        public void HearAbout(Sighting told)
        {
            if (IsDark(told.Position))
            {
                return;
            }

            if (!_seen.TryGetValue(told.Who.netId, out Sighting seen))
            {
                seen = new Sighting { Who = told.Who };
                _seen[told.Who.netId] = seen;
            }

            seen.Noticed = true;
            seen.Impostor |= told.Impostor;
            seen.LastSeen = Mathf.Max(seen.LastSeen, told.LastSeen);
            seen.Position = told.Position;
            seen.Face = told.Face;
            seen.Name = told.Name;
            seen.Firm = told.Firm;
            seen.Holding = told.Holding;
        }

        // ------------------------------------------------------------------
        // Questions the brain asks
        // ------------------------------------------------------------------

        public bool IsIntruder(Sighting seen)
        {
            if (seen.Holding == OfficeSafe.BagOf(Mine) && seen.Holding != ItemType.None && seen.Who != null && seen.Who.firmId != Mine)
            {
                return OfficeZones.IsInsideOffice(Mine, seen.Position); // No suit explains that bag.
            }

            return !DayEventManager.Is(DayEvent.OpenDay) && (seen.Impostor || (seen.Firm != Mine && seen.Firm != FirmId.None)) && OfficeZones.IsInsideOffice(Mine, seen.Position);
        }

        public static bool IsContraband(ItemType item) => ItemMetadata.IsSabotageTool(item);

        /// <summary>Useful for a crime, even if owning one isn't.</summary>
        public static bool IsGear(ItemType item) => IsContraband(item) || item == ItemType.Lighter;

        public static FirmId RoomOf(Vector3 position)
        {
            return OfficeZones.IsInsideOffice(FirmId.FirmA, position) ? FirmId.FirmA : OfficeZones.IsInsideOffice(FirmId.FirmB, position) ? FirmId.FirmB : FirmId.None;
        }
    }
}
