using System.Collections.Generic;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Drawing kit for the menus. Everything is laid out on a 1080-high page and scaled to the window,
    /// so text stays sharp and nothing drifts apart on small or very large screens.
    /// </summary>
    public static class MenuGui
    {
        public enum Face
        {
            Display = 0,
            Body = 1,
            Mono = 2
        }

        public enum ButtonKind
        {
            Primary = 0,
            Secondary = 1,
            Danger = 2,
            Quiet = 3
        }

        public static readonly Color Paper = Hex(0xF1EBDC);
        public static readonly Color PaperShade = Hex(0xE2DAC6);
        public static readonly Color Ink = Hex(0x26282E);
        public static readonly Color InkSoft = Hex(0x55534E);
        public static readonly Color Navy = Hex(0x1D2F5E);
        public static readonly Color Wine = Hex(0x7A222C);
        public static readonly Color Gold = Hex(0xF0B93C);
        public static readonly Color Green = Hex(0x2F9A57);
        public static readonly Color Cream = Hex(0xF7F1E1);

        private static readonly Dictionary<(Face, int, TextAnchor, bool), GUIStyle> Styles =
            new Dictionary<(Face, int, TextAnchor, bool), GUIStyle>();

        private static readonly Dictionary<string, float> Hover = new Dictionary<string, float>();
        private static GUIStyle _fieldStyle;
        private static Texture2D _fadeRight;
        private static float _scale = 1f;

        /// <summary>Width of the page. The height is always 1080, or more on narrow windows.</summary>
        public static float Width { get; private set; } = 1920f;
        public static float Height { get; private set; } = 1080f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Styles.Clear();
            Hover.Clear();
            _fieldStyle = null;
            _fadeRight = null;
        }

        /// <summary>Call at the start of OnGUI.</summary>
        public static void Begin()
        {
            _scale = Mathf.Max(0.2f, Mathf.Min(Screen.height / 1080f, Screen.width / 1500f));
            Width = Screen.width / _scale;
            Height = Screen.height / _scale;
        }

        public static Rect Px(Rect r)
        {
            return new Rect(r.x * _scale, r.y * _scale, r.width * _scale, r.height * _scale);
        }

        public static bool IsHovered(Rect r)
        {
            return GUI.enabled && Px(r).Contains(Event.current.mousePosition);
        }

        // ------------------------------------------------------------------
        // Shapes
        // ------------------------------------------------------------------

        public static void Fill(Rect r, Color color, float radius = 0f)
        {
            GUI.DrawTexture(Px(r), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, Tint(color), 0f, radius * _scale);
        }

        public static void Outline(Rect r, Color color, float thickness, float radius = 0f)
        {
            GUI.DrawTexture(Px(r), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, Tint(color), Mathf.Max(1f, thickness * _scale), radius * _scale);
        }

        public static void Picture(Rect r, Texture texture, float radius = 0f)
        {
            GUI.DrawTexture(Px(r), texture, ScaleMode.StretchToFill, true, 0f, Tint(Color.white), 0f, radius * _scale);
        }

        /// <summary>A white shape, coloured in.</summary>
        public static void Stamp(Rect r, Texture shape, Color color)
        {
            GUI.DrawTexture(Px(r), shape, ScaleMode.StretchToFill, true, 0f, Tint(color), 0f, 0f);
        }

        private static Material _photoPaper;

        /// <summary>
        /// A picture taken by a camera, in its true colours. The normal way of drawing textures here makes them pale.
        /// Only call while repainting.
        /// </summary>
        public static void Photo(Rect r, Texture texture) => Photo(r, texture, new Rect(0f, 0f, 1f, 1f));

        /// <summary>Part of a picture. <paramref name="part"/> is in 0 to 1, from the bottom left.</summary>
        public static void Photo(Rect r, Texture texture, Rect part)
        {
            if (Event.current.type != EventType.Repaint || texture == null)
            {
                return;
            }

            if (_photoPaper == null)
            {
                _photoPaper = new Material(Shader.Find("UI/Default")) { hideFlags = HideFlags.HideAndDontSave };
            }

            Graphics.DrawTexture(Px(r), texture, part, 0, 0, 0, 0, Color.white, _photoPaper);
        }

        /// <summary>Dark on the left, clear on the right, so menu text reads over the 3D scene.</summary>
        public static void ShadeLeft(Rect r, Color color)
        {
            if (_fadeRight == null)
            {
                _fadeRight = new Texture2D(64, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
                for (int x = 0; x < 64; x++)
                {
                    float t = 1f - x / 63f;
                    _fadeRight.SetPixel(x, 0, new Color(1f, 1f, 1f, t * t * (3f - 2f * t)));
                }

                _fadeRight.Apply();
            }

            GUI.DrawTexture(Px(r), _fadeRight, ScaleMode.StretchToFill, true, 0f, Tint(color), 0f, 0f);
        }

        /// <summary>A sheet of office paper with a coloured header strip.</summary>
        public static void Sheet(Rect r, string title, Color header)
        {
            Fill(new Rect(r.x + 8f, r.y + 12f, r.width, r.height), new Color(0f, 0f, 0f, 0.38f), 8f);
            Fill(r, Paper, 8f);
            Fill(new Rect(r.x, r.y, r.width, 74f), header, 8f);
            Fill(new Rect(r.x, r.y + 40f, r.width, 34f), header);
            Fill(new Rect(r.x, r.y + 74f, r.width, 4f), Gold);
            Text(new Rect(r.x + 32f, r.y + 6f, r.width - 64f, 66f), title, 44, Cream, Face.Display, TextAnchor.MiddleLeft);
        }

        // ------------------------------------------------------------------
        // Text
        // ------------------------------------------------------------------

        public static void Text(Rect r, string text, int size, Color color, Face face = Face.Body, TextAnchor anchor = TextAnchor.UpperLeft, bool wrap = false)
        {
            GUIStyle style = Style(face, size, anchor, wrap);
            style.normal.textColor = style.hover.textColor = TextColor(color);
            GUI.Label(Px(r), text, style);
            if (face != Face.Display && color.grayscale < 0.45f)
            {
                // Small dark letters on light paper come out thin. A second pass gives them their weight back.
                GUI.Label(Px(r), text, style);
            }
        }

        public static float TextWidth(string text, int size, Face face = Face.Body)
        {
            return Style(face, size, TextAnchor.UpperLeft, false).CalcSize(new GUIContent(text)).x / _scale;
        }

        public static float TextHeight(string text, int size, float width, Face face = Face.Body)
        {
            return Style(face, size, TextAnchor.UpperLeft, true).CalcHeight(new GUIContent(text), width * _scale) / _scale;
        }

        // ------------------------------------------------------------------
        // Controls
        // ------------------------------------------------------------------

        public static bool Button(Rect r, string label, ButtonKind kind = ButtonKind.Primary, int size = 24)
        {
            Color face = kind switch
            {
                ButtonKind.Primary => Navy,
                ButtonKind.Danger => Wine,
                ButtonKind.Secondary => PaperShade,
                _ => new Color(0f, 0f, 0f, 0f)
            };
            Color ink = kind == ButtonKind.Primary || kind == ButtonKind.Danger ? Cream : Ink;
            float hover = HoverAmount(label + r.x + r.y, IsHovered(r));
            if (!GUI.enabled)
            {
                face = PaperShade;
                ink = new Color(InkSoft.r, InkSoft.g, InkSoft.b, 0.6f);
            }
            else if (kind == ButtonKind.Quiet)
            {
                face = new Color(Ink.r, Ink.g, Ink.b, 0.10f * hover);
            }
            else
            {
                face = Color.Lerp(face, kind == ButtonKind.Secondary ? Hex(0xD3C9AF) : Color.white, kind == ButtonKind.Secondary ? hover : hover * 0.14f);
            }

            Fill(r, face, 6f);
            if (kind != ButtonKind.Quiet && GUI.enabled)
            {
                Fill(new Rect(r.x + 5f, r.yMax - 4f, r.width - 10f, 4f), new Color(0f, 0f, 0f, 0.20f));
            }

            Text(new Rect(r.x + 8f, r.y, r.width - 16f, r.height - 2f), label, size, ink, Face.Body, TextAnchor.MiddleCenter);
            return Clicked(r);
        }

        /// <summary>A big line in the home screen's list. Slides out and gains a gold marker when picked.</summary>
        public static bool MenuLine(Rect r, string label, string hint, bool selected)
        {
            float t = HoverAmount("line" + label, selected);
            Fill(new Rect(r.x - 22f, r.y + 12f, 8f * t, r.height - 24f), Gold);
            float x = r.x + 16f * t;
            Color color = Color.Lerp(new Color(0.93f, 0.90f, 0.84f, 0.86f), Color.white, t);
            Text(new Rect(x + 2f, r.y + 3f, r.width, r.height), label, 58, new Color(0f, 0f, 0f, 0.45f), Face.Display, TextAnchor.MiddleLeft);
            Text(new Rect(x, r.y, r.width, r.height), label, 58, color, Face.Display, TextAnchor.MiddleLeft);
            if (t > 0.02f)
            {
                float width = TextWidth(label, 58, Face.Display);
                Text(new Rect(x + width + 22f, r.y + 4f, 520f, r.height), hint, 21, new Color(1f, 0.93f, 0.76f, t), Face.Body, TextAnchor.MiddleLeft);
            }

            return Clicked(r);
        }

        public static string Field(Rect r, string name, string value, string placeholder, int maxLength, int size = 28, Face face = Face.Body)
        {
            if (_fieldStyle == null)
            {
                _fieldStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Clip };
            }

            _fieldStyle.font = Style(face, size, TextAnchor.MiddleLeft, false).font;
            _fieldStyle.fontSize = Pixels(size);
            _fieldStyle.normal.textColor = _fieldStyle.focused.textColor = _fieldStyle.hover.textColor = _fieldStyle.active.textColor = TextColor(Ink);
            GUI.skin.settings.cursorColor = Ink;
            GUI.skin.settings.selectionColor = new Color(0.94f, 0.73f, 0.24f, 0.55f);

            bool focused = GUI.GetNameOfFocusedControl() == name;
            Fill(r, Color.white, 6f);
            Outline(r, focused ? Navy : Hex(0xB9AF98), focused ? 3f : 2f, 6f);
            GUI.SetNextControlName(name);
            string result = GUI.TextField(Px(new Rect(r.x + 14f, r.y, r.width - 28f, r.height)), value ?? string.Empty, maxLength, _fieldStyle);
            if (string.IsNullOrEmpty(result) && !focused)
            {
                Text(new Rect(r.x + 14f, r.y, r.width - 28f, r.height), placeholder, size, new Color(InkSoft.r, InkSoft.g, InkSoft.b, 0.7f), face, TextAnchor.MiddleLeft);
            }

            return result;
        }

        public static float Slider(Rect r, float value)
        {
            float y = r.center.y;
            Fill(new Rect(r.x, y - 5f, r.width, 10f), Hex(0xCFC5AD), 5f);
            Fill(new Rect(r.x, y - 5f, r.width * value, 10f), Navy, 5f);
            float next = value;
            Event e = Event.current;
            int id = GUIUtility.GetControlID("MenuSlider".GetHashCode(), FocusType.Passive);
            Rect hit = Px(new Rect(r.x - 14f, r.y, r.width + 28f, r.height));
            if (e.type == EventType.MouseDown && e.button == 0 && GUI.enabled && hit.Contains(e.mousePosition))
            {
                GUIUtility.hotControl = id;
            }

            if (GUIUtility.hotControl == id)
            {
                if (e.type == EventType.MouseDown || e.type == EventType.MouseDrag)
                {
                    next = Mathf.Clamp01((e.mousePosition.x / _scale - r.x) / r.width);
                    e.Use();
                }
                else if (e.type == EventType.MouseUp)
                {
                    GUIUtility.hotControl = 0;
                    e.Use();
                }
            }

            Fill(new Rect(r.x + r.width * next - 13f, y - 13f, 26f, 26f), new Color(0f, 0f, 0f, 0.25f), 13f);
            Fill(new Rect(r.x + r.width * next - 12f, y - 14f, 24f, 24f), Gold, 12f);
            return next;
        }

        public static bool Toggle(Rect r, bool on)
        {
            Fill(r, on ? Green : Hex(0xB9AF98), r.height * 0.5f);
            float knob = r.height - 8f;
            Fill(new Rect(on ? r.xMax - knob - 4f : r.x + 4f, r.y + 4f, knob, knob), Color.white, knob * 0.5f);
            return Clicked(r) ? !on : on;
        }

        public static bool Clicked(Rect r)
        {
            if (!GUI.Button(Px(r), GUIContent.none, GUIStyle.none))
            {
                return false;
            }

            Click();
            return true;
        }

        public static void Click()
        {
            OfficeAmbienceAndFoleyManager.EnsureInstance().PlayUiClick();
        }

        // ------------------------------------------------------------------

        /// <summary>Smoothly moves between 0 and 1. Kept per control.</summary>
        public static float HoverAmount(string key, bool on)
        {
            Hover.TryGetValue(key, out float value);
            if (Event.current.type == EventType.Repaint)
            {
                value = Mathf.MoveTowards(value, on ? 1f : 0f, Time.unscaledDeltaTime * 7f);
                Hover[key] = value;
            }

            return value;
        }

        public static Color Hex(int rgb, float alpha = 1f)
        {
            return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, alpha);
        }

        /// <summary>Unity draws menu colours without converting them, which makes them pale. This undoes that.</summary>
        private static Color OnScreen(Color color)
        {
            return QualitySettings.activeColorSpace == ColorSpace.Linear ? color.linear : color;
        }

        /// <summary>Builds already convert text colours themselves. Only the editor's Game view doesn't.</summary>
        private static Color TextColor(Color color)
        {
#if UNITY_EDITOR
            return OnScreen(color);
#else
            return color;
#endif
        }

        private static Color Tint(Color color)
        {
            Color gui = GUI.color;
            Color screen = OnScreen(color);
            return new Color(screen.r * gui.r, screen.g * gui.g, screen.b * gui.b, screen.a * gui.a);
        }

        private static int Pixels(int size)
        {
            return Mathf.Max(8, Mathf.RoundToInt(size * _scale));
        }

        private static GUIStyle Style(Face face, int size, TextAnchor anchor, bool wrap)
        {
            int pixels = Pixels(size);
            (Face, int, TextAnchor, bool) key = (face, pixels, anchor, wrap);
            if (!Styles.TryGetValue(key, out GUIStyle style))
            {
                if (Styles.Count > 400)
                {
                    Styles.Clear(); // the window was resized many times
                }

                style = new GUIStyle
                {
                    fontSize = pixels,
                    alignment = anchor,
                    wordWrap = wrap,
                    clipping = TextClipping.Overflow,
                    richText = false
                };
                switch (face)
                {
                    case Face.Display:
                        UiTheme.ApplyDisplayFont(style);
                        break;
                    case Face.Mono:
                        UiTheme.ApplyMonoFont(style);
                        break;
                    default:
                        UiTheme.ApplyBodyFont(style);
                        break;
                }

                Styles[key] = style;
            }

            return style;
        }
    }
}
