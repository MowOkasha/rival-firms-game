using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Floating 3D world-space nameplate above remote players' heads.
    /// Displays <see cref="NetworkedPlayerController.EffectiveDisplayName"/> (so stolen-identity disguises
    /// show the victim's name), hides itself for the local player and beyond <see cref="maxVisibleDistance"/>,
    /// and billboards smoothly toward the active viewer camera.
    /// </summary>
    public class PlayerNameplate : MonoBehaviour
    {
        [Header("Nameplate Setup")]
        [SerializeField] private TextMesh nameplateTextMesh;
        [SerializeField] private Vector3 localOffset = new Vector3(0f, 2.15f, 0f);
        [SerializeField] private float maxVisibleDistance = 18f;
        [SerializeField] private float billboardLerpSpeed = 16f;

        private NetworkedPlayerController _player;
        private Transform _nameplateTransform;
        private MeshRenderer _nameplateRenderer;
        private Material _runtimeMaterial;

        private NetworkedPlayerController _cachedLocalPlayer;
        private Camera _cachedLocalCamera;
        private string _lastDisplayedName = string.Empty;
        private bool _isCurrentlyVisible = true;

        private void Awake()
        {
            _player = GetComponent<NetworkedPlayerController>() ?? GetComponentInParent<NetworkedPlayerController>();
            EnsureNameplateTextMesh();
        }

        private void OnDestroy()
        {
            if (_runtimeMaterial != null)
            {
                Destroy(_runtimeMaterial);
                _runtimeMaterial = null;
            }
        }

        private void LateUpdate()
        {
            if (_player == null)
            {
                _player = GetComponent<NetworkedPlayerController>() ?? GetComponentInParent<NetworkedPlayerController>();
                if (_player == null)
                {
                    return;
                }
            }

            if (nameplateTextMesh == null)
            {
                EnsureNameplateTextMesh();
                if (nameplateTextMesh == null)
                {
                    return;
                }
            }

            if (_player.isLocalPlayer)
            {
                SetNameplateVisible(false);
                return;
            }

            Camera viewerCam = ResolveViewerCamera();
            if (viewerCam == null)
            {
                SetNameplateVisible(false);
                return;
            }

            Vector3 toNameplate = _nameplateTransform.position - viewerCam.transform.position;
            float maxDistSqr = maxVisibleDistance * maxVisibleDistance;
            if (toNameplate.sqrMagnitude > maxDistSqr)
            {
                SetNameplateVisible(false);
                return;
            }

            SetNameplateVisible(true);

            string targetName = _player.EffectiveDisplayName;
            if (string.IsNullOrWhiteSpace(targetName))
            {
                targetName = "Employee";
            }

            if (!string.Equals(targetName, _lastDisplayedName, System.StringComparison.Ordinal))
            {
                _lastDisplayedName = targetName;
                nameplateTextMesh.text = targetName;
            }

            if (toNameplate.sqrMagnitude > 0.0001f)
            {
                // Unity TextMesh front faces -Z, so +Z points away from the viewer camera.
                Quaternion targetRot = Quaternion.LookRotation(toNameplate.normalized, Vector3.up);
                float t = 1f - Mathf.Exp(-billboardLerpSpeed * Time.deltaTime);
                _nameplateTransform.rotation = Quaternion.Slerp(_nameplateTransform.rotation, targetRot, t);
            }
        }

        private Camera ResolveViewerCamera()
        {
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            if (local != null)
            {
                if (_cachedLocalPlayer != local || _cachedLocalCamera == null)
                {
                    _cachedLocalPlayer = local;
                    _cachedLocalCamera = local.GetComponentInChildren<Camera>(true);
                }

                if (_cachedLocalCamera != null && _cachedLocalCamera.enabled)
                {
                    return _cachedLocalCamera;
                }
            }

            return Camera.main;
        }

        private void EnsureNameplateTextMesh()
        {
            if (nameplateTextMesh == null)
            {
                Transform existing = transform.Find("Nameplate");
                if (existing != null)
                {
                    nameplateTextMesh = existing.GetComponent<TextMesh>();
                }
            }

            if (nameplateTextMesh == null)
            {
                nameplateTextMesh = GetComponentInChildren<TextMesh>(true);
            }

            if (nameplateTextMesh == null)
            {
                GameObject nameplateObj = new GameObject("Nameplate");
                nameplateObj.transform.SetParent(transform, false);
                nameplateObj.transform.localPosition = localOffset;
                nameplateObj.transform.localRotation = Quaternion.identity;
                nameplateObj.transform.localScale = Vector3.one;

                nameplateTextMesh = nameplateObj.AddComponent<TextMesh>();
                nameplateTextMesh.text = "Employee";
                nameplateTextMesh.anchor = TextAnchor.MiddleCenter;
                nameplateTextMesh.alignment = TextAlignment.Center;
                nameplateTextMesh.characterSize = 0.06f;
                nameplateTextMesh.fontSize = 48;
                nameplateTextMesh.fontStyle = FontStyle.Bold;
                nameplateTextMesh.color = Color.white;

                MeshRenderer renderer = nameplateObj.GetComponent<MeshRenderer>();
                Shader depthTestedShader = Shader.Find("RivalFirms/WorldTextDepthTested");
                if (renderer != null && depthTestedShader != null)
                {
                    _runtimeMaterial = new Material(depthTestedShader);
                    if (nameplateTextMesh.font != null && nameplateTextMesh.font.material != null)
                    {
                        _runtimeMaterial.mainTexture = nameplateTextMesh.font.material.mainTexture;
                    }
                    _runtimeMaterial.color = Color.white;
                    renderer.sharedMaterial = _runtimeMaterial;
                }
            }

            _nameplateTransform = nameplateTextMesh.transform;
            _nameplateRenderer = nameplateTextMesh.GetComponent<MeshRenderer>();
        }

        private void SetNameplateVisible(bool visible)
        {
            if (_isCurrentlyVisible == visible && _nameplateRenderer != null && _nameplateRenderer.enabled == visible)
            {
                return;
            }

            _isCurrentlyVisible = visible;
            if (_nameplateRenderer != null)
            {
                _nameplateRenderer.enabled = visible;
            }
            else if (_nameplateTransform != null && _nameplateTransform != transform)
            {
                _nameplateTransform.gameObject.SetActive(visible);
            }
        }
    }
}
