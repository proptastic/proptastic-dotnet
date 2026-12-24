namespace Proptastic.Random;

/// <summary>
/// Java's <c>SplittableRandom</c>, draw for draw: the stream <c>Target</c>'s climb takes its
/// changes from, so a seed climbs alike in every edition (decision 177, E38). Its longs are
/// <see cref="SplitMix64"/>'s; its ints, bounds, booleans and doubles are Java's own.
/// </summary>
internal sealed class Splittable(ulong seed)
{
    private ulong state = seed;

    private ulong NextSeed() => state = unchecked(state + SplitMix64.Gamma);

    /// <summary>The next 64 bits, as Java's <c>nextLong()</c>.</summary>
    internal ulong NextLong() => Streams.Mixed(NextSeed());

    /// <summary>The next 32 bits, as Java's <c>nextInt()</c>.</summary>
    internal int NextInt()
    {
        var bits = NextSeed();
        bits = unchecked((bits ^ (bits >> 33)) * 0x62A9_D9ED_7997_05F5);
        return (int)(unchecked((bits ^ (bits >> 28)) * 0xCB24_D0A5_C88C_35B3) >> 32);
    }

    /// <summary>From 0 up to <paramref name="bound"/>, not including it, as Java's <c>nextInt(bound)</c>.</summary>
    internal int Below(int bound)
    {
        var most = bound - 1;
        var bits = NextInt();
        if ((bound & most) == 0)
        {
            return bits & most;
        }
        var unsigned = (int)((uint)bits >> 1);
        while (true)
        {
            var remainder = unsigned % bound;
            if (unchecked(unsigned + most - remainder) >= 0)
            {
                return remainder;
            }
            unsigned = (int)((uint)NextInt() >> 1);
        }
    }

    /// <summary>From 0 up to <paramref name="bound"/>, not including it, as Java's <c>nextLong(bound)</c>.</summary>
    internal long LongBelow(long bound)
    {
        var most = bound - 1;
        var bits = (long)NextLong();
        if ((bound & most) == 0)
        {
            return bits & most;
        }
        var unsigned = (long)((ulong)bits >> 1);
        while (true)
        {
            var remainder = unsigned % bound;
            if (unchecked(unsigned + most - remainder) >= 0)
            {
                return remainder;
            }
            unsigned = (long)(NextLong() >> 1);
        }
    }

    /// <summary>As Java's <c>nextBoolean()</c>: whether the next int is negative.</summary>
    internal bool NextBoolean() => NextInt() < 0;

    /// <summary>From 1 to 16, as Java's <c>nextInt(1, 17)</c>.</summary>
    internal long OneToSixteen() => (NextInt() & 15) + 1;

    /// <summary>From 0 up to 1, the top 53 bits of the next long, as Java's <c>nextDouble()</c>.</summary>
    internal double NextDouble() => (NextLong() >> 11) * (1.0 / (1UL << 53));
}
