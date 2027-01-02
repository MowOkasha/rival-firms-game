using UnityEngine;

namespace RivalFirms
{
    /// <summary>What you carry, big enough to read from the back of the room: the hand everybody sees and your secret pocket.</summary>
    public class InventoryHud : MonoBehaviour
    {
        private const float HandWidth = 470f;
        private const float PocketWidth = 330f;
        private const float BarHeight = 132f;

        private void OnGUI()
        {
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            if (local == null || Event.current.type != EventType.Repaint || VictoryStage.IsShowing || RoleIntro.IsShowing || NetworkedPlayerController.FilmCamera != null
                || PhotoGallery.IsOpen || local.IsSeatedLocally || (DeskTerminalUI.Instance != null && DeskTerminalUI.Instance.IsOpen)
                || (NetworkedPlayerController.IsAnyUiModalOpen && !TalkBox.IsTyping) || !local.TryGetComponent(out PlayerInventory bag))
            {
                return;
            }

            MenuGui.Begin();
            float x = (MenuGui.Width - HandWidth - PocketWidth - 14f) * 0.5f;
            float y = MenuGui.Height - BarHeight - 18f;
            DrawSlot(new Rect(x, y, HandWidth, BarHeight), "IN YOUR HAND", bag.visibleHandItem, DayEventManager.InBattle ? "Left click  BONK" : ItemMetadata.HintFor(bag.visibleHandItem), MenuGui.Hex(0x9CC4FF), true);
            DrawSlot(new Rect(x + HandWidth + 14f, y, PocketWidth, BarHeight), "HIDDEN POCKET", bag.LocalHiddenPocketItem, DayEventManager.InBattle ? "Not today" : "Q  swap hands", MenuGui.Hex(0xD3A8FF), false);

            string keys = DayEventManager.InBattle ? string.Empty
                : (local.role == FirmRole.Boss ? "F  slap      " : string.Empty) + (bag.visibleHandItem != ItemType.None ? "G  drop      Right click  throw" : string.Empty);
            if (keys.Length > 0)
            {
                float w = MenuGui.TextWidth(keys, 20) + 36f;
                Rect strip = new Rect((MenuGui.Width - w) * 0.5f, y - 42f, w, 34f);
                MenuGui.Fill(strip, MenuGui.Hex(0x0E1219, 0.78f), 8f);
                MenuGui.Text(strip, keys, 20, MenuGui.Hex(0xE3EAF5), anchor: TextAnchor.MiddleCenter);
            }

            DrawGadgets(local, new Rect(x, y, HandWidth, BarHeight));
            DrawPills(local, bag, y - 84f);
        }

        private static void DrawSlot(Rect r, string title, ItemType item, string hint, Color accent, bool big)
        {
            MenuGui.Fill(r, MenuGui.Hex(0x0E1219, 0.88f), 12f);
            MenuGui.Fill(new Rect(r.x, r.y, 7f, r.height), item == ItemType.None ? MenuGui.Hex(0x4A5568) : ItemMetadata.GetItemColor(item), 4f);
            float picture = big ? 108f : 92f;
            Rect icon = new Rect(r.x + 20f, r.y + (r.height - picture) * 0.5f, picture, picture);
            Texture2D photo = ItemIcons.Of(item);
            MenuGui.Fill(icon, MenuGui.Hex(0x29303F), 10f);
            if (photo != null)
            {
                MenuGui.Photo(new Rect(icon.x + 5f, icon.y + 5f, icon.width - 10f, icon.height - 10f), photo);
            }

            float x = icon.xMax + 18f;
            float w = r.xMax - x - 12f;
            MenuGui.Text(new Rect(x, r.y + 11f, w, 26f), title, 23, accent, MenuGui.Face.Display, TextAnchor.MiddleLeft);
            string name = ItemMetadata.GetDisplayName(item);
            int size = big ? 31 : 26;
            while (size > 18 && MenuGui.TextWidth(name, size) > w)
            {
                size--;
            }

            MenuGui.Text(new Rect(x, r.y + 38f, w, 42f), name, size, item == ItemType.None ? MenuGui.Hex(0x8C97AA) : Color.white, anchor: TextAnchor.MiddleLeft);
            MenuGui.Text(new Rect(x, r.y + 80f, w, 44f), hint, 18, MenuGui.Hex(0xB9C4D6), anchor: TextAnchor.UpperLeft, wrap: true);
        }

        /// <summary>How much is left in the extinguisher.</summary>
        private static void DrawGadgets(NetworkedPlayerController local, Rect hand)
        {
            if (!local.TryGetComponent(out PlayerGadgets gadgets))
            {
                return;
            }

            if (FireVisual.Holds(local, ItemType.Taser) && local.TryGetComponent(out TaserController taser))
            {
                Rect bar = new Rect(hand.x + 146f, hand.yMax - 18f, hand.width - 166f, 8f);
                MenuGui.Fill(bar, MenuGui.Hex(0x39414F), 4f);
                MenuGui.Fill(new Rect(bar.x, bar.y, Mathf.Max(6f, bar.width * taser.Charge), bar.height), taser.Charge < 1f ? MenuGui.Hex(0xE2452B) : MenuGui.Hex(0xF5D020), 4f);
            }

            if (FireVisual.Holds(local, ItemType.FireExtinguisher))
            {
                Rect bar = new Rect(hand.x + 146f, hand.yMax - 22f, hand.width - 166f, 10f);
                MenuGui.Fill(bar, MenuGui.Hex(0x39414F), 5f);
                MenuGui.Fill(new Rect(bar.x, bar.y, Mathf.Max(6f, bar.width * gadgets.tank), bar.height), gadgets.tank < 0.25f ? MenuGui.Hex(0xE2452B) : MenuGui.Hex(0x8CD3FF), 5f);
            }
        }

        private static void DrawPills(NetworkedPlayerController local, PlayerInventory bag, float y)
        {
            SlapController slap = local.GetComponent<SlapController>();
            string disguise = bag.disguisedAsFirm == FirmId.None ? null
                : !string.IsNullOrEmpty(bag.disguisedDisplayName) ? $"Dressed as {bag.disguisedDisplayName} from {FirmNames.Get(bag.disguisedAsFirm)}"
                : $"Dressed as {FirmNames.Get(bag.disguisedAsFirm)}   {Mathf.CeilToInt(bag.DisguiseTimeRemaining)}s";
            FirmId pass = bag.HasValidVisitorPassFor(FirmId.FirmA) ? FirmId.FirmA : bag.HasValidVisitorPassFor(FirmId.FirmB) ? FirmId.FirmB : FirmId.None;
            (string text, Color color)[] pills =
            {
                (ItemMetadata.IsLoot(bag.visibleHandItem) ? $"Get the ${OfficeSafe.Loot:N0} home! They can see you on their map" : null, MenuGui.Hex(0x1F7A38)),
                (disguise, MenuGui.Hex(0x9A3A8C)),
                (pass != FirmId.None ? $"Visitor pass: {FirmNames.Get(pass)}   {Mathf.CeilToInt(bag.VisitorPassTimeRemaining)}s" : null, MenuGui.Hex(0xB57C1C)),
                (slap != null && slap.ProductivityBoostRemaining > 0f ? $"Motivated by the Boss   {Mathf.CeilToInt(slap.ProductivityBoostRemaining)}s" : null, MenuGui.Hex(0x23804A)),
                (local.TryGetComponent(out PlayerGadgets gadgets) && gadgets.gogglesOn ? "Night vision on   N  take them off" : null, MenuGui.Hex(0x1F7A38))
            };
            float total = -10f;
            foreach ((string text, Color _) in pills)
            {
                total += text != null ? MenuGui.TextWidth(text, 20) + 42f : 0f;
            }

            float x = (MenuGui.Width - total) * 0.5f;
            foreach ((string text, Color color) in pills)
            {
                if (text == null)
                {
                    continue;
                }

                float w = MenuGui.TextWidth(text, 20) + 32f;
                MenuGui.Fill(new Rect(x, y, w, 36f), color, 8f);
                MenuGui.Text(new Rect(x, y, w, 36f), text, 20, Color.white, anchor: TextAnchor.MiddleCenter);
                x += w + 10f;
            }
        }
    }
}
