using System;
using System.Collections.Generic;
using System.Linq;

namespace Proptastic;

/// <summary>
/// Whole numbers in a range from one index, each number by its key, an unsigned image of it that
/// keeps its order: index 0 is the number nearest 0, then they go outwards, the positive one before
/// the negative, 0, 1, -1, 2, -2…, until the nearer end, then on to the farther. So lowering the
/// index simplifies the number, which is all shrinking needs (Java's <c>Whole</c>). An index fits a
/// 64-bit choice for a range of up to 2^64 numbers, and past it takes two.
/// </summary>
internal sealed record Whole
{
    /// <summary>How often a range's near end is drawn at random: as often as any choice is its largest.</summary>
    internal const double NearEndChance = 1.0 / 16;

    /// <summary>A signed type's 0, as its key: the top bit, so the least is key 0.</summary>
    internal static readonly UInt128 SignBit = UInt128.One << 127;

    /// <summary>
    /// The widths where narrowing, overflow and doubles break, in the contract's order (decision 149).
    /// </summary>
    internal static readonly Int128[] WidthEdges =
    [
        127, 128, -128, -129, 255, 256, 32_767, 32_768, -32_768, -32_769, 65_535, 65_536,
        2_147_483_647, 2_147_483_648, -2_147_483_648, -2_147_483_649, 4_294_967_295, 4_294_967_296,
        9_007_199_254_740_991, -9_007_199_254_740_991, 9_007_199_254_740_992, -9_007_199_254_740_992,
        9_007_199_254_740_993, -9_007_199_254_740_993,
    ];

    private UInt128 Origin { get; }
    private UInt128 NearDistance { get; }
    private UInt128 Span { get; }
    private bool Upper { get; }
    private bool Signed { get; }

    /// <summary>The indices of the numbers left out, in order: a draw's index steps over each (decision 92).</summary>
    private UInt128[] Skipped { get; init; } = [];

    /// <summary>Whether the random draw leans to the widths in range (decision 149).</summary>
    private bool LeansToWidths { get; init; }

    /// <summary>What the random draw leans to, worked out once: for these numbers alone, so a copy that changes them starts its own.</summary>
    private Leaning Leans { get; init; } = new();

    /// <summary>The near end, as limbs, and the widths, each as many limbs as the bound. It says nothing of which numbers these are, so any equals any.</summary>
    private sealed record Leaning
    {
        internal (Near? Near, IReadOnlyList<ulong[]> Widths)? To { get; set; }

        public bool Equals(Leaning? other) => other is not null;

        public override int GetHashCode() => 0;
    }

    /// <summary>The numbers from the key <paramref name="min"/> to the key <paramref name="max"/>, where <paramref name="zero"/> is 0's.</summary>
    internal Whole(UInt128 min, UInt128 max, UInt128 zero)
    {
        Origin = UInt128.Min(UInt128.Max(zero, min), max);
        var up = max - Origin;
        var down = Origin - min;
        NearDistance = UInt128.Min(up, down);
        Span = up + down;
        Upper = up > down;
        Signed = zero == SignBit;
    }

    /// <summary>These numbers, the random draw leaning to the widths among them where <paramref name="lean"/> says.</summary>
    internal Whole WithWidths(bool lean) => this with { LeansToWidths = lean, Leans = new() };

    /// <summary>These numbers without the keys given, each left out by its index; null if none would be left.</summary>
    internal Whole? Without(IEnumerable<UInt128> keys)
    {
        var indices = keys.Select(IndexOf).OfType<UInt128>();
        UInt128[] skipped = [.. Skipped.Concat(indices).Distinct().Order()];
        return (UInt128)skipped.Length <= Span ? this with { Skipped = skipped, Leans = new() } : null;
    }

    /// <summary>The largest index a draw takes, once the left-out ones are stepped over.</summary>
    internal UInt128 Bound => Span - (UInt128)Skipped.Length;

    /// <summary>One number's key.</summary>
    internal UInt128 Draw(Source source)
    {
        var bound = WideIndices.Limbs(Bound);
        var (near, widths) = source.Afresh ? Leans.To ??= LeansTo(bound.Length) : (null, []);
        return At(Past(WideIndices.Number(source.Wider(bound, near, widths))));
    }

    /// <summary>The near end, where there's one, and the widths, as <paramref name="limbs"/> limbs each.</summary>
    private (Near? Near, IReadOnlyList<ulong[]> Widths) LeansTo(int limbs) =>
        (NearEnd() is { } end ? new Near(WideIndices.Limbs(end, limbs), NearEndChance) : null, Widths().ConvertAll(width => WideIndices.Limbs(width, limbs)));

    /// <summary>One number's key, each index as likely as another, as a calendar's offsets are drawn.</summary>
    internal UInt128 Evenly(Source source) => At(Past(source.Even((ulong)Bound)));

    /// <summary>
    /// The indices, as drawn, of the widths in range that are neither end nor left out, in the
    /// contract's order: none unless <see cref="WithWidths"/> asked for them.
    /// </summary>
    internal List<UInt128> Widths()
    {
        if (!LeansToWidths)
        {
            return [];
        }
        UInt128? nearIndex = NearDistance > 0 ? (Upper ? 2 * NearDistance : 2 * NearDistance - 1) : null;
        return [.. WidthEdges.Select(KeyOf).OfType<UInt128>().Select(IndexOf).OfType<UInt128>()
            .Where(index => index != Span && index != nearIndex)
            .Select(DrawnAt).OfType<UInt128>()];
    }

    /// <summary>
    /// The choices that draw the number keyed <paramref name="key"/>: its index, in two 64-bit
    /// choices when the span needs them; null for a key outside the range or left out.
    /// </summary>
    internal IReadOnlyList<ulong>? ChoicesOf(UInt128 key)
    {
        if (IndexOf(key) is not { } index || DrawnAt(index) is not { } drawn)
        {
            return null;
        }
        return Bound >> 64 == 0 ? [(ulong)drawn] : WideIndices.Limbs(drawn, 2);
    }

    /// <summary>
    /// The key at <paramref name="index"/>: the origin, then a pair either side of it for each step
    /// out, the positive first, until the near end; past it, on toward the far end.
    /// </summary>
    internal UInt128 At(UInt128 index)
    {
        var paired = 2 * NearDistance;
        if (index <= paired)
        {
            var half = index / 2;
            return index % 2 == 1 ? Origin + half + 1 : Origin - half;
        }
        var rest = index - paired;
        return Upper ? Origin + NearDistance + rest : Origin - NearDistance - rest;
    }

    /// <summary>The index of the key, the inverse of <see cref="At"/>; null outside the range.</summary>
    internal UInt128? IndexOf(UInt128 key)
    {
        var above = key > Origin;
        var outward = above ? key - Origin : Origin - key;
        UInt128 index;
        if (outward <= NearDistance)
        {
            index = above ? 2 * outward - 1 : 2 * outward;
        }
        else if (above == Upper)
        {
            index = NearDistance + outward;
        }
        else
        {
            return null;
        }
        return index <= Span ? index : null;
    }

    /// <summary>The near end's index as drawn, where it isn't the origin: one left out passes to the next number in on its side.</summary>
    private UInt128? NearEnd()
    {
        if (NearDistance == 0)
        {
            return null;
        }
        var end = Upper ? 2 * NearDistance : 2 * NearDistance - 1;
        for (UInt128 step = 0; step < NearDistance; step++)
        {
            if (DrawnAt(end - 2 * step) is { } drawn)
            {
                return drawn;
            }
        }
        return null;
    }

    /// <summary>The key of <paramref name="number"/> in this range's type, null for a negative number in an unsigned type.</summary>
    private UInt128? KeyOf(Int128 number)
    {
        if (Signed)
        {
            return (UInt128)number ^ SignBit;
        }
        return number < 0 ? null : (UInt128)number;
    }

    /// <summary>The index <paramref name="drawn"/> picks once the left-out indices are stepped over.</summary>
    private UInt128 Past(UInt128 drawn)
    {
        var index = drawn;
        foreach (var skip in Skipped)
        {
            if (skip > index)
            {
                break;
            }
            index++;
        }
        return index;
    }

    /// <summary>The index a draw takes to land on <paramref name="index"/>: the inverse of <see cref="Past"/>; null when it's left out.</summary>
    private UInt128? DrawnAt(UInt128 index)
    {
        UInt128 below = 0;
        foreach (var skip in Skipped)
        {
            if (skip >= index)
            {
                return skip == index ? null : index - below;
            }
            below++;
        }
        return index - below;
    }
}
