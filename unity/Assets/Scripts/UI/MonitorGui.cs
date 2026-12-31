using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Redirects an IMGUI window from the player's screen onto a texture, and maps the mouse from the
    /// 3D monitor glass back into that window. Call Begin/End around the drawing code inside OnGUI.
    /// </summary>
    public static class MonitorGui
    {
        private const float VirtualHeight = 720f;
        private const float MaxScale = 1.5f;

        private static Matrix4x4 _previousMatrix;
        private static RenderTexture _previousTarget;
        private static bool _drawing;

        /// <summary>
        /// Must be a linear texture: drawing IMGUI into an sRGB one breaks its size and washes out the colours.
        /// The LiveMonitorScreen shader decodes it.
        /// </summary>
        public static RenderTexture CreateTexture(float aspect, string name)
        {
            Vector2 size = VirtualSize(aspect);
            float scale = FittingScale(size);
            RenderTexture texture = new RenderTexture((int)(size.x * scale), (int)(size.y * scale), 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
            {
                name = name,
                useMipMap = true,
                autoGenerateMips = false,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4
            };
            texture.Create();
            return texture;
        }

        /// <summary>
        /// Unity always draws OnGUI into a region the size of the game window, even on a texture,
        /// so a monitor texture can never be larger than the window. Recreates it if the window shrank.
        /// </summary>
        public static void EnsureTexture(ref RenderTexture texture, float aspect, string name)
        {
            if (texture != null && texture.width <= Screen.width && texture.height <= Screen.height)
            {
                return;
            }

            if (texture != null)
            {
                texture.Release();
                Object.Destroy(texture);
            }

            texture = CreateTexture(aspect, name);
        }

        private static float FittingScale(Vector2 size)
        {
            return Mathf.Min(MaxScale, Screen.width / size.x, Screen.height / size.y);
        }

        /// <summary>
        /// Starts drawing to <paramref name="target"/>. Leave <paramref name="monitor"/> null for idle screens,
        /// which never react to the mouse.
        /// </summary>
        public static Rect Begin(RenderTexture target, float aspect, MonitorScreen monitor, Camera viewer)
        {
            Vector2 size = VirtualSize(aspect);
            float pixels = target.width / size.x;
            Vector3 scale = new Vector3(pixels, pixels, 1f);
            Event current = Event.current;
            _previousMatrix = GUI.matrix;
            _drawing = current.type == EventType.Repaint;

            if (_drawing)
            {
                _previousTarget = RenderTexture.active;
                RenderTexture.active = target;
                GL.PushMatrix();
                GL.LoadPixelMatrix(0f, Screen.width, Screen.height, 0f);
                GL.Clear(true, true, Color.black);
                GUI.matrix = Matrix4x4.Scale(scale);
            }
            else
            {
                // Slide the window so the spot under the cursor on the glass sits under the real cursor.
                Vector2 mouse = current.mousePosition;
                Vector2 virtualMouse = new Vector2(-10000f, -10000f);
                if (monitor != null && viewer != null)
                {
                    Ray ray = viewer.ScreenPointToRay(new Vector3(mouse.x, Screen.height - mouse.y, 0f));
                    if (monitor.TryGetScreenPoint(ray, out Vector2 uv))
                    {
                        virtualMouse = new Vector2(uv.x * size.x, (1f - uv.y) * size.y);
                    }
                }

                Vector2 offset = mouse - Vector2.Scale(virtualMouse, scale);
                GUI.matrix = Matrix4x4.TRS(offset, Quaternion.identity, scale);
            }

            return new Rect(0f, 0f, size.x, size.y);
        }

        public static void End(RenderTexture target)
        {
            GUI.matrix = _previousMatrix;
            if (!_drawing)
            {
                return;
            }

            _drawing = false;
            GL.PopMatrix();
            RenderTexture.active = _previousTarget;
            _previousTarget = null;
            if (target != null && target.useMipMap)
            {
                target.GenerateMips();
            }
        }

        private static Vector2 VirtualSize(float aspect)
        {
            return new Vector2(Mathf.Round(VirtualHeight * Mathf.Clamp(aspect, 1.1f, 2.4f)), VirtualHeight);
        }

        private static GUIStyle _logoNameStyle;
        private static GUIStyle _logoSubStyle;

        /// <summary>The firm's mark in the middle of an unused computer's desktop.</summary>
        public static void DrawFirmLogo(Rect area, FirmId firm)
        {
            if (_logoNameStyle == null)
            {
                _logoNameStyle = new GUIStyle(GUI.skin.label) { fontSize = 60, alignment = TextAnchor.MiddleCenter, wordWrap = false };
                UiTheme.ApplyDisplayFont(_logoNameStyle);
                _logoSubStyle = new GUIStyle(GUI.skin.label) { fontSize = 17, alignment = TextAnchor.MiddleCenter, wordWrap = false };
                UiTheme.ApplyBodyFont(_logoSubStyle);
                _logoSubStyle.normal.textColor = new Color(0.34f, 0.36f, 0.40f);
            }

            bool coldman = firm == FirmId.FirmB;
            Color brand = coldman ? new Color(0.50f, 0.12f, 0.17f) : new Color(0.11f, 0.20f, 0.45f);
            Color old = GUI.color;
            float centreX = area.center.x;
            float y = area.center.y - 92f;

            // Three rising bars as the mark.
            GUI.color = brand;
            for (int i = 0; i < 3; i++)
            {
                float height = 26f + i * 22f;
                GUI.DrawTexture(new Rect(centreX - 47f + i * 34f, y + 72f - height, 26f, height), Texture2D.whiteTexture);
            }

            GUI.color = old;
            _logoNameStyle.normal.textColor = brand;
            GUI.Label(new Rect(area.x, y + 78f, area.width, 72f), FirmNames.GetUpper(firm), _logoNameStyle);
            GUI.Label(new Rect(area.x, y + 146f, area.width, 28f), "Sit down to log in", _logoSubStyle);
        }
    }
}
