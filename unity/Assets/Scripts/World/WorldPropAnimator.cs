using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Lightweight zero-allocation procedural visual animator for office world props:
    /// - <see cref="PropAnimMode.ServerRackLedPulse"/>: pulses emissive green/amber LEDs via MaterialPropertyBlock
    /// - <see cref="PropAnimMode.PrinterVibrate"/>: gentle mechanical rattle when PrinterInteractable is jammed or recently used
    /// - <see cref="PropAnimMode.CoffeeSteam"/>: animates 3 tiny soft white rising/fading steam cubes above coffee machines
    /// - <see cref="PropAnimMode.ElevatorPulse"/>: subtle glowing floor indicator pulse on Lobby Elevators
    /// </summary>
    public class WorldPropAnimator : MonoBehaviour
    {
        public enum PropAnimMode
        {
            ServerRackLedPulse,
            PrinterVibrate,
            CoffeeSteam,
            ElevatorPulse
        }

        private static readonly int BaseColorPropertyId = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColorPropertyId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorPropertyId = Shader.PropertyToID("_EmissionColor");

        private const int SteamCubeCount = 3;
        private const float DefaultRecentUseDuration = 1.8f;

        [Header("Animation Mode")]
        [SerializeField] public PropAnimMode mode = PropAnimMode.ServerRackLedPulse;

        [Header("Optional Tuning")]
        [SerializeField] private Vector3 steamOriginLocalOffset = new Vector3(0f, 0.55f, 0f);
        [SerializeField] private float printerVibrateAmplitude = 0.008f;
        [SerializeField] private float printerVibrateRollDegrees = 0.85f;

        private MaterialPropertyBlock _propertyBlock;
        private float _phaseOffset;

        // ServerRackLedPulse / ElevatorPulse state
        private Renderer[] _emissiveRenderers;

        // PrinterVibrate state
        private PrinterInteractable _printer;
        private Vector3 _restLocalPos;
        private Quaternion _restLocalRot;
        private float _manualUseUntilTime = -1f;
        private bool _wasVibrating;

        // CoffeeSteam state
        private Transform[] _steamCubes;
        private Renderer[] _steamRenderers;
        private Material _steamMaterial;

        private void Awake()
        {
            _phaseOffset = Random.Range(0f, 100f);
            _propertyBlock = new MaterialPropertyBlock();
            _restLocalPos = transform.localPosition;
            _restLocalRot = transform.localRotation;

            switch (mode)
            {
                case PropAnimMode.ServerRackLedPulse:
                    CacheEmissiveRenderers(new[] { "led", "light", "status", "indicator", "blink" });
                    break;
                case PropAnimMode.PrinterVibrate:
                    _printer = GetComponent<PrinterInteractable>() ?? GetComponentInParent<PrinterInteractable>() ?? GetComponentInChildren<PrinterInteractable>();
                    break;
                case PropAnimMode.CoffeeSteam:
                    CreateSteamCubes();
                    break;
                case PropAnimMode.ElevatorPulse:
                    CacheEmissiveRenderers(new[] { "indicator", "floor", "display", "led", "light", "button", "sign" });
                    break;
            }
        }

        private void OnDestroy()
        {
            if (_steamMaterial != null)
            {
                Destroy(_steamMaterial);
                _steamMaterial = null;
            }
        }

        private void OnDisable()
        {
            if (mode == PropAnimMode.PrinterVibrate && _wasVibrating)
            {
                transform.localPosition = _restLocalPos;
                transform.localRotation = _restLocalRot;
                _wasVibrating = false;
            }
        }

        /// <summary>
        /// Triggers a temporary mechanical vibration burst on a printer prop (e.g. after printing).
        /// </summary>
        public void TriggerRecentUse(float duration = DefaultRecentUseDuration)
        {
            _manualUseUntilTime = Mathf.Max(_manualUseUntilTime, Time.time + Mathf.Max(0.1f, duration));
        }

        private void Update()
        {
            // Unity drops this when scripts reload during Play Mode, which made the steam throw every frame.
            _propertyBlock ??= new MaterialPropertyBlock();

            float t = Time.time + _phaseOffset;

            switch (mode)
            {
                case PropAnimMode.ServerRackLedPulse:
                    UpdateServerRackLedPulse(t);
                    break;
                case PropAnimMode.PrinterVibrate:
                    UpdatePrinterVibrate(t);
                    break;
                case PropAnimMode.CoffeeSteam:
                    UpdateCoffeeSteam(t);
                    break;
                case PropAnimMode.ElevatorPulse:
                    UpdateElevatorPulse(t);
                    break;
            }
        }

        // ------------------------------------------------------------------
        // Mode 1: ServerRackLedPulse
        // ------------------------------------------------------------------

        private void UpdateServerRackLedPulse(float t)
        {
            if (_emissiveRenderers == null || _emissiveRenderers.Length == 0)
            {
                return;
            }

            for (int i = 0; i < _emissiveRenderers.Length; i++)
            {
                Renderer rend = _emissiveRenderers[i];
                if (rend == null)
                {
                    continue;
                }

                // Alternate green and amber server telemetry blinkers with staggered frequencies.
                bool isAmber = (i % 3) == 2;
                float speed = isAmber ? 5.2f : (3.4f + (i % 4) * 0.85f);
                float wave = 0.5f + 0.5f * Mathf.Sin(t * speed + i * 1.73f);
                float intensity = Mathf.Lerp(0.35f, 2.4f, wave * wave);

                Color baseColor = isAmber
                    ? new Color(1.0f, 0.66f, 0.14f, 1f)
                    : new Color(0.16f, 0.94f, 0.42f, 1f);

                rend.GetPropertyBlock(_propertyBlock);
                _propertyBlock.SetColor(BaseColorPropertyId, baseColor);
                _propertyBlock.SetColor(LegacyColorPropertyId, baseColor);
                _propertyBlock.SetColor(EmissionColorPropertyId, baseColor * intensity);
                rend.SetPropertyBlock(_propertyBlock);
            }
        }

        // ------------------------------------------------------------------
        // Mode 2: PrinterVibrate
        // ------------------------------------------------------------------

        private void UpdatePrinterVibrate(float t)
        {
            bool isJammed = _printer != null && _printer.isJammed;
            bool recentlyUsed = Time.time < _manualUseUntilTime
                || (_printer != null && (Time.time - _printer.LastUsedTime) < DefaultRecentUseDuration);

            if (!isJammed && !recentlyUsed)
            {
                if (_wasVibrating)
                {
                    transform.localPosition = _restLocalPos;
                    transform.localRotation = _restLocalRot;
                    _wasVibrating = false;
                }
                return;
            }

            _wasVibrating = true;

            // Jammed printers rattle slightly harder and more erratically than normal printing whirs.
            float strength = isJammed ? 1.0f : 0.65f;
            float amp = printerVibrateAmplitude * strength;

            float jitterX = Mathf.Sin(t * 47f) * amp;
            float jitterY = Mathf.Abs(Mathf.Cos(t * 61f)) * amp * 0.5f;
            float jitterZ = Mathf.Sin(t * 53f + 1.1f) * amp * 0.7f;
            float roll = Mathf.Sin(t * 43f) * printerVibrateRollDegrees * strength;

            transform.localPosition = _restLocalPos + new Vector3(jitterX, jitterY, jitterZ);
            transform.localRotation = _restLocalRot * Quaternion.Euler(0f, 0f, roll);
        }

        // ------------------------------------------------------------------
        // Mode 3: CoffeeSteam
        // ------------------------------------------------------------------

        private void CreateSteamCubes()
        {
            _steamCubes = new Transform[SteamCubeCount];
            _steamRenderers = new Renderer[SteamCubeCount];

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard");

            if (shader != null)
            {
                _steamMaterial = new Material(shader);
                // Configure transparent blending for URP Unlit / Lit.
                _steamMaterial.SetFloat("_Surface", 1f);
                _steamMaterial.SetFloat("_Blend", 0f);
                _steamMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                _steamMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                _steamMaterial.SetInt("_ZWrite", 0);
                _steamMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                _steamMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }

            for (int i = 0; i < SteamCubeCount; i++)
            {
                GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.name = $"CoffeeSteamPuff_{i}";
                cube.transform.SetParent(transform, false);
                cube.transform.localPosition = steamOriginLocalOffset;
                cube.transform.localScale = Vector3.one * 0.05f;

                if (cube.TryGetComponent(out Collider col))
                {
                    Destroy(col);
                }

                if (cube.TryGetComponent(out Renderer rend))
                {
                    rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    rend.receiveShadows = false;
                    if (_steamMaterial != null)
                    {
                        rend.sharedMaterial = _steamMaterial;
                    }
                    _steamRenderers[i] = rend;
                }

                _steamCubes[i] = cube.transform;
            }
        }

        private void UpdateCoffeeSteam(float t)
        {
            if (_steamCubes == null || _steamRenderers == null)
            {
                return;
            }

            const float cycleSeconds = 2.4f;
            const float riseHeight = 0.42f;

            for (int i = 0; i < _steamCubes.Length; i++)
            {
                Transform cube = _steamCubes[i];
                if (cube == null)
                {
                    continue;
                }

                float phase = Mathf.Repeat((t / cycleSeconds) + (i / (float)SteamCubeCount), 1f);
                float driftX = Mathf.Sin(t * 2.1f + i * 2.1f) * 0.045f * phase;
                float driftZ = Mathf.Cos(t * 1.7f + i * 1.6f) * 0.045f * phase;
                float y = phase * riseHeight;

                cube.localPosition = steamOriginLocalOffset + new Vector3(driftX, y, driftZ);

                // Grow gently as it rises, then shrink slightly at the top.
                float scale = Mathf.Lerp(0.035f, 0.085f, Mathf.Sin(phase * Mathf.PI));
                cube.localScale = new Vector3(scale, scale, scale);
                cube.localRotation = Quaternion.Euler(phase * 45f, t * 28f + i * 60f, phase * 30f);

                Renderer rend = _steamRenderers[i];
                if (rend != null)
                {
                    // Smooth fade in & fade out soft white steam.
                    float alpha = Mathf.Sin(phase * Mathf.PI) * 0.42f;
                    Color steamColor = new Color(0.96f, 0.97f, 1.0f, alpha);
                    _propertyBlock.Clear();
                    _propertyBlock.SetColor(BaseColorPropertyId, steamColor);
                    _propertyBlock.SetColor(LegacyColorPropertyId, steamColor);
                    rend.SetPropertyBlock(_propertyBlock);
                }
            }
        }

        // ------------------------------------------------------------------
        // Mode 4: ElevatorPulse
        // ------------------------------------------------------------------

        private void UpdateElevatorPulse(float t)
        {
            if (_emissiveRenderers == null || _emissiveRenderers.Length == 0)
            {
                return;
            }

            float wave = 0.5f + 0.5f * Mathf.Sin(t * 2.2f);
            float intensity = Mathf.Lerp(0.55f, 1.95f, wave);
            Color indicatorColor = new Color(0.98f, 0.80f, 0.34f, 1f);

            for (int i = 0; i < _emissiveRenderers.Length; i++)
            {
                Renderer rend = _emissiveRenderers[i];
                if (rend == null)
                {
                    continue;
                }

                rend.GetPropertyBlock(_propertyBlock);
                _propertyBlock.SetColor(BaseColorPropertyId, indicatorColor);
                _propertyBlock.SetColor(LegacyColorPropertyId, indicatorColor);
                _propertyBlock.SetColor(EmissionColorPropertyId, indicatorColor * intensity);
                rend.SetPropertyBlock(_propertyBlock);
            }
        }

        // ------------------------------------------------------------------
        // Helpers
        // ------------------------------------------------------------------

        private void CacheEmissiveRenderers(string[] preferredKeywords)
        {
            Renderer[] allRenderers = GetComponentsInChildren<Renderer>(true);
            if (allRenderers == null || allRenderers.Length == 0)
            {
                _emissiveRenderers = System.Array.Empty<Renderer>();
                return;
            }

            int matchCount = 0;
            for (int i = 0; i < allRenderers.Length; i++)
            {
                if (NameMatchesAny(allRenderers[i].name, preferredKeywords))
                {
                    matchCount++;
                }
            }

            if (matchCount > 0)
            {
                _emissiveRenderers = new Renderer[matchCount];
                int idx = 0;
                for (int i = 0; i < allRenderers.Length; i++)
                {
                    if (NameMatchesAny(allRenderers[i].name, preferredKeywords))
                    {
                        _emissiveRenderers[idx++] = allRenderers[i];
                    }
                }
                return;
            }

            // Fallback: use own renderer if present, otherwise all child renderers.
            if (TryGetComponent(out Renderer ownRenderer))
            {
                _emissiveRenderers = new[] { ownRenderer };
            }
            else
            {
                _emissiveRenderers = allRenderers;
            }
        }

        private static bool NameMatchesAny(string objectName, string[] keywords)
        {
            if (string.IsNullOrEmpty(objectName) || keywords == null)
            {
                return false;
            }

            for (int i = 0; i < keywords.Length; i++)
            {
                if (objectName.IndexOf(keywords[i], System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
