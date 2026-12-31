using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Venetian blinds on the Boss's glass wall. Closing lowers the slats from the top of the glass to the bottom and
    /// then tilts them shut. Opening gathers them back up under the rail.
    /// The placeholder panels in the scene only mark which panes to cover.
    /// </summary>
    public class BossBlinds : NetworkBehaviour, IInteractable
    {
        private const float SlatSpacing = 0.085f;
        private const float SlatDepth = 0.096f;
        private const float StackedSpacing = 0.010f;
        private const float RailHeight = 0.07f;
        private const float SecondsToClose = 0.9f;

        private sealed class Pane
        {
            public float Top;
            public Transform[] Slats;
        }

        [Header("Networked State")]
        [SyncVar]
        public bool blindsClosed;

        [Header("Visual Setup")]
        [SerializeField] private Renderer[] blindsRenderers;
        [SerializeField] private Color slatColor = new Color(0.86f, 0.83f, 0.76f);

        private readonly List<Pane> _panes = new List<Pane>();
        private Material _slatMaterial;
        private float _blend;

        /// <summary>True when the blinds are closed and should muffle/occlude Vivox 3D voice.</summary>
        public bool BlocksVoice => blindsClosed;

        private void Awake()
        {
            if (blindsRenderers == null || blindsRenderers.Length == 0)
            {
                blindsRenderers = GetComponentsInChildren<Renderer>(true);
            }

            _slatMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            _slatMaterial.SetColor("_BaseColor", slatColor);
            _slatMaterial.SetFloat("_Smoothness", 0.15f);
            foreach (Renderer panel in blindsRenderers)
            {
                if (panel != null)
                {
                    BuildPane(panel);
                }
            }
        }

        private void Start()
        {
            SnapToState();
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            SnapToState();
        }

        private void OnDestroy()
        {
            Destroy(_slatMaterial);
        }

        private void Update()
        {
            float target = blindsClosed ? 1f : 0f;
            if (!Mathf.Approximately(_blend, target))
            {
                _blend = Mathf.MoveTowards(_blend, target, Time.deltaTime / SecondsToClose);
                Pose(_blend);
            }
        }

        public bool CanInteract(NetworkedPlayerController interactor)
        {
            return interactor != null;
        }

        public string GetInteractionPrompt(NetworkedPlayerController interactor)
        {
            return blindsClosed ? "Open Blinds" : "Close Blinds";
        }

        [Server]
        public void ServerInteract(NetworkedPlayerController interactor)
        {
            blindsClosed = !blindsClosed;
            if (blindsClosed)
            {
                PlayerTasks.Done(interactor, TaskId.CloseBlinds);
            }
        }

        private void SnapToState()
        {
            _blend = blindsClosed ? 1f : 0f;
            Pose(_blend);
        }

        private void BuildPane(Renderer panel)
        {
            Transform area = panel.transform;
            Vector3 size = area.lossyScale;
            bool alongX = size.x > size.z;
            float width = alongX ? size.x : size.z;
            float top = area.position.y + size.y * 0.5f + 0.03f;
            float bottom = area.position.y - size.y * 0.5f;

            GameObject holder = new GameObject(panel.name + "_Slats");
            holder.transform.SetParent(transform, false);
            holder.transform.SetPositionAndRotation(
                new Vector3(area.position.x, 0f, area.position.z),
                alongX ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f));

            Bar(holder.transform, "Rail", new Vector3(width, RailHeight, SlatDepth + 0.01f)).localPosition = new Vector3(0f, top - RailHeight * 0.5f, 0f);
            float firstSlat = top - RailHeight - 0.02f;
            int count = Mathf.Max(2, Mathf.CeilToInt((firstSlat - bottom) / SlatSpacing) + 1);
            Transform[] slats = new Transform[count];
            for (int i = 0; i < count; i++)
            {
                slats[i] = Bar(holder.transform, "Slat", new Vector3(width - 0.03f, i == count - 1 ? 0.016f : 0.005f, SlatDepth));
            }

            _panes.Add(new Pane { Top = firstSlat, Slats = slats });
            panel.enabled = false;
            if (panel.TryGetComponent(out Collider solid))
            {
                solid.enabled = false;
            }
        }

        private Transform Bar(Transform parent, string name, Vector3 size)
        {
            GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bar.name = name;
            Destroy(bar.GetComponent<Collider>());
            bar.transform.SetParent(parent, false);
            bar.transform.localScale = size;
            Renderer barRenderer = bar.GetComponent<Renderer>();
            barRenderer.sharedMaterial = _slatMaterial;
            barRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return bar.transform;
        }

        private void Pose(float blend)
        {
            // Lower first, then tilt.
            float lowered = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(blend / 0.75f));
            Quaternion tilt = Quaternion.Euler(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((blend - 0.72f) / 0.28f)) * 74f, 0f, 0f);
            foreach (Pane pane in _panes)
            {
                int last = pane.Slats.Length - 1;
                float lowest = Mathf.Lerp(last * StackedSpacing, last * SlatSpacing, lowered);
                for (int i = 0; i <= last; i++)
                {
                    // Each slat hangs at its own height until the rising stack below picks it up.
                    float drop = Mathf.Min(i * SlatSpacing, lowest - (last - i) * StackedSpacing);
                    pane.Slats[i].SetLocalPositionAndRotation(new Vector3(0f, pane.Top - drop, 0f), tilt);
                }
            }
        }
    }
}
