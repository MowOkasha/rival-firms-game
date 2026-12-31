using UnityEngine;

namespace RivalFirms
{
    /// <summary>What a character wears. Derived only from public information, so a stolen identity looks identical.</summary>
    public struct CharacterLook
    {
        public string name;
        public FirmId firm;
        public FirmRole role;
        public bool undershirt;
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

        private static readonly Color[] JkTies = { Hex(0x0F6B66), Hex(0x1C8A3A), Hex(0x2B4FA8), Hex(0x3E7FA6) };
        private static readonly Color[] ColdmanTies = { Hex(0xB02A30), Hex(0xC4622A), Hex(0x8C2A62), Hex(0xB8912C) };

        public Transform torso, head, armUpperL, armUpperR, armLowerL, armLowerR;
        public Transform handL, handR, pointHandL, pointHandR;
        public Transform legUpperL, legUpperR, legLowerL, legLowerR;
        public GameObject tie, jacket, vest, hairBowl, hairSwept, hairBob;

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
        }

        // ------------------------------------------------------------------
        // Outfit
        // ------------------------------------------------------------------

        public void ApplyLook(CharacterLook look)
        {
            int seed = StableHash(look.name);
            bool coldman = look.firm == FirmId.FirmB;
            bool boss = look.role == FirmRole.Boss && !look.undershirt;
            bool wearsVest = coldman && look.role == FirmRole.Analyst && !look.undershirt;
            bool wearsTie = !look.undershirt && look.role != FirmRole.Intern && look.role != FirmRole.ITHacker && !wearsVest;

            Color shirt = look.undershirt ? Hex(0xD8D4C8)
                : look.role == FirmRole.ITHacker ? (coldman ? Hex(0x5B6472) : Hex(0x8FA9C4))
                : look.role == FirmRole.Intern ? Hex(0xD9C98F)
                : coldman ? Hex(0xD3DCE8) : Hex(0xE9E7E0);
            Color coat = boss ? (coldman ? Hex(0x3A2B33) : Hex(0x23252C)) : Hex(0x2F3B52);
            Color skin = Skins[seed % Skins.Length];

            Dress(
                skin,
                HairFor(seed),
                seed / 53 % 3,
                shirt,
                look.undershirt ? skin : boss ? coat : shirt,
                boss ? coat : coldman ? Hex(0x34363C) : Hex(0x25305E),
                (coldman ? ColdmanTies : JkTies)[seed / 11 % 4],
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

        private void Dress(
            Color skin, Color hair, int hairStyle, Color shirt, Color sleeve, Color pants, Color tieColor, Color coat,
            bool wearsTie, bool wearsJacket, bool wearsVest)
        {
            EnsureReady();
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

        /// <summary>Sitting on a seat of the given height, hands resting on the thighs.</summary>
        public void PoseSeated(float seatHeight, float breath)
        {
            EnsureReady();
            float drop = _hipRestL.y - 0.06f - seatHeight;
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
