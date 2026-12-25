using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;

namespace Proptastic;

/// <summary>
/// Integers of any size, <c>BigInteger</c>s: made by <c>BigIntegers()</c>. Unbounded, from
/// -2^127 to 2^127-1, <c>Int128</c>'s range, so <c>BigIntegers()</c> and
/// <c>Integers&lt;Int128&gt;()</c> draw the same values from the same choices. A bound may be past
/// <c>Int128</c>'s ends: one past an end moves the other end a range's width beyond it.
/// </summary>
/// <remarks>
/// As <c>Integers()</c> does, it orders the range from the number nearest 0 outwards, the positive
/// before the negative, so a counterexample shrinks toward 0, or the bound nearest it, and both
/// bounds are drawn often. A number takes one 64-bit choice for each 64 bits of the range, the
/// most significant first, and no length choice.
/// </remarks>
public sealed class BigIntegers : Domain<BigInteger>
{
    /// <summary>How often the range's near end is drawn at random: as often as its far end.</summary>
    private const double NearEnd = 1.0 / 16;

    private static readonly BigInteger Least = (BigInteger)Int128.MinValue;
    private static readonly BigInteger Most = (BigInteger)Int128.MaxValue;

    private readonly string said;
    private readonly BigInteger? low;
    private readonly BigInteger? high;
    private readonly string? refusal;

    /// <summary>The number nearest 0, index 0.</summary>
    private readonly BigInteger origin;

    /// <summary>How far the nearer end is from the origin.</summary>
    private readonly BigInteger near;

    /// <summary>How many numbers past the origin there are: the largest index.</summary>
    private readonly BigInteger span;

    /// <summary>Whether the farther end is above the origin.</summary>
    private readonly bool upper;

    /// <summary>The numbers from <paramref name="low"/> to <paramref name="high"/>, an end left out <c>Int128</c>'s, or a range's width past the other bound when that bound is past it.</summary>
    internal BigIntegers(string said, BigInteger? low, BigInteger? high)
    {
        (this.said, this.low, this.high) = (said, low, high);
        var width = Most - Least;
        var min = low ?? (high is { } below && below < Least ? below - width : Least);
        var max = high ?? (low is { } above && above > Most ? above + width : Most);
        if (min > max)
        {
            refusal = $"proptastic: {said} has no values, because {Text(min)} is above {Text(max)}.\n"
                + $"Swap the bounds, or drop one:\n  BigIntegers().AtLeast({Text(max)}).AtMost({Text(min)})";
            (min, max) = (max, min);
        }
        origin = BigInteger.Clamp(BigInteger.Zero, min, max);
        var up = max - origin;
        var down = origin - min;
        near = BigInteger.Min(up, down);
        upper = up > down;
        span = up + down;
    }

    internal override string? Refusal => refusal;

    internal override string Shape => said;

    /// <summary><paramref name="bound"/> or more.</summary>
    /// <param name="bound">The least value.</param>
    /// <returns>The bounded domain.</returns>
    public BigIntegers AtLeast(BigInteger bound) => new($"{said}.AtLeast({Text(bound)})", bound, high);

    /// <summary><paramref name="bound"/> or less.</summary>
    /// <param name="bound">The most value.</param>
    /// <returns>The bounded domain.</returns>
    public BigIntegers AtMost(BigInteger bound) => new($"{said}.AtMost({Text(bound)})", low, bound);

    /// <summary>More than <paramref name="bound"/>.</summary>
    /// <param name="bound">A value below every one drawn.</param>
    /// <returns>The bounded domain.</returns>
    public BigIntegers GreaterThan(BigInteger bound) => new($"{said}.GreaterThan({Text(bound)})", bound + 1, high);

    /// <summary>Less than <paramref name="bound"/>.</summary>
    /// <param name="bound">A value above every one drawn.</param>
    /// <returns>The bounded domain.</returns>
    public BigIntegers LessThan(BigInteger bound) => new($"{said}.LessThan({Text(bound)})", low, bound - 1);

    /// <summary>The number at the index drawn: one 64-bit choice for each 64 bits of the range.</summary>
    /// <param name="source">The try's choices.</param>
    /// <returns>The integer.</returns>
    public override BigInteger Draw(Source source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var bound = Limbs(span);
        var nearEnd = NearEndIndex() is { } index ? new Near(Padded(index, bound.Length), NearEnd) : null;
        return At(Number(source.Wider(bound, nearEnd, Widths(bound.Length))));
    }

    /// <summary>The choices that draw <paramref name="value"/>: its index, a choice for each 64 bits of the range; null outside it.</summary>
    internal override IReadOnlyList<ulong>? PlainChoices(BigInteger value) =>
        IndexOf(value) is { } index ? Padded(index, Limbs(span).Length) : null;

    /// <summary>The near end's index, where it isn't the origin: the last of the pairs either side of it.</summary>
    private BigInteger? NearEndIndex() => near.IsZero ? null : upper ? near * 2 : (near * 2) - 1;

    /// <summary>
    /// The number at <paramref name="index"/>: the origin, then a pair either side of it for each
    /// step out, the positive first, until the near end; past it, on toward the far end.
    /// </summary>
    internal BigInteger At(BigInteger index)
    {
        var paired = near * 2;
        if (index <= paired)
        {
            var half = index >> 1;
            return index.IsEven ? origin - half : origin + half + 1;
        }
        var rest = index - paired;
        return upper ? origin + near + rest : origin - near - rest;
    }

    /// <summary>The index of <paramref name="number"/>, the inverse of <see cref="At"/>; null outside the range.</summary>
    internal BigInteger? IndexOf(BigInteger number)
    {
        var above = number > origin;
        var outward = BigInteger.Abs(number - origin);
        BigInteger index;
        if (outward <= near)
        {
            index = above ? (outward * 2) - 1 : outward * 2;
        }
        else if (above == upper)
        {
            index = near + outward;
        }
        else
        {
            return null;
        }
        return index <= span ? index : null;
    }

    /// <summary>The indices of the widths in range that aren't its ends, in the contract's order (decision 149), each as many limbs as <paramref name="count"/>.</summary>
    internal List<ulong[]> Widths(int count)
    {
        var nearEnd = NearEndIndex();
        return [.. Whole.WidthEdges.Select(width => IndexOf(width)).OfType<BigInteger>()
            .Where(index => index != span && index != nearEnd)
            .Select(index => Padded(index, count))];
    }

    /// <summary><paramref name="number"/>'s 64-bit limbs, the most significant first: at least one.</summary>
    private static ulong[] Limbs(BigInteger number)
    {
        var limbs = new List<ulong>();
        for (var rest = number; !rest.IsZero; rest >>= 64)
        {
            limbs.Add((ulong)(rest & ulong.MaxValue));
        }
        limbs.Reverse();
        return limbs.Count == 0 ? [0] : [.. limbs];
    }

    /// <summary><paramref name="number"/>'s limbs, the most significant first, with 0s before them to make <paramref name="count"/>.</summary>
    private static ulong[] Padded(BigInteger number, int count)
    {
        var limbs = Limbs(number);
        return [.. Enumerable.Repeat(0UL, Math.Max(count - limbs.Length, 0)), .. limbs];
    }

    /// <summary>The number <paramref name="limbs"/> write, the most significant first.</summary>
    private static BigInteger Number(IEnumerable<ulong> limbs) =>
        limbs.Aggregate(BigInteger.Zero, (number, limb) => (number << 64) + limb);

    private static string Text(BigInteger number) => number.ToString(CultureInfo.InvariantCulture);
}
