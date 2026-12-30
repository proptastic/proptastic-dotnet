namespace Proptastic;

/// <summary>
/// What the core knows of region zones, which the <c>Proptastic.Zones</c> package draws: the
/// version of the tz database their rules come from, which it says when it's first used, so a
/// failure that drew one names it (decision 91).
/// </summary>
internal static class TzDatabase
{
    /// <summary>
    /// The version of the tz database a region zone's rules come from, <c>2026f</c>: said by the
    /// zones package when it's first used; null without it, where no region zone is drawn.
    /// </summary>
    internal static string? Version { get; set; }

    /// <summary>
    /// The <c>!</c> line for a counterexample saved under the tz database <paramref name="saved"/>
    /// that fails again under another, as a zone's rules, and so the value its choices draw, may
    /// differ; empty where it was saved under this one, or says none.
    /// </summary>
    internal static string? OtherThan(string? saved) =>
        saved is not null && Version is { } now && saved != now
            ? $"saved under tzdb {saved}, replayed under {now}: a zone's rules may have changed, and with them the value its choices draw"
            : null;

    /// <summary><see cref="OtherThan"/>, for an input a replay token made under the tz database <paramref name="made"/> gave.</summary>
    internal static string? OtherThanToken(string? made) =>
        made is not null && Version is { } now && made != now
            ? $"the token was made under tzdb {made} and replayed under {now}: a zone's rules may have changed, and with them the value its choices draw"
            : null;
}
