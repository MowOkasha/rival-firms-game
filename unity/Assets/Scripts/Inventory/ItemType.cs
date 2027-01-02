using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Physical items that can be carried in a player's Visible Hand, concealed in their
    /// Hidden Pocket (small contraband only), or picked up in the office.
    /// </summary>
    public enum ItemType
    {
        None = 0,
        WireCutters = 1,
        FakeEmailUsb = 2,
        Lighter = 3,
        TempDisguiseBadge = 4,
        FireExtinguisher = 5,
        CoffeeCup = 6,
        TradeReceipt = 7,
        BurnerPhone = 8,
        Broom = 9,
        BonkMallet = 10,
        VisitorPass = 11,
        CoffeeSpiker = 12,
        SpyCamera = 13,
        Wrench = 14,
        Cigarettes = 15,
        NightVision = 16,
        Flashlight = 17,
        Taser = 18,
        CashJKMorgan = 19,
        CashColdman = 20
    }

    /// <summary>
    /// Static metadata for physical inventory items (display names, pocket eligibility, and placeholder visuals).
    /// </summary>
    public static class ItemMetadata
    {
        /// <summary>
        /// Tools with no honest use. A lighter isn't one of them: half the office smokes.
        /// </summary>
        public static bool IsSabotageTool(ItemType item)
        {
            return item == ItemType.WireCutters
                || item == ItemType.FakeEmailUsb
                || (item == ItemType.BonkMallet && !DayEventManager.InBattle)
                || item == ItemType.CoffeeSpiker;
        }

        /// <summary>A bag of money out of somebody's safe.</summary>
        public static bool IsLoot(ItemType item) => item == ItemType.CashJKMorgan || item == ItemType.CashColdman;

        /// <summary>Things that do something on left click, so the Boss slaps with F while holding them.</summary>
        public static bool HasClickAction(ItemType item)
        {
            return item == ItemType.Lighter || item == ItemType.FireExtinguisher || item == ItemType.Flashlight || item == ItemType.NightVision || item == ItemType.Taser;
        }

        /// <summary>What the keys do with this in your hand, for the bar at the bottom of the screen.</summary>
        public static string HintFor(ItemType item)
        {
            return item switch
            {
                ItemType.None => "Look at something and press E",
                ItemType.CoffeeCup => "R  drink it",
                ItemType.Lighter => "Left click  light it      R  smoke",
                ItemType.Cigarettes => "R  smoke (needs a lighter)",
                ItemType.TempDisguiseBadge => "R  put on the disguise",
                ItemType.FireExtinguisher => "Hold left click  spray",
                ItemType.Flashlight => "Left click  on and off",
                ItemType.NightVision => "Left click  put them on",
                ItemType.SpyCamera => "Left click  take a photo      R  see your photos",
                ItemType.BonkMallet => "Left click  BONK",
                ItemType.Taser => "Left click  ZAP an intruder",
                ItemType.CashJKMorgan => "Carry it into your own office",
                ItemType.CashColdman => "Carry it into your own office",
                ItemType.BurnerPhone => "B  read your messages",
                _ => "Right click  throw it"
            };
        }

        public static string GetDisplayName(ItemType item)
        {
            return item switch
            {
                ItemType.WireCutters => "Wire Cutters",
                ItemType.FakeEmailUsb => "Fake-Email USB",
                ItemType.Lighter => "Lighter",
                ItemType.TempDisguiseBadge => "Temp Disguise Badge",
                ItemType.FireExtinguisher => "Fire Extinguisher",
                ItemType.CoffeeCup => "Coffee Cup",
                ItemType.TradeReceipt => "Trade Receipt",
                ItemType.BurnerPhone => "Burner Phone",
                ItemType.Broom => "Broom",
                ItemType.BonkMallet => "Bonk Mallet",
                ItemType.VisitorPass => "Visitor Keycard",
                ItemType.CoffeeSpiker => "Coffee Spiker",
                ItemType.SpyCamera => "Spy Camera",
                ItemType.Wrench => "Wrench",
                ItemType.Cigarettes => "Cigarettes",
                ItemType.NightVision => "Night Vision Goggles",
                ItemType.Flashlight => "Flashlight",
                ItemType.Taser => "Taser",
                ItemType.CashJKMorgan => "JK Morgan's Money",
                ItemType.CashColdman => "Coldman's Money",
                _ => "Empty"
            };
        }

        /// <summary>
        /// Only small items can be concealed inside the private Hidden Pocket slot.
        /// </summary>
        public static bool FitsInHiddenPocket(ItemType item)
        {
            return item switch
            {
                ItemType.FakeEmailUsb => true,
                ItemType.Lighter => true,
                ItemType.TempDisguiseBadge => true,
                ItemType.BurnerPhone => true,
                ItemType.VisitorPass => true,
                ItemType.CoffeeSpiker => true,
                ItemType.SpyCamera => true,
                ItemType.Cigarettes => true,
                ItemType.NightVision => true,
                ItemType.Flashlight => true,
                ItemType.Taser => true,
                _ => false
            };
        }

        public static Color GetItemColor(ItemType item)
        {
            return item switch
            {
                ItemType.WireCutters => new Color(0.95f, 0.50f, 0.12f, 1f),
                ItemType.FakeEmailUsb => new Color(0.62f, 0.28f, 0.92f, 1f),
                ItemType.Lighter => new Color(0.96f, 0.26f, 0.14f, 1f),
                ItemType.TempDisguiseBadge => new Color(0.18f, 0.78f, 0.72f, 1f),
                ItemType.FireExtinguisher => new Color(0.84f, 0.12f, 0.12f, 1f),
                ItemType.CoffeeCup => new Color(0.52f, 0.32f, 0.18f, 1f),
                ItemType.TradeReceipt => new Color(0.94f, 0.92f, 0.84f, 1f),
                ItemType.BurnerPhone => new Color(0.18f, 0.20f, 0.24f, 1f),
                ItemType.Broom => new Color(0.76f, 0.62f, 0.34f, 1f),
                ItemType.BonkMallet => new Color(0.58f, 0.18f, 0.12f, 1f),
                ItemType.VisitorPass => new Color(0.95f, 0.80f, 0.24f, 1f),
                ItemType.CoffeeSpiker => new Color(0.22f, 0.96f, 0.24f, 1f),
                ItemType.SpyCamera => new Color(0.28f, 0.32f, 0.38f, 1f),
                ItemType.Wrench => new Color(0.66f, 0.68f, 0.70f, 1f),
                ItemType.Cigarettes => new Color(0.70f, 0.15f, 0.17f, 1f),
                ItemType.NightVision => new Color(0.30f, 0.86f, 0.38f, 1f),
                ItemType.Flashlight => new Color(0.98f, 0.86f, 0.46f, 1f),
                ItemType.Taser => new Color(0.98f, 0.82f, 0.14f, 1f),
                ItemType.CashJKMorgan => new Color(0.30f, 0.66f, 0.36f, 1f),
                ItemType.CashColdman => new Color(0.30f, 0.66f, 0.36f, 1f),
                _ => new Color(0.35f, 0.38f, 0.44f, 1f)
            };
        }

        public static Vector3 GetVisualScale(ItemType item)
        {
            return item switch
            {
                ItemType.WireCutters => new Vector3(0.24f, 0.08f, 0.32f),
                ItemType.FakeEmailUsb => new Vector3(0.08f, 0.04f, 0.16f),
                ItemType.Lighter => new Vector3(0.07f, 0.13f, 0.05f),
                ItemType.TempDisguiseBadge => new Vector3(0.14f, 0.18f, 0.03f),
                ItemType.FireExtinguisher => new Vector3(0.22f, 0.52f, 0.22f),
                ItemType.CoffeeCup => new Vector3(0.13f, 0.18f, 0.13f),
                ItemType.TradeReceipt => new Vector3(0.18f, 0.02f, 0.24f),
                ItemType.BurnerPhone => new Vector3(0.09f, 0.17f, 0.03f),
                ItemType.Broom => new Vector3(0.12f, 0.95f, 0.12f),
                ItemType.BonkMallet => new Vector3(0.24f, 0.18f, 0.42f),
                ItemType.VisitorPass => new Vector3(0.12f, 0.16f, 0.02f),
                ItemType.CoffeeSpiker => new Vector3(0.06f, 0.14f, 0.06f),
                ItemType.SpyCamera => new Vector3(0.14f, 0.09f, 0.08f),
                ItemType.Wrench => new Vector3(0.08f, 0.06f, 0.32f),
                ItemType.NightVision => new Vector3(0.20f, 0.10f, 0.14f),
                ItemType.Flashlight => new Vector3(0.07f, 0.07f, 0.24f),
                ItemType.Taser => new Vector3(0.06f, 0.14f, 0.20f),
                ItemType.CashJKMorgan => new Vector3(0.40f, 0.26f, 0.24f),
                ItemType.CashColdman => new Vector3(0.40f, 0.26f, 0.24f),
                _ => new Vector3(0.15f, 0.15f, 0.15f)
            };
        }
    }
}
