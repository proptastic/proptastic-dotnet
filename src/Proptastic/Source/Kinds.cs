using System.Collections.Generic;

namespace Proptastic;

/// <summary>What drew each choice that is a whole-number domain's own value, for the shrinker's moves.</summary>
public sealed partial class Source
{
    /// <summary>The kind of each choice a whole-number domain drew as its own value, by where it is.</summary>
    private readonly Dictionary<int, WholeKind> kinds = [];

    /// <summary>
    /// Says that the choice at <paramref name="at"/> is a whole-number domain's own value of
    /// <paramref name="kind"/>, where the draw from <paramref name="at"/> took that one choice
    /// alone; a draw that took two, a 128-bit number's, has none.
    /// </summary>
    internal void Kind(int at, WholeKind kind)
    {
        if (Mark == at + 1)
        {
            kinds[at] = kind;
        }
    }

    /// <summary>The kinds said so far, apart from those said later; null if none was.</summary>
    private Dictionary<int, WholeKind>? KindsSoFar => kinds.Count == 0 ? null : new(kinds);
}
