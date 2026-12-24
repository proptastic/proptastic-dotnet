using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Proptastic;

/// <summary>
/// A length of time as its whole seconds, toward negative infinity, and the nanoseconds after
/// them, 0 to 999,999,999: so every edition's lengths, signed or not, compare as these do.
/// </summary>
internal readonly record struct Lapse(long Seconds, uint Nanos) : IComparable<Lapse>
{
    /// <summary>Nanoseconds in a second.</summary>
    internal const uint Second = 1_000_000_000;

    /// <summary>Nanoseconds in a .NET tick.</summary>
    private const uint Tick = 100;

    /// <summary>A whole number of seconds.</summary>
    internal static Lapse Whole(long seconds) => new(seconds, 0);

    /// <summary>The first nanosecond of <paramref name="length"/>'s tick.</summary>
    internal static Lapse Of(TimeSpan length)
    {
        var seconds = Math.DivRem(length.Ticks, TimeSpan.TicksPerSecond, out var ticks);
        return ticks < 0 ? new(seconds - 1, (uint)(ticks + TimeSpan.TicksPerSecond) * Tick) : new(seconds, (uint)ticks * Tick);
    }

    /// <summary>The last nanosecond of <paramref name="length"/>'s tick, what an upper bound at it reaches.</summary>
    internal static Lapse Through(TimeSpan length)
    {
        var first = Of(length);
        return first with { Nanos = first.Nanos + Tick - 1 };
    }

    /// <summary>The length this floors to, to its tick.</summary>
    internal TimeSpan ToTimeSpan() => TimeSpan.FromTicks(Seconds * TimeSpan.TicksPerSecond + Nanos / Tick);

    /// <summary>This length at the first nanosecond of the next tick, unless it's the first of its own: a low bound every draw floors at or above.</summary>
    internal Lapse Ceiled => (Nanos % Tick, Floored.Nanos + Tick) switch
    {
        (0, _) => this,
        (_, Second) => Whole(Seconds + 1),
        (_, var next) => this with { Nanos = next },
    };

    /// <summary>This length at the first nanosecond of its tick, as a bound is said.</summary>
    internal Lapse Floored => this with { Nanos = Nanos - Nanos % Tick };

    /// <summary>The length a nanosecond longer, or shorter.</summary>
    internal Lapse Step(bool longer) => (longer, Nanos) switch
    {
        (true, Second - 1) => Whole(Seconds + 1),
        (true, var nanos) => this with { Nanos = nanos + 1 },
        (false, 0) => new(Seconds - 1, Second - 1),
        (false, var nanos) => this with { Nanos = nanos - 1 },
    };

    /// <summary>The same length the other way.</summary>
    internal Lapse Negated() => Nanos == 0 ? Whole(-Seconds) : new(-Seconds - 1, Second - Nanos);

    public int CompareTo(Lapse other) => Seconds == other.Seconds ? Nanos.CompareTo(other.Nanos) : Seconds.CompareTo(other.Seconds);

    public static bool operator <(Lapse left, Lapse right) => left.CompareTo(right) < 0;

    public static bool operator >(Lapse left, Lapse right) => left.CompareTo(right) > 0;

    public static bool operator <=(Lapse left, Lapse right) => left.CompareTo(right) <= 0;

    public static bool operator >=(Lapse left, Lapse right) => left.CompareTo(right) >= 0;

    /// <summary>
    /// As Java's <c>Duration</c> writes it (decision 117): <c>PT0S</c>; the hours, minutes and
    /// seconds there are, <c>PT25H</c> or <c>PT1M30.5S</c>, the fraction without its trailing
    /// zeros; and each part of a negative length negative, <c>PT-1M-30S</c> or <c>PT-0.5S</c>.
    /// </summary>
    public override string ToString()
    {
        if (Seconds == 0 && Nanos == 0)
        {
            return "PT0S";
        }
        var towardZero = Seconds < 0 && Nanos > 0 ? Seconds + 1 : Seconds;
        var (hours, minutes, rest) = (towardZero / 3_600, towardZero % 3_600 / 60, towardZero % 60);
        var text = new StringBuilder("PT");
        text.Append(hours != 0 ? string.Create(CultureInfo.InvariantCulture, $"{hours}H") : "");
        text.Append(minutes != 0 ? string.Create(CultureInfo.InvariantCulture, $"{minutes}M") : "");
        return rest == 0 && Nanos == 0 ? text.ToString() : text.Append(SecondsWritten(rest)).ToString();
    }

    /// <summary>The seconds part, <paramref name="rest"/> and the fraction, negative where the length is: <c>-0.5S</c>.</summary>
    private string SecondsWritten(long rest)
    {
        var sign = Seconds < 0 && rest == 0 ? "-" : "";
        var fraction = Nanos == 0 ? "" : string.Create(CultureInfo.InvariantCulture, $".{(Seconds < 0 ? Second - Nanos : Nanos):000000000}").TrimEnd('0');
        return string.Create(CultureInfo.InvariantCulture, $"{sign}{rest}{fraction}S");
    }
}

/// <summary>
/// Signed lengths of time, as <see cref="TimeSpan"/>: made by <c>Durations()</c>. Within any two
/// instants of the dates' window, 73,414 days either way, unless bounded: whole seconds most tries,
/// a fraction of a second one try in 8, and about one try in five an edge, each either way: zero,
/// a tick, a second, 23 hours, a day or 25 hours. A counterexample shrinks toward zero, or the bound
/// nearest it (decision 81). A length is drawn to the nanosecond, as every edition draws it, and
/// floors to its 100 ns tick.
/// </summary>
public sealed class Durations : Domain<TimeSpan>
{
    /// <summary>How often a draw is an edge: the contract's <c>calendar.edgeShare</c>.</summary>
    private const double EdgeShare = 0.2;

    /// <summary>How often a length has a fraction of a second: one try in 8.</summary>
    private const double Fraction = 1.0 / 8;

    /// <summary>Seconds in a day.</summary>
    private const long Day = 86_400;

    /// <summary>The longest a length is unless bounded: the dates' window, 73,414 days, less a nanosecond.</summary>
    private static readonly Lapse Longest = new(73_414 * Day - 1, Lapse.Second - 1);

    /// <summary>
    /// The edges, the shortest first: zero, one unit (a tick, the least <see cref="TimeSpan"/>
    /// holds, where an edition with nanoseconds has a nanosecond), a second, 23 hours, a day and 25
    /// hours.
    /// </summary>
    private static new readonly Lapse[] Edges =
        [Lapse.Whole(0), new(0, 100), Lapse.Whole(1), Lapse.Whole(23 * 3_600), Lapse.Whole(Day), Lapse.Whole(25 * 3_600)];

    private readonly string said;
    private readonly (Lapse Low, Lapse High) bounds;
    private readonly Whole seconds;

    /// <summary>The edges within the bounds, the shortest first, each either way.</summary>
    private readonly Lapse[] edges;

    private Durations(string said, (Lapse Low, Lapse High) bounds)
    {
        if (bounds.Low > bounds.High)
        {
            throw new ArgumentException(
                $"proptastic: {said} has no values, because {bounds.Low.Floored} is after {bounds.High.Floored}.\nSwap the bounds, or drop one.");
        }
        this.said = said;
        this.bounds = bounds;
        seconds = new Whole(Key(bounds.Low.Seconds), Key(bounds.High.Seconds), Whole.SignBit);
        edges = [.. Edges.SelectMany(edge => new[] { edge, edge.Negated() }).Where(edge => edge >= bounds.Low && edge <= bounds.High).Distinct()];
    }

    /// <summary>
    /// 73,414 days less a nanosecond either way, as every edition's; the shortest at its next tick,
    /// so a draw that floors to its tick stays within.
    /// </summary>
    internal static Durations All() => new("Durations()", (Longest.Negated().Ceiled, Longest));

    internal override string Shape => said;

    /// <summary>These lengths, <paramref name="length"/> or longer.</summary>
    /// <param name="length">The shortest.</param>
    /// <returns>The lengths.</returns>
    public Durations AtLeast(TimeSpan length) => new(Word(nameof(AtLeast), length), (Lapse.Of(length), bounds.High));

    /// <summary>These lengths, <paramref name="length"/> or shorter.</summary>
    /// <param name="length">The longest.</param>
    /// <returns>The lengths.</returns>
    public Durations AtMost(TimeSpan length) => new(Word(nameof(AtMost), length), (bounds.Low, Lapse.Through(length)));

    /// <summary>These lengths, longer than <paramref name="length"/>: from the tick after it.</summary>
    /// <param name="length">The tick before the shortest.</param>
    /// <returns>The lengths.</returns>
    public Durations GreaterThan(TimeSpan length)
    {
        var word = Word(nameof(GreaterThan), length);
        return length == TimeSpan.MaxValue
            ? throw new ArgumentException($"proptastic: {word} has no values, because no length is longer than {Lapse.Of(length)}.")
            : new(word, (Lapse.Through(length).Step(true), bounds.High));
    }

    /// <summary>These lengths, shorter than <paramref name="length"/>: to the tick before it.</summary>
    /// <param name="length">The tick after the longest.</param>
    /// <returns>The lengths.</returns>
    public Durations LessThan(TimeSpan length)
    {
        var word = Word(nameof(LessThan), length);
        return length == TimeSpan.MinValue
            ? throw new ArgumentException($"proptastic: {word} has no values, because no length is shorter than {Lapse.Of(length)}.")
            : new(word, (bounds.Low, Lapse.Of(length).Step(false)));
    }

    /// <summary>Whether it's an edge, where any is in range, then which, or a whole second and perhaps its fraction.</summary>
    public override TimeSpan Draw(Source source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var mark = source.Mark;
        if (edges.Length > 0 && source.Edge(EdgeShare))
        {
            var edge = edges[(int)source.Even((ulong)edges.Length - 1)].ToTimeSpan();
            source.Plainly(mark, source.Checked(this, edge, PlainChoices(edge)));
            return edge;
        }
        var second = (long)(Int128)(seconds.Draw(source) ^ Whole.SignBit);
        var (least, most) = NanosOn(second);
        var nanos = least == most || !source.Flag(Fraction) ? least : least + (uint)source.Choice(most - least);
        return new Lapse(second, nanos).ToTimeSpan();
    }

    /// <summary>Whether there's an edge, then the length's seconds and any fraction.</summary>
    internal override IReadOnlyList<ulong>? PlainChoices(TimeSpan value)
    {
        var (second, nanos) = Lapse.Of(value);
        var (least, most) = NanosOn(second);
        if (nanos < least || nanos > most || seconds.ChoicesOf(Key(second)) is not { } index)
        {
            return null;
        }
        ulong[] fraction = least == most ? [] : nanos == least ? [0] : [1, nanos - least];
        return edges.Length > 0 ? [0, .. index, .. fraction] : [.. index, .. fraction];
    }

    /// <summary>The nanoseconds a length of <paramref name="second"/> whole seconds can have, from the low bound's on its second to the high bound's on its.</summary>
    private (uint Least, uint Most) NanosOn(long second) =>
        (second == bounds.Low.Seconds ? bounds.Low.Nanos : 0, second == bounds.High.Seconds ? bounds.High.Nanos : Lapse.Second - 1);

    private static UInt128 Key(long second) => (UInt128)(Int128)second ^ Whole.SignBit;

    private string Word(string word, TimeSpan length) => $"{said}.{word}({Lapse.Of(length)})";
}
