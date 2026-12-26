using System;
using System.Collections.Generic;
using System.Linq;
#if NET
using System.Numerics;
#endif

namespace Proptastic;

/// <summary>
/// Integers of type <typeparamref name="T"/> in a range: made by <c>Integers()</c>. A choice of 0
/// draws the number nearest 0, then they go outwards, the positive before the negative: so a
/// counterexample shrinks toward 0, or the bound nearest it. Both ends are drawn often, and so are
/// the widths where narrowing and overflow break.
/// </summary>
/// <typeparam name="T">The integer type.</typeparam>
public sealed class Integers<T> : Domain<T>, Search.IFitting
#if NET
    where T : IBinaryInteger<T>, IMinMaxValue<T>
#else
    where T : struct
#endif
{
    private readonly T min;
    private readonly T max;
    private readonly IReadOnlyList<T> excluded;
    private readonly Whole whole;
    private readonly string basis;
    private readonly string written;
    private readonly string? refusal;

    /// <summary>What a value drawn here is, for the shrinker's moves; null where it's drawn as a part of another value.</summary>
    private readonly WholeKind? kind;

    internal Integers(string basis)
        : this(Least, Most, [], (basis, basis), IntegerNumbers<T>.Refused)
    {
    }

    /// <summary>
    /// The integers from <paramref name="min"/> to <paramref name="max"/> but those
    /// <paramref name="excluded"/>, written as the call it started from and all that was said.
    /// </summary>
    private Integers(T min, T max, IReadOnlyList<T> excluded, (string Basis, string Said) written, string? refusal)
    {
        (this.min, this.max, this.excluded) = (min, max, excluded);
        (basis, this.written) = written;
        // a type that isn't an integer one, as only .NET Standard 2.1's constraint lets through,
        // is refused, and draws nothing
        if (IntegerNumbers<T>.Refused is { } refused)
        {
            (whole, this.refusal) = (new Whole(0, 0, 0), refused);
            return;
        }
        var all = new Whole(Key(min), Key(max), Key(IntegerNumbers<T>.Zero)).WithWidths(true);
        var left = all.Without(excluded.Select(Key));
        whole = left ?? all;
        // A character drawn as a number is still a character, not a whole number's own value (decision 216).
        kind = typeof(T) == typeof(char) ? null : new WholeKind(typeof(T), Key(min), Key(max), Key(IntegerNumbers<T>.Zero));
        this.refusal = refusal ?? (left is null ? $"proptastic: {this.written} leaves no value to draw." : null);
    }

    /// <summary>These integers, <paramref name="whole"/> drawing them as a part of another value: the same numbers, drawn otherwise.</summary>
    private Integers(Integers<T> integers, Whole whole)
    {
        (min, max, excluded, basis, written, refusal) = (integers.min, integers.max, integers.excluded, integers.basis, integers.written, integers.refusal);
        this.whole = whole;
    }

    /// <summary>These integers, the random draw not leaning to the widths among them: for a domain that draws an integer as a part, such as a decimal's unscaled value.</summary>
    internal Integers<T> WithoutWidths() => new(this, whole.WithWidths(false));

    /// <summary>
    /// These integers drawn alike, as a part of another value, such as a byte string's byte: the
    /// shrinker moves no amount to or from one but as it does between two under one bound.
    /// </summary>
    internal Integers<T> AsPart() => new(this, whole);

    internal override string? Refusal => refusal;

    internal override string Shape =>
        FormattableString.Invariant($"{basis}[{min},{max}]")
        + (excluded.Count > 0 ? "-[" + string.Join(",", excluded.Select(value => FormattableString.Invariant($"{value}"))) + "]" : "");

    /// <summary>The integer at the index the choices give.</summary>
    /// <param name="source">The try's choices.</param>
    /// <returns>The integer.</returns>
    public override T Draw(Source source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var at = source.Mark;
        var value = FromKey(whole.Draw(source));
        if (kind is not null)
        {
            source.Kind(at, kind);
        }
        return value;
    }

    /// <summary>The choices that draw the value: its index among the numbers left; null outside them.</summary>
    internal override IReadOnlyList<ulong>? PlainChoices(T value) => whole.ChoicesOf(Key(value));

    /// <summary>
    /// The choices that draw <paramref name="number"/>, for a search that saw it compared with:
    /// its index in this domain's order, so an int's 1000 is choice 1999; read at the type's
    /// width where the type doesn't hold it as it is, as IL compares a byte or an sbyte as an int,
    /// so a byte's -54 is 0xCA and an sbyte's 0xCA is -54; null where neither reading is in the
    /// range.
    /// </summary>
    IReadOnlyList<ulong>? Search.IFitting.Fitted(long number) =>
        IntegerNumbers<T>.AtWidth(number, out var value) && Key(value) >= Key(min) && Key(value) <= Key(max) ? PlainChoices(value) : null;

    /// <summary>A number's domain fits no string.</summary>
    IReadOnlyList<ulong>? Search.IFitting.Fitted(string text) => null;

    /// <summary><paramref name="bound"/> or more.</summary>
    /// <param name="bound">The least value.</param>
    /// <returns>The bounded domain.</returns>
    public Integers<T> AtLeast(T bound) => Bounded($"AtLeast({Shown(bound)})", bound, max);

    /// <summary><paramref name="bound"/> or less.</summary>
    /// <param name="bound">The most value.</param>
    /// <returns>The bounded domain.</returns>
    public Integers<T> AtMost(T bound) => Bounded($"AtMost({Shown(bound)})", min, bound);

    /// <summary>More than <paramref name="bound"/>.</summary>
    /// <param name="bound">The value every one drawn is above.</param>
    /// <returns>The bounded domain.</returns>
    public Integers<T> GreaterThan(T bound) =>
        Key(bound) == Key(IntegerNumbers<T>.MaxValue)
            ? Beyond($"GreaterThan({Shown(bound)})", "greater than", bound)
            : Bounded($"GreaterThan({Shown(bound)})", FromKey(Key(bound) + 1), max);

    /// <summary>Less than <paramref name="bound"/>.</summary>
    /// <param name="bound">The value every one drawn is below.</param>
    /// <returns>The bounded domain.</returns>
    public Integers<T> LessThan(T bound) =>
        Key(bound) == Key(IntegerNumbers<T>.MinValue)
            ? Beyond($"LessThan({Shown(bound)})", "less than", bound)
            : Bounded($"LessThan({Shown(bound)})", min, FromKey(Key(bound) - 1));

    /// <summary>
    /// This domain without <paramref name="values"/>, each stepped over by its index, so the rest
    /// are drawn in the same order and a shrink never lands on one. Refused if none is left.
    /// </summary>
    /// <param name="values">The values left out.</param>
    /// <returns>The domain without them.</returns>
    public new Integers<T> Excluding(params T[] values) =>
        new(min, max, [.. excluded, .. values],
            (basis, $"{written}.Excluding({string.Join(", ", values.Select(Shown))})"), refusal);

    /// <summary>These integers without <paramref name="values"/>, as <see cref="Excluding"/> says, where a domain of any type asks.</summary>
    private protected override Domain<T> Without(T[] values) => Excluding(values);

    private Integers<T> Bounded(string word, T least, T most)
    {
        var said = $"{written}.{word}";
        if (refusal is null && Key(least) <= Key(most))
        {
            return new Integers<T>(least, most, excluded, (basis, said), null);
        }
        var noValues = $"proptastic: {said} has no values, because {Shown(least)} is above {Shown(most)}.\n"
            + $"Swap the bounds, or drop one:\n  {basis}.AtLeast({Shown(most)}).AtMost({Shown(least)})";
        return new Integers<T>(min, max, excluded, (basis, said), refusal ?? noValues);
    }

    private Integers<T> Beyond(string word, string relation, T bound)
    {
        var said = $"{written}.{word}";
        var none = $"proptastic: {said} has no values, because no {typeof(T).Name} is {relation} {Shown(bound)}.";
        return new Integers<T>(min, max, excluded, (basis, said), refusal ?? none);
    }

    private static string Shown(T value) => IntegerNumbers<T>.Shown(value);

    /// <summary>The least <typeparamref name="T"/>, or its default where it's refused.</summary>
    // a refused T is never drawn, so its default only stands in; on .NET 10 none is refused
    private static T Least => IntegerNumbers<T>.Refused is null ? IntegerNumbers<T>.MinValue : default!;

    /// <summary>The most <typeparamref name="T"/>, or its default where it's refused.</summary>
    // a refused T is never drawn, so its default only stands in; on .NET 10 none is refused
    private static T Most => IntegerNumbers<T>.Refused is null ? IntegerNumbers<T>.MaxValue : default!;

    /// <summary>An unsigned 128-bit image of the integer that keeps its order: a signed one's top bit flipped, so the least is key 0.</summary>
    internal static UInt128 Key(T value) => IntegerNumbers<T>.Key(value);

    /// <summary>The integer keyed <paramref name="key"/>.</summary>
    internal static T FromKey(UInt128 key) => IntegerNumbers<T>.FromKey(key);
}
