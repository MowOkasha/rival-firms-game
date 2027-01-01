namespace RivalFirms
{
    /// <summary>
    /// Publicly visible office role assigned to a player within their firm.
    /// Secret allegiances (such as Double Agent) are NEVER stored in this enum or in public SyncVars.
    /// </summary>
    public enum FirmRole
    {
        Unassigned = 0,
        Boss = 1,
        Analyst = 2,
        ITHacker = 3,
        Intern = 4
    }

    /// <summary>
    /// Current phase of the 4-Day Fiscal Quarter match loop.
    /// </summary>
    public enum MatchPhase
    {
        Lobby = 0,
        Workday = 1,
        Boardroom = 2,
        MatchOver = 3
    }

    /// <summary>How the match ended for one player.</summary>
    public enum MatchResult : byte
    {
        None = 0,
        Won = 1,
        Lost = 2,
        Tied = 3
    }

    /// <summary>
    /// How a match concluded.
    /// </summary>
    public enum WinReason
    {
        None = 0,
        ClosingBell = 1,
        HostileTakeover = 2,
        Bankruptcy = 3
    }
}
