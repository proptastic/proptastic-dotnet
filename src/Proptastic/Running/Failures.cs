using System;
using System.Collections.Generic;
using System.Globalization;
using Proptastic.Report;

namespace Proptastic.Running;

/// <summary>What the explain phase said: the draws that didn't matter, and each draw with its parts that didn't left out, null for one with none.</summary>
internal sealed record Explained(IReadOnlyList<int> Free, IReadOnlyList<Spelled?> Elided)
{
    internal static readonly Explained Nothing = new([], []);
}

/// <summary>
/// A try that failed: its choices, the values drawn from them and its fault, and the tz database's
/// version where it drew a value in a region zone (decision 91).
/// </summary>
internal sealed record Failed(Typed Drawn, object?[] Values, Fault Fault, Exception Thrown, string? Tzdb = null);

/// <summary>
/// What became of a failure before it's reported: the failure to report, the steps shrinking
/// took to it, and whether it was flaky, passing when it ran again, and so wasn't shrunk.
/// </summary>
internal sealed record Shrinking(Failed Failed, int Steps, bool Flaky)
{
    /// <summary>Whether the shrinker ran on it: not where it was flaky, nor with shrinking off.</summary>
    internal bool Shrank { get; init; } = !Flaky;
}

/// <summary>What brings a failing input back.</summary>
internal enum FoundBy
{
    /// <summary>The run's seed: a run from it draws the input again.</summary>
    Seed,

    /// <summary>What this machine kept, a saved counterexample or a corpus entry, or a search: no seed draws the input again.</summary>
    Kept,

    /// <summary>The replay token the run was given (decision 226).</summary>
    Token,
}

/// <summary>Where a failure was found: on a random try, counted from 1, or, with none, on the counterexample the last run saved or a replay token's input.</summary>
internal sealed record Found(int? Try, Seed Seed)
{
    /// <summary>What brings the input back: the seed, unless said.</summary>
    internal FoundBy By { get; init; }

    /// <summary>What an agent reads first: <c>a property failed after 3 tries · seed 0x5eed</c>.</summary>
    internal string Verdict => By == FoundBy.Token
        ? "a property failed on the replayed input"
        : $"a property failed {(Try is { } tried ? "after " + Run.Counted(tried, "try", "tries") : "on its saved counterexample")} · seed {Seed}";

    /// <summary>What the header says after the test's name: how it failed and from which seed, but a replay token's input was drawn from none.</summary>
    internal string Header(bool flaky) => By == FoundBy.Token ? "failed on the replayed input" : $"{How(flaky)} (seed {Seed})";

    /// <summary>How it failed, flaky or not (decisions 18 and 118).</summary>
    private string How(bool flaky) => (Try, flaky) switch
    {
        (null, false) => "failed on its saved counterexample",
        (null, true) => "failed on its saved counterexample, then passed when it ran again",
        (var tried, false) => $"failed after {Run.Counted(tried.Value, "try", "tries")}",
        (var tried, true) => $"failed on try {tried.Value.ToString("N0", CultureInfo.InvariantCulture)}, then passed when that input ran again",
    };
}
