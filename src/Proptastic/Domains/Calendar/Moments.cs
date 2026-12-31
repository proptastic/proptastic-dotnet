using System;
using System.Collections.Generic;

namespace Proptastic;

/// <summary>A day and a nanosecond on it, with no zone.</summary>
internal readonly record struct Stamp(Day Day, Time Time) : IComparable<Stamp>
{
    /// <summary>Ticks in a day.</summary>
    private const long TicksADay = TimeSpan.TicksPerDay;

    /// <summary><see cref="DateTime.Ticks"/> at 1 January 1970, where a <c>Day</c> counts from.</summary>
    private static readonly long EpochTicks = DateTime.UnixEpoch.Ticks;

    /// <summary>The first nanosecond of the tick <paramref name="ticks"/> from 0001-01-01.</summary>
    internal static Stamp Of(long ticks)
    {
        var fromEpoch = ticks - EpochTicks;
        var day = Math.DivRem(fromEpoch, TicksADay, out var into);
        if (into < 0)
        {
            (day, into) = (day - 1, into + TicksADay);
        }
        return new(new Day(day), new Time((ulong)into * Time.Tick));
    }

    /// <summary>The last nanosecond of the tick <paramref name="ticks"/>, what an upper bound at it reaches.</summary>
    internal static Stamp Through(long ticks)
    {
        var first = Of(ticks);
        return first with { Time = new Time(first.Time.Nanos + Time.Tick - 1) };
    }

    /// <summary>The ticks from 0001-01-01 this stamp floors to.</summary>
    internal long Ticks => EpochTicks + Day.Number * TicksADay + (long)(Time.Nanos / Time.Tick);

    /// <summary>This stamp with its time at the first nanosecond of its tick, as a bound is said.</summary>
    internal Stamp Floored => new(Day, Time.Floored);

    /// <summary>The nanosecond after this one, or before it, crossing midnight.</summary>
    internal Stamp Moved(bool later) => (later, Time.Nanos) switch
    {
        (true, Time.Day - 1) => new(Day.Plus(1), new Time(0)),
        (true, var nanos) => new(Day, new Time(nanos + 1)),
        (false, 0) => new(Day.Plus(-1), new Time(Time.Day - 1)),
        (false, var nanos) => new(Day, new Time(nanos - 1)),
    };

    public int CompareTo(Stamp other) => Day == other.Day ? Time.CompareTo(other.Time) : Day.CompareTo(other.Day);

    public static bool operator <(Stamp left, Stamp right) => left.CompareTo(right) < 0;

    public static bool operator >(Stamp left, Stamp right) => left.CompareTo(right) > 0;

    public static bool operator <=(Stamp left, Stamp right) => left.CompareTo(right) <= 0;

    public static bool operator >=(Stamp left, Stamp right) => left.CompareTo(right) >= 0;

    /// <summary>As ISO 8601 writes it, the way Java's <c>LocalDateTime</c> does: <c>2001-01-01T00:00</c>.</summary>
    public override string ToString() => $"{Day}T{Time}";

    /// <summary>As Java's <c>Instant</c> writes it (decision 117): <c>2001-01-01T00:00:00Z</c>, its seconds always.</summary>
    internal string Instant()
    {
        var time = Time.ToString();
        return $"{Day}T{(time.Length == 5 ? time + ":00" : time)}Z";
    }
}

/// <summary>
/// The date-times a domain draws from, and how: a day as dates draw it, with its calendar edges,
/// then a time on it as the clock draws it, from or to a bound's time on the bound's own day.
/// </summary>
internal sealed class Moments : Domain<Stamp>
{
    private readonly string said;
    private readonly Stamp? low;
    private readonly Stamp? high;
    private readonly (ulong Step, string Said)? grid;
    private readonly Days days;

    /// <summary>
    /// The date-times between <paramref name="bounds"/>, on <paramref name="grid"/>'s step where
    /// there is one, a domain written as <paramref name="said"/>; an unsaid bound as dates take
    /// one, within <paramref name="limits"/>. A low bound off the grid moves to its next point.
    /// Refused with none, or a step that doesn't divide a day.
    /// </summary>
    internal Moments(string said, (Stamp? Low, Stamp? High) bounds, (ulong Step, string Said)? grid, (Day First, Day Last) limits)
    {
        this.said = said;
        this.grid = grid;
        (low, high) = bounds;
        if (grid is { } on)
        {
            Clock.DividesADay(said, on.Step, on.Said);
            low = low is { } from ? OnGridFrom(from, on.Step) : null;
        }
        if (low is { } least && high is { } most && least > most)
        {
            throw new ArgumentException(
                $"proptastic: {said} has no values, because {least.Floored} is after {most.Floored}.\nSwap the bounds, or drop one.");
        }
        days = Days.Of(said, (low?.Day, high?.Day), [], limits);
    }

    internal override string Shape => said;

    /// <summary>The first and last days it draws.</summary>
    internal (Day Min, Day Max) Bounds => days.Bounds;

    public override Stamp Draw(Source source)
    {
        var mark = source.Mark;
        var day = days.Draw(source);
        // No edge and its place: an edge's class and member say nothing of the day before.
        if (source.Mark == mark + 2)
        {
            source.TimeFollows();
        }
        return new Stamp(day, TimesOn(day).Draw(source));
    }

    /// <summary>The day's choices, then the time's on it.</summary>
    internal override IReadOnlyList<ulong>? PlainChoices(Stamp value) =>
        days.PlainChoices(value.Day) is { } day && TimesOn(value.Day).PlainChoices(value.Time) is { } time ? [.. day, .. time] : null;

    /// <summary>The times allowed on <paramref name="day"/>: all of them, but on a bound's own day, from or to the bound's.</summary>
    private Clock TimesOn(Day day)
    {
        var from = low is { } least && least.Day == day ? least.Time : new Time(0);
        var to = high is { } most && most.Day == day ? most.Time : new Time(Time.Day - 1);
        return new Clock(said, (from, to), grid);
    }

    /// <summary>The first point of the grid at or after <paramref name="stamp"/>: on its day, or the next midnight.</summary>
    private static Stamp OnGridFrom(Stamp stamp, ulong step)
    {
        var first = (stamp.Time.Nanos + step - 1) / step * step;
        return first >= Time.Day ? new(stamp.Day.Plus(1), new Time(0)) : new(stamp.Day, new Time(first));
    }
}

/// <summary>
/// Dates and times between bounds, on a grid where there's a step: what <c>DateTimes()</c> and
/// <c>Instants()</c> are made of, each bound a .NET tick standing for the 100 ns it covers.
/// </summary>
internal sealed record Stamps(string Said, Stamp? Low, Stamp? High, (ulong Step, string Said)? Grid)
{
    /// <summary>The days <see cref="DateTime"/> holds, 0001-01-01 to 9999-12-31.</summary>
    private static readonly (Day, Day) Limits = (Dates.DayOf(DateOnly.MinValue), Dates.DayOf(DateOnly.MaxValue));

    internal Moments Drawn { get; } = new(Said, (Low, High), Grid, Limits);

    internal Stamps AtLeast(long ticks, string at) => new($"{Said}.AtLeast({at})", Stamp.Of(ticks), High, Grid);

    internal Stamps AtMost(long ticks, string at) => new($"{Said}.AtMost({at})", Low, Stamp.Through(ticks), Grid);

    internal Stamps GreaterThan(long ticks, string at)
    {
        var said = $"{Said}.GreaterThan({at})";
        return Within(Stamp.Through(ticks).Moved(true)) is { } later
            ? new(said, later, High, Grid)
            : throw new ArgumentException($"proptastic: {said} has no values, because none is later than {at}.");
    }

    internal Stamps LessThan(long ticks, string at)
    {
        var said = $"{Said}.LessThan({at})";
        return Within(Stamp.Of(ticks).Moved(false)) is { } sooner
            ? new(said, Low, sooner, Grid)
            : throw new ArgumentException($"proptastic: {said} has no values, because none is sooner than {at}.");
    }

    internal Stamps Every(TimeSpan step)
    {
        var stepSaid = step.ToString("c", System.Globalization.CultureInfo.InvariantCulture);
        var nanos = step.Ticks > 0 ? (ulong)step.Ticks * Time.Tick : 0;
        return new($"{Said}.Every({stepSaid})", Low, High, (nanos, stepSaid));
    }

    private static Stamp? Within(Stamp stamp) => stamp.Day >= Limits.Item1 && stamp.Day <= Limits.Item2 ? stamp : null;
}
