using System.Collections.Generic;
using UnityEngine;

namespace RivalFirms
{
    public enum MonitorKind
    {
        Desk = 0,
        BossDesk = 1,
        ITTerminal = 2,
        SecurityCameras = 3
    }

    /// <summary>
    /// The glass of a real computer monitor in the office. Shows the live desktop drawn by the terminal UIs:
    /// a shared idle desktop while nobody is using it, or the local player's own session while they sit here.
    /// Each screen is a Unity Quad whose +X is the viewer's right and whose -Z faces the viewer.
    /// </summary>
    public class MonitorScreen : MonoBehaviour
    {
        private static readonly int DepthTestId = Shader.PropertyToID("_ZTest");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly List<MonitorScreen> ActiveScreens = new List<MonitorScreen>();

        [SerializeField] public FirmId ownerFirm = FirmId.FirmA;
        [SerializeField] public MonitorKind kind = MonitorKind.Desk;
        [Tooltip("The screen the player actually uses.")]
        [SerializeField] public Renderer mainScreen;
        [Tooltip("Extra monitors on the same desk. They show market charts.")]
        [SerializeField] public Renderer[] sideScreens = new Renderer[0];

        [System.NonSerialized] public DeskTerminalInteractable desk;

        private MaterialPropertyBlock _block;
        private Texture _shownMain;
        private Texture _shownSide;
        private RenderTexture _liveTexture;
        private Material _inUseMaterial;
        private Material _normalMaterial;

        public static IReadOnlyList<MonitorScreen> Active => ActiveScreens;

        public Vector2 WorldSize
        {
            get
            {
                Vector3 s = mainScreen.transform.lossyScale;
                return new Vector2(Mathf.Abs(s.x), Mathf.Abs(s.y));
            }
        }

        public float Aspect
        {
            get
            {
                Vector2 size = WorldSize;
                return size.y > 0.0001f ? size.x / size.y : 1.3f;
            }
        }

        private void OnEnable()
        {
            ActiveScreens.Add(this);
            MonitorFeeds.EnsureExists();
        }

        private void OnDisable()
        {
            ActiveScreens.Remove(this);
        }

        /// <summary>Shows the local player's own session on this screen. Pass null to go back to the idle desktop.</summary>
        public void SetLiveTexture(RenderTexture texture)
        {
            _liveTexture = texture;
            SetDrawnOnTop(texture != null);
        }

        /// <summary>While in use, nothing modelled through the panel (such as a monitor arm) may cover the screen.</summary>
        private void SetDrawnOnTop(bool onTop)
        {
            if (mainScreen == null)
            {
                return;
            }

            if (_normalMaterial == null)
            {
                _normalMaterial = mainScreen.sharedMaterial;
            }

            if (onTop && _inUseMaterial == null && _normalMaterial != null)
            {
                _inUseMaterial = new Material(_normalMaterial)
                {
                    renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest
                };
                _inUseMaterial.SetFloat(DepthTestId, (float)UnityEngine.Rendering.CompareFunction.Always);
            }

            mainScreen.sharedMaterial = onTop ? _inUseMaterial : _normalMaterial;
        }

        private void OnDestroy()
        {
            if (_inUseMaterial != null)
            {
                Destroy(_inUseMaterial);
            }
        }

        private void LateUpdate()
        {
            bool powerCut = FirmSystemsManager.Instance != null && FirmSystemsManager.Instance.IsPowerCut(ownerFirm);
            bool broken = desk != null && desk.trouble != DeskTrouble.None;
            Texture main = powerCut ? Texture2D.blackTexture
                : broken ? MonitorFeeds.TroubleTexture(desk.trouble)
                : (_liveTexture != null ? _liveTexture : MonitorFeeds.GetIdleTexture(kind, ownerFirm));
            Show(mainScreen, main, ref _shownMain);

            Texture side = powerCut ? Texture2D.blackTexture
                : (kind == MonitorKind.SecurityCameras ? MonitorFeeds.GetIdleTexture(kind, ownerFirm) : MonitorFeeds.ChartTexture);
            if (side == _shownSide)
            {
                return;
            }

            Texture previous = _shownSide;
            for (int i = 0; i < sideScreens.Length; i++)
            {
                Texture shown = previous;
                Show(sideScreens[i], side, ref shown);
            }

            _shownSide = side;
        }

        private void Show(Renderer target, Texture texture, ref Texture current)
        {
            // Switched off until the first frame has been drawn.
            if (texture == null)
            {
                texture = Texture2D.blackTexture;
            }

            if (target == null || texture == current)
            {
                return;
            }

            _block ??= new MaterialPropertyBlock();
            _block.SetTexture(BaseMapId, texture);
            target.SetPropertyBlock(_block);
            current = texture;
        }

        /// <summary>Camera pose that looks straight at the screen with a little of the bezel still visible.</summary>
        public void GetViewPose(float verticalFov, float cameraAspect, out Vector3 position, out Quaternion rotation)
        {
            Transform screen = mainScreen.transform;
            Vector2 size = WorldSize;
            float tan = Mathf.Tan(verticalFov * 0.5f * Mathf.Deg2Rad);
            float distance = Mathf.Max(size.y / 0.84f / (2f * tan), size.x / 0.92f / (2f * tan * cameraAspect));
            rotation = Quaternion.LookRotation(screen.forward, screen.up);
            position = screen.position - screen.forward * distance;
        }

        /// <summary>Converts a ray from the camera into a 0-1 position on the glass (origin bottom-left).</summary>
        public bool TryGetScreenPoint(Ray ray, out Vector2 uv)
        {
            uv = default;
            Transform screen = mainScreen.transform;
            Plane plane = new Plane(-screen.forward, screen.position);
            if (!plane.Raycast(ray, out float distance))
            {
                return false;
            }

            Vector3 local = screen.InverseTransformPoint(ray.GetPoint(distance));
            uv = new Vector2(local.x + 0.5f, local.y + 0.5f);
            return uv.x >= 0f && uv.x <= 1f && uv.y >= 0f && uv.y <= 1f;
        }
    }
}
