using Proptastic.Choices;

namespace Proptastic;

/// <summary>Deleting and zeroing: runs of choices, then draws' spans too long to go as a run.</summary>
internal sealed partial class Shrinker
{
    /// <summary>Deletes each run of choices, of each length from the longest to 1.</summary>
    private bool DeleteRuns()
    {
        var progress = false;
        for (var length = LongestRun; length >= 1; length--)
        {
            progress = DeleteRuns(length) || progress;
        }
        return progress;
    }

    /// <summary>Deletes each run of <paramref name="length"/> choices, trying the same place again after one goes.</summary>
    private bool DeleteRuns(int length)
    {
        var progress = false;
        var at = 0;
        while (at + length <= Count)
        {
            if (Attempt(ChoiceLists.Without(Current.Choices, at, length)))
            {
                progress = true;
            }
            else
            {
                at++;
            }
        }
        return progress;
    }

    /// <summary>Deletes each draw's span longer than the longest run, outermost first: a record of more than 8 choices goes in one deletion.</summary>
    private bool DeleteLongSpans()
    {
        var progress = false;
        var span = 0;
        while (span < Current.Spans.Count)
        {
            var (from, length) = (Current.Spans.From(span), Current.Spans.Length(span));
            // The spans are the candidate's once one goes: the one at this place is the next to try.
            if (length > LongestRun && from + length <= Count && Attempt(ChoiceLists.Without(Current.Choices, from, length)))
            {
                progress = true;
            }
            else
            {
                span++;
            }
        }
        return progress;
    }

    /// <summary>Sets each run of choices to 0, of each length from the longest to 1, where any isn't.</summary>
    private bool ZeroRuns()
    {
        var progress = false;
        for (var length = LongestRun; length >= 1; length--)
        {
            for (var at = 0; at + length <= Count; at++)
            {
                progress = AttemptZero(at, at + length) || progress;
            }
        }
        return progress;
    }

    /// <summary>Sets each draw's span longer than the longest run to 0, outermost first.</summary>
    private bool ZeroLongSpans()
    {
        var progress = false;
        for (var span = 0; span < Current.Spans.Count; span++)
        {
            var from = Current.Spans.From(span);
            var to = System.Math.Min(Current.Spans.To(span), Count);
            if (to - from > LongestRun)
            {
                progress = AttemptZero(from, to) || progress;
            }
        }
        return progress;
    }

    /// <summary>The best with the choices from <paramref name="from"/> up to <paramref name="to"/> set to 0, unless they all are.</summary>
    private bool AttemptZero(int from, int to)
    {
        var zero = true;
        for (var at = from; at < to; at++)
        {
            zero = zero && Current.Choices[at].Value == 0;
        }
        if (zero)
        {
            return false;
        }
        Choice[] candidate = [.. Current.Choices];
        for (var at = from; at < to; at++)
        {
            candidate[at] = candidate[at] with { Value = 0 };
        }
        return Attempt(candidate);
    }

    /// <summary>
    /// Swaps each character past printable ASCII for two <c>a</c>s, a string's flag and character,
    /// or for one where a string's least length draws no flag: <c>s.Length &gt; 5</c> fails on
    /// <c>"aa𐀀𐀀"</c>, as a character past the Basic Multilingual Plane is two of C#'s chars, and
    /// <c>"aaaaaa"</c> is simpler, though longer (decision 43, Java's pass).
    /// </summary>
    private bool SwapForAs()
    {
        var progress = false;
        for (var at = 0; at < Count && !Spent; at++)
        {
            if (Simplicity.IsUnusual(Current.Choices[at]))
            {
                progress = (AttemptInserting(at, new Choice(1, 1), new Choice(0, StringOrder.Bound))
                    || AttemptInserting(at, new Choice(0, StringOrder.Bound))) || progress;
            }
        }
        return progress;
    }

    /// <summary>The choice at <paramref name="at"/> made <c>a</c>, with <paramref name="inserted"/> after it.</summary>
    private bool AttemptInserting(int at, params Choice[] inserted)
    {
        Choice[] candidate = [.. Current.Choices[..(at + 1)], .. inserted, .. Current.Choices[(at + 1)..]];
        candidate[at] = candidate[at] with { Value = 0 };
        return Attempt(candidate);
    }
}
