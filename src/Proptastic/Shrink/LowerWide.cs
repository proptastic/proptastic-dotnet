using System.Linq;

namespace Proptastic;

/// <summary>
/// Lowering a wide value as one number: a run of full 64-bit choices, the most significant first,
/// where lowering one choice alone can't borrow from the one before, so <c>[1, 0]</c> reaches
/// <c>[0, 2]</c>.
/// </summary>
internal sealed partial class Shrinker
{
    /// <summary>Each run of two or more full 64-bit choices lowered as one number: by halving, then by stepping down a few.</summary>
    private bool LowerWideEach()
    {
        var progress = false;
        for (var at = 0; at < Count; at++)
        {
            if (FullRun(at) is { } length)
            {
                progress = LowerWide(at, length) || progress;
            }
        }
        return progress;
    }

    /// <summary>How many full 64-bit choices there are in a row from <paramref name="at"/>, where there are two or more.</summary>
    private int? FullRun(int at)
    {
        if (BoundAt(at) != ulong.MaxValue || at + 1 >= Count || BoundAt(at + 1) != ulong.MaxValue)
        {
            return null;
        }
        var length = 2;
        while (at + length < Count && BoundAt(at + length) == ulong.MaxValue)
        {
            length++;
        }
        return length;
    }

    /// <summary>
    /// The choices from <paramref name="at"/> lowered as one number (decision 215): to 0, else by
    /// binary search, then by binary search among the numbers of the least failing one's parity,
    /// then by stepping down a few; where a step fails, all again from the first search.
    /// </summary>
    private bool LowerWide(int at, int length)
    {
        ulong[] value = [.. Current.Choices[at..(at + length)].Select(choice => choice.Value)];
        var zero = new ulong[length];
        if (value.All(limb => limb == 0))
        {
            return false;
        }
        if (AttemptWide(at, zero))
        {
            return true;
        }
        var high = AmongParity(at, Halved(at, zero, value));
        while (SteppedDown(at, high) is { } lower)
        {
            high = AmongParity(at, Halved(at, zero, lower));
        }
        return WideIndices.Precedes(high, value);
    }

    /// <summary>The least failing number a binary search finds from <paramref name="low"/>, which passes, to <paramref name="high"/>, which fails.</summary>
    private ulong[] Halved(int at, ulong[] low, ulong[] high)
    {
        while (MoreThanOneApart(low, high))
        {
            var mid = Midpoint(low, high);
            if (AttemptWide(at, mid))
            {
                high = mid;
            }
            else
            {
                low = mid;
            }
        }
        return high;
    }

    /// <summary>
    /// The least failing number a binary search finds among those of <paramref name="high"/>'s
    /// parity, 2k + p, by k: where the sign or a pair alternates with each index, the search over
    /// every number lands on one that passes each time it halves. 1 is tried first where p is 1;
    /// 0, where it's 0, was tried already.
    /// </summary>
    private ulong[] AmongParity(int at, ulong[] high)
    {
        var parity = high[^1] & 1;
        var least = Doubled(new ulong[high.Length], parity);
        if (parity == 1 && WideIndices.Precedes(least, high) && AttemptWide(at, least))
        {
            return least;
        }
        var (low, upper) = (new ulong[high.Length], Halving(high));
        while (MoreThanOneApart(low, upper))
        {
            var mid = Midpoint(low, upper);
            if (AttemptWide(at, Doubled(mid, parity)))
            {
                upper = mid;
            }
            else
            {
                low = mid;
            }
        }
        return Doubled(upper, parity);
    }

    /// <summary>The first of 1 up to <see cref="StepsDown"/> below <paramref name="high"/> that still fails; null where none does.</summary>
    private ulong[]? SteppedDown(int at, ulong[] high)
    {
        for (ulong step = 1; step <= StepsDown; step++)
        {
            if (Less(high, step) is { } lower && AttemptWide(at, lower))
            {
                return lower;
            }
        }
        return null;
    }

    /// <summary><paramref name="number"/> halved, rounded down: its k, as 2k + p.</summary>
    private static ulong[] Halving(ulong[] number)
    {
        var half = new ulong[number.Length];
        ulong above = 0;
        for (var place = 0; place < number.Length; place++)
        {
            half[place] = (above << 63) | (number[place] >> 1);
            above = number[place] & 1;
        }
        return half;
    }

    /// <summary>2 <paramref name="half"/> + <paramref name="parity"/>, which fits, as <paramref name="half"/> is a halving.</summary>
    private static ulong[] Doubled(ulong[] half, ulong parity)
    {
        var number = new ulong[half.Length];
        var below = parity;
        for (var place = half.Length - 1; place >= 0; place--)
        {
            number[place] = (half[place] << 1) | below;
            below = half[place] >> 63;
        }
        return number;
    }

    /// <summary>The best with the choices from <paramref name="at"/> written as <paramref name="limbs"/>, if they're all still in it.</summary>
    private bool AttemptWide(int at, ulong[] limbs) =>
        AttemptValues([.. limbs.Select((limb, place) => (at + place, limb))]);

    /// <summary>Whether <paramref name="high"/> is more than one above <paramref name="low"/>.</summary>
    private static bool MoreThanOneApart(ulong[] low, ulong[] high) =>
        Less(high, 1) is { } below && WideIndices.Precedes(low, below);

    /// <summary>Halfway from <paramref name="low"/> to <paramref name="high"/>, rounded down.</summary>
    private static ulong[] Midpoint(ulong[] low, ulong[] high)
    {
        var sum = new ulong[low.Length];
        ulong carry = 0;
        for (var place = low.Length - 1; place >= 0; place--)
        {
            var partial = low[place] + high[place];
            var first = partial < low[place];
            var total = partial + carry;
            var second = total < partial;
            sum[place] = total;
            carry = first || second ? 1UL : 0UL;
        }
        var above = carry;
        for (var place = 0; place < sum.Length; place++)
        {
            var limb = sum[place];
            sum[place] = (above << 63) | (limb >> 1);
            above = limb & 1;
        }
        return sum;
    }

    /// <summary>The number less <paramref name="small"/>, if that isn't below 0.</summary>
    private static ulong[]? Less(ulong[] number, ulong small)
    {
        ulong[] difference = [.. number];
        var borrow = small;
        for (var place = difference.Length - 1; place >= 0; place--)
        {
            var under = difference[place] < borrow;
            difference[place] -= borrow;
            borrow = under ? 1UL : 0UL;
        }
        return borrow == 0 ? difference : null;
    }
}
