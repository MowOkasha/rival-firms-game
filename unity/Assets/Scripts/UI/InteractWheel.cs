using System.Collections.Generic;
using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RivalFirms
{
    /// <summary>Hold E on somebody or something with more than one use: pick a slice with the mouse and let go.</summary>
    public class InteractWheel : MonoBehaviour
    {
        private const int Size = 384;
        private const float Inner = 0.36f;
        private const float Outer = 0.97f;
        private static InteractWheel _instance;
        private static readonly Dictionary<(int, int), Texture2D> Slices = new Dictionary<(int, int), Texture2D>();

        private readonly List<Choice> _choices = new List<Choice>();
        private NetworkIdentity _target;
        private string _title = string.Empty;
        private int _hover = -1;
        private float _openedAt;

        public static bool IsOpen => _instance != null && _instance._target != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
            Slices.Clear();
        }

        public static void Open(NetworkIdentity target, List<Choice> choices)
        {
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            if (local == null || target == null || choices.Count < 2)
            {
                return;
            }

            if (_instance == null)
            {
                _instance = new GameObject("InteractWheel").AddComponent<InteractWheel>();
            }

            _instance._choices.Clear();
            _instance._choices.AddRange(choices);
            _instance._target = target;
            _instance._title = TitleOf(target);
            _instance._hover = -1;
            _instance._openedAt = Time.unscaledTime;
            NetworkedPlayerController.IsAnyUiModalOpen = true;
            local.SetCursorLocked(false);
        }

        private static string TitleOf(NetworkIdentity target)
        {
            return target.TryGetComponent(out NetworkedPlayerController person) ? person.EffectiveDisplayName
                : target.GetComponentInChildren<AmbientOfficeNpc>() is AmbientOfficeNpc npc ? npc.npcName
                : target.GetComponentInChildren<PrinterInteractable>() != null ? "Printer"
                : target.GetComponentInChildren<CoffeeMachineInteractable>() != null ? "Coffee machine"
                : target.GetComponentInChildren<BreakroomFireInteractable>() != null ? "Kitchen"
                : target.GetComponentInChildren<BinInteractable>() != null ? "Bin" : "Do what?";
        }

        private void Close()
        {
            _target = null;
            NetworkedPlayerController.IsAnyUiModalOpen = false;
            NetworkedPlayerController.LocalPlayer?.SetCursorLocked(true);
        }

        private void Update()
        {
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            if (ReferenceEquals(_target, null))
            {
                return;
            }

            if (_target == null || local == null || Keyboard.current == null || Mouse.current == null || Keyboard.current.escapeKey.wasPressedThisFrame
                || (local.TryGetComponent(out BonkIdentityController bonk) && bonk.isKnockedOut) || DayEventManager.InBattle)
            {
                Close();
                return;
            }

            Vector2 mouse = Mouse.current.position.ReadValue() - new Vector2(Screen.width, Screen.height) * 0.5f;
            _hover = SliceAt(mouse, Screen.height * 0.045f, _choices.Count);
            if (Mouse.current.leftButton.wasPressedThisFrame || !Keyboard.current.eKey.isPressed)
            {
                if (_hover >= 0)
                {
                    local.CmdChoose(_target, _choices[_hover].Id);
                }

                Close();
            }
        }

        /// <summary>Slice 0 is centred at the top, then clockwise. -1 in the middle.</summary>
        public static int SliceAt(Vector2 fromCentre, float deadZone, int count)
        {
            if (fromCentre.magnitude < deadZone || count <= 0)
            {
                return -1;
            }

            float angle = Mathf.Repeat(Mathf.Atan2(fromCentre.x, fromCentre.y) * Mathf.Rad2Deg, 360f);
            return Mathf.FloorToInt(Mathf.Repeat(angle + 180f / count, 360f) / (360f / count)) % count;
        }

        private void OnGUI()
        {
            GUI.depth = -800;
            if (_target == null || Event.current.type != EventType.Repaint)
            {
                return;
            }

            MenuGui.Begin();
            float pop = Mathf.SmoothStep(0.8f, 1f, (Time.unscaledTime - _openedAt) / 0.12f);
            float size = 820f * pop;
            Vector2 centre = new Vector2(MenuGui.Width, MenuGui.Height) * 0.5f;
            Rect wheel = new Rect(centre.x - size * 0.5f, centre.y - size * 0.5f, size, size);
            MenuGui.Fill(new Rect(0f, 0f, MenuGui.Width, MenuGui.Height), new Color(0.02f, 0.03f, 0.05f, 0.40f));
            int count = _choices.Count;
            for (int i = 0; i < count; i++)
            {
                bool on = i == _hover;
                MenuGui.Stamp(wheel, SliceTexture(count, i), on ? MenuGui.Gold : MenuGui.Hex(0x1D2635, 0.95f));
                float angle = i * Mathf.PI * 2f / count;
                float reach = size * 0.5f * (Inner + Outer) * 0.5f;
                Vector2 at = centre + new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle)) * reach;
                MenuGui.Text(new Rect(at.x - 130f, at.y - 60f, 260f, 120f), _choices[i].Label, 27, on ? MenuGui.Ink : MenuGui.Cream, anchor: TextAnchor.MiddleCenter, wrap: true);
            }

            float hub = size * (Inner - 0.03f);
            Rect middle = new Rect(centre.x - hub * 0.5f, centre.y - hub * 0.5f, hub, hub);
            MenuGui.Fill(middle, MenuGui.Hex(0x0E1219, 0.97f), hub * 0.5f);
            MenuGui.Outline(middle, _hover >= 0 ? MenuGui.Gold : MenuGui.Hex(0x5B6C88), 4f, hub * 0.5f);
            MenuGui.Text(new Rect(middle.x + 14f, centre.y - 62f, hub - 28f, 74f), _title, 36, Color.white, MenuGui.Face.Display, TextAnchor.MiddleCenter, true);
            MenuGui.Text(new Rect(middle.x + 14f, centre.y + 18f, hub - 28f, 50f), _hover >= 0 ? "Let go of E" : "Move the mouse", 19, MenuGui.Hex(0xA9B6CB), anchor: TextAnchor.MiddleCenter, wrap: true);
        }

        private static Texture2D SliceTexture(int count, int index)
        {
            if (Slices.TryGetValue((count, index), out Texture2D ready) && ready != null)
            {
                return ready;
            }

            Texture2D texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            Color32[] pixels = new Color32[Size * Size];
            float half = (Size - 1) * 0.5f;
            float middle = index * 360f / count;
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    Vector2 p = new Vector2(x - half, y - half) / half;
                    float r = p.magnitude;
                    float off = Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(p.x, p.y) * Mathf.Rad2Deg, middle));
                    // Distance to the edge of the slice, in the same units as r, with a small gap between slices.
                    float side = (180f / count - off) * Mathf.Deg2Rad * r - 0.012f;
                    float edge = Mathf.Min(side, Mathf.Min(r - Inner, Outer - r)) * half;
                    pixels[y * Size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(edge + 0.5f) * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            Slices[(count, index)] = texture;
            return texture;
        }
    }
}
