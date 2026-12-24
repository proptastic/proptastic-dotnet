using System;
using System.Collections.Generic;
using Proptastic.Choices;

namespace Proptastic;

/// <summary>
/// A candidate with the attempts ahead of a lowered choice a filter drew: the lowered attempt, from
/// <c>From</c> up to <c>End</c>, then <c>Copies</c> more of it, the lowered choice at <c>At</c> one
/// higher in each. A filter that rejects the lowered value draws its next attempt from the choices
/// after it, so one run finds the least value at or above it the filter keeps (decision 183).
/// </summary>
internal sealed record Ahead(Choice[] Choices, int At, int From, int End, int Copies)
{
    /// <summary>How many values above a lowered choice the attempts ahead try: a filter draws 100 times before it gives up.</summary>
    private const int AttemptsAhead = 99;

    /// <summary>The lowered value, the first attempt's.</summary>
    internal ulong Lowered => Choices[At].Value;

    /// <summary>How many choices each attempt holds.</summary>
    private int Length => End - From;

    /// <summary>
    /// The best's choices with the one at <paramref name="at"/>, which the filter's attempt
    /// <paramref name="attempt"/> holds, lowered to <paramref name="value"/>, and that attempt drawn
    /// again after it, the choice one higher each time, up to 99 times and below the best's.
    /// </summary>
    internal static Ahead Of(Typed best, int attempt, int at, ulong value)
    {
        var from = best.Spans.From(attempt);
        var end = Math.Min(best.Spans.To(attempt), best.Choices.Length);
        Choice[] choices = [.. best.Choices];
        choices[at] = choices[at] with { Value = value };
        var lowered = choices[from..end];
        var copies = CopiesOf(value, best.Choices[at].Value);
        var ahead = new List<Choice>();
        for (var copy = 0; copy < copies; copy++)
        {
            Choice[] again = [.. lowered];
            again[at - from] = again[at - from] with { Value = value + (ulong)copy + 1 };
            ahead.AddRange(again);
        }
        return new Ahead([.. choices[..end], .. ahead, .. choices[end..]], at, from, end, copies);
    }

    /// <summary>
    /// Which attempt the filter kept, as <paramref name="drawn"/> says: 0 for the lowered one,
    /// n for the nth ahead, and null for none of them.
    /// </summary>
    internal int? Kept(Typed drawn)
    {
        var spans = drawn.Spans;
        if (spans.Innermost(At, Label.Attempt) is not { } attempt)
        {
            return null;
        }
        // The lowered attempt's own place is -length, so it's the 0th.
        var place = spans.From(LastAttempt(spans, attempt)) - End;
        if (place % Length != 0 || place / Length >= Copies)
        {
            return null;
        }
        return place / Length + 1;
    }

    /// <summary>Whether <paramref name="drawn"/> drew past the kept attempt, reading those after it as its own.</summary>
    internal bool ReadPast(Typed drawn, int kept) => drawn.Choices.Length > End + kept * Length;

    private static int CopiesOf(ulong value, ulong below)
    {
        var copies = 0;
        while (copies < AttemptsAhead && value + (ulong)copies + 1 < below)
        {
            copies++;
        }
        return copies;
    }

    /// <summary>The last attempt the filter that drew <paramref name="attempt"/> drew: the one it kept, if any.</summary>
    private static int LastAttempt(Spans spans, int attempt)
    {
        var parent = spans.Parent(attempt);
        var last = attempt;
        for (var span = attempt + 1; span < spans.Count; span++)
        {
            if (spans.Parent(span) == parent && spans.LabelOf(span) == Label.Attempt)
            {
                last = span;
            }
        }
        return last;
    }
}

/// <summary>
/// Lowering what a filter drew. A value a filter rejects reads as a pass to the other passes, as
/// the filter draws its next attempt from the choices after the candidate, all 0 (decision 183).
/// </summary>
internal sealed partial class Shrinker
{
    /// <summary>Lowers each choice a filter's attempt holds by a binary search whose every candidate carries the attempts ahead.</summary>
    private bool LowerFilteredEach()
    {
        var progress = false;
        for (var at = 0; at < Count; at++)
        {
            if (Current.Spans.Innermost(at, Label.Attempt) is { } attempt)
            {
                // The choices up to it stay as they are, so the same attempt holds it in every best.
                var place = at;
                progress = Halve(Value(at), mid => TryAhead(attempt, place, mid)) || progress;
            }
        }
        return progress;
    }

    /// <summary>
    /// Runs the choice at <paramref name="at"/> lowered to <paramref name="value"/>, with the
    /// filter's attempt drawn again after it at each value above. That run finds the least value
    /// at or above it the filter keeps, which is then tried alone in the lowered one's place,
    /// unless the run passed with nothing drawn past the attempt that kept it.
    /// </summary>
    private bool TryAhead(int attempt, int at, ulong value)
    {
        var ahead = Ahead.Of(Current, attempt, at, value);
        if (RunCandidate(ahead.Choices) is not { } outcome)
        {
            return false;
        }
        // Taken, or a pass by a test that doesn't say what it drew.
        if (outcome.Taken || outcome.Ran.Drawn is not { } drawn)
        {
            return outcome.Taken;
        }
        if (ahead.Kept(drawn) is not { } kept || !(outcome.Ran.Failed || ahead.ReadPast(drawn, kept)))
        {
            return false;
        }
        return AttemptAt(at, ahead.Lowered + (ulong)kept);
    }
}
