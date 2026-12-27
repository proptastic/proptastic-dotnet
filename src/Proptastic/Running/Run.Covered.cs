using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Proptastic.Report;

namespace Proptastic.Running;

/// <summary>A run's <c>Require</c> shares: asked for inside the check, judged after the tries (decisions 45 and 107).</summary>
internal sealed partial class Run
{
    /// <summary>Each label <see cref="Properties.Require"/> asked a share for over the run, and the percent.</summary>
    private readonly OrderedDictionary<string, double> required = new();

    /// <summary>The shares <paramref name="trying"/> asked for, kept; one label asked at two shares is refused.</summary>
    private void Require(Trying trying)
    {
        foreach (var (label, percent) in trying.Required)
        {
            if (!required.TryAdd(label, percent) && required[label] != percent)
            {
                var before = Floating.RoundTrip(required[label]);
                throw new ArgumentException(
                    $"Require asked for \"{label}\" at {before}% and at {Floating.RoundTrip(percent)}%: one share for each label");
            }
        }
    }

    /// <summary>
    /// Whether each label <c>Require</c> asked for came up often enough: more tries while that's
    /// unsure, doubling up to 64 times those asked; a failure once a label is surely too rare; and
    /// the labels still unsure at the cap, incomplete, said on the pass or failing it.
    /// </summary>
    private IReadOnlyList<Unsure> Covered(Count count, int tries, Trial trial)
    {
        if (required.Count == 0)
        {
            return [];
        }
        var certainty = Settings.Certainty();
        var judge = new Coverage(required, certainty, exact: trial.Inputs.Every is not null || trial.Inputs.States is not null);
        var most = count.Limit * Coverage.More;
        var verdict = judge.Look(classified.Counts, count.Tried);
        while (verdict.Unsure.Count > 0 && verdict.TooRare.Count == 0 && count.Limit < most && tries > 0 && count.Budget is null)
        {
            count.Limit = Math.Min(most, count.Limit * 2);
            TryUpToLimit(count, trial);
            verdict = judge.Look(classified.Counts, count.Tried);
        }
        if (verdict.TooRare.Count > 0)
        {
            throw TooRareFailure(verdict.TooRare, count, trial.Seed);
        }
        if (verdict.Unsure.Count > 0)
        {
            Incomplete(verdict.Unsure, count, certainty, trial.Seed);
        }
        return verdict.Unsure;
    }

    /// <summary>The failure for <paramref name="labels"/>, surely too rare, told as the run's inconclusive event.</summary>
    private PropertyFailedException TooRareFailure(IReadOnlyList<string> labels, Count count, Seed seed)
    {
        var message = TooRare(labels, count.Tried, seed);
        Inconclusive(new Ending(Ending.Coverage, labels, message), seed, (count.Tried, count.Discarded));
        return new PropertyFailedException(message);
    }

    /// <summary>The failure for labels surely too rare: a fact for each, the rerun line, how to draw it more often, then the table.</summary>
    private string TooRare(IReadOnlyList<string> labels, int ran, Seed seed)
    {
        var facts = labels.Select(label =>
            new Fact("too rare", Coverage.Told(label, classified.Counts.GetValueOrDefault(label), ran, required[label]))).ToList();
        facts.AddRange(RerunFact(seed));
        var header = $"{asked.Shown} covered too little in {ran.ToString("N0", CultureInfo.InvariantCulture)} tries (seed {seed})";
        return Block.Of(header, facts, [Coverage.Hint], Settings.Width()) + "\n\n" + Statistics.Table(classified.Counts, Math.Max(1, ran)) + SizesTable();
    }

    /// <summary>Labels still unsure at the cap: printed under a pass, or, with <c>PROPTASTIC_INCOMPLETE=fail</c>, the property's failure with the table.</summary>
    private void Incomplete(IReadOnlyList<Unsure> labels, Count count, double certainty, Seed seed)
    {
        var fails = Settings.IncompleteFails();
        var facts = Coverage.Incomplete(labels, certainty).Concat(RerunFact(seed)).ToList();
        var how = fails ? "failed: its coverage is" : "passed, but its coverage is";
        var header = $"{asked.Shown} {how} incomplete after {count.Tried.ToString("N0", CultureInfo.InvariantCulture)} tries (seed {seed})";
        var block = Block.Of(header, facts, fails ? [Coverage.Settle] : [Coverage.Settle, Coverage.ToFail], Settings.Width());
        if (fails)
        {
            var message = block + "\n\n" + Statistics.Table(classified.Counts, count.Tried) + SizesTable();
            Inconclusive(new Ending(Ending.Coverage, [.. labels.Select(label => label.Label)], message), seed, (count.Tried, count.Discarded));
            throw new PropertyFailedException(message);
        }
        Printed.Out.WriteLine(Colour.Painted(block));
    }

    /// <summary>The <c>rerun</c> fact for <paramref name="seed"/>, where there's a line for it.</summary>
    private IEnumerable<Fact> RerunFact(Seed seed) =>
        asked.Seed is null && Rerun.Line(asked.Identity, seed, Hosts.Of(asked.Tests)) is { } line ? [new Fact("rerun", line)] : [];
}
