using UnityEngine;

namespace RivalFirms
{
    /// <summary>Coffee in the face: brown splats over the whole screen that run down and slowly clear.</summary>
    public class CoffeeSplatOverlay : MonoBehaviour
    {
        private struct Blob
        {
            public Vector2 Centre;
            public float Size;
            public float Angle;
            public float Run;
            public Color Color;
        }

        private static CoffeeSplatOverlay _instance;
        private static Texture2D _splat;

        private Blob[] _blobs = new Blob[0];
        private float _start;
        private float _seconds;

        public static bool IsShowing => _instance != null && Time.time < _instance._start + _instance._seconds;

        /// <summary>White splat shape with soft edges and stray drops.</summary>
        public static Texture2D Splat
        {
            get
            {
                if (_splat == null)
                {
                    _splat = MakeSplat();
                }

                return _splat;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
            _splat = null;
        }

        public static void Show(float seconds)
        {
            if (_instance == null)
            {
                _instance = new GameObject("CoffeeSplatOverlay").AddComponent<CoffeeSplatOverlay>();
            }

            _instance.Begin(seconds);
        }

        private void Begin(float seconds)
        {
            _start = Time.time;
            _seconds = seconds;
            _blobs = new Blob[9];
            for (int i = 0; i < _blobs.Length; i++)
            {
                // One right in the middle, the rest all over.
                Vector2 centre = i == 0 ? new Vector2(0.5f, 0.46f) : new Vector2(Random.Range(0.05f, 0.95f), Random.Range(0.02f, 0.85f));
                float shade = Random.Range(0.8f, 1.15f);
                _blobs[i] = new Blob
                {
                    Centre = centre,
                    Size = i == 0 ? 1.35f : Random.Range(0.45f, 0.95f),
                    Angle = Random.Range(0f, 360f),
                    Run = Random.Range(0.05f, 0.20f),
                    Color = new Color(0.34f * shade, 0.20f * shade, 0.10f * shade, 0.97f)
                };
            }
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || !IsShowing)
            {
                return;
            }

            GUI.depth = -20;
            float t = (Time.time - _start) / _seconds;
            float clear = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.55f) / 0.45f));
            float height = Screen.height;
            Matrix4x4 before = GUI.matrix;
            foreach (Blob blob in _blobs)
            {
                float size = blob.Size * height * Mathf.SmoothStep(0.55f, 1f, Mathf.Clamp01(t * 25f));
                Vector2 centre = new Vector2(blob.Centre.x * Screen.width, (blob.Centre.y + blob.Run * t) * height);
                Color color = blob.Color.linear; // menu drawing doesn't convert colours itself
                color.a *= clear;
                GUI.matrix = before * Matrix4x4.TRS(centre, Quaternion.Euler(0f, 0f, blob.Angle), Vector3.one);
                GUI.DrawTexture(new Rect(-size * 0.5f, -size * 0.5f, size, size), Splat, ScaleMode.StretchToFill, true, 0f, color, 0f, 0f);
            }

            GUI.matrix = before;
        }

        private static Texture2D MakeSplat()
        {
            const int size = 256;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            System.Random random = new System.Random(11);
            Vector3[] drops = new Vector3[16];
            for (int i = 0; i < drops.Length; i++)
            {
                float angle = i / (float)drops.Length * Mathf.PI * 2f + (float)random.NextDouble() * 0.3f;
                float reach = 0.30f + (float)random.NextDouble() * 0.14f;
                drops[i] = new Vector3(0.5f + Mathf.Cos(angle) * reach, 0.5f + Mathf.Sin(angle) * reach, 0.018f + (float)random.NextDouble() * 0.030f);
            }

            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2((x + 0.5f) / size, (y + 0.5f) / size);
                    Vector2 d = p - new Vector2(0.5f, 0.5f);
                    float angle = Mathf.Atan2(d.y, d.x);
                    float edge = 0.255f + Mathf.Sin(angle * 7f) * 0.035f + Mathf.Sin(angle * 13f + 1.7f) * 0.028f + Mathf.Sin(angle * 3f + 0.6f) * 0.022f;
                    float inside = edge - d.magnitude;
                    foreach (Vector3 drop in drops)
                    {
                        inside = Mathf.Max(inside, drop.z - (p - new Vector2(drop.x, drop.y)).magnitude);
                    }

                    byte alpha = (byte)(Mathf.Clamp01(inside * 110f) * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, alpha);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }
    }
}
