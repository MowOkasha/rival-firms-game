using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RivalFirms
{
    /// <summary>
    /// Attached to Player.prefab. Lets any player holding a Boss Spy Camera snap
    /// evidence photos ([F], Left-Click, or [R] on a 1.5s cooldown) with a brief
    /// camera flash, procedural shutter click, and local-client thumbnail capture,
    /// and hand collected photos to their firm's Boss ([E] near Boss or Boardroom button).
    /// </summary>
    [RequireComponent(typeof(NetworkedPlayerController))]
    [RequireComponent(typeof(PlayerInventory))]
    public class EvidenceCameraController : NetworkBehaviour
    {
        private const float SnapCooldown = 1.5f;
        private const float FlashPulseDuration = 0.24f;
        private const float SubmitBossRange = 3.5f;
        
        private static AudioClip _shutterClip;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            if (_shutterClip != null)
            {
                Destroy(_shutterClip);
                _shutterClip = null;
            }
        }

        private NetworkedPlayerController _playerController;
        private PlayerInventory _inventory;
        private Camera _playerCamera;

        private float _localNextSnapTime;
        private double _serverNextSnapTime;
        private float _flashTimer;
        private bool _canSubmitToNearbyBoss;
        private string _nearbyBossName = string.Empty;

        private Texture2D _flashTexture;
        private Texture2D _hintBgTex;
        private GUIStyle _hintStyle;
        private bool _stylesInitialized;

        private void Awake()
        {
            _playerController = GetComponent<NetworkedPlayerController>();
            _inventory = GetComponent<PlayerInventory>();
            _playerCamera = GetComponentInChildren<Camera>(true);
        }

        private void OnDestroy()
        {
            if (_flashTexture != null)
            {
                Destroy(_flashTexture);
                _flashTexture = null;
            }

            if (_hintBgTex != null)
            {
                Destroy(_hintBgTex);
                _hintBgTex = null;
            }
        }

        private void Update()
        {
            if (!isLocalPlayer)
            {
                return;
            }

            if (_flashTimer > 0f)
            {
                _flashTimer = Mathf.Max(0f, _flashTimer - Time.unscaledDeltaTime);
            }

            _canSubmitToNearbyBoss = false;
            _nearbyBossName = string.Empty;

            if (_playerController == null || !_playerController.CanControlCharacter)
            {
                return;
            }

            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;

            bool holdingCamera = _inventory != null && _inventory.visibleHandItem == ItemType.SpyCamera;
            if (holdingCamera)
            {
                bool snapPressed =
                    (keyboard != null && (keyboard.fKey.wasPressedThisFrame || keyboard.rKey.wasPressedThisFrame)) ||
                    (mouse != null && mouse.leftButton.wasPressedThisFrame);

                if (snapPressed && Time.unscaledTime >= _localNextSnapTime)
                {
                    _localNextSnapTime = Time.unscaledTime + SnapCooldown;
                    CmdSnapEvidencePhoto();
                }
            }

            // Allow non-Boss photographers with unsubmitted photos to press [E] near their Boss to hand them over.
            if (_playerController.role != FirmRole.Boss
                && EvidencePhotoManager.Instance != null
                && EvidencePhotoManager.Instance.CountUnsubmittedPhotosForFirm(_playerController.firmId) > 0)
            {
                NetworkedPlayerController nearbyBoss = FindNearbyFirmBoss();
                if (nearbyBoss != null)
                {
                    _canSubmitToNearbyBoss = true;
                    _nearbyBossName = string.IsNullOrWhiteSpace(nearbyBoss.displayName) ? "Boss" : nearbyBoss.displayName;

                    if (keyboard != null && keyboard.eKey.wasPressedThisFrame && _playerController.HoveredInteractable == null)
                    {
                        CmdSubmitEvidencePhotos();
                    }
                }
            }
        }

        private void OnGUI()
        {
            if (!isLocalPlayer)
            {
                return;
            }

            if (_flashTimer > 0.001f)
            {
                if (_flashTexture == null)
                {
                    _flashTexture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                    _flashTexture.SetPixel(0, 0, Color.white);
                    _flashTexture.Apply();
                }

                float t = _flashTimer / FlashPulseDuration;
                float alpha = t * t * 0.55f;
                Color prevColor = GUI.color;
                GUI.color = new Color(1f, 0.99f, 0.95f, alpha);
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), _flashTexture);
                GUI.color = prevColor;
            }

            if (_playerController == null || !_playerController.CanControlCharacter)
            {
                return;
            }

            bool holdingCamera = _inventory != null && _inventory.visibleHandItem == ItemType.SpyCamera;
            if (!holdingCamera && !_canSubmitToNearbyBoss)
            {
                return;
            }

            EnsureStyles();

            if (_canSubmitToNearbyBoss)
            {
                string prompt = $"[E] Hand Evidence Photos to {_nearbyBossName}";
                Rect rect = new Rect((Screen.width - 360f) * 0.5f, Screen.height * 0.56f, 360f, 28f);
                GUI.Box(rect, prompt, _hintStyle);
            }
            else if (holdingCamera)
            {
                string prompt = "SPY CAMERA READY — [F / LMB / R] Snap Evidence Photo";
                Rect rect = new Rect((Screen.width - 380f) * 0.5f, Screen.height - 96f, 380f, 26f);
                GUI.Box(rect, prompt, _hintStyle);
            }
        }

        // ------------------------------------------------------------------
        // Commands & RPCs
        // ------------------------------------------------------------------

        [Command]
        private void CmdSnapEvidencePhoto()
        {
            ServerSnapEvidencePhoto();
        }

        [Server]
        public void ServerSnapEvidencePhoto()
        {
            if (_playerController == null || _inventory == null)
            {
                return;
            }

            if (_inventory.visibleHandItem != ItemType.SpyCamera)
            {
                return;
            }

            if (NetworkTime.time < _serverNextSnapTime)
            {
                return;
            }

            _serverNextSnapTime = NetworkTime.time + SnapCooldown;

            Vector3 flashPos = _playerController.HeadTransform.position + _playerController.HeadTransform.forward * 0.45f;
            RpcPlayCameraFlash(flashPos);

            if (EvidencePhotoManager.Instance == null)
            {
                if (connectionToClient != null)
                {
                    _playerController.TargetTradeFeedback(connectionToClient, false, "Evidence system unavailable.");
                }
                return;
            }

            bool captured = EvidencePhotoManager.Instance.ServerRecordPhoto(
                _playerController,
                out EvidencePhoto createdPhoto,
                out string feedback);

            if (connectionToClient != null)
            {
                _playerController.TargetTradeFeedback(connectionToClient, captured, feedback);
                if (captured)
                {
                    TargetCaptureLocalThumbnail(connectionToClient, createdPhoto.photoId);
                }
            }
        }

        [Command]
        public void CmdSubmitEvidencePhotos()
        {
            ServerSubmitEvidencePhotos();
        }

        [Server]
        public void ServerSubmitEvidencePhotos()
        {
            if (_playerController == null)
            {
                return;
            }

            if (EvidencePhotoManager.Instance == null)
            {
                if (connectionToClient != null)
                {
                    _playerController.TargetTradeFeedback(connectionToClient, false, "Evidence system unavailable.");
                }
                return;
            }

            bool ok = EvidencePhotoManager.Instance.ServerSubmitAllPhotosToBoss(_playerController, out string feedback);
            if (connectionToClient != null)
            {
                _playerController.TargetTradeFeedback(connectionToClient, ok, feedback);
            }
        }

        [Command]
        private void CmdKeepPicture(int photoId, byte[] jpg)
        {
            EvidencePhotoManager.Instance?.ServerKeepPicture(_playerController, photoId, jpg);
        }

        [TargetRpc]
        private void TargetCaptureLocalThumbnail(NetworkConnectionToClient target, int photoId)
        {
            if (EvidencePhotoManager.Instance == null)
            {
                return;
            }

            if (_playerCamera == null)
            {
                _playerCamera = GetComponentInChildren<Camera>(true);
            }

            if (_playerCamera == null)
            {
                return;
            }

            RenderTexture prevActive = RenderTexture.active;
            RenderTexture prevTarget = _playerCamera.targetTexture;
            RenderTexture rt = RenderTexture.GetTemporary(EvidencePhotoManager.PictureWidth, EvidencePhotoManager.PictureHeight, 16, RenderTextureFormat.ARGB32);

            try
            {
                _playerCamera.targetTexture = rt;
                _playerCamera.Render();
                RenderTexture.active = rt;

                Texture2D thumb = new Texture2D(EvidencePhotoManager.PictureWidth, EvidencePhotoManager.PictureHeight, TextureFormat.RGB24, false);
                thumb.ReadPixels(new Rect(0f, 0f, EvidencePhotoManager.PictureWidth, EvidencePhotoManager.PictureHeight), 0, 0);
                thumb.Apply();

                EvidencePhotoManager.Instance.StoreLocalThumbnail(photoId, thumb);
                for (int quality = 80; quality >= 30; quality -= 25)
                {
                    byte[] jpg = thumb.EncodeToJPG(quality);
                    if (jpg.Length <= EvidencePhotoManager.MaxPictureBytes)
                    {
                        CmdKeepPicture(photoId, jpg);
                        break;
                    }
                }
            }
            finally
            {
                _playerCamera.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        [ClientRpc]
        private void RpcPlayCameraFlash(Vector3 worldPos)
        {
            if (isLocalPlayer)
            {
                _flashTimer = FlashPulseDuration;
            }

            SpawnFlashLightPulse(worldPos);
            PlayProceduralShutterClick(worldPos);
        }

        // ------------------------------------------------------------------
        // Helpers
        // ------------------------------------------------------------------

        private NetworkedPlayerController FindNearbyFirmBoss()
        {
            if (_playerController == null)
            {
                return null;
            }

            Transform head = _playerController.HeadTransform;
            Vector3 origin = head.position;

            NetworkedPlayerController[] allPlayers = FindObjectsByType<NetworkedPlayerController>();
            NetworkedPlayerController closest = null;
            float closestDist = SubmitBossRange;

            for (int i = 0; i < allPlayers.Length; i++)
            {
                NetworkedPlayerController candidate = allPlayers[i];
                if (candidate == null || candidate == _playerController)
                {
                    continue;
                }

                if (candidate.firmId != _playerController.firmId || candidate.role != FirmRole.Boss)
                {
                    continue;
                }

                float dist = Vector3.Distance(origin, candidate.HeadTransform.position);
                if (dist <= closestDist)
                {
                    closestDist = dist;
                    closest = candidate;
                }
            }

            return closest;
        }

        private static void SpawnFlashLightPulse(Vector3 worldPos)
        {
            GameObject flashObj = new GameObject("SpyCamFlashPulse");
            flashObj.transform.position = worldPos;
            Light flashLight = flashObj.AddComponent<Light>();
            flashLight.type = LightType.Point;
            flashLight.color = new Color(1f, 0.98f, 0.92f, 1f);
            flashLight.intensity = 10f;
            flashLight.range = 8f;
            Destroy(flashObj, 0.14f);
        }

        private static void PlayProceduralShutterClick(Vector3 position)
        {
            AudioClip clip = GetOrCreateShutterClip();
            if (clip == null)
            {
                return;
            }

            GameObject audioObj = new GameObject("SpyCamShutterSFX");
            audioObj.transform.position = position;
            AudioSource source = audioObj.AddComponent<AudioSource>();
            source.clip = clip;
            source.spatialBlend = 1f;
            source.minDistance = 2f;
            source.maxDistance = 16f;
            source.volume = 0.85f;
            source.pitch = Random.Range(0.96f, 1.04f);
            source.Play();
            Destroy(audioObj, clip.length + 0.05f);
        }

        private static AudioClip GetOrCreateShutterClip()
        {
            if (_shutterClip != null)
            {
                return _shutterClip;
            }

            const int sampleRate = 22050;
            const float duration = 0.11f;
            int sampleCount = Mathf.CeilToInt(sampleRate * duration);
            float[] samples = new float[sampleCount];

            // Crisp mechanical double-click camera shutter transient.
            uint state = 0xC41E5A77u;
            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)sampleRate;
                state = state * 1664525u + 1013904223u;
                float noise = ((state & 0xFFFFu) / 32767.5f) - 1f;

                float click1 = Mathf.Exp(-t * 140f) * (noise * 0.85f + Mathf.Sin(2f * Mathf.PI * 1850f * t) * 0.35f);
                float t2 = Mathf.Max(0f, t - 0.032f);
                float click2 = t >= 0.032f
                    ? Mathf.Exp(-t2 * 160f) * (noise * 0.75f + Mathf.Sin(2f * Mathf.PI * 2400f * t2) * 0.25f)
                    : 0f;

                samples[i] = Mathf.Clamp(click1 + click2, -1f, 1f);
            }

            _shutterClip = AudioClip.Create("ProceduralCameraShutter", sampleCount, 1, sampleRate, false);
            _shutterClip.SetData(samples, 0);
            return _shutterClip;
        }

        private void EnsureStyles()
        {
            if (_stylesInitialized)
            {
                return;
            }

            _hintBgTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            _hintBgTex.SetPixel(0, 0, new Color(0.08f, 0.10f, 0.14f, 0.88f));
            _hintBgTex.Apply();

            _hintStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _hintStyle.normal.background = _hintBgTex;
            _hintStyle.normal.textColor = new Color(0.96f, 0.90f, 0.50f, 1f);

            _stylesInitialized = true;
        }
    }
}
