using System.Text;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>Dark text on a pale card that faces the viewer and pops away when the line is over.</summary>
    public class SpeechBubble : MonoBehaviour
    {
        private const float MaxDistance = 15f;
        private const int LineLength = 26;

        private static Material _textMaterial;
        private static Material _cardMaterial;

        private TextMesh _text;
        private Transform _card;
        private float _until;
        private float _shownAt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _textMaterial = null;
            _cardMaterial = null;
        }

        public static SpeechBubble Create(Transform parent)
        {
            GameObject root = new GameObject("SpeechBubble");
            root.transform.SetParent(parent, false);
            SpeechBubble bubble = root.AddComponent<SpeechBubble>();
            Shader shader = Shader.Find("RivalFirms/WorldTextDepthTested");
            if (_textMaterial == null)
            {
                _textMaterial = new Material(shader) { color = Color.white, mainTexture = UiTheme.WorldFont.material.mainTexture, renderQueue = 3012 };
                _cardMaterial = new Material(shader) { color = new Color(0.97f, 0.95f, 0.88f, 0.94f), mainTexture = Texture2D.whiteTexture, renderQueue = 3010 };
            }

            GameObject card = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(card.GetComponent<Collider>());
            card.transform.SetParent(root.transform, false);
            card.transform.localPosition = new Vector3(0f, 0f, 0.01f);
            MeshRenderer cardRenderer = card.GetComponent<MeshRenderer>();
            cardRenderer.sharedMaterial = _cardMaterial;
            cardRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            bubble._card = card.transform;

            GameObject text = new GameObject("Text");
            text.transform.SetParent(root.transform, false);
            bubble._text = text.AddComponent<TextMesh>();
            bubble._text.font = UiTheme.WorldFont;
            bubble._text.fontSize = 64;
            bubble._text.characterSize = 0.021f;
            bubble._text.fontStyle = FontStyle.Bold;
            bubble._text.anchor = TextAnchor.MiddleCenter;
            bubble._text.alignment = TextAlignment.Center;
            bubble._text.color = new Color(0f, 0f, 0.01f);
            text.GetComponent<MeshRenderer>().sharedMaterial = _textMaterial;
            return bubble;
        }

        public void Show(string line, float seconds)
        {
            _text.text = Wrap(line);
            _shownAt = Time.time;
            _until = Time.time + seconds;
            Bounds size = _text.GetComponent<MeshRenderer>().localBounds;
            _card.localScale = new Vector3(size.size.x + 0.14f, size.size.y + 0.1f, 1f);
            _card.localPosition = new Vector3(size.center.x, size.center.y, 0.01f);
            gameObject.SetActive(true);
            LateUpdate();
        }

        public void SetHeight(float height)
        {
            transform.localPosition = new Vector3(0f, height, 0f);
        }

        private void LateUpdate()
        {
            Camera viewer = NetworkedPlayerController.LocalPlayer != null ? NetworkedPlayerController.LocalPlayer.ViewCamera : Camera.main;
            if (Time.time >= _until || viewer == null)
            {
                gameObject.SetActive(false);
                return;
            }

            float distance = Vector3.Distance(viewer.transform.position, transform.position);
            transform.rotation = viewer.transform.rotation;
            float pop = Mathf.SmoothStep(0f, 1f, Mathf.Min((Time.time - _shownAt) / 0.14f, (_until - Time.time) / 0.14f));
            transform.localScale = Vector3.one * (distance > MaxDistance ? 0f : pop * Mathf.Clamp(distance / 5f, 0.8f, 2f) * (VictoryStage.IsShowing ? 0.62f : 1f));
        }

        private static string Wrap(string line)
        {
            StringBuilder wrapped = new StringBuilder();
            int column = 0;
            foreach (string word in line.Split(' '))
            {
                if (column > 0 && column + word.Length > LineLength)
                {
                    wrapped.Append('\n');
                    column = 0;
                }
                else if (column > 0)
                {
                    wrapped.Append(' ');
                }

                wrapped.Append(word);
                column += word.Length + 1;
            }

            return wrapped.ToString();
        }
    }
}
