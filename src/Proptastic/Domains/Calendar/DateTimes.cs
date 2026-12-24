using System;
using System.Collections.Generic;

namespace Proptastic;

/// <summary>
/// Dates and times with no zone, as <see cref="DateTime"/> of <see cref="DateTimeKind.Unspecified"/>:
/// made by <c>DateTimes()</c>. In the dates' window, 1900 to 2100, unless bounded: a date as
/// <c>Dates()</c> draws it, with its calendar edges, then a time on that date as <c>Times()</c>
/// draws it, so a counterexample shrinks toward <c>2001-01-01T00:00</c>, or the bound nearest it. A
/// bound holds the time only on the bound's own date. <see cref="Every"/> keeps them on a grid of
/// whole steps from midnight.
/// </summary>
public sealed class DateTimes : Domain<DateTime>
{
    private readonly Stamps stamps;

    private DateTimes(Stamps stamps) => this.stamps = stamps;

    internal static DateTimes All() => new(new Stamps("DateTimes()", null, null, null));

    internal override string Shape => stamps.Said;

    /// <summary>The date-times it draws from, and how: what <c>.InZones(…)</c> places in zones.</summary>
    internal Stamps Stamps => stamps;

    /// <summary>These, <paramref name="at"/> or later.</summary>
    /// <param name="at">The earliest.</param>
    /// <returns>The date-times.</returns>
    public DateTimes AtLeast(DateTime at) => new(stamps.AtLeast(at.Ticks, Said(at)));

    /// <summary>These, <paramref name="at"/> or sooner.</summary>
    /// <param name="at">The latest.</param>
    /// <returns>The date-times.</returns>
    public DateTimes AtMost(DateTime at) => new(stamps.AtMost(at.Ticks, Said(at)));

    /// <summary>These, later than <paramref name="at"/>: from the tick after it.</summary>
    /// <param name="at">The tick before the earliest.</param>
    /// <returns>The date-times.</returns>
    public DateTimes GreaterThan(DateTime at) => new(stamps.GreaterThan(at.Ticks, Said(at)));

    /// <summary>These, sooner than <paramref name="at"/>: to the tick before it.</summary>
    /// <param name="at">The tick after the latest.</param>
    /// <returns>The date-times.</returns>
    public DateTimes LessThan(DateTime at) => new(stamps.LessThan(at.Ticks, Said(at)));

    /// <summary>
    /// Only times a whole number of <paramref name="step"/>s from midnight:
    /// <c>.Every(TimeSpan.FromHours(1))</c>. The step must divide a day; a low bound off the grid
    /// moves to its next point.
    /// </summary>
    /// <param name="step">The grid's step.</param>
    /// <returns>The date-times.</returns>
    public DateTimes Every(TimeSpan step) => new(stamps.Every(step));

    /// <summary>
    /// These dates and times as serial numbers in <paramref name="system"/>, a day and its
    /// fraction: <c>DateTimes().InSerials(Serial.OleAutomation)</c>. As <c>Dates().InSerials</c>
    /// draws them, with times whose fractions are edges too: 0, 0.5, a millisecond, and under half
    /// a millisecond before 1.
    /// </summary>
    /// <param name="system">The serial system.</param>
    /// <returns>The serials.</returns>
    public Domain<double> InSerials(Serial system)
    {
        var drawn = stamps.Drawn.Bounds;
        var range = Serials.Range(stamps.Said, drawn, stamps.Low is not null, system);
        var from = range.Low == drawn.Min ? stamps : new Stamps(stamps.Said, new Stamp(range.Low, new Time(0)), stamps.High, stamps.Grid);
        return new InSerials(stamps.Said, from.Drawn, system, range, true);
    }

    /// <summary>A day with its edges, then a time on it, floored to its tick.</summary>
    public override DateTime Draw(Source source) => new(stamps.Drawn.Draw(source).Ticks, DateTimeKind.Unspecified);

    internal override IReadOnlyList<ulong>? PlainChoices(DateTime value) => stamps.Drawn.PlainChoices(Stamp.Of(value.Ticks));

    private static string Said(DateTime at) => Stamp.Of(at.Ticks).ToString();
}
