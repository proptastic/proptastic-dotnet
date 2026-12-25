using System;
using System.Collections.Generic;
using System.Globalization;
using Proptastic.Choices;
using Proptastic.Report;

namespace Proptastic.Running;

/// <summary>
/// How a run runs choices again and what it says: its test's name, whether the check may run, a
/// try from choices (its failure, or null), whether two failures are the same bug, and the run's
/// seed and rerun line.
/// </summary>
internal sealed record Again(
    string Test,
    bool May,
    Func<Choice[], Exception?> Attempt,
    Func<Exception, Exception, bool> Same,
    (Seed Seed, IReadOnlyList<Fact> Rerun) Said);

/// <summary>
/// The <c>nondeterministic</c> health check (decision 160): whether the same choices give the same
/// outcome. Shrinking, replay, pins and the corpus all take a property's outcome to be a function
/// of its choices. After the tries, up to 10 of those that passed, spread evenly over them, run
/// again from their own choices; while shrinking, every 10th candidate does, up to 10. Another
/// outcome warns once on stderr, and the run's outcome doesn't change.
/// </summary>
internal sealed class Determinism
{
    /// <summary>The check's name, as <c>Allow</c> takes it.</summary>
    internal const string Check = "nondeterministic";

    /// <summary>The most passing tries, and the most shrink candidates, run again.</summary>
    internal const int Most = 10;

    /// <summary>Every how many shrink candidates one runs again.</summary>
    internal const int Every = 10;

    /// <summary>The most passing tries kept to choose from; past that, every other one goes.</summary>
    internal const int Kept = 1_000;


    private readonly List<int> numbers = [];
    private readonly List<Choice[]> passed = [];
    private int stride = 1;
    private int seen;
    private int untilAgain = Every;
    private int checkedCandidates;
    private bool warned;

    /// <summary>A try that passed, its number and its choices, kept if it falls on the stride.</summary>
    internal void Passed(int number, Choice[] drawn)
    {
        if (seen++ % stride != 0)
        {
            return;
        }
        numbers.Add(number);
        passed.Add(drawn);
        if (passed.Count >= 2 * Kept)
        {
            for (var index = 0; index < Kept; index++)
            {
                numbers[index] = numbers[2 * index];
                passed[index] = passed[2 * index];
            }
            numbers.RemoveRange(Kept, numbers.Count - Kept);
            passed.RemoveRange(Kept, passed.Count - Kept);
            stride *= 2;
        }
    }

    /// <summary>Where the tries run again sit among those kept: up to 10, spread evenly.</summary>
    internal static List<int> Spread(int kept)
    {
        var count = Math.Min(Most, kept);
        var places = new List<int>();
        for (var index = 0; index < count; index++)
        {
            places.Add((int)((2L * index + 1) * kept / (2L * count)));
        }
        return places;
    }

    /// <summary>The tries that passed, some run again once they all have; warns if one fails now.</summary>
    internal void AfterTries(Again again)
    {
        foreach (var place in Spread(passed.Count))
        {
            if (warned || !again.May)
            {
                return;
            }
            if (RunAgain(again, passed[place]) is not null)
            {
                Warn(again, $"try {numbers[place].ToString("N0", CultureInfo.InvariantCulture)} passed, then failed when run again from the same choices");
            }
        }
    }

    /// <summary>A shrink candidate that ran, failing with <paramref name="first"/> or passing: every 10th runs again.</summary>
    internal void Candidate(Choice[] drawn, Exception? first, Again again)
    {
        if (--untilAgain > 0)
        {
            return;
        }
        untilAgain = Every;
        if (checkedCandidates >= Most || warned || !again.May)
        {
            return;
        }
        checkedCandidates++;
        if (Differs(first, RunAgain(again, drawn), again.Same) is { } what)
        {
            Warn(again, $"a candidate while shrinking {what} when run again from the same choices");
        }
    }

    /// <summary>How two runs of the same choices differ, if they do: null when both passed, or failed alike.</summary>
    internal static string? Differs(Exception? first, Exception? second, Func<Exception, Exception, bool> same) =>
        (first, second) switch
        {
            (null, null) => null,
            (null, _) => "passed, then failed",
            (_, null) => "failed, then passed",
            _ => same(first, second) ? null : "failed, then failed otherwise",
        };

    /// <summary>The warning: the header, the rerun line, what ran differently, then what to do.</summary>
    internal static string Warning(string test, Seed seed, string what, IEnumerable<Fact> rerun)
    {
        string[] hints =
        [
            $"{Check}: {what}",
            "look for the clock, hash codes, threads of its own, or state an earlier try left",
            $"or say why it's fine: .Allow(\"{Check}\", \"…\")",
        ];
        return Block.Of($"proptastic: {test} ran differently from the same choices (seed {seed})", [.. rerun], hints, Settings.Width());
    }

    private static Exception? RunAgain(Again again, Choice[] drawn) => again.Attempt(drawn);

    private void Warn(Again again, string what)
    {
        warned = true;
        Printed.Error.WriteLine(Warning(again.Test, again.Said.Seed, what, again.Said.Rerun));
    }
}
