using System;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// The live scene behind the home screen: both Bosses arguing over a desk while their staff scheme behind them.
    /// Built by StylePassBuilder well away from the office, and switched off during a game.
    /// </summary>
    public class MenuStage : MonoBehaviour
    {
        public enum Act
        {
            Argue = 0,
            Hold = 1,
            Sneak = 2,
            Watch = 3
        }

        [Serializable]
        public class Actor
        {
            public CharacterVisual body;
            public string look = "Employee";
            public FirmId firm = FirmId.FirmA;
            public FirmRole role = FirmRole.Analyst;
            public ItemType item = ItemType.None;
            public Act act = Act.Hold;
            public Transform target;
            [NonSerialized] public Transform Hand;
            [NonSerialized] public Vector3 Home;
        }

        [SerializeField] public Actor[] actors = Array.Empty<Actor>();
        [SerializeField] public Transform cameraSpot;
        [SerializeField] public float fieldOfView = 38f;

        public static MenuStage Instance { get; private set; }

        private GameObject _content;
        private Camera _camera;
        private Vector3 _cameraHome;
        private Quaternion _cameraHomeRotation;
        private float _cameraHomeFov;
        private bool _showing;
        private Vector2 _drift;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            Instance = this;
            _content = transform.GetChild(0).gameObject;
            foreach (Actor actor in actors)
            {
                actor.Home = actor.body.transform.localPosition;
                actor.body.ApplyLook(new CharacterLook { name = actor.look, firm = actor.firm, role = actor.role });
                if (actor.item != ItemType.None)
                {
                    actor.Hand = new GameObject("Held").transform;
                    actor.Hand.SetParent(actor.body.transform, false);
                    ItemVisuals.Show(actor.Hand, actor.item);
                }
            }

            GameObject lobby = GameObject.Find("LobbyCamera");
            if (lobby != null && lobby.TryGetComponent(out _camera))
            {
                _cameraHome = _camera.transform.position;
                _cameraHomeRotation = _camera.transform.rotation;
                _cameraHomeFov = _camera.fieldOfView;
            }

            Show(true);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Show(bool show)
        {
            _showing = show;
            _content.SetActive(show);
            if (_camera != null && !show)
            {
                _camera.transform.SetPositionAndRotation(_cameraHome, _cameraHomeRotation);
                _camera.fieldOfView = _cameraHomeFov;
            }
        }

        private void LateUpdate()
        {
            bool wanted = !NetworkServer.active && !NetworkClient.isConnected;
            if (wanted != _showing)
            {
                Show(wanted);
            }

            if (!_showing)
            {
                return;
            }

            float t = Time.unscaledTime;
            for (int i = 0; i < actors.Length; i++)
            {
                Pose(actors[i], t, i);
            }

            MoveCamera(t);
        }

        private static void Pose(Actor actor, float t, int index)
        {
            CharacterVisual body = actor.body;
            Transform root = body.transform;
            float breath = Mathf.Sin(t * 1.7f + index * 1.3f);
            Vector3 target = actor.target != null ? actor.target.position : root.position + root.forward * 3f + Vector3.up * 1.5f;
            switch (actor.act)
            {
                case Act.Argue:
                {
                    // The two Bosses take turns: one jabs a finger while the other leans back.
                    bool first = index % 2 == 0;
                    float turn = Mathf.Sin(t * 0.55f) * (first ? 1f : -1f);
                    float talking = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(turn * 2.5f + 0.5f));
                    float jab = Mathf.Max(0f, Mathf.Sin(t * 8.5f + index)) * talking;
                    root.localPosition = actor.Home + root.localRotation * new Vector3(0f, 0f, 0.05f * talking);
                    body.PoseStanding(0f, 0f, breath + jab * 2f);
                    body.torso.localRotation = Quaternion.Euler(Mathf.Lerp(-3f, 11f, talking) + jab * 2f, 0f, 0f);
                    body.PointArm(false, target + Vector3.up * (0.12f * jab - 0.05f), Mathf.Lerp(0.72f, 1f, talking));
                    body.ReachArm(true, root.TransformPoint(new Vector3(-0.30f, 0.92f, 0.06f)));
                    body.SetPointing(false, true);
                    body.LookAt(target, 1f);
                    Transform head = body.head;
                    head.localRotation *= Quaternion.Euler(jab * 5f, 0f, Mathf.Sin(t * 5f + index) * 3f * talking);
                    break;
                }

                case Act.Sneak:
                {
                    float creep = Mathf.PingPong(t * 0.10f, 0.32f);
                    bool forwards = Mathf.Repeat(t * 0.10f, 0.64f) < 0.32f;
                    root.localPosition = actor.Home + root.localRotation * new Vector3(0f, 0f, creep);
                    body.PoseStanding(t * (forwards ? 2.4f : -2.4f), 0.30f, breath);
                    body.torso.localRotation *= Quaternion.Euler(14f, 0f, 0f);
                    Hold(actor, new Vector3(0.36f, 1.56f + breath * 0.02f, 0.16f), Quaternion.Euler(-12f, 0f, -16f));
                    body.LookAt(target, 1f);
                    break;
                }

                case Act.Watch:
                    body.PoseStanding(0f, 0f, breath);
                    body.LookAt(target + root.right * (Mathf.Sin(t * 0.55f) * 0.8f), 1f);
                    break;

                default:
                    body.PoseStanding(0f, 0f, breath);
                    Hold(actor, HoldPoint(actor.item) + Vector3.up * (breath * 0.012f), Quaternion.identity);
                    body.LookAt(target, 0.9f);
                    break;
            }
        }

        private static Vector3 HoldPoint(ItemType item)
        {
            return item switch
            {
                ItemType.SpyCamera => new Vector3(0.05f, 1.46f, 0.36f),
                ItemType.Broom => new Vector3(0.30f, 1.02f, 0.26f),
                _ => new Vector3(0.20f, 1.12f, 0.32f)
            };
        }

        private static void Hold(Actor actor, Vector3 point, Quaternion rotation)
        {
            if (actor.Hand == null)
            {
                return;
            }

            actor.Hand.SetLocalPositionAndRotation(point, rotation);
            actor.body.ReachArm(false, actor.Hand.position - actor.body.transform.up * 0.02f);
        }

        /// <summary>Slow drift, plus a little parallax from the mouse.</summary>
        private void MoveCamera(float t)
        {
            if (_camera == null || cameraSpot == null)
            {
                return;
            }

            Vector2 mouse = Vector2.zero;
            if (UnityEngine.InputSystem.Mouse.current != null && Application.isFocused)
            {
                Vector2 p = UnityEngine.InputSystem.Mouse.current.position.ReadValue();
                mouse = new Vector2(
                    Mathf.Clamp(p.x / Mathf.Max(1f, Screen.width) * 2f - 1f, -1f, 1f),
                    Mathf.Clamp(p.y / Mathf.Max(1f, Screen.height) * 2f - 1f, -1f, 1f));
            }

            _drift = Vector2.Lerp(_drift, mouse, 1f - Mathf.Exp(-3f * Time.unscaledDeltaTime));
            Vector3 offset = cameraSpot.right * (Mathf.Sin(t * 0.21f) * 0.10f + _drift.x * 0.10f)
                + cameraSpot.up * (Mathf.Sin(t * 0.17f) * 0.035f + _drift.y * 0.045f);
            _camera.transform.SetPositionAndRotation(cameraSpot.position + offset, cameraSpot.rotation * Quaternion.Euler(-_drift.y * 0.6f, _drift.x * 0.9f, 0f));
            _camera.fieldOfView = fieldOfView;
        }
    }
}
