using UnityEngine;

namespace RivalFirms
{
    /// <summary>A small set far below the office where a live copy of your character poses for <see cref="RoleIntro"/>.</summary>
    public class RoleStage : MonoBehaviour
    {
        private CharacterVisual _body;
        private Transform _hand;
        private Camera _lens;
        private Material _wall;
        private string _key = string.Empty;
        private FirmRole _role;
        private ItemType _item;
        private float _born;

        public RenderTexture Picture { get; private set; }

        public static RoleStage Build()
        {
            GameObject root = new GameObject("RoleStage");
            root.transform.position = new Vector3(40f, -140f, 0f);
            return root.AddComponent<RoleStage>();
        }

        private void Awake()
        {
            _born = Time.unscaledTime;
            _body = CharacterVisual.Spawn(transform);
            _hand = new GameObject("Hand").transform;
            _hand.SetParent(transform, false);
            _wall = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            _wall.SetFloat("_Smoothness", 0f);
            Block("Wall", new Vector3(0f, 2f, -1.6f), new Vector3(9f, 6f, 0.1f));
            Block("Floor", new Vector3(0f, -0.05f, 0f), new Vector3(9f, 0.1f, 5f));
            Lamp(new Vector3(-1.5f, 2.9f, 2.4f), 6.5f, new Color(1f, 0.94f, 0.84f));
            Lamp(new Vector3(1.8f, 1.9f, 1.6f), 1.5f, new Color(0.80f, 0.88f, 1f));
            Lamp(new Vector3(0.9f, 2.4f, -1.0f), 2.4f, new Color(1f, 0.85f, 0.65f));

            float aspect = Mathf.Clamp(Screen.width * 0.44f / Mathf.Max(1f, Screen.height), 0.4f, 1.6f);
            int tall = Mathf.Clamp(Screen.height, 540, 1440);
            Picture = new RenderTexture(Mathf.RoundToInt(tall * aspect), tall, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            _lens = new GameObject("Lens").AddComponent<Camera>();
            _lens.transform.SetParent(transform, false);
            _lens.transform.localPosition = new Vector3(0.35f, 1.20f, 3.75f);
            _lens.transform.LookAt(transform.TransformPoint(new Vector3(0f, 1.12f, 0f)));
            _lens.fieldOfView = 36f;
            _lens.nearClipPlane = 0.1f;
            _lens.farClipPlane = 12f;
            _lens.targetTexture = Picture;
        }

        private void Block(string name, Vector3 at, Vector3 size)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            Destroy(cube.GetComponent<Collider>());
            cube.transform.SetParent(transform, false);
            cube.transform.localPosition = at;
            cube.transform.localScale = size;
            cube.GetComponent<Renderer>().sharedMaterial = _wall;
        }

        private void Lamp(Vector3 at, float intensity, Color color)
        {
            Light lamp = new GameObject("Lamp").AddComponent<Light>();
            lamp.transform.SetParent(transform, false);
            lamp.transform.localPosition = at;
            lamp.type = LightType.Point;
            lamp.range = 8f;
            lamp.intensity = intensity;
            lamp.color = color;
        }

        public void Dress(NetworkedPlayerController player)
        {
            string key = $"{player.displayName}|{player.firmId}|{player.role}";
            if (_body == null || key == _key)
            {
                return;
            }

            _key = key;
            _role = player.role;
            _body.ApplyLook(new CharacterLook { name = player.displayName, firm = player.firmId, role = player.role });
            _wall.SetColor("_BaseColor", player.firmId == FirmId.FirmB ? new Color(0.44f, 0.13f, 0.16f) : new Color(0.13f, 0.21f, 0.42f));
            _item = _role switch { FirmRole.Analyst => ItemType.CoffeeCup, FirmRole.ITHacker => ItemType.Wrench, FirmRole.Intern => ItemType.Broom, _ => ItemType.None };
            ItemVisuals.Show(_hand, _item);
        }

        private void LateUpdate()
        {
            if (_body == null)
            {
                return;
            }

            float t = Time.unscaledTime - _born;
            float breath = Mathf.Sin(t * 2.1f);
            _body.transform.localPosition = Vector3.zero;
            _body.PoseStanding(0f, 0f, breath);
            _body.AddMood(_role == FirmRole.Intern ? Mood.Sad : Mood.Happy, t);
            _body.SetMood(_role == FirmRole.Intern ? Mood.Sad : Mood.Happy);
            _body.LookAt(_lens.transform.position, 0.7f);

            float wave = Mathf.SmoothStep(0f, 1f, (t - 0.4f) / 0.3f) * (1f - Mathf.SmoothStep(0f, 1f, (t - 2.6f) / 0.4f));
            if (wave > 0f)
            {
                _body.PointArm(true, transform.TransformPoint(new Vector3(-0.62f + Mathf.Sin(t * 11f) * 0.22f, 2.15f, 0.15f)), wave);
            }

            if (_item != ItemType.None)
            {
                _hand.localPosition = new Vector3(0.25f, _item == ItemType.Broom ? 0.98f : 1.10f + breath * 0.008f, 0.40f);
                _hand.localRotation = Quaternion.Euler(0f, _item == ItemType.CoffeeCup ? 120f : 0f, 0f);
                _body.ReachArm(false, _hand.position - transform.forward * 0.07f + transform.right * 0.04f);
            }
            else
            {
                // The Boss wants you. Specifically you.
                float point = Mathf.SmoothStep(0f, 1f, (t - 2.9f) / 0.3f);
                _body.PointArm(false, _lens.transform.position + Vector3.down * 0.1f, point);
                _body.SetPointing(false, point > 0.5f);
            }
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
