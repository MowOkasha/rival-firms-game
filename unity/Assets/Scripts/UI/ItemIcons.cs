using System.Collections.Generic;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>Takes one picture of each item's 3D model, for the bar at the bottom of the screen.</summary>
    public class ItemIcons : MonoBehaviour
    {
        private const int Size = 256;
        private static ItemIcons _instance;
        private readonly Dictionary<ItemType, Texture2D> _done = new Dictionary<ItemType, Texture2D>();
        private ItemType _taking;
        private Transform _stand;
        private Camera _lens;
        private RenderTexture _film;
        private int _wait;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _instance = null;

        /// <summary>The picture, or null for the first few frames. Ask again.</summary>
        public static Texture2D Of(ItemType item)
        {
            if (item == ItemType.None)
            {
                return null;
            }

            if (_instance == null)
            {
                _instance = new GameObject("ItemIcons").AddComponent<ItemIcons>();
            }

            if (_instance._done.TryGetValue(item, out Texture2D picture))
            {
                return picture;
            }

            if (_instance._taking == ItemType.None)
            {
                _instance.Begin(item);
            }

            return null;
        }

        private void Awake()
        {
            transform.position = new Vector3(-60f, -140f, 0f);
            _stand = new GameObject("Stand").transform;
            _stand.SetParent(transform, false);
            _film = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            _lens = new GameObject("Lens").AddComponent<Camera>();
            _lens.transform.SetParent(transform, false);
            _lens.enabled = false;
            _lens.clearFlags = CameraClearFlags.SolidColor;
            _lens.backgroundColor = new Color(0.22f, 0.26f, 0.34f, 1f);
            _lens.fieldOfView = 24f;
            _lens.nearClipPlane = 0.05f;
            _lens.farClipPlane = 8f;
            _lens.targetTexture = _film;
            Lamp(new Vector3(-0.9f, 1.3f, -1.6f), 5f);
            Lamp(new Vector3(1.3f, 0.4f, -1.2f), 2f);
        }

        private void Lamp(Vector3 at, float intensity)
        {
            Light lamp = new GameObject("Lamp").AddComponent<Light>();
            lamp.transform.SetParent(transform, false);
            lamp.transform.localPosition = at;
            lamp.type = LightType.Point;
            lamp.range = 5f;
            lamp.intensity = intensity;
        }

        private void Begin(ItemType item)
        {
            _taking = item;
            _wait = 3;
            _stand.gameObject.SetActive(true);
            GameObject model = ItemVisuals.Show(_stand, item);
            if (model == null)
            {
                _done[item] = null;
                _taking = ItemType.None;
                return;
            }

            _stand.localRotation = Quaternion.Euler(-14f, 148f, item == ItemType.Broom || item == ItemType.Wrench || item == ItemType.BonkMallet || item == ItemType.WireCutters ? -38f : 0f);
            Bounds box = new Bounds(_stand.position, Vector3.zero);
            bool first = true;
            foreach (Renderer part in model.GetComponentsInChildren<Renderer>())
            {
                if (first)
                {
                    box = part.bounds;
                    first = false;
                }
                else
                {
                    box.Encapsulate(part.bounds);
                }
            }

            float away = box.extents.magnitude / Mathf.Sin(12f * Mathf.Deg2Rad) * 0.86f;
            _lens.transform.position = box.center + Vector3.back * Mathf.Max(0.12f, away);
        }

        private void LateUpdate()
        {
            if (_taking == ItemType.None || --_wait > 0)
            {
                return;
            }

            _lens.Render();
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = _film;
            Texture2D picture = new Texture2D(Size, Size, TextureFormat.RGB24, true) { hideFlags = HideFlags.HideAndDontSave };
            picture.ReadPixels(new Rect(0f, 0f, Size, Size), 0, 0);
            picture.Apply(true);
            RenderTexture.active = before;
            _done[_taking] = picture;
            _taking = ItemType.None;
            _stand.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            foreach (Texture2D picture in _done.Values)
            {
                Destroy(picture);
            }

            _lens.targetTexture = null;
            _film.Release();
            Destroy(_film);
        }
    }
}
