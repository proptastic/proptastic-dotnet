using System;

namespace Proptastic;

/// <summary>
/// Probes for a failure only a few values cause. A binary search finds a choice's least failing
/// value only where every value above it fails too; where only a few fail, it stops at a failing
/// value whose neighbour below passes, and halving or stepping down can't cross the gap
/// (decision 182).
/// </summary>
internal sealed partial class Shrinker
{
    /// <summary>The most a choice is divided by.</summary>
    private const ulong MostDividedBy = 8;

    /// <summary>The least a choice is divided by: halving is lowering's.</summary>
    private const ulong LeastDividedBy = 3;

    /// <summary>How many of the lowest values scanning tries for a choice: 1 up to 63.</summary>
    private const ulong LowestScanned = 64;

    /// <summary>Tries each choice divided by 8 down to 3, the smallest result first, keeping the first that fails.</summary>
    private bool DivideEach()
    {
        var progress = false;
        for (var at = 0; at < Count; at++)
        {
            progress = DividedDown(at, Value(at)) || progress;
        }
        return progress;
    }

    private bool DividedDown(int at, ulong value)
    {
        for (var divisor = MostDividedBy; divisor >= LeastDividedBy; divisor--)
        {
            var lower = value / divisor;
            if (lower > 0 && AttemptAt(at, lower))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>Tries each choice at 1, 2, and up to 63, below it, keeping the first that fails.</summary>
    private bool ScanEachUp()
    {
        var progress = false;
        for (var at = 0; at < Count; at++)
        {
            progress = ScannedUp(at, Value(at)) || progress;
        }
        return progress;
    }

    private bool ScannedUp(int at, ulong value)
    {
        for (ulong lower = 1; lower < Math.Min(value, LowestScanned); lower++)
        {
            if (AttemptAt(at, lower))
            {
                return true;
            }
        }
        return false;
    }
}
