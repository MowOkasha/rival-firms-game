using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Unified custom-font IMGUI theme helper for Rival Firms.
    /// Lazily loads OFL fonts from Resources/Fonts/ and falls back gracefully to GUI.skin.font.
    /// </summary>
    public static class UiTheme
    {
        private const string DisplayFontPath = "Fonts/BebasNeue-Regular";
        private const string BodyFontPath = "Fonts/SpaceGrotesk-Medium";
        private const string MonoFontPath = "Fonts/IBMPlexMono-Medium";

        private static bool _fontsLoaded;
        private static Font _displayFont;
        private static Font _bodyFont;
        private static Font _monoFont;

        private static GUIStyle _headerStyle;
        private static GUIStyle _monoStyle;
        private static GUIStyle _bodyStyle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _fontsLoaded = false;
            _displayFont = null;
            _bodyFont = null;
            _monoFont = null;
            _headerStyle = null;
            _monoStyle = null;
            _bodyStyle = null;
        }

        // ------------------------------------------------------------------
        // Size. The older panels were drawn in raw pixels, which made them tiny on sharp screens.
        // ------------------------------------------------------------------

        /// <summary>How much bigger than their original pixels those panels are on this screen.</summary>
        public static float Zoom => Mathf.Clamp(Mathf.Min(Screen.height / 1080f * 1.45f, Screen.width / 1280f), 0.8f, 6f);

        /// <summary>Size of the screen in the units those panels use.</summary>
        public static float W => Screen.width / Zoom;

        public static float H => Screen.height / Zoom;

        /// <summary>Call at the start of OnGUI, and lay out with <see cref="W"/> and <see cref="H"/>.</summary>
        public static void BeginZoom() => GUI.matrix = Matrix4x4.Scale(new Vector3(Zoom, Zoom, 1f));

        /// <summary>Clean font for text placed in the 3D world. Safe to use outside OnGUI.</summary>
        public static Font WorldFont
        {
            get
            {
                EnsureFontsLoaded();
                return _bodyFont != null ? _bodyFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
        }

        public static Font DisplayFont
        {
            get
            {
                EnsureFontsLoaded();
                return _displayFont != null ? _displayFont : GetFallbackSkinFont();
            }
        }

        public static Font BodyFont
        {
            get
            {
                EnsureFontsLoaded();
                return _bodyFont != null ? _bodyFont : GetFallbackSkinFont();
            }
        }

        public static Font MonoFont
        {
            get
            {
                EnsureFontsLoaded();
                return _monoFont != null ? _monoFont : GetFallbackSkinFont();
            }
        }

        /// <summary>
        /// Upgrades the active IMGUI skin's default font to SpaceGrotesk-Medium when available.
        /// Call at the start of OnGUI().
        /// </summary>
        public static void ApplyDefaultSkinFont()
        {
            if (Event.current == null || GUI.skin == null)
            {
                return;
            }

            EnsureFontsLoaded();
            if (_bodyFont != null && GUI.skin.font != _bodyFont)
            {
                GUI.skin.font = _bodyFont;
            }
        }

        /// <summary>
        /// Shared bold condensed Wall Street display header style (BebasNeue-Regular).
        /// </summary>
        public static GUIStyle HeaderStyle
        {
            get
            {
                if (_headerStyle == null && Event.current != null && GUI.skin != null)
                {
                    _headerStyle = new GUIStyle(GUI.skin.label)
                    {
                        fontSize = 20,
                        fontStyle = FontStyle.Normal
                    };
                    _headerStyle.normal.textColor = Color.white;
                    ApplyDisplayFont(_headerStyle);
                }

                return _headerStyle;
            }
        }

        /// <summary>
        /// Shared crisp monospace style for timers, tickers, prices, and numeric readouts (IBMPlexMono-Medium).
        /// </summary>
        public static GUIStyle MonoStyle
        {
            get
            {
                if (_monoStyle == null && Event.current != null && GUI.skin != null)
                {
                    _monoStyle = new GUIStyle(GUI.skin.label)
                    {
                        fontSize = 13,
                        fontStyle = FontStyle.Bold
                    };
                    _monoStyle.normal.textColor = Color.white;
                    ApplyMonoFont(_monoStyle);
                }

                return _monoStyle;
            }
        }

        /// <summary>
        /// Shared clean modern UI body style (SpaceGrotesk-Medium).
        /// </summary>
        public static GUIStyle BodyStyle
        {
            get
            {
                if (_bodyStyle == null && Event.current != null && GUI.skin != null)
                {
                    _bodyStyle = new GUIStyle(GUI.skin.label)
                    {
                        fontSize = 13,
                        wordWrap = true
                    };
                    _bodyStyle.normal.textColor = new Color(0.92f, 0.94f, 0.97f, 1f);
                    ApplyBodyFont(_bodyStyle);
                }

                return _bodyStyle;
            }
        }

        public static void ApplyDisplayFont(GUIStyle style)
        {
            if (style == null)
            {
                return;
            }

            Font font = DisplayFont;
            if (font != null)
            {
                style.font = font;
            }
        }

        public static void ApplyBodyFont(GUIStyle style)
        {
            if (style == null)
            {
                return;
            }

            Font font = BodyFont;
            if (font != null)
            {
                style.font = font;
            }
        }

        public static void ApplyMonoFont(GUIStyle style)
        {
            if (style == null)
            {
                return;
            }

            Font font = MonoFont;
            if (font != null)
            {
                style.font = font;
            }
        }

        private static void EnsureFontsLoaded()
        {
            if (_fontsLoaded)
            {
                return;
            }

            _displayFont = Resources.Load<Font>(DisplayFontPath);
            _bodyFont = Resources.Load<Font>(BodyFontPath);
            _monoFont = Resources.Load<Font>(MonoFontPath);
            _fontsLoaded = true;
        }

        private static Font GetFallbackSkinFont()
        {
            return Event.current != null && GUI.skin != null ? GUI.skin.font : null;
        }
    }
}
