using UnityEngine;

namespace RivalFirms
{
    /// <summary>One puff of smoke. Floats up, grows and is gone.</summary>
    public class SmokePuff : MonoBehaviour
    {
        private const float Life = 1.8f;
        private static Material _material;
        private float _age;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _material = null;
        }

        public static void Spawn(Vector3 at)
        {
            if (_material == null)
            {
                _material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                _material.SetColor("_BaseColor", new Color(0.82f, 0.82f, 0.80f));
                _material.SetFloat("_Smoothness", 0f);
            }

            GameObject puff = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(puff.GetComponent<Collider>());
            puff.name = "SmokePuff";
            puff.transform.SetPositionAndRotation(at, Random.rotation);
            puff.transform.localScale = Vector3.zero;
            Renderer renderer = puff.GetComponent<Renderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            puff.AddComponent<SmokePuff>();
        }

        private void Update()
        {
            _age += Time.deltaTime;
            float t = _age / Life;
            if (t >= 1f)
            {
                Destroy(gameObject);
                return;
            }

            transform.position += new Vector3(Mathf.Sin(_age * 3f) * 0.05f, 0.32f, 0f) * Time.deltaTime;
            transform.Rotate(20f * Time.deltaTime, 35f * Time.deltaTime, 0f);
            transform.localScale = Vector3.one * (0.10f * Mathf.Sin(Mathf.Min(1f, t * 1.15f) * Mathf.PI));
        }
    }
}
