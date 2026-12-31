using UnityEngine;

namespace RivalFirms
{
    /// <summary>The big TV in a meeting room. Draws the slide deck while the local player is in or near that room.</summary>
    public class MeetingTv : MonoBehaviour
    {
        private const float FramesPerSecond = 20f;
        private const float ViewDistance = 16f;
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");

        [SerializeField] public FirmId ownerFirm = FirmId.FirmA;
        [SerializeField] public Renderer glass;

        private RenderTexture _picture;
        private MaterialPropertyBlock _block;
        private float _nextFrame;
        private bool _showingBlack;

        private float Aspect => Mathf.Abs(glass.transform.lossyScale.x / Mathf.Max(0.001f, glass.transform.lossyScale.y));

        private void Start()
        {
            _block = new MaterialPropertyBlock();
            Show(Texture2D.blackTexture);
            _showingBlack = true;
        }

        private void OnDestroy()
        {
            if (_picture != null)
            {
                _picture.Release();
                Destroy(_picture);
            }
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || Time.unscaledTime < _nextFrame)
            {
                return;
            }

            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            bool powered = FirmSystemsManager.Instance == null || !FirmSystemsManager.Instance.IsPowerCut(ownerFirm);
            if (local == null || !powered)
            {
                if (!_showingBlack)
                {
                    Show(Texture2D.blackTexture);
                    _showingBlack = true;
                }

                return;
            }

            if ((local.transform.position - glass.transform.position).sqrMagnitude > ViewDistance * ViewDistance)
            {
                return;
            }

            _nextFrame = Time.unscaledTime + 1f / FramesPerSecond;
            RenderTexture before = _picture;
            MonitorGui.EnsureTexture(ref _picture, Aspect, "MeetingTv_" + ownerFirm);
            Rect rect = MonitorGui.Begin(_picture, Aspect, null, null);
            MeetingSlides.Draw(rect, ownerFirm);
            MonitorGui.End(_picture);
            if (_showingBlack || before != _picture)
            {
                Show(_picture);
                _showingBlack = false;
            }
        }

        private void Show(Texture texture)
        {
            _block.SetTexture(BaseMapId, texture);
            glass.SetPropertyBlock(_block);
        }
    }
}
