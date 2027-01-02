using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RivalFirms
{
    /// <summary>
    /// The arrow game. A row of arrows appears and has to be typed in order before the time runs out. A wrong key sends
    /// you back to the start of the row, and running out of time deals a new one. The host deals the rows and checks
    /// every key, so nobody can skip to the end.
    /// </summary>
    public class KeyPuzzle : NetworkBehaviour
    {
        private const float WrongSeconds = 0.45f;
        private const int Up = 0;
        private const int Right = 1;
        private const int Down = 2;
        private const int Left = 3;

        private NetworkedPlayerController _player;
        private BonkIdentityController _bonk;

        // Host.
        private NetworkIdentity _target;
        private KeyPuzzleRules _rules;
        private byte[] _dealt = new byte[0];
        private int _typed;
        private int _rowsDone;

        // This player's own screen.
        private bool _open;
        private string _title = string.Empty;
        private byte[] _keys = new byte[0];
        private int _at;
        private int _row;
        private int _rows;
        private float _seconds;
        private float _endsAt;
        private float _wrongUntil;
        private float _goodUntil;
        private bool _tooSlow;
        private float _openedAt;
        private static Texture2D _arrow;
        private static AudioClip _tick;
        private static AudioClip _wrong;

        public static bool IsOpen => NetworkedPlayerController.LocalPlayer != null && NetworkedPlayerController.LocalPlayer.TryGetComponent(out KeyPuzzle mine) && mine._open;

        /// <summary>Host: who is typing what, for tests.</summary>
        public byte[] ServerRow => _dealt;

        public bool ServerIsBusy => _target != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _arrow = null;
            _tick = null;
            _wrong = null;
        }

        private void Awake()
        {
            _player = GetComponent<NetworkedPlayerController>();
            _bonk = GetComponent<BonkIdentityController>();
        }

        // ------------------------------------------------------------------
        // Host
        // ------------------------------------------------------------------

        [Command]
        public void CmdBegin(NetworkIdentity target) => ServerBegin(target);

        [Server]
        public void ServerBegin(NetworkIdentity target)
        {
            if (!_player.ServerCanReach(target, out IInteractable thing) || !(thing is IKeyPuzzle puzzle) || puzzle.PuzzleFor(_player).Rows <= 0)
            {
                return;
            }

            _target = target;
            _rules = puzzle.PuzzleFor(_player);
            _rowsDone = 0;
            ServerDeal();
        }

        [Server]
        private void ServerDeal()
        {
            _typed = 0;
            _dealt = new byte[_rules.Keys];
            for (int i = 0; i < _dealt.Length; i++)
            {
                _dealt[i] = (byte)Random.Range(0, 4);
            }

            if (connectionToClient != null)
            {
                TargetRow(connectionToClient, _rules.Title, _dealt, _rowsDone, _rules.Rows, _rules.SecondsPerRow);
            }
        }

        [Command]
        private void CmdKey(byte key) => ServerKey(key);

        [Server]
        public void ServerKey(byte key)
        {
            if (_target == null)
            {
                return;
            }

            if (key != _dealt[_typed])
            {
                _typed = 0;
                return;
            }

            _typed++;
            if (_typed < _dealt.Length)
            {
                return;
            }

            _rowsDone++;
            if (_rowsDone < _rules.Rows)
            {
                ServerDeal();
                return;
            }

            NetworkIdentity done = _target;
            ServerClose();
            _player.ServerTryInteract(done);
        }

        [Command]
        private void CmdTooSlow()
        {
            if (_target != null)
            {
                ServerDeal();
            }
        }

        [Command]
        private void CmdStop() => ServerClose();

        [Server]
        private void ServerClose()
        {
            _target = null;
            if (connectionToClient != null)
            {
                TargetClose(connectionToClient);
            }
        }

        // ------------------------------------------------------------------
        // The player's own keys
        // ------------------------------------------------------------------

        private void Update()
        {
            if (isServer && _target != null
                && (!_player.ServerCanReach(_target, out IInteractable thing) || !(thing is IKeyPuzzle puzzle) || puzzle.PuzzleFor(_player).Rows <= 0))
            {
                ServerClose();
            }

            if (!isLocalPlayer || !_open)
            {
                return;
            }

            if (_bonk.isKnockedOut)
            {
                _open = false;
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            if (keyboard.escapeKey.wasPressedThisFrame || (keyboard.eKey.wasPressedThisFrame && Time.unscaledTime > _openedAt + 0.3f))
            {
                _open = false;
                CmdStop();
                return;
            }

            if (_at >= _keys.Length || Time.unscaledTime < _wrongUntil)
            {
                return;
            }

            if (Time.unscaledTime >= _endsAt)
            {
                _at = _keys.Length; // Nothing counts until the new row is here.
                _wrongUntil = Time.unscaledTime + WrongSeconds;
                _tooSlow = true;
                Play(Wrong());
                CmdTooSlow();
                return;
            }

            int pressed = Pressed(keyboard);
            if (pressed >= 0)
            {
                Type(pressed);
            }
        }

        private static int Pressed(Keyboard k)
        {
            return k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame ? Up
                : k.rightArrowKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame ? Right
                : k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame ? Down
                : k.leftArrowKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame ? Left : -1;
        }

        /// <summary>One arrow from the local player.</summary>
        public void Type(int key)
        {
            CmdKey((byte)key);
            if (key == _keys[_at])
            {
                _at++;
                _goodUntil = Time.unscaledTime + 0.12f;
                Play(Tick(), 0.9f + 0.09f * _at);
                return;
            }

            _at = 0;
            _tooSlow = false;
            _wrongUntil = Time.unscaledTime + WrongSeconds;
            _endsAt = _wrongUntil + _seconds;
            Play(Wrong());
        }

        [TargetRpc]
        private void TargetRow(NetworkConnectionToClient target, string title, byte[] keys, int row, int rows, float seconds)
        {
            if (!_open)
            {
                _openedAt = Time.unscaledTime;
                _wrongUntil = 0f;
            }

            _open = true;
            _title = title;
            _keys = keys;
            _row = row;
            _rows = rows;
            _at = 0;
            _seconds = seconds;
            _endsAt = Mathf.Max(Time.unscaledTime, _wrongUntil) + seconds;
        }

        [TargetRpc]
        private void TargetClose(NetworkConnectionToClient target) => _open = false;

        // ------------------------------------------------------------------
        // Drawing
        // ------------------------------------------------------------------

        private void OnGUI()
        {
            if (!isLocalPlayer || !_open || Event.current.type != EventType.Repaint)
            {
                return;
            }

            GUI.depth = -50;
            MenuGui.Begin();
            const float size = 96f;
            const float gap = 14f;
            float wide = Mathf.Max(620f, _keys.Length * (size + gap) - gap + 80f);
            Rect card = new Rect((MenuGui.Width - wide) * 0.5f, MenuGui.Height * 0.5f - 60f, wide, 268f);
            bool wrong = Time.unscaledTime < _wrongUntil;
            float shake = wrong ? Mathf.Sin(Time.unscaledTime * 70f) * 9f * (_wrongUntil - Time.unscaledTime) / WrongSeconds : 0f;
            card.x += shake;
            MenuGui.Fill(card, MenuGui.Hex(0x0E1219, 0.94f), 14f);
            MenuGui.Outline(card, wrong ? MenuGui.Hex(0xE2452B) : MenuGui.Hex(0x4A5568), 3f, 14f);
            MenuGui.Text(new Rect(card.x + 40f, card.y + 14f, wide - 80f, 44f), wrong ? _tooSlow ? "TOO SLOW! HERE'S ANOTHER" : "WRONG! START THE ROW AGAIN" : _title, 32, wrong ? MenuGui.Hex(0xFF8A73) : MenuGui.Gold, MenuGui.Face.Display, TextAnchor.MiddleLeft);
            for (int i = 0; i < _rows; i++)
            {
                MenuGui.Fill(new Rect(card.xMax - 40f - (_rows - i) * 30f, card.y + 27f, 20f, 20f), i < _row ? MenuGui.Green : MenuGui.Hex(0x39414F), 10f);
            }

            float x = card.x + (wide - _keys.Length * (size + gap) + gap) * 0.5f;
            for (int i = 0; i < _keys.Length; i++)
            {
                Rect cell = new Rect(x + i * (size + gap), card.y + 72f, size, size);
                bool next = i == _at && !wrong;
                Color back = wrong ? MenuGui.Hex(0x6B2A20) : i < _at ? MenuGui.Green : next ? MenuGui.Gold : MenuGui.Hex(0x29303F);
                MenuGui.Fill(cell, back, 12f);
                DrawArrow(cell, _keys[i], next ? MenuGui.Ink : Color.white, i == _at - 1 && Time.unscaledTime < _goodUntil ? 1.18f : 1f);
            }

            float left = Mathf.Clamp01((_endsAt - Time.unscaledTime) / Mathf.Max(0.1f, _seconds));
            Rect bar = new Rect(card.x + 40f, card.y + 188f, wide - 80f, 14f);
            MenuGui.Fill(bar, MenuGui.Hex(0x29303F), 7f);
            MenuGui.Fill(new Rect(bar.x, bar.y, Mathf.Max(14f, bar.width * left), bar.height), left < 0.3f ? MenuGui.Hex(0xE2452B) : MenuGui.Hex(0x8CD3FF), 7f);
            MenuGui.Text(new Rect(card.x + 40f, card.y + 212f, wide - 80f, 40f), "Arrow keys or WASD      E  stop", 21, MenuGui.Hex(0xB9C4D6), anchor: TextAnchor.MiddleCenter);
        }

        private static void DrawArrow(Rect cell, int key, Color color, float scale)
        {
            _arrow ??= MakeArrow();
            Matrix4x4 before = GUI.matrix;
            GUIUtility.RotateAroundPivot(key * 90f, MenuGui.Px(cell).center);
            float size = 62f * scale;
            MenuGui.Stamp(new Rect(cell.center.x - size * 0.5f, cell.center.y - size * 0.5f, size, size), _arrow, color);
            GUI.matrix = before;
        }

        /// <summary>A plain fat arrow pointing up.</summary>
        private static Texture2D MakeArrow()
        {
            const int size = 64;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float side = Mathf.Abs(x - 31.5f);
                    float head = Mathf.Min((61f - y) * 0.92f - side, y - 29f);
                    float stem = Mathf.Min(8.5f - side, Mathf.Min(y - 4f, 34f - y));
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(Mathf.Max(head, stem) + 0.5f)));
                }
            }

            texture.Apply();
            return texture;
        }

        // ------------------------------------------------------------------
        // Sounds
        // ------------------------------------------------------------------

        private static AudioClip Tick() => _tick ??= Beep("PuzzleTick", 660f, 0.07f, 26f, 0f);

        private static AudioClip Wrong() => _wrong ??= Beep("PuzzleWrong", 150f, 0.28f, 8f, 0.5f);

        private static AudioClip Beep(string name, float pitch, float seconds, float fade, float buzz)
        {
            const int rate = 22050;
            float[] data = new float[Mathf.CeilToInt(rate * seconds)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate;
                float wave = Mathf.Sin(t * pitch * Mathf.PI * 2f);
                data[i] = Mathf.Lerp(wave, Mathf.Sign(wave), buzz) * Mathf.Exp(-t * fade) * Mathf.Clamp01(t * 400f) * 0.5f;
            }

            AudioClip clip = AudioClip.Create(name, data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static void Play(AudioClip clip, float pitch = 1f)
        {
            GameObject speaker = new GameObject("PuzzleSound");
            AudioSource source = speaker.AddComponent<AudioSource>();
            source.clip = clip;
            source.pitch = pitch;
            source.volume = 0.7f;
            source.Play();
            Destroy(speaker, clip.length / pitch + 0.1f);
        }
    }
}
