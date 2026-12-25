using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Proptastic;

/// <summary>
/// Times of day, as <see cref="TimeOnly"/>: made by <c>Times()</c>. From midnight to the day's last
/// tick unless bounded, drawn as a second of the day, then one try in 8 a fraction of a second, or
/// with <see cref="Every"/> on a grid of whole steps from midnight. About one try in five it's an
/// edge, each in range and on the grid as likely as another: midnight, half a microsecond and half
/// a millisecond after it, 00:59:59, 11:59:59, noon, 12:59:59, 13:00, 23:59:59, the half millisecond
/// and half microsecond before midnight, and the day's last tick. A counterexample
/// shrinks toward midnight, the fraction first, or the bound nearest it. A time is drawn to the
/// nanosecond, as every edition draws it, and floors to its 100 ns tick.
/// </summary>
public sealed class Times : Domain<TimeOnly>
{
    /// <summary>How often a time is an edge: the contract's <c>calendar.edgeShare</c>.</summary>
    private const double EdgeShare = 0.2;

    /// <summary>The times of day where 12- and 24-hour clocks and rounding break, the earliest first, as nanoseconds of the day (decision 146).</summary>
    private static new readonly ulong[] Edges =
    [
        0, 500, 500_000, 3_599 * Time.Second, 43_199 * Time.Second, 43_200 * Time.Second, 46_799 * Time.Second,
        46_800 * Time.Second, 86_399 * Time.Second, Time.Day - 500_000, Time.Day - 500, Time.Day - 1,
    ];

    private readonly string said;
    private readonly (Time Low, Time High) bounds;
    private readonly (ulong Step, string Said)? grid;
    private readonly Clock clock;

    /// <summary>The edges in range and on the grid, the earliest first.</summary>
    private readonly Time[] edges;

    private Times(string said, (Time Low, Time High) bounds, (ulong Step, string Said)? grid)
    {
        this.said = said;
        this.bounds = bounds;
        this.grid = grid;
        clock = new Clock(said, bounds, grid);
        edges = [.. Edges.Where(nanos => nanos >= bounds.Low.Nanos && nanos <= bounds.High.Nanos && (grid is not { } on || nanos % on.Step == 0))
            .Select(nanos => new Time(nanos))];
    }

    internal static Times All() => new("Times()", (new Time(0), new Time(Time.Day - 1)), null);

    internal override string Shape => said;

    /// <summary>These times, <paramref name="time"/> or later.</summary>
    /// <param name="time">The earliest.</param>
    /// <returns>The times.</returns>
    public Times AtLeast(TimeOnly time) => new(Word(nameof(AtLeast), time), (Time.Of(time), bounds.High), grid);

    /// <summary>These times, <paramref name="time"/> or sooner.</summary>
    /// <param name="time">The latest.</param>
    /// <returns>The times.</returns>
    public Times AtMost(TimeOnly time) => new(Word(nameof(AtMost), time), (bounds.Low, Time.Through(time)), grid);

    /// <summary>These times, later than <paramref name="time"/>: from the tick after it.</summary>
    /// <param name="time">The tick before the earliest.</param>
    /// <returns>The times.</returns>
    public Times GreaterThan(TimeOnly time)
    {
        var word = Word(nameof(GreaterThan), time);
        return time == TimeOnly.MaxValue
            ? throw new ArgumentException($"proptastic: {word} has no values, because no time of day is later than {Time.Of(time)}.")
            : new(word, (new Time(Time.Through(time).Nanos + 1), bounds.High), grid);
    }

    /// <summary>These times, sooner than <paramref name="time"/>: to the tick before it.</summary>
    /// <param name="time">The tick after the latest.</param>
    /// <returns>The times.</returns>
    public Times LessThan(TimeOnly time)
    {
        var word = Word(nameof(LessThan), time);
        return time == TimeOnly.MinValue
            ? throw new ArgumentException($"proptastic: {word} has no values, because no time of day is sooner than {Time.Of(time)}.")
            : new(word, (bounds.Low, new Time(Time.Of(time).Nanos - 1)), grid);
    }

    /// <summary>
    /// Only times a whole number of <paramref name="step"/>s from midnight:
    /// <c>.Every(TimeSpan.FromMinutes(15))</c>. The step must divide a day, so the grid is the same
    /// every day; a counterexample shrinks to the grid's point nearest midnight, or the bound.
    /// </summary>
    /// <param name="step">The grid's step.</param>
    /// <returns>The times.</returns>
    /// <example>
    /// <code>
    /// ForAll(Times().Every(TimeSpan.FromMinutes(15)))
    ///     .Check(slot => Assert.Equal(0, slot.Minute % 15));
    /// </code>
    /// </example>
    public Times Every(TimeSpan step)
    {
        var stepSaid = step.ToString("c", CultureInfo.InvariantCulture);
        var nanos = step.Ticks > 0 ? (ulong)step.Ticks * Time.Tick : 0;
        return new($"{said}.Every({stepSaid})", bounds, (nanos, stepSaid));
    }

    /// <summary>Whether it's an edge, where any is in range, then which, or the time as the clock draws it.</summary>
    public override TimeOnly Draw(Source source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var mark = source.Mark;
        if (edges.Length > 0 && source.Edge(EdgeShare))
        {
            var edge = edges[(int)source.Even((ulong)edges.Length - 1)].ToTimeOnly();
            source.Plainly(mark, source.Checked(this, edge, PlainChoices(edge)));
            return edge;
        }
        return clock.Draw(source).ToTimeOnly();
    }

    /// <summary>No edge, where there could be one, then the clock's choices for the tick's first nanosecond.</summary>
    internal override IReadOnlyList<ulong>? PlainChoices(TimeOnly value)
    {
        if (clock.PlainChoices(Time.Of(value)) is not { } choices)
        {
            return null;
        }
        return edges.Length > 0 ? [0, .. choices] : choices;
    }

    private string Word(string word, TimeOnly time) => $"{said}.{word}({Time.Of(time)})";
}
