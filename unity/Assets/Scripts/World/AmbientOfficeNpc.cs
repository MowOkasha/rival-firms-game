using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Animated ambient office / café / lobby NPC with procedural stylized low-poly articulation,
    /// distinct looping activity animations, and a depth-tested billboard nameplate reading
    /// "<see cref="npcName"/> (npc)". Zero colliders are placed on animated limbs or props.
    /// </summary>
    public class AmbientOfficeNpc : MonoBehaviour
    {
        public enum NpcActivity
        {
            ScrollingPhone = 0,
            DrinkingCoffee = 1,
            Chatting = 2,
            ReceptionIdle = 3
        }

        private static readonly int BaseColorPropertyId = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColorPropertyId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorPropertyId = Shader.PropertyToID("_EmissionColor");

        private const float ReceptionGlanceRange = 6.5f;

        [Header("NPC Identity & Activity")]
        [SerializeField] public string npcName = "Chadwick";
        [SerializeField] public NpcActivity activity = NpcActivity.ScrollingPhone;
        [SerializeField] public Color outfitColor = new Color(0.25f, 0.35f, 0.50f, 1f);
        [SerializeField] public bool isSeated;


        private CharacterVisual _body;
        private WorldNameTag _nameTag;
        private Transform _torso;
        private Transform _head;
        private Transform _leftArm;
        private Transform _rightArm;
        private Transform _phoneProp;
        private Transform _coffeeMugProp;

        private Vector3 _torsoRestPos;
        private Quaternion _torsoRestRot;
        private Vector3 _headRestPos;
        private Quaternion _headRestRot;
        private Quaternion _leftArmRestRot;
        private Quaternion _rightArmRestRot;

        private Material _sharedBodyMaterial;
        private Material _phoneScreenMaterial;
        private MaterialPropertyBlock _propertyBlock;

        private float _phaseOffset;

        private void Awake()
        {
            _phaseOffset = Random.Range(0f, 100f);
            _propertyBlock = new MaterialPropertyBlock();

            _sharedBodyMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            _sharedBodyMaterial.SetFloat("_Smoothness", 0.2f);

            BuildOrBindRig();
            CacheRestPoses();
            _nameTag = WorldNameTag.Create(transform, isSeated ? 1.74f : 2.10f, 0.72f, 9f);
            _nameTag.Set($"{npcName} (npc)", new Color(0.86f, 0.84f, 0.78f, 1f));
        }

        private SpeechBubble _bubble;

        /// <summary>Says something over their head, on this computer only.</summary>
        public void Say(string line)
        {
            if (_bubble == null)
            {
                _bubble = SpeechBubble.Create(transform);
                _bubble.SetHeight(isSeated ? 2.0f : 2.4f);
            }

            _bubble.Show(line, 3.2f + line.Length * 0.06f);
        }

        private void OnDestroy()
        {
            if (_sharedBodyMaterial != null)
            {
                Destroy(_sharedBodyMaterial);
                _sharedBodyMaterial = null;
            }

            if (_phoneScreenMaterial != null)
            {
                Destroy(_phoneScreenMaterial);
                _phoneScreenMaterial = null;
            }
        }

        private void Update()
        {
            float t = Time.time + _phaseOffset;

            switch (activity)
            {
                case NpcActivity.ScrollingPhone:
                    AnimateScrollingPhone(t);
                    break;
                case NpcActivity.DrinkingCoffee:
                    AnimateDrinkingCoffee(t);
                    break;
                case NpcActivity.Chatting:
                    AnimateChatting(t);
                    break;
                case NpcActivity.ReceptionIdle:
                    AnimateReceptionIdle(t);
                    break;
            }
        }

        // ------------------------------------------------------------------
        // Procedural Animations (zero per-frame allocations)
        // ------------------------------------------------------------------

        private void AnimateScrollingPhone(float t)
        {
            float breath = Mathf.Sin(t * 2.1f);

            if (_torso != null)
            {
                _torso.localPosition = _torsoRestPos + new Vector3(0f, breath * 0.012f, 0f);
                _torso.localRotation = _torsoRestRot * Quaternion.Euler(4f + breath * 1.1f, 0f, Mathf.Sin(t * 0.7f) * 1.5f);
            }

            if (_head != null)
            {
                // Occasional amused nod every ~5.5 seconds.
                float cycle = Mathf.Repeat(t * 0.18f, 1f);
                float amusedNod = 0f;
                if (cycle > 0.76f && cycle < 0.94f)
                {
                    float u = (cycle - 0.76f) / 0.18f;
                    amusedNod = Mathf.Sin(u * Mathf.PI * 3f) * 6.5f * Mathf.Sin(u * Mathf.PI);
                }

                float tiltDown = 30f + Mathf.Sin(t * 1.3f) * 2.2f + amusedNod;
                float slightYaw = Mathf.Sin(t * 0.55f) * 4.5f;
                _head.localRotation = _headRestRot * Quaternion.Euler(tiltDown, slightYaw, Mathf.Sin(t * 0.8f) * 2f);
            }

            if (_leftArm != null)
            {
                // Left hand holds glowing smartphone up in front of chest.
                float phoneBob = Mathf.Sin(t * 2.1f) * 1.8f;
                _leftArm.localRotation = _leftArmRestRot * Quaternion.Euler(-62f + phoneBob, 24f, -14f);
            }

            if (_rightArm != null)
            {
                // Right hand taps & scrolls rhythmically in bursts.
                float burst = Mathf.Clamp01(Mathf.Sin(t * 1.4f) * 1.6f + 0.35f);
                float tap = Mathf.Sin(t * 11.5f) * 5.5f * burst;
                float swipe = Mathf.Sin(t * 3.8f) * 3.5f;
                _rightArm.localRotation = _rightArmRestRot * Quaternion.Euler(-58f + tap, -28f + swipe, 12f);
            }
        }

        private void AnimateDrinkingCoffee(float t)
        {
            float breath = Mathf.Sin(t * 1.9f);

            // 7.5s sip cycle: [0..0.46] idle hold, [0.46..0.60] raise mug, [0.60..0.76] pause & sip, [0.76..0.90] lower, [0.90..1.0] rest.
            float cycle = Mathf.Repeat(t / 7.5f, 1f);
            float sipBlend;
            if (cycle < 0.46f)
            {
                sipBlend = 0f;
            }
            else if (cycle < 0.60f)
            {
                sipBlend = SmoothStep01((cycle - 0.46f) / 0.14f);
            }
            else if (cycle < 0.76f)
            {
                sipBlend = 1f;
            }
            else if (cycle < 0.90f)
            {
                sipBlend = 1f - SmoothStep01((cycle - 0.76f) / 0.14f);
            }
            else
            {
                sipBlend = 0f;
            }

            if (_torso != null)
            {
                _torso.localPosition = _torsoRestPos + new Vector3(0f, breath * 0.014f, 0f);
                float leanBack = -sipBlend * 4.5f;
                _torso.localRotation = _torsoRestRot * Quaternion.Euler(leanBack + breath * 0.9f, 0f, Mathf.Sin(t * 0.5f) * 1.6f);
            }

            if (_head != null)
            {
                // Casual glance around the café when not sipping, slight tilt back while sipping.
                float glanceYaw = Mathf.Sin(t * 0.48f) * 18f * (1f - sipBlend * 0.85f);
                float glancePitch = Mathf.Sin(t * 0.9f) * 3.5f * (1f - sipBlend) - sipBlend * 11f;
                _head.localRotation = _headRestRot * Quaternion.Euler(glancePitch, glanceYaw, Mathf.Sin(t * 0.35f) * 2.5f);
            }

            if (_leftArm != null)
            {
                float restPitch = isSeated ? -36f : -12f;
                _leftArm.localRotation = _leftArmRestRot * Quaternion.Euler(restPitch + breath * 1.8f, 8f, -6f);
            }

            if (_rightArm != null)
            {
                float idlePitch = isSeated ? -42f : -26f;
                float sipPitch = -104f;
                float pitch = Mathf.Lerp(idlePitch, sipPitch, sipBlend) + breath * 1.4f;
                float yaw = Mathf.Lerp(-8f, -26f, sipBlend);
                float roll = Mathf.Lerp(6f, 18f, sipBlend);
                _rightArm.localRotation = _rightArmRestRot * Quaternion.Euler(pitch, yaw, roll);
            }
        }

        private void AnimateChatting(float t)
        {
            float breath = Mathf.Sin(t * 2.3f);
            float emphasis = Mathf.Sin(t * 2.9f);
            float counterEmphasis = Mathf.Cos(t * 2.1f);

            if (_torso != null)
            {
                _torso.localPosition = _torsoRestPos + new Vector3(0f, Mathf.Abs(breath) * 0.016f, 0f);
                float leanForward = 5f + Mathf.Sin(t * 1.35f) * 3.5f;
                float twistYaw = Mathf.Sin(t * 0.95f) * 7.5f;
                float swayRoll = Mathf.Sin(t * 1.6f) * 3.0f;
                _torso.localRotation = _torsoRestRot * Quaternion.Euler(leanForward, twistYaw, swayRoll);
            }

            if (_head != null)
            {
                // Rhythmic nods and turns toward conversation partner.
                float nod = Mathf.Sin(t * 4.2f) * 7.5f + Mathf.Sin(t * 1.7f) * 3.5f;
                float turn = Mathf.Sin(t * 0.85f) * 14f;
                float tilt = Mathf.Cos(t * 1.4f) * 4.5f;
                _head.localRotation = _headRestRot * Quaternion.Euler(nod, turn, tilt);
            }

            if (_leftArm != null)
            {
                float leftPitch = -38f + emphasis * 22f;
                float leftYaw = 14f + counterEmphasis * 10f;
                float leftRoll = -14f - Mathf.Max(0f, emphasis) * 12f;
                _leftArm.localRotation = _leftArmRestRot * Quaternion.Euler(leftPitch, leftYaw, leftRoll);
            }

            if (_rightArm != null)
            {
                float rightPitch = -40f - emphasis * 20f + Mathf.Sin(t * 4.6f) * 6f;
                float rightYaw = -14f - counterEmphasis * 10f;
                float rightRoll = 14f + Mathf.Max(0f, -emphasis) * 12f;
                _rightArm.localRotation = _rightArmRestRot * Quaternion.Euler(rightPitch, rightYaw, rightRoll);
            }
        }

        private void AnimateReceptionIdle(float t)
        {
            float breath = Mathf.Sin(t * 1.85f);

            if (_torso != null)
            {
                _torso.localPosition = _torsoRestPos + new Vector3(0f, breath * 0.013f, 0f);
                _torso.localRotation = _torsoRestRot * Quaternion.Euler(2.5f + breath * 1.0f, 0f, 0f);
            }

            // Typing bursts on reception desk keyboard.
            float typingActive = Mathf.Clamp01(Mathf.Sin(t * 0.9f) * 1.8f + 0.4f);
            if (_leftArm != null)
            {
                float leftTap = Mathf.Sin(t * 14f) * 4.2f * typingActive;
                _leftArm.localRotation = _leftArmRestRot * Quaternion.Euler(-52f + leftTap, 12f, -6f);
            }

            if (_rightArm != null)
            {
                float rightTap = Mathf.Sin(t * 14f + 2.4f) * 4.2f * typingActive;
                _rightArm.localRotation = _rightArmRestRot * Quaternion.Euler(-52f + rightTap, -12f, 6f);
            }

            if (_head != null)
            {
                Quaternion targetHeadLocalRot = _headRestRot * Quaternion.Euler(
                    8f + Mathf.Sin(t * 1.1f) * 3f,
                    Mathf.Sin(t * 0.55f) * 10f,
                    0f);

                // Glance smoothly toward nearby player if within reception desk range.
                NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
                if (local != null)
                {
                    Vector3 toPlayer = local.HeadTransform.position - _head.position;
                    if (toPlayer.sqrMagnitude <= ReceptionGlanceRange * ReceptionGlanceRange && toPlayer.sqrMagnitude > 0.01f)
                    {
                        Vector3 localDir = transform.InverseTransformDirection(toPlayer.normalized);
                        if (localDir.z > -0.2f)
                        {
                            float lookYaw = Mathf.Clamp(Mathf.Atan2(localDir.x, Mathf.Max(0.1f, localDir.z)) * Mathf.Rad2Deg, -45f, 45f);
                            float lookPitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(localDir.y, -0.7f, 0.7f)) * Mathf.Rad2Deg, -18f, 22f);
                            targetHeadLocalRot = _headRestRot * Quaternion.Euler(lookPitch, lookYaw, 0f);
                        }
                    }
                }

                float headLerp = 1f - Mathf.Exp(-6.5f * Time.deltaTime);
                _head.localRotation = Quaternion.Slerp(_head.localRotation, targetHeadLocalRot, headLerp);
            }
        }

        // ------------------------------------------------------------------
        // Procedural Low-Poly Rig Construction
        // ------------------------------------------------------------------

        private void BuildOrBindRig()
        {
            _body = CharacterVisual.Spawn(transform);
            if (_body == null)
            {
                return;
            }

            _body.ApplyNpcLook(npcName, outfitColor);
            if (isSeated)
            {
                _body.PoseSeated(0.47f, 0f);
            }
            else
            {
                _body.PoseStanding(0f, 0f, 0f);
            }

            _torso = _body.torso;
            _head = _body.head;
            _leftArm = _body.armUpperL;
            _rightArm = _body.armUpperR;

            // The activity animations below swing the shoulders, so start them from a straight arm with a bent elbow.
            _leftArm.localRotation = _rightArm.localRotation = Quaternion.identity;
            float elbow = activity == NpcActivity.ReceptionIdle ? -22f : -48f;
            _body.armLowerL.localRotation = _body.armLowerR.localRotation = Quaternion.Euler(elbow, 0f, 0f);
            EnsureActivityProps();
        }

        private void EnsureActivityProps()
        {
            if (activity == NpcActivity.ScrollingPhone && _phoneProp == null && _body != null)
            {
                GameObject phoneRoot = new GameObject("PhoneProp");
                phoneRoot.transform.SetParent(_body.handL, false);
                phoneRoot.transform.localPosition = new Vector3(0.01f, -0.09f, 0.05f);
                phoneRoot.transform.localRotation = Quaternion.Euler(28f, -15f, 0f);
                _phoneProp = phoneRoot.transform;

                CreatePartPrimitive("PhoneBody", PrimitiveType.Cube, _phoneProp,
                    Vector3.zero, new Vector3(0.09f, 0.16f, 0.016f), new Color(0.10f, 0.11f, 0.14f, 1f));

                GameObject screen = GameObject.CreatePrimitive(PrimitiveType.Cube);
                screen.name = "PhoneScreen";
                screen.transform.SetParent(_phoneProp, false);
                screen.transform.localPosition = new Vector3(0f, 0f, -0.010f);
                screen.transform.localScale = new Vector3(0.076f, 0.138f, 0.004f);
                if (screen.TryGetComponent(out Collider screenCol))
                {
                    Destroy(screenCol);
                }

                Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                if (litShader != null && screen.TryGetComponent(out Renderer screenRenderer))
                {
                    _phoneScreenMaterial = new Material(litShader);
                    Color glowColor = new Color(0.45f, 0.85f, 1.0f, 1f);
                    _phoneScreenMaterial.SetColor(BaseColorPropertyId, glowColor);
                    _phoneScreenMaterial.SetColor(LegacyColorPropertyId, glowColor);
                    _phoneScreenMaterial.EnableKeyword("_EMISSION");
                    _phoneScreenMaterial.SetColor(EmissionColorPropertyId, glowColor * 2.2f);
                    screenRenderer.sharedMaterial = _phoneScreenMaterial;
                }
            }

            if (activity == NpcActivity.DrinkingCoffee && _coffeeMugProp == null && _body != null)
            {
                GameObject mugRoot = new GameObject("CoffeeMugProp");
                mugRoot.transform.SetParent(_body.handR, false);
                mugRoot.transform.localPosition = new Vector3(0f, -0.07f, 0.07f);
                mugRoot.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                _coffeeMugProp = mugRoot.transform;

                CreatePartPrimitive("MugBody", PrimitiveType.Cylinder, _coffeeMugProp,
                    Vector3.zero, new Vector3(0.095f, 0.07f, 0.095f), new Color(0.95f, 0.94f, 0.90f, 1f));
                CreatePartPrimitive("CoffeeTop", PrimitiveType.Cylinder, _coffeeMugProp,
                    new Vector3(0f, 0.064f, 0f), new Vector3(0.082f, 0.008f, 0.082f), new Color(0.22f, 0.12f, 0.06f, 1f));
                CreatePartPrimitive("MugHandle", PrimitiveType.Cube, _coffeeMugProp,
                    new Vector3(0.055f, 0f, 0f), new Vector3(0.03f, 0.075f, 0.02f), new Color(0.95f, 0.94f, 0.90f, 1f));
            }
        }

        private GameObject CreatePartPrimitive(string partName, PrimitiveType type, Transform parent, Vector3 localPos, Vector3 localScale, Color color)
        {
            GameObject obj = GameObject.CreatePrimitive(type);
            obj.name = partName;
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = localPos;
            obj.transform.localRotation = Quaternion.identity;
            obj.transform.localScale = localScale;

            // Zero interfering colliders on procedural NPC parts.
            if (obj.TryGetComponent(out Collider col))
            {
                Destroy(col);
            }

            if (obj.TryGetComponent(out Renderer rend))
            {
                if (_sharedBodyMaterial != null)
                {
                    rend.sharedMaterial = _sharedBodyMaterial;
                }

                _propertyBlock.Clear();
                _propertyBlock.SetColor(BaseColorPropertyId, color);
                _propertyBlock.SetColor(LegacyColorPropertyId, color);
                rend.SetPropertyBlock(_propertyBlock);
            }

            return obj;
        }

        private void CacheRestPoses()
        {
            if (_torso != null)
            {
                _torsoRestPos = _torso.localPosition;
                _torsoRestRot = _torso.localRotation;
            }

            if (_head != null)
            {
                _headRestPos = _head.localPosition;
                _headRestRot = _head.localRotation;
            }

            if (_leftArm != null)
            {
                _leftArmRestRot = _leftArm.localRotation;
            }

            if (_rightArm != null)
            {
                _rightArmRestRot = _rightArm.localRotation;
            }
        }







        // ------------------------------------------------------------------
        // Helpers
        // ------------------------------------------------------------------



        private static float SmoothStep01(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }
    }
}
