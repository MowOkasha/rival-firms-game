using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Centralized brand names, ticker abbreviations, and brand colors for the two rival firms.
    /// FirmA = JK Morgan, FirmB = Coldman Snacks.
    /// </summary>
    public static class FirmNames
    {
        private static readonly Color FirmAPrimaryColor = new Color(0.1686f, 0.4235f, 0.6902f, 1f); // #2B6CB0 corporate cobalt
        private static readonly Color FirmBPrimaryColor = new Color(0.7725f, 0.1882f, 0.1882f, 1f); // #C53030 high-contrast crimson
        private static readonly Color NeutralPrimaryColor = new Color(0.72f, 0.76f, 0.82f, 1f);

        private static readonly Color FirmAUiTextColor = new Color(0.45f, 0.72f, 1f, 1f);
        private static readonly Color FirmBUiTextColor = new Color(1f, 0.45f, 0.45f, 1f);

        public static string Get(FirmId firm)
        {
            return firm switch
            {
                FirmId.FirmA => "JK Morgan",
                FirmId.FirmB => "Coldman Snacks",
                _ => "Neutral"
            };
        }

        public static string GetUpper(FirmId firm)
        {
            return firm switch
            {
                FirmId.FirmA => "JK MORGAN",
                FirmId.FirmB => "COLDMAN SNACKS",
                _ => "NEUTRAL"
            };
        }

        public static string GetShort(FirmId firm)
        {
            return firm switch
            {
                FirmId.FirmA => "JMK",
                FirmId.FirmB => "CSN",
                _ => "NEU"
            };
        }

        public static Color GetPrimaryColor(FirmId firm)
        {
            return firm switch
            {
                FirmId.FirmA => FirmAPrimaryColor,
                FirmId.FirmB => FirmBPrimaryColor,
                _ => NeutralPrimaryColor
            };
        }

        /// <summary>
        /// High-contrast readable brand tint for text rendered over dark IMGUI panels.
        /// </summary>
        public static Color GetUiTextColor(FirmId firm)
        {
            return firm switch
            {
                FirmId.FirmA => FirmAUiTextColor,
                FirmId.FirmB => FirmBUiTextColor,
                _ => Color.white
            };
        }
    }
}
