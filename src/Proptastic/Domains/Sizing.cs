using System;
using System.Globalization;

namespace Proptastic;

/// <summary>
/// How a domain's sizes are named where it refuses one: a collection's <c>OfSize</c> and
/// <c>size</c>, or a string's <c>OfLength</c> and <c>length</c>.
/// </summary>
internal sealed record SizeWords(string Word, string Noun, string Average)
{
    internal static readonly SizeWords Sizes = new("OfSize", "size", "AverageSize");
    internal static readonly SizeWords Lengths = new("OfLength", "length", "AverageLength");
}

/// <summary>
/// A collection's least and most elements, the average size asked for, if any, and why it has no
/// sizes, if it has none.
/// </summary>
internal sealed record Sizing
{
    /// <summary>The longest a collection is unless sized.</summary>
    internal const int MaxSize = 100;

    /// <summary>A collection's chance of one more element past its least, at random: about 7 more on average.</summary>
    internal const double MoreChance = 0.875;

    internal int Least { get; init; }
    internal int Most { get; init; } = MaxSize;
    internal double? Average { get; init; }
    internal string? Refusal { get; init; }
    internal SizeWords Words { get; init; } = SizeWords.Sizes;

    /// <summary>The sizes as a domain's shape writes them: <c>[0,100]</c>, and <c>~7</c> for an average.</summary>
    internal string Shape =>
        FormattableString.Invariant($"[{Least},{Most}]") + (Average is { } average ? "~" + average.ToString("R", System.Globalization.CultureInfo.InvariantCulture) : "");

    /// <summary>
    /// Sized from <paramref name="lower"/> to <paramref name="upper"/>, either unsaid, written as
    /// <paramref name="written"/>. An unsaid upper bound is 100 or twice the lower, whichever is
    /// more, so a large least still varies. A refusal suggests the bounds swapped as they were
    /// written: as <see cref="Bound"/>s where <paramref name="bounds"/>, else as named numbers.
    /// </summary>
    internal Sizing Of(int? lower, int? upper, string written, bool bounds = false)
    {
        var least = lower ?? 0;
        var most = upper ?? (least > int.MaxValue / 2 ? int.MaxValue : Math.Max(2 * least, MaxSize));
        if (least < 0 || most < 0)
        {
            return this with { Refusal = Refusal ?? $"proptastic: {written} has no {Words.Noun}s, because a {Words.Noun} is 0 or more." };
        }
        if (least > most)
        {
            var swapped = $"proptastic: {written} has no {Words.Noun}s, because {least} is above {most}.\n"
                + $"Swap the bounds, or drop one:\n  {Words.Word}({(bounds ? $"AtLeast({most}), AtMost({least})" : $"atLeast: {most}, atMost: {least}")})";
            return this with { Refusal = Refusal ?? swapped };
        }
        return this with { Least = least, Most = most };
    }

    /// <summary>At least one element.</summary>
    internal Sizing NonEmpty() => this with { Least = Math.Max(Least, 1), Most = Math.Max(Most, 1) };

    /// <summary>About <paramref name="average"/> elements on average, within the bounds; refused unless it's 0 or more and finite.</summary>
    internal Sizing Averaging(double average) =>
        average >= 0 && double.IsFinite(average)
            ? this with { Average = average }
            : this with
            {
                Refusal = Refusal ?? $"proptastic: {Words.Average}() needs a {Words.Noun} of 0 or more, not {average.ToString(CultureInfo.InvariantCulture)}.",
            };

    /// <summary>
    /// The chance of one more element past the least: 7 in 8, or what the average needs. Each
    /// element past the least is one more flag, so the extra is geometric, its mean p / (1 - p).
    /// </summary>
    internal double More
    {
        get
        {
            if (Average is not { } average)
            {
                return MoreChance;
            }
            var extra = Math.Max(average - Least, 0);
            return extra / (extra + 1);
        }
    }

    /// <summary>How <paramref name="word"/> with <paramref name="bounds"/> writes itself where a refusal quotes it: <c>OfSize(AtLeast(50), AtMost(1))</c>.</summary>
    internal static string Written(string word, Bound[] bounds) => $"{word}({string.Join(", ", (object[])bounds)})";

    /// <summary>How the size words write themselves where a refusal quotes them.</summary>
    internal static string Written(int? atLeast, int? atMost) =>
        (atLeast, atMost) switch
        {
            ({ } least, { } most) => $"OfSize(atLeast: {least}, atMost: {most})",
            ({ } least, null) => $"OfSize(atLeast: {least})",
            (null, { } most) => $"OfSize(atMost: {most})",
            _ => "OfSize()",
        };
}

/// <summary>A collection's domain: <c>OfSize</c>, <c>NonEmpty</c> and <c>AverageSize</c> are the same on each.</summary>
/// <typeparam name="T">What the domain draws.</typeparam>
/// <typeparam name="TSelf">The domain's own type, which the size words return.</typeparam>
public abstract class Sized<T, TSelf> : Domain<T>
    where TSelf : Sized<T, TSelf>
{
    internal Sized(Sizing sizing)
    {
        Sizing = sizing;
    }

    /// <summary>Its least and most elements, and its average size.</summary>
    internal Sizing Sizing { get; }

    /// <summary>This domain, sized as <paramref name="sizing"/> says: what the size words return.</summary>
    internal abstract TSelf Resized(Sizing sizing);

    /// <summary>Exactly <paramref name="count"/> elements.</summary>
    /// <param name="count">The size.</param>
    /// <returns>The sized domain.</returns>
    /// <example>
    /// <code>
    /// ForAll(Lists(Integers()).OfSize(3))
    ///     .Check(xs => Assert.Equal(3, xs.Count));
    /// </code>
    /// </example>
    public TSelf OfSize(int count) => Resized(Sizing.Of(count, count, $"OfSize({count})"));

    /// <summary>
    /// From <paramref name="atLeast"/> to <paramref name="atMost"/> elements, either left out:
    /// <c>OfSize(atLeast: 1, atMost: 50)</c>, the same as <c>OfSize(AtLeast(1), AtMost(50))</c>.
    /// A least without a most is at most 100 or twice the least, whichever is more.
    /// </summary>
    /// <param name="atLeast">The least size.</param>
    /// <param name="atMost">The most size.</param>
    /// <returns>The sized domain.</returns>
    public TSelf OfSize(int? atLeast = null, int? atMost = null) =>
        Resized(Sizing.Of(atLeast, atMost, Sizing.Written(atLeast, atMost)));

    /// <summary>
    /// Within <paramref name="bound"/>: <c>OfSize(AtLeast(1))</c> or <c>OfSize(AtMost(50))</c>, the
    /// same as <c>OfSize(atLeast: 1)</c> or <c>OfSize(atMost: 50)</c>. A least without a most is at
    /// most 100 or twice the least, whichever is more.
    /// </summary>
    /// <param name="bound">The least or the most size.</param>
    /// <returns>The sized domain.</returns>
    public TSelf OfSize(Bound bound) => OfSize([bound]);

    /// <summary>
    /// Within both bounds: <c>OfSize(AtLeast(1), AtMost(50))</c>, the same as
    /// <c>OfSize(atLeast: 1, atMost: 50)</c>; where both say one end, the second.
    /// </summary>
    /// <param name="first">The least or the most size.</param>
    /// <param name="second">The other.</param>
    /// <returns>The sized domain.</returns>
    public TSelf OfSize(Bound first, Bound second) => OfSize([first, second]);

    /// <summary>At least one element.</summary>
    /// <returns>The sized domain.</returns>
    /// <example>
    /// <code>
    /// ForAll(Lists(Integers()).NonEmpty())
    ///     .Check(xs => Assert.Equal(xs.Max(), xs.Order().Last()));
    /// </code>
    /// </example>
    public TSelf NonEmpty() => Resized(Sizing.NonEmpty());

    /// <summary>About <paramref name="average"/> elements on average, within the bounds.</summary>
    /// <param name="average">The average size.</param>
    /// <returns>The sized domain.</returns>
    /// <example>
    /// <code>
    /// ForAll(Lists(Integers()).AverageSize(100))
    ///     .Check(xs => Assert.Equal(xs.Count, xs.Order().Count()));
    /// </code>
    /// </example>
    public TSelf AverageSize(double average) => Resized(Sizing.Averaging(average));

    private TSelf OfSize(Bound[] bounds)
    {
        foreach (var bound in bounds)
        {
            ArgumentNullException.ThrowIfNull(bound);
        }
        var (least, most) = Bound.Ends(bounds);
        return Resized(Sizing.Of(least, most, Sizing.Written("OfSize", bounds), bounds: true));
    }
}
