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
    /// The choices from <paramref name="at"/> lowered as one number: to 0, else by binary search,
    /// then by stepping down a few at a time from the least failing value it found.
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
        var (low, high) = (zero, value);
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
        ulong step = 1;
        while (step <= StepsDown)
        {
            if (Less(high, step) is { } lower && AttemptWide(at, lower))
            {
                high = lower;
                step = 1;
            }
            else
            {
                step++;
            }
        }
        return WideIndices.Precedes(high, value);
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
