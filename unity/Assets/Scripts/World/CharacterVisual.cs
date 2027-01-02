using UnityEngine;

namespace RivalFirms
{
    public enum Mood
    {
        Neutral = 0,
        Happy = 1,
        Sad = 2
    }

    /// <summary>What a character wears. Derived only from public information, so a stolen identity looks identical.</summary>
    public struct CharacterLook
    {
        public string name;
        public FirmId firm;
        public FirmRole role;
        public bool undershirt;

        /// <summary>Team colours instead of office clothes, for Bonk Day.</summary>
        public bool team;
    }

    /// <summary>
    /// The low-poly office worker body used by players and NPCs: outfit, colours and joint posing.
    /// Lives on Resources/Characters/OfficeWorker.prefab, which StylePassBuilder assembles from CHR_OfficeWorker.fbx.
    /// </summary>
    public class CharacterVisual : MonoBehaviour
    {
        private const string PrefabPath = "Characters/OfficeWorker";
        private const float UpperArm = 0.245f;
        private const float LowerArm = 0.225f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private static readonly Color[] Skins =
        {
            Hex(0xE3C08F), Hex(0xD9AE7C), Hex(0xEBCBA0), Hex(0xA9774B), Hex(0x7C5233)
        };

        private static readonly Color[] Hairs =
        {
            Hex(0x5A3A22), Hex(0x3A2618), Hex(0xC9782B), Hex(0x24201E), Hex(0xB99352), Hex(0x77716A)
        };

        /// <summary>The two darkest skins only get dark hair, so the hairline always reads.</summary>
        private static Color HairFor(int seed)
        {
            return seed % Skins.Length >= 3 ? Hairs[seed / 7 % 2 == 0 ? 1 : 3] : Hairs[seed / 7 % Hairs.Length];
        }

        private static readonly Color[] Ties = { Hex(0x0F6B66), Hex(0x1C8A3A), Hex(0x2B4FA8), Hex(0xB02A30), Hex(0xC4622A), Hex(0x8C2A62), Hex(0xB8912C), Hex(0x4A4E58) };
        private static readonly Color[] Trousers = { Hex(0x34363C), Hex(0x25305E), Hex(0x4A4038) };

        public Transform torso, head, armUpperL, armUpperR, armLowerL, armLowerR;
        public Transform handL, handR, pointHandL, pointHandR;
        public Transform legUpperL, legUpperR, legLowerL, legLowerR;
        public GameObject tie, jacket, vest, hairBowl, hairSwept, hairBob;
        public GameObject faceNeutral, faceHappy, faceSad;

        private MaterialPropertyBlock _block;
        private Vector3 _torsoRest;
        private Vector3 _hipRestL;
        private Vector3 _hipRestR;
        private bool _ready;

        public static CharacterVisual Spawn(Transform parent)
        {
            GameObject prefab = Resources.Load<GameObject>(PrefabPath);
            if (prefab == null)
            {
                Debug.LogError($"[CharacterVisual] Missing Resources/{PrefabPath}. Run Rival Firms > Apply Style Pass.");
                return null;
            }

            GameObject instance = Instantiate(prefab, parent, false);
            instance.name = "OfficeWorker";
            return instance.GetComponent<CharacterVisual>();
        }

        private void Awake()
        {
            EnsureReady();
        }

        private void EnsureReady()
        {
            if (_ready)
            {
                return;
            }

            _ready = true;
            _torsoRest = torso.localPosition;
            _hipRestL = legUpperL.localPosition;
            _hipRestR = legUpperR.localPosition;
            SetPointing(false, false);
            SetMood(Mood.Neutral);
        }

        public void SetMood(Mood mood)
        {
            if (faceNeutral == null)
            {
                return;
            }

            faceNeutral.SetActive(mood == Mood.Neutral);
            faceHappy.SetActive(mood == Mood.Happy);
            faceSad.SetActive(mood == Mood.Sad);
        }

        // ------------------------------------------------------------------
        // Outfit
        // ------------------------------------------------------------------

        public void ApplyLook(CharacterLook look)
        {
            int seed = StableHash(look.name);
            // Nothing here depends on the firm. Working out who belongs is the players' job.
            bool boss = look.role == FirmRole.Boss && !look.undershirt;
            bool wearsVest = look.role == FirmRole.Analyst && seed / 29 % 2 == 0 && !look.undershirt;
            bool wearsTie = !look.undershirt && look.role != FirmRole.Intern && look.role != FirmRole.ITHacker && !wearsVest;

            Color shirt = look.undershirt ? Hex(0xD8D4C8)
                : look.role == FirmRole.ITHacker ? Hex(0x7288A0)
                : look.role == FirmRole.Intern ? Hex(0xD9C98F)
                : seed / 17 % 2 == 0 ? Hex(0xD3DCE8) : Hex(0xE9E7E0);
            Color coat = boss ? Hex(0x23252C) : Hex(0x2F3B52);
            Color skin = Skins[seed % Skins.Length];
            if (look.team)
            {
                Color kit = look.firm == FirmId.FirmB ? Hex(0xC22F2F) : Hex(0x2A62C4);
                Dress(skin, HairFor(seed), seed / 53 % 3, kit, kit, Hex(0x2A2C33), kit, kit, false, false, false);
                return;
            }

            Dress(
                skin,
                HairFor(seed),
                seed / 53 % 3,
                shirt,
                look.undershirt ? skin : boss ? coat : shirt,
                boss ? coat : Trousers[seed / 37 % Trousers.Length],
                Ties[seed / 11 % Ties.Length],
                coat,
                wearsTie,
                boss,
                wearsVest);
        }

        /// <summary>Ambient NPCs pick their own clothes.</summary>
        public void ApplyNpcLook(string npcName, Color outfit)
        {
            int seed = StableHash(npcName);
            bool wearsVest = seed % 3 == 0;
            Dress(
                Skins[seed % Skins.Length],
                HairFor(seed),
                npcName.Contains("Karen") || npcName.Contains("Brenda") || npcName.Contains("Pam") || npcName.Contains("Linda") ? 2 : seed / 53 % 2,
                wearsVest ? Hex(0xE4E1D8) : outfit,
                wearsVest ? Hex(0xE4E1D8) : outfit,
                Hex(0x3A3B42),
                Color.Lerp(outfit, Color.black, 0.45f),
                outfit,
                !wearsVest,
                false,
                wearsVest);
        }

        /// <summary>What was last put on, for anything that has to match.</summary>
        public Color SkinColor { get; private set; } = Hex(0xE3C08F);

        private void Dress(
            Color skin, Color hair, int hairStyle, Color shirt, Color sleeve, Color pants, Color tieColor, Color coat,
            bool wearsTie, bool wearsJacket, bool wearsVest)
        {
            EnsureReady();
            SkinColor = skin;
            tie.SetActive(wearsTie);
            jacket.SetActive(wearsJacket);
            vest.SetActive(wearsVest);
            hairBowl.SetActive(hairStyle == 0);
            hairSwept.SetActive(hairStyle == 1);
            hairBob.SetActive(hairStyle == 2);

            _block ??= new MaterialPropertyBlock();
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                Material[] materials = r.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null)
                    {
                        continue;
                    }

                    Color? color = materials[i].name switch
                    {
                        "MAT_CHR_Skin" => skin,
                        "MAT_CHR_Hair" => hair,
                        "MAT_CHR_Shirt" => shirt,
                        "MAT_CHR_Sleeve" => sleeve,
                        "MAT_CHR_Pants" => pants,
                        "MAT_CHR_Tie" => tieColor,
                        "MAT_CHR_Jacket" => coat,
                        _ => null
                    };

                    if (color.HasValue)
                    {
                        _block.Clear();
                        _block.SetColor(BaseColorId, color.Value);
                        r.SetPropertyBlock(_block, i);
                    }
                }
            }
        }

        // ------------------------------------------------------------------
        // Posing. Call one body pose first, then override individual arms.
        // ------------------------------------------------------------------

        /// <summary>Standing or walking. <paramref name="stride"/> is the leg swing phase in radians.</summary>
        public void PoseStanding(float stride, float moveAmount, float breath)
        {
            EnsureReady();
            SitDrop = 0f;
            float swing = Mathf.Sin(stride) * 38f * moveAmount;
            float bounce = Mathf.Abs(Mathf.Cos(stride)) * 0.035f * moveAmount;
            torso.localPosition = _torsoRest + Vector3.up * (bounce + breath * 0.006f);
            torso.localRotation = Quaternion.Euler(6f * moveAmount, Mathf.Sin(stride) * 7f * moveAmount, Mathf.Cos(stride) * 2.5f * moveAmount);
            legUpperL.localPosition = _hipRestL + Vector3.up * bounce;
            legUpperR.localPosition = _hipRestR + Vector3.up * bounce;
            legUpperL.localRotation = Quaternion.Euler(-swing, 0f, 0f);
            legUpperR.localRotation = Quaternion.Euler(swing, 0f, 0f);
            legLowerL.localRotation = Quaternion.Euler(Mathf.Max(0f, -Mathf.Cos(stride)) * 48f * moveAmount, 0f, 0f);
            legLowerR.localRotation = Quaternion.Euler(Mathf.Max(0f, Mathf.Cos(stride)) * 48f * moveAmount, 0f, 0f);

            float bend = -10f - 26f * moveAmount;
            armUpperL.localRotation = Quaternion.Euler(swing * 0.8f, 0f, -9f - breath);
            armUpperR.localRotation = Quaternion.Euler(-swing * 0.8f, 0f, 9f + breath);
            armLowerL.localRotation = Quaternion.Euler(bend, 0f, 3f);
            armLowerR.localRotation = Quaternion.Euler(bend, 0f, -3f);
            head.localRotation = Quaternion.identity;
        }

        /// <summary>How much lower the upper body is than when standing.</summary>
        public float SitDrop { get; private set; }

        /// <summary>Sitting on a seat of the given height, hands resting on the thighs.</summary>
        public void PoseSeated(float seatHeight, float breath)
        {
            EnsureReady();
            float drop = _hipRestL.y - 0.06f - seatHeight;
            SitDrop = drop;
            torso.localPosition = _torsoRest + Vector3.down * drop + Vector3.up * (breath * 0.006f);
            torso.localRotation = Quaternion.Euler(3f, 0f, 0f);
            legUpperL.localPosition = _hipRestL + Vector3.down * drop;
            legUpperR.localPosition = _hipRestR + Vector3.down * drop;
            float shin = Mathf.Asin(Mathf.Clamp01((seatHeight + 0.06f) / 0.45f)) * Mathf.Rad2Deg;
            legUpperL.localRotation = Quaternion.Euler(-88f, -5f, 0f);
            legUpperR.localRotation = Quaternion.Euler(-88f, 5f, 0f);
            legLowerL.localRotation = legLowerR.localRotation = Quaternion.Euler(shin - 2f, 0f, 0f);
            armUpperL.localRotation = Quaternion.Euler(-28f, 0f, -9f);
            armUpperR.localRotation = Quaternion.Euler(-28f, 0f, 9f);
            armLowerL.localRotation = armLowerR.localRotation = Quaternion.Euler(-52f, 0f, 0f);
            head.localRotation = Quaternion.identity;
        }

        /// <summary>Bends an arm so the wrist reaches a world position, or as far towards it as it can.</summary>
        public void ReachArm(bool left, Vector3 target, float weight = 1f)
        {
            Transform upper = left ? armUpperL : armUpperR;
            Transform lower = left ? armLowerL : armLowerR;
            Vector3 toTarget = target - upper.position;
            float scale = Mathf.Max(0.01f, transform.lossyScale.y);
            float a = UpperArm * scale;
            float b = LowerArm * scale;
            float distance = Mathf.Clamp(toTarget.magnitude, Mathf.Abs(a - b) + 0.01f, a + b - 0.002f);
            Vector3 direction = toTarget.sqrMagnitude > 0.0001f ? toTarget.normalized : transform.forward;

            // Elbow points down and slightly outwards.
            Vector3 pole = -transform.up + transform.right * (left ? -0.45f : 0.45f);
            Vector3 bendAxis = Vector3.Cross(direction, pole).normalized;
            float shoulderAngle = Mathf.Acos(Mathf.Clamp((a * a + distance * distance - b * b) / (2f * a * distance), -1f, 1f)) * Mathf.Rad2Deg;
            Vector3 upperDirection = Quaternion.AngleAxis(shoulderAngle, bendAxis) * direction;
            Vector3 elbow = upper.position + upperDirection * a;
            Vector3 lowerDirection = (upper.position + direction * distance - elbow).normalized;

            upper.rotation = Quaternion.Slerp(upper.rotation, BoneRotation(upperDirection), weight);
            lower.rotation = Quaternion.Slerp(lower.rotation, BoneRotation(lowerDirection), weight);
        }

        /// <summary>Straight arm aimed at a world position with the index finger out.</summary>
        public void PointArm(bool left, Vector3 target, float weight)
        {
            Transform upper = left ? armUpperL : armUpperR;
            Transform lower = left ? armLowerL : armLowerR;
            Quaternion rotation = BoneRotation((target - upper.position).normalized);
            upper.rotation = Quaternion.Slerp(upper.rotation, rotation, weight);
            lower.rotation = Quaternion.Slerp(lower.rotation, rotation, weight);
        }

        /// <summary>Turns the head towards a world position within natural limits.</summary>
        public void LookAt(Vector3 target, float weight)
        {
            Vector3 local = transform.InverseTransformDirection(target - head.position);
            if (local.sqrMagnitude < 0.0001f)
            {
                return;
            }

            local.Normalize();
            float yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -65f, 65f);
            float pitch = Mathf.Clamp(-Mathf.Asin(local.y) * Mathf.Rad2Deg, -35f, 35f);
            head.localRotation = Quaternion.Slerp(head.localRotation, Quaternion.Euler(pitch, yaw, 0f), weight);
        }

        /// <summary>Added on top of a standing pose: a proud bounce, or a slump.</summary>
        public void AddMood(Mood mood, float t)
        {
            switch (mood)
            {
                case Mood.Happy:
                    Lift(Mathf.Abs(Mathf.Sin(t * 3.1f)) * 0.022f);
                    torso.localRotation *= Quaternion.Euler(-3f, Mathf.Sin(t * 1.55f) * 5f, Mathf.Sin(t * 3.1f) * 1.6f);
                    head.localRotation *= Quaternion.Euler(-5f, Mathf.Sin(t * 0.9f) * 9f, Mathf.Sin(t * 3.1f) * 3f);
                    break;
                case Mood.Sad:
                    torso.localRotation *= Quaternion.Euler(10f + Mathf.Sin(t * 1.1f) * 1.2f, 0f, 0f);
                    armUpperL.localRotation = Quaternion.Euler(-13f, 0f, -3f);
                    armUpperR.localRotation = Quaternion.Euler(-13f, 0f, 3f);
                    armLowerL.localRotation = armLowerR.localRotation = Quaternion.Euler(-4f, 0f, 0f);
                    head.localRotation *= Quaternion.Euler(9f, Mathf.Sin(t * 0.8f) * 11f, 0f);
                    break;
            }
        }

        /// <summary>Signs that use the whole body. <paramref name="weight"/> eases them in and out.</summary>
        public void AddEmote(HandEmoteType emote, float t, float weight)
        {
            float w = Mathf.SmoothStep(0f, 1f, weight);
            switch (emote)
            {
                case HandEmoteType.Cheer:
                {
                    float hop = Mathf.Abs(Mathf.Sin(t * 6.2f)) * w;
                    Lift(hop * 0.15f);
                    Tuck(hop * 0.5f, hop * 0.5f);
                    PointArm(true, At(-0.38f, 2.35f, 0.08f + Mathf.Sin(t * 12.4f) * 0.16f), w);
                    PointArm(false, At(0.38f, 2.35f, 0.08f - Mathf.Sin(t * 12.4f) * 0.16f), w);
                    head.localRotation *= Quaternion.Euler(-14f * w, 0f, 0f);
                    break;
                }

                case HandEmoteType.Clap:
                {
                    float gap = 0.035f + 0.13f * Mathf.Abs(Mathf.Sin(t * 8.5f));
                    ReachArm(true, At(-gap, 1.24f, 0.34f), w);
                    ReachArm(false, At(gap, 1.24f, 0.34f), w);
                    torso.localRotation *= Quaternion.Euler(3f * w, Mathf.Sin(t * 2.1f) * 6f * w, 0f);
                    break;
                }

                case HandEmoteType.Dance:
                {
                    float beat = Mathf.Sin(t * 6.4f);
                    bool leftUp = Mathf.Repeat(t * 6.4f, Mathf.PI * 8f) < Mathf.PI * 4f;
                    float side = leftUp ? -1f : 1f;
                    Lift(Mathf.Abs(beat) * 0.045f * w);
                    Tuck(Mathf.Max(0f, beat) * 0.75f * w, Mathf.Max(0f, -beat) * 0.75f * w);
                    torso.localRotation *= Quaternion.Euler(0f, beat * 15f * w, beat * 7f * w);
                    PointArm(leftUp, At(side * (0.62f + beat * 0.10f), 2.05f + beat * 0.16f, 0.30f), w);
                    ReachArm(!leftUp, At(-side * 0.27f, 0.98f, 0.10f), w);
                    head.localRotation *= Quaternion.Euler(0f, side * 14f * w, -beat * 9f * w);
                    break;
                }

                case HandEmoteType.Cry:
                {
                    float sob = Mathf.Sin(t * 15f) * 1.5f;
                    torso.localRotation *= Quaternion.Euler((15f + sob) * w, 0f, 0f);
                    head.localRotation *= Quaternion.Euler((15f + sob) * w, Mathf.Sin(t * 2.2f) * 6f * w, 0f);
                    float rub = Mathf.Sin(t * 7f) * 0.012f;
                    ReachArm(true, head.TransformPoint(new Vector3(-0.115f + rub, 0.09f, 0.255f)), w);
                    ReachArm(false, head.TransformPoint(new Vector3(0.115f - rub, 0.09f, 0.255f)), w);
                    break;
                }

                case HandEmoteType.Facepalm:
                {
                    torso.localRotation *= Quaternion.Euler(7f * w, 0f, 0f);
                    head.localRotation *= Quaternion.Euler(13f * w, Mathf.Sin(t * 3.4f) * 11f * w, 0f);
                    ReachArm(false, head.TransformPoint(new Vector3(0.075f, 0.09f, 0.255f)), w);
                    break;
                }
            }
        }

        private Vector3 At(float x, float y, float z)
        {
            return transform.TransformPoint(new Vector3(x, y - SitDrop, z));
        }

        private void Lift(float metres)
        {
            transform.localPosition += Vector3.up * (SitDrop > 0f ? metres * 0.4f : metres);
        }

        private void Tuck(float left, float right)
        {
            if (SitDrop > 0f)
            {
                return; // The legs stay under the table.
            }

            legUpperL.localRotation *= Quaternion.Euler(-34f * left, 0f, 0f);
            legLowerL.localRotation *= Quaternion.Euler(58f * left, 0f, 0f);
            legUpperR.localRotation *= Quaternion.Euler(-34f * right, 0f, 0f);
            legLowerR.localRotation *= Quaternion.Euler(58f * right, 0f, 0f);
        }

        public void SetPointing(bool left, bool right)
        {
            handL.gameObject.SetActive(!left);
            pointHandL.gameObject.SetActive(left);
            handR.gameObject.SetActive(!right);
            pointHandR.gameObject.SetActive(right);
        }

        public void SetHandVisible(bool left, bool visible)
        {
            (left ? handL : handR).gameObject.SetActive(visible);
        }

        /// <summary>Limbs are modelled hanging down, so -Y runs along the bone.</summary>
        private Quaternion BoneRotation(Vector3 direction)
        {
            Vector3 forward = Vector3.Cross(direction, transform.right);
            if (forward.sqrMagnitude < 0.001f)
            {
                forward = transform.up;
            }

            return Quaternion.LookRotation(forward, -direction);
        }

        /// <summary>Same on every machine, unlike string.GetHashCode.</summary>
        public static int StableHash(string text)
        {
            uint hash = 2166136261;
            foreach (char c in text ?? string.Empty)
            {
                hash = (hash ^ c) * 16777619;
            }

            return (int)(hash & 0x7FFFFFFF);
        }

        private static Color Hex(int rgb)
        {
            return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);
        }
    }
}
