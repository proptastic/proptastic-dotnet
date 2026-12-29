using System;
using System.Globalization;
using Proptastic.Report;

namespace Proptastic.Running;

/// <summary>What a run says when it passes, runs out of budget or gives up: the hint to check every value, the statistics, and why it stopped.</summary>
internal sealed partial class Run
{
    /// <summary>
    /// What a pass says before its statistics: that it ran every value, or, for a random pass over
    /// draws with no more ways to go than it tried, nor than <c>.Exhaustively()</c> runs, how to
    /// check them all (decision 47); nothing when its budget ran out first, as it then tried fewer
    /// than it meant to.
    /// </summary>
    private void PrintPassed(Count count, Inputs inputs)
    {
        if (count.Budget is not null)
        {
            return;
        }
        if (inputs.States is { } states)
        {
            Printed.Out.WriteLine(Colour.Painted(states.Passed(asked.Shown)));
        }
        else if (inputs.Every is not null)
        {
            Printed.Out.WriteLine(Colour.Painted(Exhaustive.Passed(asked.Shown, count.Tried, count.Discarded)));
        }
        else if (asked.HintsExhaustively && count.Tried > 0 && Exhaustive.Every(asked.Draw, Math.Min(count.Tried, Exhaustive.Most)) is { } every)
        {
            Printed.Out.WriteLine(Colour.Painted(Exhaustive.Hint(asked.Shown, count.Tried, every.Count)));
        }
    }

    /// <summary>A pass's <c>Classify</c> and <c>sizes</c> tables, when <c>PROPTASTIC_STATISTICS</c> asks and there is either.</summary>
    private void PrintStatistics(Count count)
    {
        if ((classified.Counts.Count == 0 && classified.Sizes.IsEmpty) || !Setting.Statistics.On())
        {
            return;
        }
        Printed.Out.WriteLine(Statistics.Passed(asked.Shown, count.Tried, count.Discarded));
        if (classified.Counts.Count > 0)
        {
            Printed.Out.WriteLine(Statistics.Table(classified.Counts, Math.Max(1, count.Tried)));
        }
        if (!classified.Sizes.IsEmpty)
        {
            Printed.Out.WriteLine(Statistics.Sizes(classified.Sizes.Rows(asked.Names)));
        }
    }

    /// <summary>The <c>sizes</c> table under a <c>Classify</c> one, a blank line before it; nothing where no sized value was drawn.</summary>
    private string SizesTable() =>
        classified.Sizes.IsEmpty ? "" : "\n\n" + Statistics.Sizes(classified.Sizes.Rows(asked.Names));

    /// <summary>
    /// How many tries a run of <paramref name="tries"/> makes over a corpus of
    /// <paramref name="entries"/>: in the <c>pr</c> profile every entry, then the tries; else the
    /// entries are among the tries, and with none asked for, every entry runs (decision 208).
    /// </summary>
    private static int Limit(int tries, int entries) =>
        !Settings.EntriesCounted() ? entries + tries
        : tries > 0 ? tries
        : entries;

    /// <summary>
    /// How many tries a run makes from <paramref name="inputs"/>: its entries and its runs to every
    /// state, or every value, where it runs them all; else as <see cref="Limit(int, int)"/> says.
    /// </summary>
    private static int Limit(Inputs inputs, int tries) =>
        inputs.States is { } states ? (int)Math.Min(int.MaxValue, inputs.Entries + states.Limit)
        : inputs.Every is { } every ? inputs.Entries + every.Count
        : Limit(tries, inputs.Entries);

    /// <summary>The budget ran out before the tries did: the run is judged on the tries it made, and says so (decision 131).</summary>
    private void RanOut(Count count, TimeSpan budget, StateSearch? states)
    {
        count.Budget = Durations.Said(budget);
        ranOut = true;
        if (states is not null)
        {
            Printed.Error.WriteLine(states.RanOut(asked.Shown, count.Budget));
            return;
        }
        var passed = count.Tried.ToString("N0", CultureInfo.InvariantCulture);
        Printed.Error.WriteLine($"proptastic: {asked.Shown} passed {passed} of {Counted(count.Limit, "try", "tries")} before its budget of {count.Budget} ran out");
    }

    /// <summary>
    /// Gives up once more tries were rejected than 10 for each of <paramref name="count"/>'s limit,
    /// naming what rejected the most: a filter, <c>Assume</c> or a test framework's assumption.
    /// </summary>
    private void GiveUpPast(Count count, Seed seed)
    {
        var discarded = count.Discarded;
        if (discarded > (long)count.Limit * DiscardsPerTry && discards.Most is ({ } by, var most))
        {
            var message = GaveUp(by, most, (count.Tried, discarded));
            Inconclusive(new Ending(Ending.GaveUp, [by], message), seed, (count.Tried, discarded));
            throw new PropertyFailedException(message);
        }
    }

    /// <summary>
    /// What a run that gave up says, as every edition says it: what rejected the most,
    /// <paramref name="by"/>, its share and count, <paramref name="most"/>, how few were checked,
    /// and how to build values that meet it, in the run's dialect.
    /// </summary>
    private string GaveUp(string by, int most, (int Checked, int Discarded) count)
    {
        var total = count.Checked + count.Discarded;
        var percent = (int)Math.Round(100.0 * most / total, MidpointRounding.AwayFromZero);
        var was = count.Checked == 1 ? "was" : "were";
        var example = Dialect.Current?.Combining ?? "ForAll(Domain(Integers(), Integers(), (a, b) => (Math.Min(a, b), Math.Max(a, b))))";
        return $"proptastic: {asked.Shown} gave up after {Counted(total, "try", "tries")}: {by} rejected {percent}% of them ({Grouped(most)}), "
            + $"so only {Grouped(count.Checked)} {was} checked.\n"
            + "Build values that meet it, in place of discarding the rest: combine domains so every value qualifies, as in\n"
            + "  " + example.Replace("\n", "\n  ", StringComparison.Ordinal);
    }

    /// <summary><c>1,024</c>: a count with its thousands grouped, as every edition groups them.</summary>
    private static string Grouped(int count) => count.ToString("N0", CultureInfo.InvariantCulture);
}
