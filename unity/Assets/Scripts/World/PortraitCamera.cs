using UnityEngine;

namespace RivalFirms
{
    /// <summary>A tiny set far below the office with a copy of your head and shoulders, filmed from the side.</summary>
    public class PortraitCamera : MonoBehaviour
    {
        private const int Pixels = 320;

        private CharacterVisual _body;
        private Camera _lens;
        private Material _wall;
        private GameObject _goggles;
        private string _key = string.Empty;
        private Mood _mood;
        private float _changed;
        private float _happy;
        private float _sad;

        public RenderTexture Picture { get; private set; }

        public static PortraitCamera Build()
        {
            GameObject root = new GameObject("PortraitCamera");
            DontDestroyOnLoad(root);
            root.transform.position = new Vector3(-20f, -140f, 0f);
            return root.AddComponent<PortraitCamera>();
        }

        private void Awake()
        {
            _body = CharacterVisual.Spawn(transform);
            _wall = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            _wall.SetFloat("_Smoothness", 0f);
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(wall.GetComponent<Collider>());
            wall.transform.SetParent(transform, false);
            wall.transform.localPosition = new Vector3(0f, 1.5f, -1.1f);
            wall.transform.localScale = new Vector3(5f, 4f, 0.1f);
            wall.GetComponent<Renderer>().sharedMaterial = _wall;
            Lamp(new Vector3(-0.9f, 2.3f, 1.5f), 3.4f);
            Lamp(new Vector3(1.2f, 1.6f, 1.1f), 0.9f);

            Picture = new RenderTexture(Pixels, Pixels, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            _lens = new GameObject("Lens").AddComponent<Camera>();
            _lens.transform.SetParent(transform, false);
            _lens.transform.localPosition = new Vector3(0f, 1.64f, 2.2f);
            _lens.transform.localRotation = Quaternion.Euler(1.5f, 180f, 0f);
            _lens.fieldOfView = 19f;
            _lens.nearClipPlane = 0.1f;
            _lens.farClipPlane = 6f;
            _lens.targetTexture = Picture;
        }

        private void Lamp(Vector3 at, float intensity)
        {
            Light lamp = new GameObject("Lamp").AddComponent<Light>();
            lamp.transform.SetParent(transform, false);
            lamp.transform.localPosition = at;
            lamp.type = LightType.Point;
            lamp.range = 5f;
            lamp.intensity = intensity;
            lamp.color = new Color(1f, 0.95f, 0.88f);
            lamp.shadows = LightShadows.None;
        }

        /// <summary>Your own clothes, whatever anybody else thinks they see.</summary>
        public void Show(NetworkedPlayerController player, Mood mood)
        {
            if (_body == null)
            {
                return;
            }

            bool robbed = player.TryGetComponent(out BonkIdentityController bonk) && bonk.hasSuitStolen;
            bool team = DayEventManager.InBattle;
            string key = $"{player.displayName}|{player.firmId}|{player.role}|{robbed}|{team}";
            if (key != _key)
            {
                _key = key;
                _body.ApplyLook(new CharacterLook { name = player.displayName, firm = player.firmId, role = player.role, undershirt = robbed, team = team });
                _wall.SetColor("_BaseColor", player.firmId == FirmId.FirmB ? new Color(0.50f, 0.17f, 0.20f) : player.firmId == FirmId.FirmA ? new Color(0.17f, 0.27f, 0.52f) : new Color(0.30f, 0.32f, 0.36f));
            }

            bool goggles = player.TryGetComponent(out PlayerGadgets gadgets) && gadgets.gogglesOn;
            if (goggles && _goggles == null)
            {
                _goggles = PlayerGadgets.PutGogglesOn(_body.head);
            }

            if (_goggles != null)
            {
                _goggles.SetActive(goggles);
            }

            if (mood != _mood)
            {
                _mood = mood;
                _changed = Time.unscaledTime;
            }
        }

        private void LateUpdate()
        {
            // Every other frame is plenty for a picture this small.
            _lens.enabled = Time.frameCount % 2 == 0;
            if (_body == null)
            {
                return;
            }

            float t = Time.unscaledTime;
            float ease = 1f - Mathf.Exp(-7f * Time.unscaledDeltaTime);
            _happy = Mathf.Lerp(_happy, _mood == Mood.Happy ? 1f : 0f, ease);
            _sad = Mathf.Lerp(_sad, _mood == Mood.Sad ? 1f : 0f, ease);
            float calm = Mathf.Clamp01(1f - _happy - _sad);

            _body.PoseStanding(0f, 0f, Mathf.Sin(t * 2.1f));
            _body.SetMood(_mood);

            // A hop when the face changes, a bounce while happy, a sob while sad.
            float since = t - _changed;
            float pop = since < 0.35f ? Mathf.Sin(since / 0.35f * Mathf.PI) * 0.05f : 0f;
            float bounce = Mathf.Abs(Mathf.Sin(t * 5.2f)) * 0.028f * _happy;
            float sob = (Mathf.Sin(t * 13f) * 0.006f - 0.03f) * _sad;
            _body.transform.localPosition = new Vector3(0f, pop + bounce + sob, 0f);
            _body.transform.localRotation = Quaternion.Euler(0f, -32f, 0f);

            // Now and then a glance at something more interesting than work.
            float glance = Mathf.Sin(t * 0.37f) + Mathf.Sin(t * 0.83f + 1.4f);
            float yaw = Mathf.Clamp((Mathf.Abs(glance) - 0.9f) * 1.6f, 0f, 1f) * Mathf.Sign(glance) * 24f * calm + 14f + Mathf.Sin(t * 1.5f) * 7f * _happy + Mathf.Sin(t * 1.1f) * 9f * _sad;
            float pitch = Mathf.Sin(t * 0.9f) * 1.5f - 6f * _happy + 13f * _sad;
            float roll = Mathf.Sin(t * 2.6f) * 5f * _happy + 5f * _sad;
            _body.head.localRotation = Quaternion.Euler(pitch, yaw, roll);
        }

        private void OnDestroy()
        {
            _lens.targetTexture = null;
            Picture.Release();
            Destroy(Picture);
            Destroy(_wall);
        }
    }
}
