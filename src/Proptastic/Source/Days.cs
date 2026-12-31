using System.Collections.Generic;

namespace Proptastic;

/// <summary>Where each day with a time on it was drawn, for the shrinker's moves.</summary>
public sealed partial class Source
{
    /// <summary>Where each day drawn from its place is, a time on it drawn next, kept only where spans are.</summary>
    private readonly List<int> days = [];

    /// <summary>
    /// Says that the last choice drawn is a day's place, and that the next is a time on it, so the
    /// shrinker can lower the day and raise the time together (decision 227).
    /// </summary>
    internal void TimeFollows()
    {
        if (recorder is not null)
        {
            days.Add(Mark - 1);
        }
    }
}
