using UnityEngine;

namespace RivalFirms
{
    /// <summary>Blocky flames with a flickering light, for anything that can burn.</summary>
    public class FireVisual : MonoBehaviour
    {
        public const float PutOutSeconds = 2f;

        private Transform[] _flames;
        private Light _light;
        private static Material[] _materials;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _materials = null;
        }

        public static bool Holds(NetworkedPlayerController player, ItemType item)
        {
            return player != null && player.TryGetComponent(out PlayerInventory inventory) && inventory.visibleHandItem == item;
        }

        /// <summary>A lighter in the hand or the pocket.</summary>
        public static bool HasLighter(NetworkedPlayerController player)
        {
            return player != null && player.TryGetComponent(out PlayerInventory inventory) && inventory.Has(ItemType.Lighter);
        }

        public static FireVisual Create(Transform parent, Vector3 at, float size, bool smoke = true)
        {
            GameObject root = new GameObject("Fire");
            root.transform.SetParent(parent, false);
            root.transform.position = at;
            root.transform.localScale = Vector3.one * size;
            FireVisual fire = root.AddComponent<FireVisual>();
            fire.Build();
            if (smoke)
            {
                Effects.FireSmoke(root.transform, size);
            }

            return fire;
        }

        private float _strength = 2.4f;

        /// <summary>How far the light reaches and how bright it is.</summary>
        public void SetGlow(float range, float strength)
        {
            _light.range = range;
            _strength = strength;
        }

        private void Build()
        {
            if (_materials == null || _materials[0] == null)
            {
                Color[] colors = { new Color(1f, 0.24f, 0.05f), new Color(1f, 0.54f, 0.06f), new Color(1f, 0.80f, 0.16f) };
                _materials = new Material[colors.Length];
                for (int i = 0; i < colors.Length; i++)
                {
                    _materials[i] = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    _materials[i].SetColor("_BaseColor", colors[i]);
                    _materials[i].EnableKeyword("_EMISSION");
                    _materials[i].SetColor("_EmissionColor", colors[i] * 2.4f);
                }
            }

            Vector3[] offsets = { new Vector3(0f, 0.12f, 0f), new Vector3(-0.13f, 0.05f, 0.09f), new Vector3(0.13f, 0.07f, -0.08f) };
            _flames = new Transform[offsets.Length];
            for (int i = 0; i < offsets.Length; i++)
            {
                GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(cube.GetComponent<Collider>());
                cube.transform.SetParent(transform, false);
                cube.transform.localPosition = offsets[i];
                cube.GetComponent<Renderer>().sharedMaterial = _materials[i];
                _flames[i] = cube.transform;
            }

            _light = new GameObject("FireLight").AddComponent<Light>();
            _light.transform.SetParent(transform, false);
            _light.transform.localPosition = Vector3.up * 0.5f;
            _light.type = LightType.Point;
            _light.color = new Color(1f, 0.45f, 0.12f);
            _light.range = 4.5f;
            Update();
        }

        private void Update()
        {
            for (int i = 0; i < _flames.Length; i++)
            {
                float phase = Time.time * (11f + i * 2.4f) + i * 1.2f;
                float wide = 0.24f + Mathf.Sin(phase * 0.8f) * 0.05f;
                _flames[i].localScale = new Vector3(wide, 0.34f + Mathf.Abs(Mathf.Sin(phase)) * 0.28f, wide);
                _flames[i].Rotate(Vector3.up, (50f + i * 22f) * Time.deltaTime, Space.Self);
            }

            _light.intensity = _strength * (1f + Mathf.Sin(Time.time * 12f) * 0.2f);
        }
    }
}
