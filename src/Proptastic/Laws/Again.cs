using System;
using System.Collections.Generic;
using System.Numerics;

namespace Proptastic;

/// <summary>
/// One of a law's three draws, <c>a</c>, <c>b</c> or <c>c</c>: drawn from its domain; or, one try
/// in 4, drawn again from what the draw before it took, a separate value equal to it if its type's
/// <c>Equals</c> is any good; or, one try in 4, drawn near it. Some laws break only on equal values
/// that aren't the same object, and others on nearly equal ones, which two independent draws
/// seldom give (decisions 150, 151 and 171).
/// </summary>
/// <remarks>
/// A near draw takes a hint. Half the time, by the hint's bit 61, the value before is replayed
/// with the hint, and the first leaf domain that has a neighbour of its own takes it: a string with
/// one letter's case swapped, the next double along. Otherwise, or where no leaf takes it, one of
/// the value before's choices, picked at random, moves up or down by a power of two no wider than
/// its bound. Shrinking lowers the flags to draw the value on its own again, and a near draw's
/// choices toward the smallest move.
/// </remarks>
internal sealed class Again<T>(Domain<T> domain, Again<T>? before) : Domain<T>
{
    /// <summary>How often a draw is drawn again from the one before's choices.</summary>
    internal const double Same = 1.0 / 4;

    /// <summary>How often a draw is drawn near the one before, of all tries.</summary>
    internal const double Near = 1.0 / 4;

    /// <summary>The hint's bound, 2^63 - 1: which neighbour a leaf draws, and, by bit 61, whether a leaf is asked for one.</summary>
    internal const ulong HintBound = long.MaxValue;

    /// <summary>The hint's bit that, clear, asks the domain for a neighbour of its own.</summary>
    private const int Ask = 61;

    /// <summary>The widest step a nudge takes: 2 to this power.</summary>
    private const int Widest = 62;

    internal override string? Refusal => domain.Refusal;

    internal override string Shape => before is null ? domain.Shape : $"again({domain.Shape})";

    /// <summary>The domain's own plain choices, after two unset flags where there's a draw before: drawn on its own.</summary>
    internal override IReadOnlyList<ulong>? PlainChoices(T value) =>
        domain.PlainChoices(value) is not { } own || before is null ? domain.PlainChoices(value) : [0, 0, .. own];

    public override T Draw(Source source)
    {
        if (before is not null && source.Flag(Same))
        {
            // the draw before drew first in this try, so its choices are remembered
            var from = source.Remembered(before)!;
            source.Remember(this, from);
            return Source.Again(domain, from);
        }
        if (before is not null && source.Flag(Near / (1 - Same)))
        {
            // the draw before drew first in this try, so its choices are remembered
            return Nearby(source, source.Remembered(before)!);
        }
        var mark = source.Mark;
        var value = source.Draw(domain);
        source.Remember(this, new Drawn(source.Since(mark), []));
        return value;
    }

    /// <summary>A value near the one <paramref name="from"/> draws: the domain's own neighbour, or a choice moved.</summary>
    private T Nearby(Source source, Drawn from)
    {
        var hint = source.Even(HintBound);
        if (((hint >> Ask) & 1) == 0)
        {
            var asked = from.Hinted(hint);
            var replay = Source.Hinted(asked);
            var value = replay.Draw(domain);
            if (replay.TookEveryHint)
            {
                source.Remember(this, asked);
                return value;
            }
        }
        var nudged = Nudged(source, from);
        source.Remember(this, nudged);
        return Source.Again(domain, nudged);
    }

    /// <summary>
    /// <paramref name="from"/> with one of its choices, picked at random, moved up or down by
    /// 2^k, k no more than the bound is wide: held within the bound and 0. None are drawn where
    /// there are no choices to move.
    /// </summary>
    internal static Drawn Nudged(Source source, Drawn from)
    {
        var count = from.Choices.Length;
        if (count == 0)
        {
            return from;
        }
        var at = (int)source.Even((ulong)count - 1);
        var up = source.Flag(0.5);
        var (value, bound) = from.Choices[at];
        var width = Math.Min(Math.Max(63 - BitOperations.LeadingZeroCount(bound), 0), Widest);
        var step = 1UL << (int)source.Even((ulong)width);
        return from.Moved(at, up ? (bound - value < step ? bound : value + step) : (value < step ? 0 : value - step));
    }
}
