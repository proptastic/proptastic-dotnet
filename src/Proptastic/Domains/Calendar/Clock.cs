using System;
using System.Collections.Generic;
using System.Globalization;

namespace Proptastic;

/// <summary>
/// A time of day as its nanosecond from midnight, <c>0</c> to a day less one, as every edition
/// draws it. .NET holds a time in 100 ns ticks, so a tick stands for the hundred nanoseconds it
/// covers: a draw's nanosecond floors to its tick, an upper bound is its tick's last nanosecond, and
/// the choices are the other editions' (N2).
/// </summary>
internal readonly record struct Time(ulong Nanos) : IComparable<Time>
{
    /// <summary>Nanoseconds in a second.</summary>
    internal const ulong Second = 1_000_000_000;

    /// <summary>Nanoseconds in a day: a step must divide it.</summary>
    internal const ulong Day = 86_400 * Second;

    /// <summary>Nanoseconds in a .NET tick.</summary>
    internal const ulong Tick = 100;

    /// <summary>The day's last tick, 23:59:59.9999999.</summary>
    internal const long LastTick = (long)(Day / Tick) - 1;

    /// <summary>
    /// The first nanosecond of <paramref name="time"/>'s tick. A time of day is a
    /// <c>TimeSpan</c> on .NET Standard 2.1, which has no <c>TimeOnly</c>: one outside the day
    /// is refused, as <c>TimeOnly</c> refuses it.
    /// </summary>
    internal static Time Of(TimeOnly time) =>
        time.Ticks is >= 0 and <= LastTick
            ? new((ulong)time.Ticks * Tick)
            : throw new ArgumentOutOfRangeException(nameof(time), time, "proptastic: a time of day is from midnight to the day's last tick");

    /// <summary>The last nanosecond of <paramref name="time"/>'s tick, what an upper bound at it reaches.</summary>
    internal static Time Through(TimeOnly time) => new(Of(time).Nanos + Tick - 1);

    /// <summary>The first nanosecond of this one's tick, as a bound is said.</summary>
    internal Time Floored => new(Nanos - Nanos % Tick);

    /// <summary>The time of day this nanosecond floors to.</summary>
    internal TimeOnly ToTimeOnly() => new((long)(Nanos / Tick));

    public int CompareTo(Time other) => Nanos.CompareTo(other.Nanos);

    public static bool operator <(Time left, Time right) => left.Nanos < right.Nanos;

    public static bool operator >(Time left, Time right) => left.Nanos > right.Nanos;

    public static bool operator <=(Time left, Time right) => left.Nanos <= right.Nanos;

    public static bool operator >=(Time left, Time right) => left.Nanos >= right.Nanos;

    /// <summary>
    /// As ISO 8601 writes it, the way <c>java.time</c> does (decision 117): <c>09:30</c>,
    /// <c>09:30:15</c>, <c>09:30:15.250</c>, a fraction's digits in threes, as few as it needs.
    /// </summary>
    public override string ToString()
    {
        var seconds = Nanos / Second;
        var nanos = Nanos % Second;
        var text = string.Create(CultureInfo.InvariantCulture, $"{seconds / 3_600:00}:{seconds / 60 % 60:00}");
        if (seconds % 60 == 0 && nanos == 0)
        {
            return text;
        }
        text += string.Create(CultureInfo.InvariantCulture, $":{seconds % 60:00}");
        return nanos switch
        {
            0 => text,
            _ when nanos % 1_000_000 == 0 => text + string.Create(CultureInfo.InvariantCulture, $".{nanos / 1_000_000:000}"),
            _ when nanos % 1_000 == 0 => text + string.Create(CultureInfo.InvariantCulture, $".{nanos / 1_000:000000}"),
            _ => text + string.Create(CultureInfo.InvariantCulture, $".{nanos:000000000}"),
        };
    }
}

/// <summary>
/// The times a time-of-day domain draws from, and how: on a grid of whole steps from midnight, by
/// the point's place from the first, or any time between two bounds, a second each as likely as
/// another, then one try in 8 its fraction.
/// </summary>
internal sealed class Clock : Domain<Time>
{
    /// <summary>How often a time has a fraction of a second: one try in 8.</summary>
    private const double Fraction = 1.0 / 8;

    private readonly Time low;
    private readonly Time high;
    private readonly ulong? step;
    private readonly ulong first;
    private readonly Whole whole;

    /// <summary>
    /// The times from <paramref name="bounds"/>' low to its high, on <paramref name="grid"/>'s step
    /// where there is one, a domain written as <paramref name="said"/>. Refused with none, or a
    /// step that doesn't divide a day.
    /// </summary>
    internal Clock(string said, (Time Low, Time High) bounds, (ulong Step, string Said)? grid)
    {
        (low, high) = bounds;
        if (low > high)
        {
            throw new ArgumentException($"proptastic: {said} has no values, because {low.Floored} is after {high.Floored}.\nSwap the bounds, or drop one.");
        }
        if (grid is null)
        {
            whole = new Whole(low.Nanos / Time.Second, high.Nanos / Time.Second, 0);
            return;
        }
        var (every, everySaid) = grid.Value;
        step = DividesADay(said, every, everySaid);
        first = (low.Nanos + every - 1) / every;
        var last = high.Nanos / every;
        if (first > last)
        {
            throw new ArgumentException($"proptastic: {said} has no values: no time between its bounds is a whole {everySaid} from midnight");
        }
        whole = new Whole(0, last - first, 0);
    }

    internal override string Shape => "Clock";

    /// <summary><paramref name="step"/>, refused unless it divides a day, so its grid is the same every day.</summary>
    internal static ulong DividesADay(string said, ulong step, string stepSaid) =>
        step == 0 || Time.Day % step != 0
            ? throw new ArgumentException(
                $"proptastic: {said} takes a step that divides a day, so its grid is the same every day: {stepSaid} doesn't")
            : step;

    public override Time Draw(Source source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (step is { } every)
        {
            return new Time((first + (ulong)whole.Evenly(source)) * every);
        }
        var second = (ulong)whole.Evenly(source);
        var (least, most) = NanosOn(second);
        var nanos = least == most || !source.Flag(Fraction) ? least : least + source.Choice(most - least);
        return new Time(second * Time.Second + nanos);
    }

    /// <summary>The grid point's place, or the second and whether it has a fraction, and the fraction.</summary>
    internal override IReadOnlyList<ulong>? PlainChoices(Time value)
    {
        if (step is { } every)
        {
            return value.Nanos % every != 0 || value.Nanos / every < first ? null : whole.ChoicesOf(value.Nanos / every - first);
        }
        var second = value.Nanos / Time.Second;
        var nanos = value.Nanos % Time.Second;
        var (least, most) = NanosOn(second);
        if (nanos < least || nanos > most || whole.ChoicesOf(second) is not { } index)
        {
            return null;
        }
        ulong[] fraction = least == most ? [] : nanos == least ? [0] : [1, nanos - least];
        return [.. index, .. fraction];
    }

    /// <summary>The nanoseconds a time of <paramref name="second"/> can have, from the low bound's on its second to the high bound's on its.</summary>
    private (ulong Least, ulong Most) NanosOn(ulong second) =>
        (second == low.Nanos / Time.Second ? low.Nanos % Time.Second : 0,
            second == high.Nanos / Time.Second ? high.Nanos % Time.Second : Time.Second - 1);
}
