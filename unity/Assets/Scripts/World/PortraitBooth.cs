using System.Collections;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Takes a front-on photo of a player's character for the slide deck: a copy in the same clothes, far below the
    /// office, in front of its own camera.
    /// </summary>
    public class PortraitBooth : MonoBehaviour
    {
        private const int Size = 384;

        private static PortraitBooth _instance;

        private Texture2D _photo;
        private string _photoOf = string.Empty;
        private bool _busy;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
        }

        /// <summary>The photo, or null while it is being taken. Ask again on later frames.</summary>
        public static Texture PhotoOf(string playerName, FirmId firm, FirmRole role)
        {
            if (_instance == null)
            {
                _instance = new GameObject("PortraitBooth").AddComponent<PortraitBooth>();
                _instance.transform.position = new Vector3(0f, -120f, 0f);
            }

            string key = $"{playerName}|{firm}|{role}";
            if (_instance._photoOf != key && !_instance._busy)
            {
                _instance.StartCoroutine(_instance.Take(key, playerName, firm, role));
            }

            return _instance._photoOf == key ? _instance._photo : null;
        }

        private void OnDestroy()
        {
            Destroy(_photo);
        }

        private IEnumerator Take(string key, string playerName, FirmId firm, FirmRole role)
        {
            _busy = true;
            CharacterVisual body = CharacterVisual.Spawn(transform);
            if (body == null)
            {
                _photoOf = key;
                _busy = false;
                yield break;
            }

            body.ApplyLook(new CharacterLook { name = playerName, firm = firm, role = role });
            body.PoseStanding(0f, 0f, 0f);

            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(wall.GetComponent<Collider>());
            wall.transform.SetParent(transform, false);
            wall.transform.localPosition = new Vector3(0f, 1.5f, -0.9f);
            wall.transform.localScale = new Vector3(4f, 4f, 0.05f);
            Material paper = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            paper.SetColor("_BaseColor", firm == FirmId.FirmB ? new Color(0.62f, 0.27f, 0.28f) : new Color(0.32f, 0.45f, 0.68f));
            paper.SetFloat("_Smoothness", 0f);
            wall.GetComponent<Renderer>().sharedMaterial = paper;

            AddLight(new Vector3(-0.9f, 2.3f, 1.4f), 2.4f);
            AddLight(new Vector3(1.1f, 1.7f, 1.2f), 0.5f);

            RenderTexture target = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Camera lens = new GameObject("Lens").AddComponent<Camera>();
            lens.transform.SetParent(transform, false);
            lens.transform.localPosition = new Vector3(0f, 1.52f, 1.75f);
            lens.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            lens.fieldOfView = 30f;
            lens.farClipPlane = 6f;
            lens.targetTexture = target;

            // Two frames: one for the new lights to register, one to draw.
            yield return null;
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();

            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = target;
            Destroy(_photo);
            _photo = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            _photo.ReadPixels(new Rect(0f, 0f, Size, Size), 0, 0);
            _photo.Apply();
            RenderTexture.active = previous;

            lens.targetTexture = null;
            target.Release();
            Destroy(target);
            Destroy(paper);
            foreach (Transform child in transform)
            {
                Destroy(child.gameObject);
            }

            _photoOf = key;
            _busy = false;
        }

        private void AddLight(Vector3 position, float intensity)
        {
            Light light = new GameObject("BoothLight").AddComponent<Light>();
            light.transform.SetParent(transform, false);
            light.transform.localPosition = position;
            light.type = LightType.Point;
            light.range = 5f;
            light.intensity = intensity;
            light.color = new Color(1f, 0.95f, 0.88f);
        }
    }
}
