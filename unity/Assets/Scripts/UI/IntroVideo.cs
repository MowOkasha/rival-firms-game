using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

namespace RivalFirms
{
    /// <summary>
    /// Plays the "How to play" video over the home screen: by itself the first time the game is opened, and again from
    /// the menu. Hold any key to skip. If the video can't play on this computer, it simply closes.
    /// </summary>
    public class IntroVideo : MonoBehaviour
    {
        private const string ClipPath = "Video/Intro";
        private const string SeenKey = "intro.seen";
        private const float HoldToSkip = 0.7f;
        private const float GiveUpAfter = 6f;

        public static IntroVideo Instance { get; private set; }

        public static bool IsPlaying => Instance != null;

        /// <summary>Nobody on this computer has watched or skipped it yet.</summary>
        public static bool IsNew => PlayerPrefs.GetInt(SeenKey, 0) == 0;

        private VideoPlayer _player;
        private AudioSource _sound;
        private RenderTexture _picture;
        private float _openedAt;
        private float _held;
        private bool _started;
        private bool _ready;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        public static void Play()
        {
            if (Instance == null)
            {
                Instance = new GameObject("IntroVideo").AddComponent<IntroVideo>();
            }
        }

        private void Awake()
        {
            _openedAt = Time.unscaledTime;
            VideoClip clip = Resources.Load<VideoClip>(ClipPath);
            if (clip == null)
            {
                Debug.LogWarning("[IntroVideo] Resources/Video/Intro is missing. Film it with tools/film/make_intro.sh.");
                return;
            }

            _picture = new RenderTexture(1920, 1080, 0) { name = "IntroVideo" };
            _picture.Create();
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = _picture;
            GL.Clear(true, true, Color.black);
            RenderTexture.active = before;

            BuildScreen();
            _sound = gameObject.AddComponent<AudioSource>();
            _sound.playOnAwake = false;
            _sound.spatialBlend = 0f;
            _sound.volume = OfficeAmbienceAndFoleyManager.EnsureInstance().MasterVolume;

            _player = gameObject.AddComponent<VideoPlayer>();
            _player.playOnAwake = false;
            _player.source = VideoSource.VideoClip;
            _player.clip = clip;
            _player.renderMode = VideoRenderMode.RenderTexture;
            _player.targetTexture = _picture;
            _player.aspectRatio = VideoAspectRatio.FitInside;
            _player.audioOutputMode = VideoAudioOutputMode.AudioSource;
            _player.EnableAudioTrack(0, true);
            _player.SetTargetAudioSource(0, _sound);
            _player.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
            _player.skipOnDrop = true;
            _player.prepareCompleted += p =>
            {
                _ready = true;
                p.Play();
            };
            _player.loopPointReached += _ => Close();
            _player.errorReceived += (_, problem) =>
            {
                Debug.LogWarning("[IntroVideo] " + problem);
                Close();
            };
            _player.Prepare();
        }

        /// <summary>A canvas, because the old-style GUI the menus use draws video colours too pale.</summary>
        private void BuildScreen()
        {
            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5000;

            RectTransform black = new GameObject("Black").AddComponent<RectTransform>();
            black.SetParent(transform, false);
            black.anchorMin = Vector2.zero;
            black.anchorMax = Vector2.one;
            black.offsetMin = black.offsetMax = Vector2.zero;
            black.gameObject.AddComponent<Image>().color = Color.black;

            RawImage picture = new GameObject("Picture").AddComponent<RawImage>();
            picture.transform.SetParent(transform, false);
            picture.texture = _picture;
            AspectRatioFitter fit = picture.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 16f / 9f;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            if (_picture != null)
            {
                _picture.Release();
                Destroy(_picture);
            }
        }

        private void Update()
        {
            _started |= _ready && _player.isPlaying && _player.frame > 0;
            if (_player == null || (!_started && Time.unscaledTime - _openedAt > GiveUpAfter))
            {
                Close();
                return;
            }

            bool pressed = (Keyboard.current != null && Keyboard.current.anyKey.isPressed) || (Mouse.current != null && Mouse.current.leftButton.isPressed);
            // The press that opened it doesn't count.
            _held = pressed && Time.unscaledTime - _openedAt > 0.6f ? _held + Time.unscaledDeltaTime : 0f;
            if (_held >= HoldToSkip)
            {
                Close();
            }
        }

        private void Close()
        {
            PlayerPrefs.SetInt(SeenKey, 1);
            PlayerPrefs.Save();
            if (_player != null)
            {
                _player.Stop();
            }

            if (Instance == this)
            {
                Instance = null;
            }

            enabled = false;
            Destroy(gameObject);
        }

        private void OnGUI()
        {
            GUI.depth = -3000;
            MenuGui.Begin();
            Rect skip = new Rect(MenuGui.Width - 268f, 28f, 240f, 46f);
            MenuGui.Fill(skip, new Color(0.05f, 0.05f, 0.06f, 0.70f), 8f);
            if (_held > 0f)
            {
                MenuGui.Fill(new Rect(skip.x, skip.y, skip.width * Mathf.Clamp01(_held / HoldToSkip), skip.height), MenuGui.Gold, 8f);
            }

            MenuGui.Text(skip, "Hold any key to skip", 20, _held > 0f ? MenuGui.Ink : MenuGui.Cream, anchor: TextAnchor.MiddleCenter);
        }
    }
}
