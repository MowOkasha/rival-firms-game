using UnityEngine;

namespace RivalFirms
{
    /// <summary>A thrown item tumbling through the air. Only for show; the host decides what it hits.</summary>
    public class ThrownVisual : MonoBehaviour
    {
        private static AudioClip _thud;
        private static AudioClip _splash;

        private Vector3 _velocity;
        private float _gravity;
        private float _until;
        private Vector3 _spin;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _thud = _splash = null;
        }

        public static ThrownVisual Launch(ItemType item, Vector3 from, Vector3 velocity, float gravity, float seconds)
        {
            GameObject root = new GameObject("Thrown_" + item);
            root.transform.SetPositionAndRotation(from, Quaternion.LookRotation(velocity));
            ItemVisuals.Show(root.transform, item);
            ThrownVisual flight = root.AddComponent<ThrownVisual>();
            flight._velocity = velocity;
            flight._gravity = gravity;
            flight._until = Time.time + seconds;
            flight._spin = new Vector3(620f, 90f, 0f);
            return flight;
        }

        private void Update()
        {
            _velocity.y += _gravity * Time.deltaTime;
            transform.position += _velocity * Time.deltaTime;
            transform.Rotate(_spin * Time.deltaTime, Space.Self);
            if (Time.time > _until)
            {
                Destroy(gameObject);
            }
        }

        public static void PlayImpact(ThrowWeight weight, Vector3 point, bool hitSomeone)
        {
            bool wet = weight == ThrowWeight.Messy;
            _thud ??= Synthesise(false);
            _splash ??= Synthesise(true);
            float loudness = (OfficeAmbienceAndFoleyManager.Instance != null ? OfficeAmbienceAndFoleyManager.Instance.SfxVolume : 1f) * (weight == ThrowWeight.Light ? 0.35f : 0.9f);
            GameObject speaker = new GameObject("ThrowImpact");
            speaker.transform.position = point;
            AudioSource source = speaker.AddComponent<AudioSource>();
            source.clip = wet ? _splash : _thud;
            source.spatialBlend = 1f;
            source.minDistance = 1.5f;
            source.maxDistance = 18f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.pitch = (weight == ThrowWeight.Heavy ? 0.75f : 1.15f) * (hitSomeone ? 1.1f : 0.95f);
            source.volume = loudness;
            source.Play();
            Destroy(speaker, 1.2f);
        }

        private static AudioClip Synthesise(bool wet)
        {
            const int rate = 22050;
            float[] samples = new float[(int)(rate * (wet ? 0.45f : 0.22f))];
            System.Random random = new System.Random(wet ? 7 : 3);
            float low = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)rate;
                float noise = (float)(random.NextDouble() * 2.0 - 1.0);
                low = Mathf.Lerp(low, noise, wet ? 0.35f : 0.08f);
                float fade = Mathf.Exp(-t * (wet ? 9f : 26f));
                samples[i] = Mathf.Clamp((wet ? low * 0.9f : low * 1.6f + Mathf.Sin(t * 2f * Mathf.PI * 130f) * 0.7f) * fade, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(wet ? "Splash" : "Thud", samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }

    /// <summary>A brown puddle where a coffee landed. Dries up by itself.</summary>
    public class CoffeeStain : MonoBehaviour
    {
        private const float Seconds = 25f;
        private static Material _material;

        private float _born;

        public static void Place(Vector3 point, Vector3 normal)
        {
            GameObject stain = GameObject.CreatePrimitive(PrimitiveType.Quad);
            stain.name = "CoffeeStain";
            Destroy(stain.GetComponent<Collider>());
            stain.transform.SetPositionAndRotation(point + normal * 0.012f, Quaternion.LookRotation(-normal) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)));
            if (_material == null)
            {
                _material = new Material(Shader.Find("RivalFirms/WorldTextDepthTested"))
                {
                    mainTexture = CoffeeSplatOverlay.Splat,
                    color = new Color(0.085f, 0.040f, 0.016f, 0.92f)
                };
            }

            // The text shader takes its colour from the vertices.
            Mesh mesh = stain.GetComponent<MeshFilter>().mesh;
            mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            stain.GetComponent<Renderer>().sharedMaterial = _material;
            stain.AddComponent<CoffeeStain>()._born = Time.time;
        }

        private void Update()
        {
            float age = (Time.time - _born) / Seconds;
            float spread = Mathf.SmoothStep(0.2f, 1f, Mathf.Clamp01((Time.time - _born) * 5f));
            transform.localScale = Vector3.one * (0.75f * spread * Mathf.Clamp01((1f - age) * 6f));
            if (age >= 1f)
            {
                Destroy(gameObject);
            }
        }
    }
}
