using System.Collections.Generic;
using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RivalFirms
{
    /// <summary>
    /// Fortnite-style Hold-to-Open circular radial Hand Signs emote wheel (IMGUI).
    /// Hold [T] to open, move mouse to highlight one of 9 slices (Point + 4 NYSE + 4 Comedy),
    /// release [T] or Left-Click a slice to trigger the emote, or press [Esc] to cancel.
    /// </summary>
    public class EmoteWheelUI : MonoBehaviour
    {
        private const int WheelTexSize = 256;
        private const int HubTexSize = 128;
        private const int SliceCount = 14;
        private const float SliceAngleDeg = 360f / SliceCount;
        private const float HalfSliceAngleDeg = SliceAngleDeg * 0.5f;
        private const float CenterDeadzonePx = 36f;

        // Normalized radial ring bounds in [0..1] of texture half-size
        private const float OuterRadiusNorm = 0.96f;
        private const float InnerRadiusNorm = 0.40f;

        // Category badge colors (NYSE emerald/gold vs COMEDY coral/violet)
        private static readonly Color NyseBadgeBg = new Color(0.08f, 0.46f, 0.30f, 0.95f);
        private static readonly Color NyseBadgeText = new Color(0.98f, 0.88f, 0.42f, 1f);
        private static readonly Color ComedyBadgeBg = new Color(0.46f, 0.16f, 0.46f, 0.95f);
        private static readonly Color ComedyBadgeText = new Color(1.00f, 0.62f, 0.52f, 1f);

        public static EmoteWheelUI Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        public bool IsOpen { get; private set; }
        public int HoveredSliceIndex { get; private set; } = -1;
        public HandEmoteType HoveredEmote { get; private set; } = HandEmoteType.None;

        // Cached procedural textures (created once in EnsureTextures, destroyed in OnDestroy)
        private bool _texturesInitialized;
        private Texture2D _backdropTex;
        private Texture2D _wheelBaseTex;
        private Texture2D[] _wedgeHighlightTextures;
        private Texture2D _centerHubTex;
        private Texture2D _centerHubRingTex;
        private Texture2D _solidWhiteTex;

        // Cached IMGUI styles (created once in EnsureStyles)
        private bool _stylesInitialized;
        private GUIStyle _sliceLabelStyle;
        private GUIStyle _sliceLabelHoverStyle;
        private GUIStyle _badgeTextStyle;
        private GUIStyle _hubTitleStyle;
        private GUIStyle _hubCalloutStyle;
        private GUIStyle _hubHintStyle;
        private GUIStyle _hubSubHintStyle;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[EmoteWheelUI] Multiple EmoteWheelUI instances detected; keeping latest.", this);
            }

            Instance = this;
        }

        private void OnDestroy()
        {
            if (IsOpen)
            {
                Close(relockCursor: false);
            }

            if (Instance == this)
            {
                Instance = null;
            }

            DestroyTexture(ref _backdropTex);
            DestroyTexture(ref _wheelBaseTex);
            DestroyTexture(ref _centerHubTex);
            DestroyTexture(ref _centerHubRingTex);
            DestroyTexture(ref _solidWhiteTex);

            if (_wedgeHighlightTextures != null)
            {
                for (int i = 0; i < _wedgeHighlightTextures.Length; i++)
                {
                    DestroyTexture(ref _wedgeHighlightTextures[i]);
                }

                _wedgeHighlightTextures = null;
            }
        }

        private void Update()
        {
            bool isConnected = NetworkClient.isConnected || NetworkServer.active;
            NetworkedPlayerController localPlayer = NetworkedPlayerController.LocalPlayer;

            if (!isConnected || localPlayer == null)
            {
                if (IsOpen)
                {
                    Close(relockCursor: false);
                }

                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || TalkBox.IsTyping)
            {
                return;
            }

            if (!IsOpen)
            {
                if (keyboard.tKey.wasPressedThisFrame && !IsOtherModalOpen())
                {
                    Open();
                }

                return;
            }

            // While open: cancel immediately on Esc
            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                Close(relockCursor: true);
                return;
            }

            // Update hovered slice from cursor angle relative to screen center
            UpdateHoveredSlice();

            Mouse mouse = Mouse.current;
            bool releasedT = keyboard.tKey.wasReleasedThisFrame || !keyboard.tKey.isPressed;
            bool clickedSlice = mouse != null && mouse.leftButton.wasPressedThisFrame && HoveredSliceIndex >= 0;

            if (releasedT || clickedSlice)
            {
                HandEmoteType chosenEmote = HoveredEmote;
                Close(relockCursor: true);

                if (chosenEmote != HandEmoteType.None)
                {
                    HandEmoteController controller = localPlayer.GetComponent<HandEmoteController>();
                    if (controller != null)
                    {
                        controller.CmdPerformEmote(chosenEmote);
                    }
                }
            }
        }

        public void Open()
        {
            if (IsOpen)
            {
                return;
            }

            IsOpen = true;
            HoveredSliceIndex = -1;
            HoveredEmote = HandEmoteType.None;
            NetworkedPlayerController.IsAnyUiModalOpen = true;

            NetworkedPlayerController localPlayer = NetworkedPlayerController.LocalPlayer;
            if (localPlayer != null)
            {
                localPlayer.SetCursorLocked(false);
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void Close(bool relockCursor = true)
        {
            IsOpen = false;
            HoveredSliceIndex = -1;
            HoveredEmote = HandEmoteType.None;
            NetworkedPlayerController.IsAnyUiModalOpen = false;

            if (relockCursor)
            {
                NetworkedPlayerController localPlayer = NetworkedPlayerController.LocalPlayer;
                if (localPlayer != null)
                {
                    localPlayer.SetCursorLocked(true);
                }

                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private void UpdateHoveredSlice()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                HoveredSliceIndex = -1;
                HoveredEmote = HandEmoteType.None;
                return;
            }

            IReadOnlyList<HandEmoteType> wheelOrder = HandEmoteMetadata.WheelOrder;
            if (wheelOrder == null || wheelOrder.Count == 0)
            {
                HoveredSliceIndex = -1;
                HoveredEmote = HandEmoteType.None;
                return;
            }

            // Mouse.current.position has (0,0) at bottom-left (+Y is UP)
            Vector2 mousePos = mouse.position.ReadValue();
            float dx = mousePos.x - Screen.width * 0.5f;
            float dyUp = mousePos.y - Screen.height * 0.5f;
            float distSq = dx * dx + dyUp * dyUp;

            float dead = CenterDeadzonePx * UiTheme.Zoom;
            if (distSq < dead * dead)
            {
                HoveredSliceIndex = -1;
                HoveredEmote = HandEmoteType.None;
                return;
            }

            // Clockwise angle in degrees from 12 o'clock (0 deg = top, 90 deg = right, 180 = bottom, 270 = left)
            float angleDeg = Mathf.Atan2(dx, dyUp) * Mathf.Rad2Deg;
            if (angleDeg < 0f)
            {
                angleDeg += 360f;
            }

            int count = Mathf.Min(SliceCount, wheelOrder.Count);
            float sliceWidth = 360f / count;
            int sliceIndex = Mathf.FloorToInt(((angleDeg + sliceWidth * 0.5f) % 360f) / sliceWidth);
            sliceIndex = Mathf.Clamp(sliceIndex, 0, count - 1);

            HoveredSliceIndex = sliceIndex;
            HoveredEmote = wheelOrder[sliceIndex];
        }

        private static bool IsOtherModalOpen()
        {
            if (NetworkedPlayerController.IsAnyUiModalOpen)
            {
                return true;
            }

            if (DeskTerminalUI.Instance != null && DeskTerminalUI.Instance.IsOpen)
            {
                return true;
            }

            if (ITHackerUI.Instance != null && ITHackerUI.Instance.IsOpen)
            {
                return true;
            }

            if (BurnerPhoneUI.Instance != null && BurnerPhoneUI.Instance.IsOpen)
            {
                return true;
            }

            if (PoachOfferUI.Instance != null && PoachOfferUI.Instance.IsOpen)
            {
                return true;
            }

            if (SecurityCameraUI.Instance != null && SecurityCameraUI.Instance.IsOpen)
            {
                return true;
            }

            if (TestingSandboxHud.Instance != null && TestingSandboxHud.Instance.IsOpen)
            {
                return true;
            }

            if (MatchHud.Instance != null && MatchHud.Instance.IsBoardroomPanelOpen)
            {
                return true;
            }

            return false;
        }

        private void OnGUI()
        {
            if (!IsOpen)
            {
                return;
            }

            bool isConnected = NetworkClient.isConnected || NetworkServer.active;
            if (!isConnected || NetworkedPlayerController.LocalPlayer == null)
            {
                Close(relockCursor: false);
                return;
            }

            UiTheme.ApplyDefaultSkinFont();
            UiTheme.BeginZoom();
            EnsureTextures();
            EnsureStyles();

            IReadOnlyList<HandEmoteType> wheelOrder = HandEmoteMetadata.WheelOrder;
            if (wheelOrder == null || wheelOrder.Count == 0)
            {
                return;
            }

            int count = Mathf.Min(SliceCount, wheelOrder.Count);
            float centerX = UiTheme.W * 0.5f;
            float centerY = UiTheme.H * 0.5f;
            float wheelSize = Mathf.Clamp(Mathf.Min(UiTheme.W, UiTheme.H) * 0.90f, 480f, 780f);
            float wheelRadius = wheelSize * 0.5f;
            Rect wheelRect = new Rect(centerX - wheelRadius, centerY - wheelRadius, wheelSize, wheelSize);

            // Subtle dark screen vignette so the radial wheel pops cleanly
            GUI.DrawTexture(new Rect(0f, 0f, UiTheme.W, UiTheme.H), _backdropTex);

            // 1. Base circular radial ring disc with dividers
            GUI.DrawTexture(wheelRect, _wheelBaseTex);

            // 2. Highlighted wedge overlay tinted with the hovered emote's accent color
            if (HoveredSliceIndex >= 0 && HoveredSliceIndex < count && _wedgeHighlightTextures != null)
            {
                Color accent = HandEmoteMetadata.GetAccentColor(HoveredEmote);
                Color prevColor = GUI.color;
                GUI.color = new Color(accent.r, accent.g, accent.b, 0.92f);
                GUI.DrawTexture(wheelRect, _wedgeHighlightTextures[HoveredSliceIndex]);
                GUI.color = prevColor;
            }

            // 3. Slice labels + NYSE / COMEDY colored badges positioned at each slice's midpoint
            float labelRingRadius = wheelRadius * ((InnerRadiusNorm + OuterRadiusNorm) * 0.5f);
            for (int i = 0; i < count; i++)
            {
                HandEmoteType emote = wheelOrder[i];
                bool isHovered = i == HoveredSliceIndex;
                float midAngleRad = (i * SliceAngleDeg) * Mathf.Deg2Rad;

                // IMGUI screen space: +X right, +Y down (0 deg = top => -Y)
                float sliceX = centerX + Mathf.Sin(midAngleRad) * labelRingRadius;
                float sliceY = centerY - Mathf.Cos(midAngleRad) * labelRingRadius;

                DrawSliceContent(emote, sliceX, sliceY, isHovered);
            }

            // 4. Center hub circle with active/hovered emote details
            DrawCenterHub(centerX, centerY, wheelSize);
        }

        private void DrawSliceContent(HandEmoteType emote, float cx, float cy, bool isHovered)
        {
            bool isNyse = IsNyseEmote(emote);
            string displayName = HandEmoteMetadata.GetDisplayName(emote);
            string shortTag = HandEmoteMetadata.GetShortTag(emote);
            string categoryLabel = shortTag;

            // Colored category pill badge
            float badgeWidth = 58f;
            float badgeHeight = 16f;
            Rect badgeRect = new Rect(cx - badgeWidth * 0.5f, cy - 22f, badgeWidth, badgeHeight);

            Color prevColor = GUI.color;
            Color badgeBg = isNyse ? NyseBadgeBg : ComedyBadgeBg;
            if (isHovered)
            {
                badgeBg = Color.Lerp(badgeBg, Color.white, 0.22f);
                badgeBg.a = 1f;
            }

            GUI.color = badgeBg;
            GUI.DrawTexture(badgeRect, _solidWhiteTex);
            GUI.color = prevColor;

            _badgeTextStyle.normal.textColor = isNyse ? NyseBadgeText : ComedyBadgeText;
            GUI.Label(badgeRect, categoryLabel, _badgeTextStyle);

            // Emote display name
            Rect nameRect = new Rect(cx - 56f, cy - 4f, 112f, 22f);
            GUI.Label(nameRect, displayName, isHovered ? _sliceLabelHoverStyle : _sliceLabelStyle);

            // Optional short tag sub-caption if distinct from display name and category
            if (!string.IsNullOrEmpty(shortTag) &&
                !string.Equals(shortTag, displayName, System.StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(shortTag, categoryLabel, System.StringComparison.OrdinalIgnoreCase))
            {
                Rect tagRect = new Rect(cx - 52f, cy + 14f, 104f, 15f);
                Color accent = HandEmoteMetadata.GetAccentColor(emote);
                _hubSubHintStyle.normal.textColor = isHovered
                    ? Color.white
                    : new Color(accent.r, accent.g, accent.b, 0.85f);
                GUI.Label(tagRect, shortTag, _hubSubHintStyle);
            }
        }

        private void DrawCenterHub(float centerX, float centerY, float wheelSize)
        {
            float hubSize = wheelSize * (InnerRadiusNorm - 0.01f);
            Rect hubRect = new Rect(centerX - hubSize * 0.5f, centerY - hubSize * 0.5f, hubSize, hubSize);

            GUI.DrawTexture(hubRect, _centerHubTex);

            Color prevColor = GUI.color;
            Color ringColor = HoveredSliceIndex >= 0
                ? HandEmoteMetadata.GetAccentColor(HoveredEmote)
                : new Color(0.42f, 0.52f, 0.68f, 0.85f);
            GUI.color = ringColor;
            GUI.DrawTexture(hubRect, _centerHubRingTex);
            GUI.color = prevColor;

            float textWidth = hubSize - 24f;
            float textX = centerX - textWidth * 0.5f;

            if (HoveredSliceIndex >= 0 && HoveredEmote != HandEmoteType.None)
            {
                string displayName = HandEmoteMetadata.GetDisplayName(HoveredEmote);
                string callout = HandEmoteMetadata.GetCalloutText(HoveredEmote);
                Color accent = HandEmoteMetadata.GetAccentColor(HoveredEmote);

                _hubTitleStyle.normal.textColor = Color.white;
                GUI.Label(new Rect(textX, centerY - 40f, textWidth, 26f), displayName, _hubTitleStyle);

                _hubCalloutStyle.normal.textColor = Color.Lerp(accent, Color.white, 0.28f);
                GUI.Label(new Rect(textX, centerY - 12f, textWidth, 32f), callout, _hubCalloutStyle);

                _hubHintStyle.normal.textColor = new Color(0.84f, 0.90f, 0.96f, 0.95f);
                GUI.Label(new Rect(textX, centerY + 24f, textWidth, 18f), "Release [T] to Perform", _hubHintStyle);

                _hubSubHintStyle.normal.textColor = new Color(0.62f, 0.70f, 0.80f, 0.85f);
                GUI.Label(new Rect(textX, centerY + 40f, textWidth, 16f), "Click Slice · [Esc] Cancel", _hubSubHintStyle);
            }
            else
            {
                _hubTitleStyle.normal.textColor = new Color(0.92f, 0.95f, 1f, 1f);
                GUI.Label(new Rect(textX, centerY - 34f, textWidth, 24f), "HAND SIGNS", _hubTitleStyle);

                NetworkedPlayerController localPlayer = NetworkedPlayerController.LocalPlayer;
                HandEmoteController controller = localPlayer != null ? localPlayer.GetComponent<HandEmoteController>() : null;
                HandEmoteType currentActive = controller != null ? controller.activeEmote : HandEmoteType.None;

                if (currentActive != HandEmoteType.None)
                {
                    _hubCalloutStyle.normal.textColor = HandEmoteMetadata.GetAccentColor(currentActive);
                    GUI.Label(
                        new Rect(textX, centerY - 8f, textWidth, 24f),
                        $"Active: {HandEmoteMetadata.GetDisplayName(currentActive)}",
                        _hubCalloutStyle);
                }
                else
                {
                    _hubCalloutStyle.normal.textColor = new Color(0.70f, 0.78f, 0.88f, 0.92f);
                    GUI.Label(new Rect(textX, centerY - 8f, textWidth, 24f), "Move mouse to select", _hubCalloutStyle);
                }

                _hubHintStyle.normal.textColor = new Color(0.64f, 0.72f, 0.82f, 0.88f);
                GUI.Label(new Rect(textX, centerY + 22f, textWidth, 18f), "Release [T] to Cancel", _hubHintStyle);

                _hubSubHintStyle.normal.textColor = new Color(0.55f, 0.62f, 0.72f, 0.80f);
                GUI.Label(new Rect(textX, centerY + 38f, textWidth, 16f), "[Esc] Cancel", _hubSubHintStyle);
            }
        }

        private static bool IsNyseEmote(HandEmoteType emote)
        {
            return emote == HandEmoteType.NyseBuy
                || emote == HandEmoteType.NyseSell
                || emote == HandEmoteType.NyseHold
                || emote == HandEmoteType.NyseMoon;
        }

        // --------------------------------------------------------------------
        // Procedural Anti-Aliased Textures (Generated Once, Destroyed in OnDestroy)
        // --------------------------------------------------------------------

        private void EnsureTextures()
        {
            if (_texturesInitialized)
            {
                return;
            }

            _backdropTex = MakeSolidTexture(new Color(0.02f, 0.03f, 0.05f, 0.36f));
            _solidWhiteTex = MakeSolidTexture(Color.white);
            _wheelBaseTex = GenerateWheelBaseTexture(WheelTexSize);
            _centerHubTex = GenerateHubFillTexture(HubTexSize);
            _centerHubRingTex = GenerateHubRingTexture(HubTexSize);

            _wedgeHighlightTextures = new Texture2D[SliceCount];
            for (int i = 0; i < SliceCount; i++)
            {
                _wedgeHighlightTextures[i] = GenerateWedgeHighlightTexture(WheelTexSize, i);
            }

            _texturesInitialized = true;
        }

        private static Texture2D GenerateWheelBaseTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color[] pixels = new Color[size * size];
            float half = (size - 1) * 0.5f;
            float invHalf = 1f / half;
            float aaWidth = 1.6f * invHalf;

            Color innerFill = new Color(0.055f, 0.075f, 0.115f, 0.90f);
            Color outerFill = new Color(0.095f, 0.125f, 0.185f, 0.94f);
            Color borderColor = new Color(0.42f, 0.54f, 0.72f, 0.78f);
            Color dividerColor = new Color(0.50f, 0.62f, 0.80f, 0.42f);

            for (int y = 0; y < size; y++)
            {
                float dyUp = (y - half) * invHalf;
                int rowOffset = y * size;

                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) * invHalf;
                    float r = Mathf.Sqrt(dx * dx + dyUp * dyUp);

                    float outerAlpha = 1f - SmoothStep(OuterRadiusNorm - aaWidth, OuterRadiusNorm + aaWidth, r);
                    float innerAlpha = SmoothStep(InnerRadiusNorm - aaWidth, InnerRadiusNorm + aaWidth, r);
                    float ringMask = outerAlpha * innerAlpha;

                    if (ringMask <= 0.001f)
                    {
                        pixels[rowOffset + x] = Color.clear;
                        continue;
                    }

                    float t = Mathf.Clamp01((r - InnerRadiusNorm) / (OuterRadiusNorm - InnerRadiusNorm));
                    Color col = Color.Lerp(innerFill, outerFill, t);

                    // Outer and inner crisp borders
                    float outerBorder = SmoothStep(OuterRadiusNorm - 0.020f, OuterRadiusNorm - 0.008f, r);
                    float innerBorder = 1f - SmoothStep(InnerRadiusNorm + 0.006f, InnerRadiusNorm + 0.018f, r);
                    float borderBlend = Mathf.Clamp01(Mathf.Max(outerBorder, innerBorder));
                    col = Color.Lerp(col, borderColor, borderBlend * 0.75f);

                    // Anti-aliased radial divider lines between slices
                    float angleDeg = Mathf.Atan2(dx, dyUp) * Mathf.Rad2Deg;
                    if (angleDeg < 0f)
                    {
                        angleDeg += 360f;
                    }

                    float mod = (angleDeg + HalfSliceAngleDeg) % SliceAngleDeg;
                    float distToDividerDeg = Mathf.Min(mod, SliceAngleDeg - mod);
                    float arcDistPx = (distToDividerDeg * Mathf.Deg2Rad) * (r * half);
                    float dividerMask = 1f - SmoothStep(0.75f, 1.85f, arcDistPx);

                    col = Color.Lerp(col, dividerColor, dividerMask * dividerColor.a);
                    col.a *= ringMask;
                    pixels[rowOffset + x] = col;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D GenerateWedgeHighlightTexture(int size, int sliceIndex)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color[] pixels = new Color[size * size];
            float half = (size - 1) * 0.5f;
            float invHalf = 1f / half;
            float aaWidth = 1.6f * invHalf;
            float sliceCenterDeg = sliceIndex * SliceAngleDeg;

            for (int y = 0; y < size; y++)
            {
                float dyUp = (y - half) * invHalf;
                int rowOffset = y * size;

                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) * invHalf;
                    float r = Mathf.Sqrt(dx * dx + dyUp * dyUp);

                    float outerAlpha = 1f - SmoothStep(OuterRadiusNorm - aaWidth, OuterRadiusNorm + aaWidth, r);
                    float innerAlpha = SmoothStep(InnerRadiusNorm - aaWidth, InnerRadiusNorm + aaWidth, r);
                    float ringMask = outerAlpha * innerAlpha;

                    if (ringMask <= 0.001f)
                    {
                        pixels[rowOffset + x] = Color.clear;
                        continue;
                    }

                    float angleDeg = Mathf.Atan2(dx, dyUp) * Mathf.Rad2Deg;
                    if (angleDeg < 0f)
                    {
                        angleDeg += 360f;
                    }

                    float deltaDeg = Mathf.Abs(Mathf.DeltaAngle(angleDeg, sliceCenterDeg));
                    float edgeDistPx = ((HalfSliceAngleDeg - deltaDeg) * Mathf.Deg2Rad) * (r * half);
                    float angleMask = SmoothStep(-0.6f, 1.4f, edgeDistPx);

                    float mask = ringMask * angleMask;
                    if (mask <= 0.001f)
                    {
                        pixels[rowOffset + x] = Color.clear;
                        continue;
                    }

                    // Soft radial gradient with a bright Fortnite-style outer rim arc
                    float t = Mathf.Clamp01((r - InnerRadiusNorm) / (OuterRadiusNorm - InnerRadiusNorm));
                    float rimBoost = SmoothStep(OuterRadiusNorm - 0.055f, OuterRadiusNorm - 0.012f, r);
                    float alpha = Mathf.Lerp(0.24f, 0.44f, t) + rimBoost * 0.52f;
                    alpha = Mathf.Clamp01(alpha) * mask;

                    // White base so GUI.color tints cleanly to the emote's accent color
                    float brightness = Mathf.Lerp(0.88f, 1.0f, rimBoost);
                    pixels[rowOffset + x] = new Color(brightness, brightness, brightness, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D GenerateHubFillTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color[] pixels = new Color[size * size];
            float half = (size - 1) * 0.5f;
            float invHalf = 1f / half;
            float aaWidth = 1.6f * invHalf;
            const float radius = 0.94f;

            Color centerColor = new Color(0.06f, 0.08f, 0.12f, 0.95f);
            Color edgeColor = new Color(0.03f, 0.04f, 0.07f, 0.97f);

            for (int y = 0; y < size; y++)
            {
                float dy = (y - half) * invHalf;
                int rowOffset = y * size;

                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) * invHalf;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float mask = 1f - SmoothStep(radius - aaWidth, radius + aaWidth, r);

                    if (mask <= 0.001f)
                    {
                        pixels[rowOffset + x] = Color.clear;
                        continue;
                    }

                    Color col = Color.Lerp(centerColor, edgeColor, Mathf.Clamp01(r / radius));
                    col.a *= mask;
                    pixels[rowOffset + x] = col;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D GenerateHubRingTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color[] pixels = new Color[size * size];
            float half = (size - 1) * 0.5f;
            float invHalf = 1f / half;
            float aaWidth = 1.6f * invHalf;
            const float outerR = 0.95f;
            const float innerR = 0.89f;

            for (int y = 0; y < size; y++)
            {
                float dy = (y - half) * invHalf;
                int rowOffset = y * size;

                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) * invHalf;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float outer = 1f - SmoothStep(outerR - aaWidth, outerR + aaWidth, r);
                    float inner = SmoothStep(innerR - aaWidth, innerR + aaWidth, r);
                    float alpha = outer * inner;

                    pixels[rowOffset + x] = alpha > 0.001f
                        ? new Color(1f, 1f, 1f, alpha * 0.90f)
                        : Color.clear;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static float SmoothStep(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static Texture2D MakeSolidTexture(Color color)
        {
            Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            tex.SetPixel(0, 0, color);
            tex.Apply(false, false);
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

        // --------------------------------------------------------------------
        // Cached IMGUI Styles
        // --------------------------------------------------------------------

        private void EnsureStyles()
        {
            if (_stylesInitialized)
            {
                return;
            }

            _sliceLabelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false
            };
            _sliceLabelStyle.normal.textColor = new Color(0.90f, 0.93f, 0.98f, 0.95f);

            _sliceLabelHoverStyle = new GUIStyle(_sliceLabelStyle)
            {
                fontSize = 13
            };
            _sliceLabelHoverStyle.normal.textColor = Color.white;

            _badgeTextStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 9,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            UiTheme.ApplyMonoFont(_badgeTextStyle);

            _hubTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.MiddleCenter
            };
            _hubTitleStyle.normal.textColor = Color.white;
            UiTheme.ApplyDisplayFont(_hubTitleStyle);

            _hubCalloutStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.BoldAndItalic,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };

            _hubHintStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };

            _hubSubHintStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                alignment = TextAnchor.MiddleCenter
            };

            _stylesInitialized = true;
        }
    }
}
