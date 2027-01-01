using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RivalFirms
{
    /// <summary>The screen on the back of the camera: R while you hold it. Shows every photo your firm's cameras have taken.</summary>
    public class PhotoGallery : MonoBehaviour
    {
        private static PhotoGallery _instance;
        private readonly List<EvidencePhoto> _photos = new List<EvidencePhoto>();
        private readonly HashSet<int> _asked = new HashSet<int>();
        private int _at;
        private int _openedFrame;
        private bool _open;

        public static bool IsOpen => _instance != null && _instance._open;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _instance = null;

        public static void Open()
        {
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            if (local == null || IsOpen)
            {
                return;
            }

            if (_instance == null)
            {
                _instance = new GameObject("PhotoGallery").AddComponent<PhotoGallery>();
            }

            _instance._open = true;
            _instance._openedFrame = Time.frameCount;
            _instance._asked.Clear();
            _instance.Refresh(local);
            _instance._at = Mathf.Max(0, _instance._photos.Count - 1);
            NetworkedPlayerController.IsAnyUiModalOpen = true;
            local.SetCursorLocked(false);
        }

        public static void Close()
        {
            if (!IsOpen)
            {
                return;
            }

            _instance._open = false;
            NetworkedPlayerController.IsAnyUiModalOpen = false;
            NetworkedPlayerController.LocalPlayer?.SetCursorLocked(true);
        }

        private void Refresh(NetworkedPlayerController local)
        {
            _photos.Clear();
            if (EvidencePhotoManager.Instance == null)
            {
                return;
            }

            foreach (EvidencePhoto photo in EvidencePhotoManager.Instance.Photos)
            {
                if (photo.ownerFirm == local.firmId)
                {
                    _photos.Add(photo);
                }
            }

            _at = Mathf.Clamp(_at, 0, Mathf.Max(0, _photos.Count - 1));
        }

        private void Update()
        {
            if (!_open)
            {
                return;
            }

            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            Keyboard keys = Keyboard.current;
            MatchLoopManager match = MatchLoopManager.Instance;
            if (local == null || !FireVisual.Holds(local, ItemType.SpyCamera) || local.GetComponent<BonkIdentityController>().isKnockedOut
                || (match != null && match.currentPhase == MatchPhase.MatchOver)
                || (keys != null && Time.frameCount != _openedFrame && (keys.rKey.wasPressedThisFrame || keys.escapeKey.wasPressedThisFrame)))
            {
                Close();
                return;
            }

            Refresh(local);
            if (keys != null && (keys.aKey.wasPressedThisFrame || keys.leftArrowKey.wasPressedThisFrame))
            {
                Turn(-1);
            }
            else if (keys != null && (keys.dKey.wasPressedThisFrame || keys.rightArrowKey.wasPressedThisFrame))
            {
                Turn(1);
            }

            // Somebody else took it, so the picture has to come from the host.
            if (_photos.Count > 0 && EvidencePhotoManager.Instance.GetLocalThumbnail(_photos[_at].photoId) == null && _asked.Add(_photos[_at].photoId))
            {
                local.GetComponent<EvidenceCameraController>().CmdAskPicture(_photos[_at].photoId);
            }
        }

        public void Turn(int by)
        {
            if (_photos.Count > 0)
            {
                _at = (_at + by + _photos.Count) % _photos.Count;
            }
        }

        private void OnGUI()
        {
            GUI.depth = -850;
            if (!_open)
            {
                return;
            }

            MenuGui.Begin();
            MenuGui.Fill(new Rect(0f, 0f, MenuGui.Width, MenuGui.Height), new Color(0.02f, 0.03f, 0.05f, 0.62f));
            const float w = 1240f;
            const float h = 900f;
            Rect camera = new Rect((MenuGui.Width - w) * 0.5f, (MenuGui.Height - h) * 0.5f, w, h);
            MenuGui.Fill(camera, MenuGui.Hex(0x24272D), 38f);
            MenuGui.Outline(camera, MenuGui.Hex(0x4A4F59), 5f, 38f);
            Rect screen = new Rect(camera.x + 110f, camera.y + 42f, 1020f, 637f);
            MenuGui.Fill(new Rect(screen.x - 10f, screen.y - 10f, screen.width + 20f, screen.height + 20f), Color.black, 10f);
            if (_photos.Count == 0)
            {
                MenuGui.Text(screen, "No photos yet.\nLeft click takes one.", 40, MenuGui.Hex(0x7F8BA0), anchor: TextAnchor.MiddleCenter, wrap: true);
            }
            else
            {
                EvidencePhoto photo = _photos[_at];
                Texture2D picture = EvidencePhotoManager.Instance != null ? EvidencePhotoManager.Instance.GetLocalThumbnail(photo.photoId) : null;
                if (picture != null)
                {
                    MenuGui.Photo(screen, picture);
                }
                else
                {
                    MenuGui.Text(screen, "Loading the picture...", 32, MenuGui.Hex(0x7F8BA0), anchor: TextAnchor.MiddleCenter);
                }

                Rect stamp = new Rect(screen.x + 18f, screen.y + 16f, 270f, 46f);
                MenuGui.Fill(stamp, photo.isGuiltyEvidence ? MenuGui.Hex(0xB3191F, 0.94f) : MenuGui.Hex(0x101216, 0.72f), 6f);
                MenuGui.Text(stamp, photo.isGuiltyEvidence ? "CAUGHT!" : "Nothing illegal", 27, Color.white, photo.isGuiltyEvidence ? MenuGui.Face.Display : MenuGui.Face.Body, TextAnchor.MiddleCenter);
                MenuGui.Text(new Rect(camera.x + 110f, screen.yMax + 20f, 1020f, 50f), photo.suspectName, 38, Color.white, MenuGui.Face.Display, TextAnchor.MiddleCenter);
                MenuGui.Text(new Rect(camera.x + 150f, screen.yMax + 66f, 940f, 64f), photo.offenseSummary, 23, MenuGui.Hex(0xC9D3E3), anchor: TextAnchor.UpperCenter, wrap: true);
                string shown = photo.isPresentedInBoardroom ? "Already shown in a meeting" : "Press P in the meeting to show it on the TV";
                MenuGui.Text(new Rect(camera.x + 110f, camera.yMax - 62f, 1020f, 36f), $"Photo {_at + 1} of {_photos.Count}   ·   Day {photo.dayTaken}, by {photo.photographerName}   ·   {shown}", 20, MenuGui.Hex(0x93A0B6), anchor: TextAnchor.MiddleCenter);
                if (MenuGui.Button(new Rect(camera.x + 22f, screen.y + 270f, 68f, 96f), "<", MenuGui.ButtonKind.Secondary, 44))
                {
                    Turn(-1);
                }

                if (MenuGui.Button(new Rect(camera.xMax - 90f, screen.y + 270f, 68f, 96f), ">", MenuGui.ButtonKind.Secondary, 44))
                {
                    Turn(1);
                }
            }

            MenuGui.Text(new Rect(0f, camera.yMax + 10f, MenuGui.Width, 36f), "A and D turn the page      R puts it away", 23, Color.white, anchor: TextAnchor.MiddleCenter);
        }
    }
}
