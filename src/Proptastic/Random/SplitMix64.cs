using System;

namespace Proptastic.Random;

/// <summary>
/// SplitMix64: each value the next of a 64-bit counter's walk, its bits spread by
/// <see cref="Streams.Mixed"/>. What a try's random choices come from, as in proptastic-rs and
/// proptastic-swift.
/// </summary>
internal struct SplitMix64
{
    /// <summary>The step each draw adds to the state: the golden ratio's 64 bits.</summary>
    internal const ulong Gamma = 0x9E37_79B9_7F4A_7C15;

    private ulong state;

    /// <summary>The walk from <paramref name="seed"/>: the same seed walks the same way.</summary>
    internal SplitMix64(ulong seed)
    {
        state = seed;
    }

    /// <summary>The next 64 random bits.</summary>
    internal ulong Next()
    {
        state = unchecked(state + Gamma);
        return Streams.Mixed(state);
    }

    /// <summary>
    /// Uniform in 0 to <paramref name="bound"/>, without the bias a remainder would give the small
    /// values: Lemire's method, the high half of a 128-bit product, redrawn in the sliver that
    /// would make some values one more likely than the rest.
    /// </summary>
    internal ulong UpTo(ulong bound)
    {
        if (bound == ulong.MaxValue)
        {
            return Next();
        }
        var span = bound + 1;
        var floor = unchecked(0 - span) % span;
        var high = Math.BigMul(Next(), span, out var low);
        while (low < floor)
        {
            high = Math.BigMul(Next(), span, out low);
        }
        return high;
    }

    /// <summary>A number from 0 up to 1, not including it: the top 53 bits of the next value.</summary>
    internal double Unit() => (Next() >> 11) * (1.0 / (1UL << 53));
}
