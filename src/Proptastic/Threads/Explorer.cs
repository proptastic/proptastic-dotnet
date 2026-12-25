using System.Collections.Generic;
using System.Linq;

namespace Proptastic.Stateful;

/// <summary>
/// Every schedule with at most a bound of preemptions, one after another, depth first, as the
/// picks made at its points: the next changes the last pick that has another option within the
/// bound. A preemption is going on with another thread when the running one could have gone on;
/// when it's done or waiting, any thread may go on for free. Most concurrency bugs need two
/// preemptions or fewer (CHESS's iterative context bounding, Musuvathi and Qadeer, 2007).
/// </summary>
internal sealed class Explorer(int bound)
{
    /// <summary>What a schedule that took another path at a point than the same picks did before says.</summary>
    internal const string Differently =
        "the steps ran differently on the same schedule: they must decide the same way each time, "
        + "by their state and arguments alone, not by time or by threads of their own";

    private readonly List<Pick> path = [];
    private int at;

    /// <summary>
    /// Which of <paramref name="options"/> threads goes on, from 0; the first is the one that was
    /// running when <paramref name="preempts"/>, so any other is a preemption. Null when this point
    /// has another number of options than the same picks met before.
    /// </summary>
    internal int? Choose(int options, bool preempts)
    {
        var place = at++;
        if (place >= path.Count)
        {
            path.Add(new Pick(0, options, preempts));
            return 0;
        }
        return path[place].Options == options ? path[place].Chosen : null;
    }

    /// <summary>Moves to the next schedule: whether there's one within the bound.</summary>
    internal bool Next()
    {
        at = 0;
        for (var index = path.Count - 1; index >= 0; index--)
        {
            var pick = path[index];
            var cost = pick.Preempts ? 1 : 0;
            if (pick.Chosen + 1 < pick.Options && Preemptions(index) + cost <= bound)
            {
                path[index] = pick with { Chosen = pick.Chosen + 1 };
                path.RemoveRange(index + 1, path.Count - index - 1);
                return true;
            }
        }
        return false;
    }

    /// <summary>The preemptions the picks before <paramref name="end"/> make.</summary>
    private int Preemptions(int end) => path.Take(end).Count(pick => pick.Preempts && pick.Chosen > 0);

    /// <summary>A point's pick: which option, of how many, and whether any but the first preempts.</summary>
    private sealed record Pick(int Chosen, int Options, bool Preempts);
}
