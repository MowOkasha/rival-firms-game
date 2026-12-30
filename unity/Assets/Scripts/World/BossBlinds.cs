using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Networked glass-office privacy blinds for each Firm's Boss office.
    /// Smoothly toggles blind mesh scale/opacity and exposes BlocksVoice for Vivox muffling.
    /// </summary>
    public class BossBlinds : NetworkBehaviour, IInteractable
    {
        private static readonly int BaseColorPropertyId = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColorPropertyId = Shader.PropertyToID("_Color");

        [Header("Networked State")]
        [SyncVar(hook = nameof(OnBlindsStateChanged))]
        public bool blindsClosed;

        [Header("Visual Setup")]
        [SerializeField] private Transform blindsMeshTransform;
        [SerializeField] private Renderer[] blindsRenderers;
        [SerializeField] private bool animateScaleY = true;
        [SerializeField] private float openScaleY = 0.06f;
        [SerializeField] private float closedScaleY = 1.0f;
        [SerializeField] private bool animateOpacity = true;
        [SerializeField] private Color closedColor = new Color(0.18f, 0.20f, 0.24f, 0.96f);
        [SerializeField] private Color openColor = new Color(0.75f, 0.85f, 0.95f, 0.15f);
        [SerializeField] private float transitionSpeed = 10f;

        private MaterialPropertyBlock _propertyBlock;
        private float _currentBlend;
        private Vector3 _baseLocalScale = Vector3.one;
        private bool _cachedScale;

        /// <summary>
        /// True when the blinds are closed and should muffle/occlude Vivox 3D voice.
        /// </summary>
        public bool BlocksVoice => blindsClosed;

        private void Awake()
        {
            _propertyBlock = new MaterialPropertyBlock();

            if (blindsMeshTransform == null)
            {
                blindsMeshTransform = transform;
            }

            if (blindsRenderers == null || blindsRenderers.Length == 0)
            {
                blindsRenderers = GetComponentsInChildren<Renderer>(true);
            }

            CacheBaseScale();
        }

        private void Start()
        {
            _currentBlend = blindsClosed ? 1f : 0f;
            ApplyVisualBlend(_currentBlend);
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            CacheBaseScale();
            _currentBlend = blindsClosed ? 1f : 0f;
            ApplyVisualBlend(_currentBlend);
        }

        private void Update()
        {
            float target = blindsClosed ? 1f : 0f;
            if (Mathf.Approximately(_currentBlend, target))
            {
                return;
            }

            float t = 1f - Mathf.Exp(-transitionSpeed * Time.deltaTime);
            _currentBlend = Mathf.Lerp(_currentBlend, target, t);
            if (Mathf.Abs(_currentBlend - target) < 0.002f)
            {
                _currentBlend = target;
            }

            ApplyVisualBlend(_currentBlend);
        }

        public bool CanInteract(NetworkedPlayerController interactor)
        {
            return interactor != null;
        }

        public string GetInteractionPrompt(NetworkedPlayerController interactor)
        {
            return blindsClosed ? "Open Blinds" : "Close Blinds";
        }

        [Server]
        public void ServerInteract(NetworkedPlayerController interactor)
        {
            blindsClosed = !blindsClosed;
        }

        private void CacheBaseScale()
        {
            if (_cachedScale || blindsMeshTransform == null)
            {
                return;
            }

            _baseLocalScale = blindsMeshTransform.localScale;
            _cachedScale = true;
        }

        private void OnBlindsStateChanged(bool oldValue, bool newValue)
        {
            // Smooth interpolation runs in Update().
        }

        private void ApplyVisualBlend(float blend)
        {
            if (animateScaleY && blindsMeshTransform != null)
            {
                Vector3 scale = _baseLocalScale;
                scale.y = _baseLocalScale.y * Mathf.Lerp(openScaleY, closedScaleY, blend);
                blindsMeshTransform.localScale = scale;
            }

            if (animateOpacity && blindsRenderers != null && blindsRenderers.Length > 0)
            {
                if (_propertyBlock == null)
                {
                    _propertyBlock = new MaterialPropertyBlock();
                }

                Color blendedColor = Color.Lerp(openColor, closedColor, blend);
                for (int i = 0; i < blindsRenderers.Length; i++)
                {
                    Renderer r = blindsRenderers[i];
                    if (r == null)
                    {
                        continue;
                    }

                    r.GetPropertyBlock(_propertyBlock);
                    _propertyBlock.SetColor(BaseColorPropertyId, blendedColor);
                    _propertyBlock.SetColor(LegacyColorPropertyId, blendedColor);
                    r.SetPropertyBlock(_propertyBlock);
                }
            }
        }
    }
}
