using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Proptastic.Report;

namespace Proptastic;

// The edges are decisions 145 and 157; the reference shows no decision's number.
/// <summary>
/// Floating-point numbers of type <typeparamref name="T"/>, <c>double</c> or <c>float</c>, in a
/// range: made by <c>Doubles()</c> and <c>Floats()</c>. A try draws a whole number first, then one
/// with sixteenths, then anything in range, so a counterexample shrinks to the plainest number
/// that still fails, <c>0.0</c> if it can. Unbounded, it also draws NaN, the infinities, -0.0 and
/// the smallest subnormal, one try in 16 among them, in place of the number drawn first: so a
/// special is always more choices than the number beside it. Then, one try in 16, one of the
/// finite edges in range: the amounts of money binary can't hold, rounding ties and the values
/// printing turns on.
/// </summary>
/// <typeparam name="T"><c>double</c> or <c>float</c>.</typeparam>
public sealed class Doubles<T> : Domain<T>
    where T : struct, IBinaryFloatingPointIeee754<T>, IMinMaxValue<T>
{
    /// <summary>Fractions in sixteenths: short to print, exact in binary.</summary>
    private const ulong Sixteenths = 16;

    /// <summary>The fraction's choices: its bound, the whole unit, and its ends, 0 and the unit.</summary>
    private const ulong Unit = 1UL << 53;

    /// <summary>How often any number's fraction is one of its ends at random.</summary>
    private const double AtAnEnd = 1.0 / 8;

    /// <summary>How often an unbounded number is one of the specials at random.</summary>
    private const double Special = 1.0 / 16;

    /// <summary>How often a number is one of the finite edges in its range at random.</summary>
    private const double Edge = 1.0 / 16;

    /// <summary>2^63, the first double past <c>long</c>'s range.</summary>
    private const double TwoTo63 = 9_223_372_036_854_775_808.0;

    private static readonly double[] DoubleEdges =
    [
        0.1, -0.1, 0.2, -0.2, 0.3, -0.3, 1.15, -1.15, 0.29, -0.29, 4.35, -4.35, 0.5, -0.5, 1.5, 2.5, -2.5,
        0.49999999999999994, 9_007_199_254_740_992.0, 9_007_199_254_740_994.0, 2.2250738585072014E-308, 1.0e7, 0.001,
    ];

    private static readonly float[] FloatEdges =
    [
        0.1f, -0.1f, 0.2f, -0.2f, 0.3f, -0.3f, 1.15f, -1.15f, 0.29f, -0.29f, 4.35f, -4.35f, 0.5f, -0.5f, 1.5f, 2.5f, -2.5f,
        0.49999997f, 16_777_216f, 16_777_218f, 1.17549435E-38f, 1.0e7f, 0.001f,
    ];

    /// <summary>
    /// The finite edges, in the contract's order, each the nearest of its type: the amounts of
    /// money binary can't hold, then rounding ties and the values printing turns on. A float takes
    /// its own where a double's would round to another edge, or to zero (decision 157).
    /// </summary>
    private static readonly T[] FiniteEdges = typeof(T) == typeof(float)
        ? [.. FloatEdges.Select(T.CreateTruncating)]
        : [.. DoubleEdges.Select(T.CreateTruncating)];

    private readonly T min;
    private readonly T max;
    private readonly bool specials;
    private readonly IReadOnlyList<T> edges;
    private readonly string basis;
    private readonly string written;
    private readonly string? refusal;

    internal Doubles(string basis)
        : this(-T.MaxValue, T.MaxValue, true, (basis, basis), null)
    {
    }

    private Doubles(T min, T max, bool specials, (string Basis, string Said) written, string? refusal)
    {
        (this.min, this.max, this.specials, this.refusal) = (min, max, specials, refusal);
        (basis, this.written) = written;
        edges = [.. FiniteEdges.Where(edge => edge >= min && edge <= max)];
    }

    internal override string? Refusal => refusal;

    internal override string Shape =>
        $"{basis}[{Floating.Written(min)},{Floating.Written(max)}]" + (specials ? "+special" : "");

    /// <summary>
    /// Finite numbers only: no NaN, no infinities, no -0.0 and no subnormal special. A bounded
    /// range is always finite.
    /// </summary>
    /// <returns>The finite domain.</returns>
    /// <example>
    /// <code>
    /// ForAll(Doubles().Finite())
    ///     .Check(x => Assert.True(double.IsFinite(x)));
    /// </code>
    /// </example>
    public Doubles<T> Finite() => new(min, max, false, (basis, $"{written}.Finite()"), refusal);

    /// <summary><paramref name="bound"/> or more.</summary>
    /// <param name="bound">The least value.</param>
    /// <returns>The bounded domain.</returns>
    public Doubles<T> AtLeast(T bound) => Bounded($"AtLeast({Floating.Written(bound)})", bound, max);

    /// <summary><paramref name="bound"/> or less.</summary>
    /// <param name="bound">The most value.</param>
    /// <returns>The bounded domain.</returns>
    public Doubles<T> AtMost(T bound) => Bounded($"AtMost({Floating.Written(bound)})", min, bound);

    /// <summary>More than <paramref name="bound"/>: from the next number above it.</summary>
    /// <param name="bound">The value every one drawn is above.</param>
    /// <returns>The bounded domain.</returns>
    public Doubles<T> GreaterThan(T bound) =>
        Bounded($"GreaterThan({Floating.Written(bound)})", T.BitIncrement(bound), max);

    /// <summary>Less than <paramref name="bound"/>: up to the next number below it.</summary>
    /// <param name="bound">The value every one drawn is below.</param>
    /// <returns>The bounded domain.</returns>
    public Doubles<T> LessThan(T bound) =>
        Bounded($"LessThan({Floating.Written(bound)})", min, T.BitDecrement(bound));

    /// <summary>
    /// The number the choices give: a plain one, else a special or an edge in its place; then,
    /// where a law's near draw hints, a neighbour of it, none for NaN or the infinities.
    /// </summary>
    /// <param name="source">The try's choices.</param>
    /// <returns>The number.</returns>
    public override T Draw(Source source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var drawn = Plainly(source);
        if (!T.IsFinite(drawn) || source.Hint is not { } hint)
        {
            return drawn;
        }
        source.TookHint();
        return Near(drawn, hint);
    }

    /// <summary>
    /// The neighbour of <paramref name="drawn"/> that <paramref name="hint"/> says, in
    /// <typeparamref name="T"/>'s own arithmetic (decision 171): up where its bit 0 is clear, else
    /// down; the next number that way where <c>(hint &gt;&gt; 1) % 3</c> is 0, else 2^k added that
    /// way, k from -60 to 60; held within the bounds by the total order, so -0.0 is below a bound
    /// of 0.0 and held to it.
    /// </summary>
    internal T Near(T drawn, ulong hint)
    {
        var up = (hint & 1) == 0;
        T moved;
        if ((hint >> 1) % 3 == 0)
        {
            moved = up ? T.BitIncrement(drawn) : T.BitDecrement(drawn);
        }
        else
        {
            var step = T.ScaleB(T.One, (int)((hint >> 3) % 121) - 60);
            moved = up ? drawn + step : drawn - step;
        }
        var least = AtMostByTotalOrder(min, moved) ? moved : min;
        return AtMostByTotalOrder(least, max) ? least : max;
    }

    /// <summary>Whether <paramref name="lower"/> is at most <paramref name="upper"/> by IEEE 754's total order: -0.0 below 0.0.</summary>
    private static bool AtMostByTotalOrder(T lower, T upper) =>
        lower < upper || (lower == upper && (T.IsNegative(lower) || !T.IsNegative(upper)));

    /// <summary>The number the choices give: a plain one, else a special or an edge in its place.</summary>
    private T Plainly(Source source)
    {
        var value = T.CreateTruncating(Number(source, double.CreateTruncating(min), double.CreateTruncating(max)));
        // After the number, so a special is always more choices than the number beside it:
        // shrinking prefers fewer, and lowering the flag leaves that number.
        if (specials && source.Flag(Special))
        {
            return Specials()[(int)source.Even(4)];
        }
        // Then, where any is in range, the finite edges' own flag and which, so a domain with none
        // draws as it always did (decision 145).
        if (edges.Count > 0 && source.Flag(Edge))
        {
            return edges[(int)source.Even((ulong)edges.Count - 1)];
        }
        return value;
    }

    private Doubles<T> Bounded(string word, T least, T most)
    {
        var said = $"{written}.{word}";
        if (refusal is null && !T.IsNaN(least) && !T.IsNaN(most) && least <= most)
        {
            return new Doubles<T>(least, most, false, (basis, said), null);
        }
        var (shownLeast, shownMost) = (Floating.Written(least), Floating.Written(most));
        var noValues = $"proptastic: {said} has no values, because {shownLeast} is above {shownMost}.\n"
            + $"Swap the bounds, or drop one:\n  {basis}.AtLeast({shownMost}).AtMost({shownLeast})";
        return new Doubles<T>(min, max, specials, (basis, said), refusal ?? noValues);
    }

    /// <summary>NaN, the infinities, -0.0 and the smallest subnormal, in that order.</summary>
    private static T[] Specials() => [T.NaN, T.PositiveInfinity, T.NegativeInfinity, T.NegativeZero, T.Epsilon];

    /// <summary>
    /// A finite number in <paramref name="least"/> to <paramref name="most"/>: a whole one, one
    /// with sixteenths, or any, by a fraction of the range (Java's <c>DoubleDomain.number</c>).
    /// </summary>
    private static double Number(Source source, double least, double most)
    {
        var (low, high) = (Math.Ceiling(least), Math.Floor(most));
        // A range of one whole number, [0, 1), would draw it a third of the time as the whole kind:
        // it's drawn with sixteenths instead, as their 0, and still shrinks to it.
        var kind = low < high ? source.Even(2) : low == high ? 1 + source.Even(1) : 2;
        if (kind < 2)
        {
            var value = Whole(source, Saturated(low), Saturated(high));
            if (kind == 1)
            {
                var fraction = (double)source.Even(Sixteenths - 1) / Sixteenths;
                value = value < 0 ? value - fraction : value + fraction;
            }
            if (value >= least && value <= most)
            {
                return value;
            }
        }
        var unit = (double)source.EvenOr(Unit, [0, Unit], AtAnEnd) / Unit;
        return Math.Clamp((least * (1 - unit)) + (most * unit), least, most);
    }

    /// <summary>A whole number from <paramref name="low"/> to <paramref name="high"/>, nearest 0 first.</summary>
    private static double Whole(Source source, long low, long high)
    {
        var whole = new Whole(Integers<long>.Key(low), Integers<long>.Key(high), Integers<long>.Key(0));
        return Integers<long>.FromKey(whole.Draw(source));
    }

    /// <summary><paramref name="value"/>, a whole number, as a <c>long</c>, held to <c>long</c>'s range.</summary>
    private static long Saturated(double value) =>
        value >= TwoTo63 ? long.MaxValue : value <= -TwoTo63 ? long.MinValue : (long)value;
}
