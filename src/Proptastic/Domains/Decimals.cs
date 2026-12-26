using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;

namespace Proptastic;

/// <summary>
/// Exact decimals, C#'s <c>decimal</c>, with at most 10 places unless <see cref="Places"/> says:
/// made by <c>Decimals()</c>. Each is drawn from two choices, the places after the point and then
/// the unscaled whole number at them, so a counterexample shrinks to fewer places, then toward 0.
/// One try in five is an edge: zero at the most places, a tie (<c>0.25</c>), a value at a second
/// scale (<c>0.70</c>), a tie further along, just below a tie, a negative tie, or the digits a
/// hundred times over.
/// </summary>
public sealed class Decimals : Domain<decimal>
{
    /// <summary>How often a draw is an edge: the contract's <c>calendar.edgeShare</c>.</summary>
    private const double EdgeShare = 0.2;

    /// <summary>The places drawn unless said.</summary>
    private const int PlacesByDefault = 10;

    /// <summary>The most places a <c>decimal</c> holds.</summary>
    private const int MostPlaces = 28;

    /// <summary>The kinds of edge (decision 158).</summary>
    private const ulong EdgeKinds = 8;

    /// <summary>The kind that's a tie further along, which draws its place.</summary>
    private const ulong FurtherTie = 4;

    private static readonly Int128 Pow96 = Int128.One << 96;

    private readonly string said;
    private readonly End? low;
    private readonly End? high;
    private readonly int places;
    private readonly int fewest;
    private readonly IReadOnlyList<Integers<long>> unscaled = [];
    private readonly string? refusal;

    /// <summary>A bound, and whether it's drawn.</summary>
    internal readonly record struct End(decimal Value, bool Inclusive);

    internal Decimals(string said, End? low, End? high, int places)
    {
        (this.said, this.low, this.high, this.places) = (said, low, high, places);
        if (places is < 0 or > MostPlaces)
        {
            refusal = $"proptastic: {said} draws more places than a decimal holds: at most {MostPlaces}";
            return;
        }
        var atEach = new List<Integers<long>?>();
        for (var scale = 0; scale <= places && refusal is null; scale++)
        {
            (var each, refusal) = Unscaled(said, (low, high), scale);
            atEach.Add(each);
        }
        fewest = atEach.FindIndex(each => each is not null);
        if (refusal is null && fewest < 0)
        {
            refusal = $"proptastic: {said} has no values with at most {places} places";
        }
        unscaled = [.. atEach.OfType<Integers<long>>()];
    }

    internal override string? Refusal => refusal;

    internal override string Shape => said;

    /// <summary><paramref name="bound"/> or more.</summary>
    /// <param name="bound">The least value.</param>
    /// <returns>The bounded domain.</returns>
    public Decimals AtLeast(decimal bound) => new(Word("AtLeast", bound), new End(bound, true), high, places);

    /// <summary><paramref name="bound"/> or less.</summary>
    /// <param name="bound">The most value.</param>
    /// <returns>The bounded domain.</returns>
    public Decimals AtMost(decimal bound) => new(Word("AtMost", bound), low, new End(bound, true), places);

    /// <summary>More than <paramref name="bound"/>.</summary>
    /// <param name="bound">A value below every one drawn.</param>
    /// <returns>The bounded domain.</returns>
    public Decimals GreaterThan(decimal bound) => new(Word("GreaterThan", bound), new End(bound, false), high, places);

    /// <summary>Less than <paramref name="bound"/>.</summary>
    /// <param name="bound">A value above every one drawn.</param>
    /// <returns>The bounded domain.</returns>
    public Decimals LessThan(decimal bound) => new(Word("LessThan", bound), low, new End(bound, false), places);

    /// <summary>At most <paramref name="most"/> places after the point, 0 to 28: <c>Places(2)</c> for cents. A bound with more places rounds into the range.</summary>
    /// <param name="most">The most places.</param>
    /// <returns>The domain.</returns>
    /// <example>
    /// <code>
    /// ForAll(Decimals().AtLeast(0).AtMost(1000).Places(2))
    ///     .Check(price => Assert.Equal(price, Math.Round(price, 2)));
    /// </code>
    /// </example>
    public Decimals Places(int most) => new($"{said}.Places({most})", low, high, most);

    /// <summary>
    /// The edge flag, an edge's kind, the places past the fewest, then the unscaled value; for a
    /// tie further along, its place after them. An edge says the choices it's drawn from plainly,
    /// so a failure at one shrinks on from it.
    /// </summary>
    /// <param name="source">The try's choices.</param>
    /// <returns>The decimal.</returns>
    public override decimal Draw(Source source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var mark = source.Mark;
        var edge = source.Edge(EdgeShare);
        var kind = edge ? source.Even(EdgeKinds - 1) : 0;
        var more = (int)source.Choice((ulong)(places - fewest));
        // an unscaled long is below 2^96, and fewest + more is within the places a decimal has
        var drawn = Made(source.Draw(unscaled[more]), fewest + more)!.Value;
        if (!edge)
        {
            return drawn;
        }
        // A tie further along takes its place, from two past the value's own to the most, the
        // nearest first; where there's none, the value drawn is the edge.
        var nearest = drawn.Scale + 2;
        var further = kind == FurtherTie && nearest <= places ? nearest + (int)source.Even((ulong)(places - nearest)) : nearest;
        var value = Edge(kind, drawn, further);
        source.Plainly(mark, source.Checked(this, value, PlainChoices(value)));
        return value;
    }

    /// <summary>No edge, the places past the fewest, then the unscaled value's index; null for a value outside the domain.</summary>
    internal override IReadOnlyList<ulong>? PlainChoices(decimal value)
    {
        if (Held(value) is not { } whole)
        {
            return null;
        }
        var more = value.Scale - fewest;
        return unscaled[more].PlainChoices(whole) is { } index ? [0, (ulong)more, .. index] : null;
    }

    /// <summary>The unscaled value of <paramref name="value"/> where it's in the bounds, within the places and 64 bits; else null.</summary>
    internal long? Held(decimal value)
    {
        var above = low is not { } least || (least.Inclusive ? value >= least.Value : value > least.Value);
        var below = high is not { } most || (most.Inclusive ? value <= most.Value : value < most.Value);
        var whole = Mantissa(value);
        return value.Scale <= places && above && below && whole >= long.MinValue && whole <= long.MaxValue ? (long)whole : null;
    }

    /// <summary>The edge of <paramref name="kind"/> made from <paramref name="drawn"/>, or the value drawn where the edge isn't in the domain.</summary>
    internal decimal Edge(ulong kind, decimal drawn, int further)
    {
        var whole = Mantissa(drawn);
        var scale = drawn.Scale;
        var tie = (whole * 10) + 5;
        var edge = kind switch
        {
            0 => Made(0, places),
            1 => Made(tie, scale + 1),
            2 => Made(whole, places),
            3 => Made(whole * 10, scale + 1),
            FurtherTie => Shifted(whole, further - scale) is { } digits ? Made(digits + 5, further) : null,
            5 => places >= scale + 1 && Shifted(tie, places - scale - 1) is { } below ? Made(below - 1, places) : null,
            6 => Made(-tie, scale + 1),
            _ => Shifted(whole, 2) is { } hundred ? Made(hundred, 0) : null,
        };
        return edge is { } value && Held(value) is not null ? value : drawn;
    }

    /// <summary>The integers each unscaled value at <paramref name="scale"/> places is drawn from, null for none, or why there can be none.</summary>
    private static (Integers<long>? Each, string? Refusal) Unscaled(string said, (End? Low, End? High) ends, int scale)
    {
        var least = ends.Low is { } low ? Scaled(low, scale, lower: true) : long.MinValue;
        var most = ends.High is { } high ? Scaled(high, scale, lower: false) : long.MaxValue;
        if (least > most)
        {
            return (null, null);
        }
        if (least < long.MinValue || most > long.MaxValue)
        {
            return (null, $"proptastic: {said} needs an unscaled value past 64 bits at {scale} places, the most one choice holds: "
                + "bound it within ±9,223,372,036,854,775,807 at that scale, or draw fewer places");
        }
        return (Properties.Integers<long>().AtLeast((long)least).AtMost((long)most).WithoutWidths(), null);
    }

    /// <summary>
    /// <paramref name="end"/> as a whole number at <paramref name="scale"/> places, rounded into
    /// the range where it has more places; one step in for a bound that isn't drawn.
    /// </summary>
    internal static BigInteger Scaled(End end, int scale, bool lower)
    {
        var mantissa = (BigInteger)Mantissa(end.Value);
        var from = end.Value.Scale;
        BigInteger whole;
        bool exact;
        if (scale >= from)
        {
            (whole, exact) = (mantissa * BigInteger.Pow(10, scale - from), true);
        }
        else
        {
            var divisor = BigInteger.Pow(10, from - scale);
            var floor = BigInteger.Divide(mantissa - (((mantissa % divisor) + divisor) % divisor), divisor);
            exact = mantissa % divisor == 0;
            whole = lower && !exact ? floor + 1 : floor;
        }
        return exact && !end.Inclusive ? (lower ? whole + 1 : whole - 1) : whole;
    }

    /// <summary><paramref name="whole"/> times ten to <paramref name="power"/>, or null where that's past 128 bits.</summary>
    private static Int128? Shifted(Int128 whole, int power)
    {
        var shifted = (BigInteger)whole * BigInteger.Pow(10, power);
        return shifted >= (BigInteger)Int128.MinValue && shifted <= (BigInteger)Int128.MaxValue ? (Int128)shifted : null;
    }

    /// <summary>The decimal <paramref name="whole"/> at <paramref name="scale"/> places, or null where a decimal can't hold it.</summary>
    internal static decimal? Made(Int128 whole, int scale)
    {
        var magnitude = Int128.Abs(whole);
        if (magnitude >= Pow96 || scale is < 0 or > MostPlaces)
        {
            return null;
        }
        return new decimal((int)(uint)magnitude, (int)(uint)(magnitude >> 32), (int)(uint)(magnitude >> 64), whole < 0, (byte)scale);
    }

    /// <summary>The unscaled whole number of <paramref name="value"/>: <c>150</c> for <c>1.50</c>.</summary>
    internal static Int128 Mantissa(decimal value)
    {
        Span<int> bits = stackalloc int[4];
        decimal.GetBits(value, bits);
        var magnitude = ((Int128)(uint)bits[2] << 64) | ((Int128)(uint)bits[1] << 32) | (uint)bits[0];
        return value < 0 || (bits[3] < 0 && magnitude != 0) ? -magnitude : magnitude;
    }

    private string Word(string word, decimal bound) => $"{said}.{word}({bound.ToString(CultureInfo.InvariantCulture)}m)";
}
