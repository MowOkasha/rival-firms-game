using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Networked physical item sitting in the office that players can pick up via [E].
    /// </summary>
    [RequireComponent(typeof(NetworkIdentity))]
    public class WorldPickupItem : NetworkBehaviour, IInteractable
    {
        private static readonly int BaseColorPropertyId = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColorPropertyId = Shader.PropertyToID("_Color");

        [SyncVar(hook = nameof(OnItemTypeChanged))]
        public ItemType itemType = ItemType.None;

        [Header("Visuals")]
        [SerializeField] private Transform visualTransform;
        [SerializeField] private Renderer visualRenderer;
        [SerializeField] private float bobAmplitude = 0.04f;
        [SerializeField] private float bobSpeed = 2.4f;
        [SerializeField] private float spinSpeed = 35f;

        private MaterialPropertyBlock _propertyBlock;
        private Vector3 _visualBaseLocalPos;
        private bool _visualInitialized;

        private void Awake()
        {
            _propertyBlock = new MaterialPropertyBlock();
            EnsureVisualAndCollider();
        }

        private void Start()
        {
            ApplyVisual(itemType);
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            EnsureVisualAndCollider();
            ApplyVisual(itemType);
        }

        private void Update()
        {
            if (visualTransform == null || itemType == ItemType.None)
            {
                return;
            }

            float bobOffset = Mathf.Sin(Time.time * bobSpeed) * bobAmplitude;
            visualTransform.localPosition = _visualBaseLocalPos + new Vector3(0f, bobOffset, 0f);
            visualTransform.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.Self);
        }

        public bool CanInteract(NetworkedPlayerController interactor)
        {
            return itemType != ItemType.None && interactor != null;
        }

        public string GetInteractionPrompt(NetworkedPlayerController interactor)
        {
            return $"Pick up {ItemMetadata.GetDisplayName(itemType)}";
        }

        public void ServerInteract(NetworkedPlayerController interactor)
        {
            if (!isServer || interactor == null || itemType == ItemType.None)
            {
                return;
            }

            PlayerInventory inventory = interactor.GetComponent<PlayerInventory>();
            if (inventory == null)
            {
                return;
            }

            if (inventory.ServerTryPickup(itemType))
            {
                itemType = ItemType.None;
                NetworkServer.Destroy(gameObject);
            }
        }

        private void OnItemTypeChanged(ItemType oldItem, ItemType newItem)
        {
            ApplyVisual(newItem);
        }

        private void EnsureVisualAndCollider()
        {
            if (_visualInitialized)
            {
                return;
            }

            if (GetComponent<Collider>() == null && GetComponentInChildren<Collider>() == null)
            {
                BoxCollider col = gameObject.AddComponent<BoxCollider>();
                col.size = new Vector3(0.45f, 0.45f, 0.45f);
                col.center = new Vector3(0f, 0.22f, 0f);
            }

            if (visualRenderer == null)
            {
                visualRenderer = GetComponentInChildren<Renderer>(true);
            }

            if (visualRenderer == null)
            {
                GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.name = "PickupVisual";
                cube.transform.SetParent(transform, false);
                cube.transform.localPosition = new Vector3(0f, 0.22f, 0f);
                if (cube.TryGetComponent(out Collider cubeCol))
                {
                    Destroy(cubeCol);
                }
                visualRenderer = cube.GetComponent<Renderer>();
                visualTransform = cube.transform;
            }
            else if (visualTransform == null)
            {
                visualTransform = visualRenderer.transform;
            }

            _visualBaseLocalPos = visualTransform != null ? visualTransform.localPosition : Vector3.zero;
            _visualInitialized = true;
        }

        private void ApplyVisual(ItemType item)
        {
            EnsureVisualAndCollider();

            if (item != ItemType.None && visualTransform != null && ItemVisuals.Show(visualTransform, item) is GameObject model)
            {
                // Real model: hide the placeholder box and the generic briefcase.
                visualTransform.gameObject.SetActive(true);
                visualTransform.localScale = Vector3.one;
                foreach (Renderer placeholder in GetComponentsInChildren<Renderer>(true))
                {
                    placeholder.enabled = placeholder.transform.IsChildOf(model.transform);
                }
                return;
            }

            if (visualTransform != null)
            {
                bool active = item != ItemType.None;
                visualTransform.gameObject.SetActive(active);
                if (active)
                {
                    visualTransform.localScale = ItemMetadata.GetVisualScale(item);
                }
            }

            if (visualRenderer == null || item == ItemType.None)
            {
                return;
            }

            if (_propertyBlock == null)
            {
                _propertyBlock = new MaterialPropertyBlock();
            }

            Color color = ItemMetadata.GetItemColor(item);
            visualRenderer.GetPropertyBlock(_propertyBlock);
            _propertyBlock.SetColor(BaseColorPropertyId, color);
            _propertyBlock.SetColor(LegacyColorPropertyId, color);
            visualRenderer.SetPropertyBlock(_propertyBlock);
        }
    }
}
