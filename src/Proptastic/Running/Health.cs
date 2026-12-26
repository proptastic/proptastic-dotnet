using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Proptastic.Report;

namespace Proptastic.Running;

/// <summary>
/// Health checks over a run's first 100 random draws (decision 46): whether its domains draw what
/// the check can use, before the tries are spent. <c>filter</c>: more than 3 in 4 draws discarded,
/// or of the values filters drew, rejected. <c>large</c>: more than 1 in 4 draws taking over 10,000
/// choices. Both fail the run, as the same seed draws the same again. <c>slow</c>: drawing, not
/// checking, took over a second; only a warning, as the same draws take longer on a busier
/// machine. <c>.Allow(name, why)</c> says why one is fine, and it isn't checked.
/// </summary>
internal sealed class Health(IReadOnlyDictionary<string, string> allowed)
{
    /// <summary>The checks, by the names <c>Allow</c> takes.</summary>
    internal static readonly IReadOnlyList<string> Checks = ["filter", "large", "slow", Determinism.Check];

    /// <summary>How many random draws the checks look at.</summary>
    internal const int Window = 100;

    /// <summary>The fewest draws judged, when a run draws fewer than the window.</summary>
    internal const int Fewest = 20;

    /// <summary>A draw of more choices than this is large.</summary>
    internal const int Large = 10_000;

    /// <summary>Drawing the window's values for longer than this is slow.</summary>
    internal static readonly TimeSpan Slow = TimeSpan.FromSeconds(1);

    /// <summary>What to do about a draw that's too large, or too slow.</summary>
    private const string Bound = "bound the sizes: .OfSize(atMost: …), .OfLength(atMost: …) or .AverageSize(…)";

    private int draws;
    private int discarded;
    private int large;
    private long drawing;
    private long filterDrew;
    private long filterRejected;
    private bool judged;
    private bool warned;

    /// <summary>Whether the window is full, so the checks can be judged.</summary>
    internal bool Full => !judged && draws >= Window;

    /// <summary><paramref name="check"/>, where it names a health check; refused where it doesn't.</summary>
    internal static string Named(string check) =>
        Checks.Contains(check)
            ? check
            : throw new ArgumentException(Dialect.Hinted($"Allow names a health check, one of {string.Join(", ", Checks)}, not {check}"), nameof(check));

    /// <summary>One random draw: how many choices it took, whether it was discarded, and what drawing it took.</summary>
    internal void Count(int choices, bool wasDiscarded, DrawClock drawn)
    {
        if (judged)
        {
            return;
        }
        draws++;
        discarded += wasDiscarded ? 1 : 0;
        large += choices > Large ? 1 : 0;
        drawing += drawn.Ticks;
        filterDrew += drawn.FilterDrew;
        filterRejected += drawn.FilterRejected;
    }

    /// <summary>The checks failed, as facts, once the window is full or the tries are done; else none.</summary>
    internal List<Fact> Judge()
    {
        if (judged || draws < Fewest)
        {
            return [];
        }
        judged = true;
        var failed = new List<Fact>();
        if (!allowed.ContainsKey("filter") && Filter() is { } filter)
        {
            failed.Add(filter);
        }
        if (large * 4 > draws && !allowed.ContainsKey("large"))
        {
            failed.Add(new Fact("large", $"{Grouped(large)} of the first {Grouped(draws)} draws took over {Grouped(Large)} choices each, over 1 in 4"));
        }
        return failed;
    }

    /// <summary>More than 3 in 4 draws discarded, or more than 3 in 4 of the values filters drew rejected: most of what's drawn is thrown away.</summary>
    private Fact? Filter()
    {
        if (discarded * 4 > draws * 3)
        {
            return new Fact("filter", $"{Grouped(discarded)} of the first {Grouped(draws)} tries were discarded, over 3 in 4");
        }
        if (filterDrew >= Fewest && filterRejected * 4 > filterDrew * 3)
        {
            return new Fact(
                "filter",
                $"filters rejected {Grouped(filterRejected)} of the {Grouped(filterDrew)} values they drew in the first {Grouped(draws)} tries, over 3 in 4");
        }
        return null;
    }

    /// <summary>The warning for a slow window, unless it's allowed: the header, the rerun line, how long drawing took, then what to do.</summary>
    internal string? Slowly(string test, Seed seed, IEnumerable<Fact> rerun)
    {
        if (warned)
        {
            return null;
        }
        warned = true;
        if (TimeSpan.FromTicks(drawing) <= Slow || allowed.ContainsKey("slow"))
        {
            return null;
        }
        var seconds = Shares.OnePlace(TimeSpan.FromTicks(drawing).TotalSeconds);
        string[] hints =
        [
            $"slow: drawing the first {Grouped(draws)} tries' values took {seconds} s, not counting the checks",
            "look for costly work in Map, Filter or FlatMap: do it once, outside the domain, or in the check",
            "or " + Bound,
            "or say why it's fine: .Allow(\"slow\", \"…\")",
        ];
        return Block.Of($"proptastic: {test} drew slowly (seed {seed})", [.. rerun], hints, Settings.Width());
    }

    /// <summary>The failure: a fact for each check failed, the rerun line, then what to do.</summary>
    internal static string Failure(string header, IReadOnlyList<Fact> failed, IEnumerable<Fact> rerun)
    {
        var hints = failed.Select(fact => fact.Key == "filter" ? "build values that meet the filter, in place of discarding the rest" : Bound).ToList();
        hints.Add($"or say why it's fine: .Allow(\"{failed[0].Key}\", \"…\")");
        return Block.Of(header, [.. failed, .. rerun], hints, Settings.Width());
    }

    private static string Grouped(long count) => count.ToString("N0", CultureInfo.InvariantCulture);
}
