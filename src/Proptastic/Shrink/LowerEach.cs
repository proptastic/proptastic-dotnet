using System;

namespace Proptastic;

/// <summary>
/// Lowering choices: each alone, two equal ones together, and two nearby ones swapped. A pass needs
/// no check of the budget of its own: once it's spent, an attempt runs nothing.
/// </summary>
internal sealed partial class Shrinker
{
    /// <summary>How far apart two choices may be for <see cref="SwapCloser"/> to swap them.</summary>
    private const int Nearby = 8;

    /// <summary>Lowers each choice: to 0, else to the least failing value a binary search finds, then by halving it again while that still fails.</summary>
    private bool LowerEach()
    {
        var progress = false;
        for (var at = 0; at < Count; at++)
        {
            var value = Value(at);
            if (value > 0)
            {
                progress = Lower(at, value) || progress;
            }
        }
        return progress;
    }

    /// <summary>
    /// The choice at <paramref name="at"/> lowered: to 0, else by binary search, then halved again
    /// and again while each half still fails, as a failure that comes and goes between 0 and the
    /// choice stops a binary search at the first pass in its path.
    /// </summary>
    private bool Lower(int at, ulong start)
    {
        if (AttemptAt(at, 0))
        {
            return true;
        }
        var progress = Halve(start, mid => AttemptAt(at, mid));
        while (at < Count && LoweredByHalves(at, Value(at)))
        {
            progress = true;
            HalveAt(at);
        }
        return progress;
    }

    /// <summary>
    /// Between 0, which passes, and <paramref name="value"/>, which fails: halves the gap until it
    /// finds the least value <paramref name="fails"/> says still fails.
    /// </summary>
    internal static bool Halve(ulong value, Func<ulong, bool> fails)
    {
        var progress = false;
        var (low, high) = (0UL, value);
        while (high - low > 1)
        {
            var mid = low + (high - low) / 2;
            if (fails(mid))
            {
                high = mid;
                progress = true;
            }
            else
            {
                low = mid;
            }
        }
        return progress;
    }

    /// <summary>Whether the choice at <paramref name="at"/> still fails halved, or halved again, before it's 0.</summary>
    private bool LoweredByHalves(int at, ulong value)
    {
        for (var lower = value >> 1; lower > 0; lower >>= 1)
        {
            if (AttemptAt(at, lower))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>Halves the choice at <paramref name="at"/> toward 0, if it's still there.</summary>
    private void HalveAt(int at)
    {
        if (at < Count)
        {
            Halve(Value(at), mid => AttemptAt(at, mid));
        }
    }

    /// <summary>
    /// Steps each choice down a few at a time, then halves again from one that fails, and tries
    /// again from there: a binary search reads a value its draw rejected as a pass.
    /// </summary>
    private bool StepEachDown()
    {
        var progress = false;
        var at = 0;
        while (at < Count)
        {
            if (LoweredBySteps(at, Value(at)))
            {
                progress = true;
                HalveAt(at);
            }
            else
            {
                at++;
            }
        }
        return progress;
    }

    /// <summary>Whether the choice at <paramref name="at"/> still fails a step or a few below.</summary>
    private bool LoweredBySteps(int at, ulong value)
    {
        for (ulong step = 1; step <= Math.Min(StepsDown, value); step++)
        {
            if (AttemptAt(at, value - step))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Lowers two equal choices of one bound at once: alone, either change can make <c>[x, x]</c>
    /// pass. Each pair in turn, the first's every later choice before the next first.
    /// </summary>
    private bool LowerTogether()
    {
        var progress = false;
        var (first, second) = (0, 1);
        while (second < Count)
        {
            progress = LowerPair(first, second) || progress;
            (first, second) = second + 1 < Count ? (first, second + 1) : (first + 1, first + 2);
        }
        return progress;
    }

    /// <summary>The choices at <paramref name="first"/> and <paramref name="second"/>, if they're equal, above 0 and of one bound, lowered together.</summary>
    private bool LowerPair(int first, int second)
    {
        var value = Value(first);
        if (value == 0 || Value(second) != value || BoundAt(second) != BoundAt(first))
        {
            return false;
        }
        bool Pair(ulong lowered) => AttemptValues((first, lowered), (second, lowered));
        return Pair(0) || Halve(value, Pair);
    }

    /// <summary>
    /// Swaps each two choices of one bound up to 8 apart when the later is lower: no lowering of
    /// one choice takes <c>[1, 0]</c> to <c>[0, 1]</c>.
    /// </summary>
    private bool SwapCloser()
    {
        var progress = false;
        var (first, second) = (0, 1);
        while (second < Count)
        {
            progress = Swap(first, second) || progress;
            var next = second + 1;
            var near = next < Count && next - first <= Nearby;
            (first, second) = near ? (first, next) : (first + 1, first + 2);
        }
        return progress;
    }

    /// <summary>The choices at <paramref name="first"/> and <paramref name="second"/> swapped, if they're of one bound and the later is lower.</summary>
    private bool Swap(int first, int second)
    {
        var (low, high) = (Value(second), Value(first));
        return BoundAt(first) == BoundAt(second) && high > low && AttemptValues((first, low), (second, high));
    }
}
