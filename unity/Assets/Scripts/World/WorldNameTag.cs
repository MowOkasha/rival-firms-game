using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Small floating name that always faces the viewer upright, stays readable at a distance,
    /// fades out when far away and is hidden behind walls.
    /// </summary>
    public class WorldNameTag : MonoBehaviour
    {
        private const float FadeMetres = 3f;

        private TextMesh _text;
        private TextMesh _shadow;
        private Color _color = Color.white;
        private float _maxDistance = 16f;
        private float _size = 1f;
        private bool _hidden;
        private static Material _material;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _material = null;
        }

        public static WorldNameTag Create(Transform parent, float height, float size, float maxDistance)
        {
            GameObject root = new GameObject("NameTag");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(0f, height, 0f);
            WorldNameTag tag = root.AddComponent<WorldNameTag>();
            tag._size = size;
            tag._maxDistance = maxDistance;
            tag._shadow = CreateText(root.transform, "Shadow", new Vector3(0.006f, -0.006f, 0.004f));
            tag._text = CreateText(root.transform, "Text", Vector3.zero);
            tag.LateUpdate();
            return tag;
        }

        public void Set(string text, Color color)
        {
            if (_text.text != text)
            {
                _text.text = text;
                _shadow.text = text;
            }

            _color = color;
        }

        public void SetHeight(float height)
        {
            transform.localPosition = new Vector3(0f, height, 0f);
        }

        public void SetSize(float size)
        {
            _size = size;
        }

        public void SetHidden(bool hidden)
        {
            _hidden = hidden;
        }

        private void LateUpdate()
        {
            Camera viewer = NetworkedPlayerController.LocalPlayer != null ? NetworkedPlayerController.LocalPlayer.ViewCamera : Camera.main;
            float distance = viewer != null ? Vector3.Distance(viewer.transform.position, transform.position) : float.MaxValue;
            float alpha = _hidden ? 0f : Mathf.Clamp01((_maxDistance - distance) / FadeMetres);
            bool visible = alpha > 0.01f;
            _text.gameObject.SetActive(visible);
            _shadow.gameObject.SetActive(visible);
            if (!visible)
            {
                return;
            }

            // Match the camera exactly, so the text is never skewed or edge-on.
            transform.rotation = viewer.transform.rotation;
            float scale = _size * Mathf.Clamp(distance / 5f, 0.8f, 2.2f);
            Vector3 parentScale = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
            transform.localScale = new Vector3(scale / parentScale.x, scale / parentScale.y, scale / parentScale.z);
            _text.color = new Color(_color.r, _color.g, _color.b, alpha);
            _shadow.color = new Color(0f, 0f, 0f, alpha * 0.65f);
        }

        private static TextMesh CreateText(Transform parent, string name, Vector3 offset)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = offset;
            TextMesh text = go.AddComponent<TextMesh>();
            Font font = UiTheme.WorldFont;
            text.font = font;
            text.fontSize = 64;
            text.characterSize = 0.022f;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            if (_material == null)
            {
                _material = new Material(Shader.Find("RivalFirms/WorldTextDepthTested")) { color = Color.white };
                _material.mainTexture = font.material.mainTexture;
            }

            go.GetComponent<MeshRenderer>().sharedMaterial = _material;
            return text;
        }
    }
}
