namespace RivalFirms
{
    /// <summary>
    /// Identifies which of the two rival firms a player or office zone belongs to.
    /// FirmA = JK Morgan (Legacy Corporate), FirmB = Coldman Snacks (Modern Quant Trading Floor).
    /// </summary>
    public enum FirmId
    {
        None = 0,
        FirmA = 1,
        FirmB = 2
    }

    public static class FirmIdExtensions
    {
        public static string GetDisplayName(this FirmId firm) => FirmNames.Get(firm);

        public static string GetUpperName(this FirmId firm) => FirmNames.GetUpper(firm);
    }
}
