using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Proptastic.Random;

namespace Proptastic;

/// <summary>A range's near end, as limbs, and how often the random draw lands on it.</summary>
internal sealed record Near(ulong[] Limbs, double Chance);

/// <summary>
/// Wide indices as their 64-bit limbs, the most significant first: how a source draws a number of
/// any width at random by the law a single choice follows (decision 87).
/// </summary>
internal static class WideIndices
{
    /// <summary>How often a whole number is one of its widths at random, besides its near end (decision 149).</summary>
    internal const double WidthChance = 1.0 / 16;

    /// <summary>The number's limbs, the most significant first: one for a number that fits 64 bits, else two.</summary>
    internal static ulong[] Limbs(UInt128 number) =>
        number >> 64 == 0 ? [(ulong)number] : [(ulong)(number >> 64), (ulong)number];

    /// <summary>The number written in <paramref name="count"/> limbs, one or two, the most significant first.</summary>
    internal static ulong[] Limbs(UInt128 number, int count) =>
        count == 1 ? [(ulong)number] : [(ulong)(number >> 64), (ulong)number];

    /// <summary>The number the limbs write, the most significant first.</summary>
    internal static UInt128 Number(IEnumerable<ulong> limbs) =>
        limbs.Aggregate(UInt128.Zero, (number, limb) => (number << 64) | limb);

    /// <summary>Whether <paramref name="first"/> comes before <paramref name="second"/>, limb by limb.</summary>
    internal static bool Precedes(IReadOnlyList<ulong> first, IReadOnlyList<ulong> second) =>
        Simplicity.InTurn(first, second) == Order.Before;

    /// <summary>
    /// A wide index at random, as many limbs as <paramref name="bound"/>: <paramref name="near"/>
    /// with its chance, and one of <paramref name="widths"/> one time in 16 besides; else the bound
    /// one time in 16, or uniform up to 3, 255 or the bound, each a third of the rest, as a single
    /// choice leans.
    /// </summary>
    internal static ulong[] AtRandom(ref SplitMix64 random, ulong[] bound, Near? near, IReadOnlyList<ulong[]> widths)
    {
        if (near is not null || widths.Count > 0)
        {
            var unit = random.Unit();
            if (near is not null && unit < near.Chance)
            {
                return near.Limbs;
            }
            var pastNear = unit - (near?.Chance ?? 0);
            if (widths.Count > 0 && pastNear < WidthChance)
            {
                return widths[(int)random.UpTo((ulong)(widths.Count - 1))];
            }
        }
        var bucket = random.Next() % 16;
        if (bucket == 0)
        {
            return bound;
        }
        ulong[][] most = [Small(3, bound), Small(255, bound), bound];
        return UpTo(ref random, most[(int)(bucket % 3)]);
    }

    /// <summary>The small number in as many limbs as <paramref name="bound"/>, or the bound where it's less.</summary>
    private static ulong[] Small(ulong number, ulong[] bound)
    {
        var limbs = new ulong[bound.Length];
        limbs[^1] = number;
        return Precedes(bound, limbs) ? bound : limbs;
    }

    /// <summary>
    /// Uniform in 0 to <paramref name="bound"/>, as many limbs as the bound. Below the first limb
    /// that isn't 0 the rest are drawn: one alone as a single choice is, several as fresh 64-bit
    /// values, the first cut to its limb's width, redrawn while they're past the bound.
    /// </summary>
    private static ulong[] UpTo(ref SplitMix64 random, ulong[] bound)
    {
        var zeros = Array.FindIndex(bound, limb => limb != 0);
        zeros = zeros < 0 ? bound.Length - 1 : zeros;
        var lead = bound[..zeros];
        var rest = bound[zeros..];
        if (rest.Length == 1)
        {
            return [.. lead, random.UpTo(rest[0])];
        }
        var mask = ulong.MaxValue >> BitOperations.LeadingZeroCount(rest[0]);
        var bits = Drawn(ref random, rest.Length, mask);
        while (Precedes(rest, bits))
        {
            bits = Drawn(ref random, rest.Length, mask);
        }
        return [.. lead, .. bits];
    }

    private static ulong[] Drawn(ref SplitMix64 random, int count, ulong mask)
    {
        var bits = new ulong[count];
        for (var place = 0; place < count; place++)
        {
            bits[place] = random.Next();
        }
        bits[0] &= mask;
        return bits;
    }
}
