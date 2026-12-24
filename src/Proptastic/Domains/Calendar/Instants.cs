using System;
using System.Collections.Generic;

namespace Proptastic;

/// <summary>
/// Instants, as <see cref="DateTimeOffset"/> at +00:00: made by <c>Instants()</c>. In the dates'
/// window, 1900 to 2100 in UTC, unless bounded: a date and a time on it in UTC, as
/// <c>DateTimes()</c> draws them, with the calendar's edges, so a counterexample shrinks toward
/// <c>2001-01-01T00:00:00Z</c>, or the bound nearest it. A bound at another offset is taken as the
/// instant it is. <see cref="Every"/> keeps them on a grid of whole steps from midnight UTC.
/// </summary>
public sealed class Instants : Domain<DateTimeOffset>
{
    private readonly Stamps stamps;

    private Instants(Stamps stamps) => this.stamps = stamps;

    internal static Instants All() => new(new Stamps("Instants()", null, null, null));

    internal override string Shape => stamps.Said;

    /// <summary>These, <paramref name="at"/> or later.</summary>
    /// <param name="at">The earliest.</param>
    /// <returns>The instants.</returns>
    public Instants AtLeast(DateTimeOffset at) => new(stamps.AtLeast(at.UtcTicks, Said(at)));

    /// <summary>These, <paramref name="at"/> or sooner.</summary>
    /// <param name="at">The latest.</param>
    /// <returns>The instants.</returns>
    public Instants AtMost(DateTimeOffset at) => new(stamps.AtMost(at.UtcTicks, Said(at)));

    /// <summary>These, later than <paramref name="at"/>: from the tick after it.</summary>
    /// <param name="at">The tick before the earliest.</param>
    /// <returns>The instants.</returns>
    public Instants GreaterThan(DateTimeOffset at) => new(stamps.GreaterThan(at.UtcTicks, Said(at)));

    /// <summary>These, sooner than <paramref name="at"/>: to the tick before it.</summary>
    /// <param name="at">The tick after the latest.</param>
    /// <returns>The instants.</returns>
    public Instants LessThan(DateTimeOffset at) => new(stamps.LessThan(at.UtcTicks, Said(at)));

    /// <summary>
    /// Only instants a whole number of <paramref name="step"/>s from midnight UTC:
    /// <c>.Every(TimeSpan.FromMinutes(1))</c>. The step must divide a day.
    /// </summary>
    /// <param name="step">The grid's step.</param>
    /// <returns>The instants.</returns>
    public Instants Every(TimeSpan step) => new(stamps.Every(step));

    /// <summary>A day with its edges, then a time on it in UTC, floored to its tick.</summary>
    public override DateTimeOffset Draw(Source source) => new(stamps.Drawn.Draw(source).Ticks, TimeSpan.Zero);

    internal override IReadOnlyList<ulong>? PlainChoices(DateTimeOffset value) => stamps.Drawn.PlainChoices(Stamp.Of(value.UtcTicks));

    private static string Said(DateTimeOffset at) => Stamp.Of(at.UtcTicks).Instant();
}
