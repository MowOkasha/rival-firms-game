using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RivalFirms
{
    /// <summary>
    /// Live CCTV Security Camera Monitor UI (IMGUI) for each firm's Boss Office.
    /// Renders a single active security camera into an on-demand 512x288 RenderTexture
    /// (zero GPU overhead when closed) alongside the firm's Recent ID Badge Swipe Log.
    /// </summary>
    public class SecurityCameraUI : MonoBehaviour
    {
        private const int FeedWidth = 512;
        private const int FeedHeight = 288;

        public static SecurityCameraUI Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        public bool IsOpen { get; private set; }

        private SecurityMonitorInteractable _activeMonitor;
        private int _selectedCameraIndex;
        private Camera _activeCamera;
        private RenderTexture _rt;
        private Vector2 _logScrollPos;
        private bool _pendingClose;
        private MonitorScreen _monitor;
        private RenderTexture _liveTexture;

        // Cached IMGUI styles & textures
        private bool _stylesInitialized;
        private Texture2D _backdropTex;
        private Texture2D _windowBgTex;
        private Texture2D _headerBgTex;
        private Texture2D _panelBgTex;
        private Texture2D _feedBgTex;
        private Texture2D _camBtnActiveTex;
        private Texture2D _camBtnInactiveTex;

        private GUIStyle _windowStyle;
        private GUIStyle _headerStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _sectionStyle;
        private GUIStyle _panelStyle;
        private GUIStyle _logEntryStyle;
        private GUIStyle _metaStyle;
        private GUIStyle _offlineStyle;
        private GUIStyle _recBadgeStyle;
        private GUIStyle _camBtnActiveStyle;
        private GUIStyle _camBtnInactiveStyle;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
        }

        private void OnDestroy()
        {
            DisableActiveCamera();
            DetachMonitor();

            if (_rt != null)
            {
                _rt.Release();
                Destroy(_rt);
                _rt = null;
            }

            if (Instance == this)
            {
                Instance = null;
            }

            DestroyTexture(ref _backdropTex);
            DestroyTexture(ref _windowBgTex);
            DestroyTexture(ref _headerBgTex);
            DestroyTexture(ref _panelBgTex);
            DestroyTexture(ref _feedBgTex);
            DestroyTexture(ref _camBtnActiveTex);
            DestroyTexture(ref _camBtnInactiveTex);
        }

        private void Update()
        {
            if (!IsOpen)
            {
                return;
            }

            if ((!NetworkClient.isConnected && !NetworkServer.active) || _activeMonitor == null)
            {
                Close(relockCursor: false);
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.escapeKey.wasPressedThisFrame)
                {
                    Close(relockCursor: true);
                    return;
                }

                if (keyboard.digit1Key.wasPressedThisFrame) SelectCamera(0);
                else if (keyboard.digit2Key.wasPressedThisFrame) SelectCamera(1);
                else if (keyboard.digit3Key.wasPressedThisFrame) SelectCamera(2);
                else if (keyboard.digit4Key.wasPressedThisFrame) SelectCamera(3);
            }
        }

        public void Open(SecurityMonitorInteractable monitor)
        {
            if (monitor == null)
            {
                return;
            }

            DisableActiveCamera();

            DetachMonitor();
            _activeMonitor = monitor;
            if (monitor.monitorScreen != null && monitor.monitorScreen.mainScreen != null)
            {
                _monitor = monitor.monitorScreen;
                _liveTexture = MonitorGui.CreateTexture(_monitor.Aspect, "LiveSecuritySession");
                _monitor.SetLiveTexture(_liveTexture);
            }
            _selectedCameraIndex = 0;
            _pendingClose = false;
            IsOpen = true;
            NetworkedPlayerController.IsAnyUiModalOpen = true;

            EnsureRenderTexture();
            SelectCamera(0);

            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            if (local != null)
            {
                local.SetCursorLocked(false);
            }
        }

        public void Close(bool relockCursor = true)
        {
            DisableActiveCamera();
            if (_activeMonitor != null)
            {
                _activeMonitor.DisableAllCameras();
            }

            DetachMonitor();
            _activeMonitor = null;
            IsOpen = false;
            _pendingClose = false;
            NetworkedPlayerController.IsAnyUiModalOpen = false;

            if (relockCursor)
            {
                NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
                if (local != null)
                {
                    if (local.IsSeatedLocally)
                    {
                        local.ExitSeatedComputerMode();
                    }
                    else
                    {
                        local.SetCursorLocked(true);
                    }
                }
            }
        }

        public void SelectCamera(int index)
        {
            if (_activeMonitor == null)
            {
                return;
            }

            int camCount = GetCameraSlotCount();
            if (camCount <= 0)
            {
                DisableActiveCamera();
                _selectedCameraIndex = 0;
                return;
            }

            _selectedCameraIndex = Mathf.Clamp(index, 0, camCount - 1);
            DisableActiveCamera();
            _activeMonitor.DisableAllCameras();

            if (_activeMonitor.securityCameras != null
                && _selectedCameraIndex < _activeMonitor.securityCameras.Length)
            {
                Camera cam = _activeMonitor.securityCameras[_selectedCameraIndex];
                if (cam != null)
                {
                    EnsureRenderTexture();
                    cam.targetTexture = _rt;
                    cam.enabled = true;
                    _activeCamera = cam;
                }
            }
        }

        private void DisableActiveCamera()
        {
            if (_activeCamera != null)
            {
                _activeCamera.targetTexture = null;
                _activeCamera.enabled = false;
                _activeCamera = null;
            }
        }

        private void EnsureRenderTexture()
        {
            if (_rt == null)
            {
                _rt = new RenderTexture(FeedWidth, FeedHeight, 16, RenderTextureFormat.ARGB32)
                {
                    name = "SecurityCameraFeedRT"
                };
                _rt.Create();
            }
        }

        private int GetCameraSlotCount()
        {
            if (_activeMonitor == null)
            {
                return 0;
            }

            int cams = _activeMonitor.securityCameras != null ? _activeMonitor.securityCameras.Length : 0;
            int names = _activeMonitor.cameraNames != null ? _activeMonitor.cameraNames.Length : 0;
            return Mathf.Max(cams, names, 4);
        }

        private string GetCameraName(int index)
        {
            if (_activeMonitor != null
                && _activeMonitor.cameraNames != null
                && index >= 0
                && index < _activeMonitor.cameraNames.Length
                && !string.IsNullOrWhiteSpace(_activeMonitor.cameraNames[index]))
            {
                return _activeMonitor.cameraNames[index];
            }

            return $"Camera {index + 1}";
        }

        private void OnGUI()
        {
            if (!IsOpen || _activeMonitor == null)
            {
                return;
            }

            if (Event.current.type == EventType.Layout && _pendingClose)
            {
                Close(relockCursor: true);
                return;
            }

            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
            {
                _pendingClose = true;
                Event.current.Use();
            }

            UiTheme.ApplyDefaultSkinFont();
            EnsureStyles();

            if (_monitor != null && _liveTexture != null)
            {
                if (Event.current.type == EventType.Layout)
                {
                    RenderTexture before = _liveTexture;
                    MonitorGui.EnsureTexture(ref _liveTexture, _monitor.Aspect, "LiveSecuritySession");
                    if (_liveTexture != before)
                    {
                        _monitor.SetLiveTexture(_liveTexture);
                    }
                }

                NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
                Rect glass = MonitorGui.Begin(_liveTexture, _monitor.Aspect, _monitor, local != null ? local.ViewCamera : null);
                DrawWindow(glass);
                MonitorGui.End(_liveTexture);
                return;
            }

            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), _backdropTex);
            float width = Mathf.Clamp(Screen.width * 0.82f, 820f, 1120f);
            float height = Mathf.Clamp(Screen.height * 0.78f, 520f, 700f);
            DrawWindow(new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height));
        }

        private void DetachMonitor()
        {
            if (_monitor != null)
            {
                _monitor.SetLiveTexture(null);
                _monitor = null;
            }

            if (_liveTexture != null)
            {
                _liveTexture.Release();
                Destroy(_liveTexture);
                _liveTexture = null;
            }
        }

        private void DrawWindow(Rect windowRect)
        {
            GUI.Box(windowRect, GUIContent.none, _windowStyle);

            GUILayout.BeginArea(new Rect(windowRect.x + 14f, windowRect.y + 12f, windowRect.width - 28f, windowRect.height - 24f));
            DrawHeader();
            GUILayout.Space(10f);

            GUILayout.BeginHorizontal();
            DrawCameraFeedColumn(windowRect.width - 340f);
            GUILayout.Space(12f);
            DrawBadgeSwipeLogColumn(286f);
            GUILayout.EndHorizontal();

            GUILayout.EndArea();
        }

        private void DrawHeader()
        {
            FirmId firm = _activeMonitor.ownerFirm;
            string firmLabel = firm == FirmId.None ? "CORPORATE" : FirmNames.GetUpper(firm);

            GUILayout.BeginVertical(_headerStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label($"{firmLabel} — BOSS OFFICE SECURITY CAMERA MONITOR", _titleStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Close [ESC]", GUILayout.Width(100f), GUILayout.Height(28f)))
            {
                _pendingClose = true;
            }
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
        }

        private void DrawCameraFeedColumn(float columnWidth)
        {
            FirmId firm = _activeMonitor.ownerFirm;
            bool powerCut = FirmSystemsManager.Instance != null && FirmSystemsManager.Instance.IsPowerCut(firm);

            GUILayout.BeginVertical(_panelStyle, GUILayout.Width(columnWidth), GUILayout.ExpandHeight(true));

            string camName = GetCameraName(_selectedCameraIndex);
            GUILayout.BeginHorizontal();
            GUILayout.Label($"LIVE FEED — CAM {_selectedCameraIndex + 1}: {camName.ToUpperInvariant()}", _sectionStyle);
            GUILayout.FlexibleSpace();
            if (!powerCut && _activeCamera != null)
            {
                GUILayout.Label("● REC", _recBadgeStyle);
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(6f);

            Rect feedRect = GUILayoutUtility.GetRect(columnWidth - 24f, 360f, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            GUI.DrawTexture(feedRect, _feedBgTex);

            if (powerCut)
            {
                GUI.Label(feedRect, "NO SIGNAL — OFFICE POWER CUT\n(Repair Breaker Panel to restore CCTV)", _offlineStyle);
            }
            else if (_activeCamera != null && _rt != null)
            {
                GUI.DrawTexture(feedRect, _rt, ScaleMode.ScaleToFit, false);
            }
            else
            {
                GUI.Label(feedRect, $"NO SIGNAL — CAM {_selectedCameraIndex + 1} ({camName})\n(Camera not assigned)", _offlineStyle);
            }

            GUILayout.Space(10f);

            int slotCount = Mathf.Min(GetCameraSlotCount(), 6);
            GUILayout.BeginHorizontal();
            for (int i = 0; i < slotCount; i++)
            {
                GUIStyle style = i == _selectedCameraIndex ? _camBtnActiveStyle : _camBtnInactiveStyle;
                string label = $"CAM {i + 1}\n{GetCameraName(i)}";
                if (GUILayout.Button(label, style, GUILayout.Height(42f)))
                {
                    SelectCamera(i);
                }
                if (i < slotCount - 1)
                {
                    GUILayout.Space(6f);
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();
        }

        private void DrawBadgeSwipeLogColumn(float columnWidth)
        {
            FirmId firm = _activeMonitor.ownerFirm;

            GUILayout.BeginVertical(_panelStyle, GUILayout.Width(columnWidth), GUILayout.ExpandHeight(true));
            GUILayout.Label("RECENT ID BADGE SWIPE LOG", _sectionStyle);
            GUILayout.Label($"Front Door Keycard Access ({FirmNames.Get(firm)})", _metaStyle);
            GUILayout.Space(8f);

            SyncList<string> logs = FirmSystemsManager.Instance != null
                ? FirmSystemsManager.Instance.GetBadgeLogs(firm)
                : null;

            _logScrollPos = GUILayout.BeginScrollView(_logScrollPos);

            if (logs == null || logs.Count == 0)
            {
                GUILayout.Label("No ID badge swipes recorded yet.", _metaStyle);
            }
            else
            {
                for (int i = logs.Count - 1; i >= 0; i--)
                {
                    GUILayout.Label(logs[i], _logEntryStyle);
                    GUILayout.Space(4f);
                }
            }

            GUILayout.EndScrollView();
            GUILayout.EndVertical();
        }

        private void EnsureStyles()
        {
            if (_stylesInitialized)
            {
                return;
            }

            _backdropTex = MakeSolidTexture(new Color(0.01f, 0.02f, 0.03f, 0.80f));
            _windowBgTex = MakeSolidTexture(new Color(0.06f, 0.08f, 0.10f, 0.98f));
            _headerBgTex = MakeSolidTexture(new Color(0.10f, 0.14f, 0.19f, 1f));
            _panelBgTex = MakeSolidTexture(new Color(0.10f, 0.12f, 0.15f, 1f));
            _feedBgTex = MakeSolidTexture(new Color(0.03f, 0.04f, 0.05f, 1f));
            _camBtnActiveTex = MakeSolidTexture(new Color(0.16f, 0.48f, 0.62f, 1f));
            _camBtnInactiveTex = MakeSolidTexture(new Color(0.16f, 0.19f, 0.23f, 1f));

            _windowStyle = new GUIStyle(GUI.skin.box);
            _windowStyle.normal.background = _windowBgTex;

            _headerStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(12, 12, 10, 10) };
            _headerStyle.normal.background = _headerBgTex;

            _titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Normal };
            _titleStyle.normal.textColor = new Color(0.84f, 0.94f, 1f, 1f);
            UiTheme.ApplyDisplayFont(_titleStyle);

            _sectionStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Normal };
            _sectionStyle.normal.textColor = Color.white;
            UiTheme.ApplyDisplayFont(_sectionStyle);

            _panelStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(12, 12, 10, 10) };
            _panelStyle.normal.background = _panelBgTex;

            _logEntryStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true };
            _logEntryStyle.normal.textColor = new Color(0.84f, 0.92f, 0.88f, 1f);
            UiTheme.ApplyMonoFont(_logEntryStyle);

            _metaStyle = new GUIStyle(GUI.skin.label) { fontSize = 11 };
            _metaStyle.normal.textColor = new Color(0.64f, 0.72f, 0.78f, 1f);

            _offlineStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _offlineStyle.normal.textColor = new Color(0.92f, 0.40f, 0.35f, 1f);
            UiTheme.ApplyMonoFont(_offlineStyle);

            _recBadgeStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold };
            _recBadgeStyle.normal.textColor = new Color(1f, 0.28f, 0.26f, 1f);
            UiTheme.ApplyMonoFont(_recBadgeStyle);

            _camBtnActiveStyle = CreateButtonStyle(_camBtnActiveTex, 11, FontStyle.Bold);
            _camBtnInactiveStyle = CreateButtonStyle(_camBtnInactiveTex, 11, FontStyle.Normal);

            _stylesInitialized = true;
        }

        private static GUIStyle CreateButtonStyle(Texture2D background, int fontSize, FontStyle fontStyle)
        {
            var style = new GUIStyle(GUI.skin.button)
            {
                fontSize = fontSize,
                fontStyle = fontStyle,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };
            style.normal.background = background;
            style.hover.background = background;
            style.active.background = background;
            style.normal.textColor = Color.white;
            style.hover.textColor = Color.white;
            style.active.textColor = new Color(0.9f, 0.9f, 0.9f, 1f);
            return style;
        }

        private static Texture2D MakeSolidTexture(Color color)
        {
            Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            tex.SetPixel(0, 0, color);
            tex.Apply();
            return tex;
        }

        private static void DestroyTexture(ref Texture2D tex)
        {
            if (tex != null)
            {
                Destroy(tex);
                tex = null;
            }
        }
    }
}
