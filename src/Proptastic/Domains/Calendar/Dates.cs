using System;
using System.Collections.Generic;
using System.Linq;

namespace Proptastic;

/// <summary>
/// Calendar dates, as <see cref="DateOnly"/>: made by <c>Dates()</c>. From 1 January 1900 to 31
/// December 2100 unless bounded, any bound <see cref="DateOnly"/> holds taken. About one try in five
/// is a calendar edge: a leap day, a month end, the ISO week-year's seam, a quarter
/// end, where 32-bit seconds turn, and after <see cref="Excluding(DayOfWeek[])"/> or
/// <see cref="On"/> the days a business calendar turns on. A counterexample shrinks toward Monday
/// 1 January 2001, or the allowed day nearest it. Days left out are drawn by construction, never by
/// filter: no try is discarded and no shrink lands on a day left out.
/// </summary>
public sealed class Dates : Domain<DateOnly>
{
    /// <summary><see cref="DateOnly.DayNumber"/> of 1 January 1970, which a <c>Day</c> counts from.</summary>
    private const long Epoch = 719_162;

    private static readonly (Day, Day) Limits = (DayOf(DateOnly.MinValue), DayOf(DateOnly.MaxValue));

    private readonly string said;
    private readonly (Day? Low, Day? High) bounds;
    private readonly IReadOnlyList<Func<Day, bool>> leaving;
    private readonly Days days;

    private Dates(string said, (Day? Low, Day? High) bounds, IReadOnlyList<Func<Day, bool>> leaving)
    {
        this.said = said;
        this.bounds = bounds;
        this.leaving = leaving;
        days = Days.Of(said, bounds, leaving, Limits);
    }

    internal static Dates All() => new("Dates()", (null, null), []);

    internal override string Shape => said;

    /// <summary>These dates, <paramref name="date"/> or later.</summary>
    /// <param name="date">The earliest.</param>
    /// <returns>The dates.</returns>
    public Dates AtLeast(DateOnly date) => new(Word(nameof(AtLeast), date), (DayOf(date), bounds.High), leaving);

    /// <summary>These dates, <paramref name="date"/> or sooner.</summary>
    /// <param name="date">The latest.</param>
    /// <returns>The dates.</returns>
    public Dates AtMost(DateOnly date) => new(Word(nameof(AtMost), date), (bounds.Low, DayOf(date)), leaving);

    /// <summary>These dates, later than <paramref name="date"/>.</summary>
    /// <param name="date">The day before the earliest.</param>
    /// <returns>The dates.</returns>
    public Dates GreaterThan(DateOnly date)
    {
        var word = Word(nameof(GreaterThan), date);
        return DayOf(date) == Limits.Item2
            ? throw new ArgumentException($"proptastic: {word} has no values, because no date is later than {DayOf(date)}.")
            : new(word, (DayOf(date).Plus(1), bounds.High), leaving);
    }

    /// <summary>These dates, sooner than <paramref name="date"/>.</summary>
    /// <param name="date">The day after the latest.</param>
    /// <returns>The dates.</returns>
    public Dates LessThan(DateOnly date)
    {
        var word = Word(nameof(LessThan), date);
        return DayOf(date) == Limits.Item1
            ? throw new ArgumentException($"proptastic: {word} has no values, because no date is sooner than {DayOf(date)}.")
            : new(word, (bounds.Low, DayOf(date).Plus(-1)), leaving);
    }

    /// <summary>
    /// These dates but <paramref name="values"/>, a test's own holidays: drawn by construction, so
    /// within 100,000 days; refused if no day is left.
    /// </summary>
    /// <param name="values">The dates left out.</param>
    /// <returns>The dates.</returns>
    public new Dates Excluding(params DateOnly[] values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var left = values.Select(DayOf).ToHashSet();
        return Leave("Excluding(…)", left.Contains);
    }

    /// <summary>These dates without <paramref name="values"/>, as <see cref="Excluding(DateOnly[])"/> says, where a domain of any type asks.</summary>
    private protected override Domain<DateOnly> Without(DateOnly[] values) => Excluding(values);

    /// <summary>
    /// These dates but those on <paramref name="weekdays"/>:
    /// <c>Dates().Excluding(DayOfWeek.Saturday, DayOfWeek.Sunday)</c>. Drawn by construction.
    /// </summary>
    /// <param name="weekdays">The days of the week left out.</param>
    /// <returns>The dates.</returns>
    public Dates Excluding(params DayOfWeek[] weekdays)
    {
        ArgumentNullException.ThrowIfNull(weekdays);
        var left = weekdays.Select(MondayZero).ToHashSet();
        return Leave("Excluding(…)", day => left.Contains(day.Weekday));
    }

    /// <summary>These dates but those <paramref name="leftOut"/> is true for: <c>.Excluding(date =&gt; date.Day == 1)</c>. Drawn by construction.</summary>
    /// <param name="leftOut">Whether a date is left out.</param>
    /// <returns>The dates.</returns>
    public Dates Excluding(Func<DateOnly, bool> leftOut)
    {
        ArgumentNullException.ThrowIfNull(leftOut);
        return Leave("Excluding(…)", day => leftOut(DateOf(day)));
    }

    /// <summary>Only dates on <paramref name="weekdays"/>: <c>.On(DayOfWeek.Monday)</c>. Drawn by construction.</summary>
    /// <param name="weekdays">The days of the week kept.</param>
    /// <returns>The dates.</returns>
    /// <example>
    /// <code>
    /// ForAll(Dates().On(DayOfWeek.Saturday, DayOfWeek.Sunday))
    ///     .Check(day => Assert.True(day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday));
    /// </code>
    /// </example>
    public Dates On(params DayOfWeek[] weekdays)
    {
        ArgumentNullException.ThrowIfNull(weekdays);
        var kept = weekdays.Select(MondayZero).ToHashSet();
        return Leave("On(…)", day => !kept.Contains(day.Weekday));
    }

    /// <summary>
    /// These dates as serial numbers in <paramref name="system"/>, a spreadsheet's <c>double</c>s:
    /// <c>Dates().InSerials(Serial.Excel1900)</c>. Each is a date's serial, but also, about as
    /// often as one calendar edge, a serial no real date gives, such as Excel 1900's 0 and
    /// fictitious 60, where the range reaches them. An unsaid lower end starts at the
    /// system's first day.
    /// </summary>
    /// <param name="system">The serial system.</param>
    /// <returns>The serials.</returns>
    /// <example>
    /// <code>
    /// ForAll(Dates().InSerials(Serial.OleAutomation))
    ///     .Check(serial => Assert.Equal(serial, DateTime.FromOADate(serial).ToOADate()));
    /// </code>
    /// </example>
    public Domain<double> InSerials(Serial system)
    {
        var range = Serials.Range(said, days.Bounds, bounds.Low is not null, system);
        var from = new Dates(said, (range.Low, bounds.High), leaving);
        return new InSerials(said, new Midnights(from.days), system, range, false);
    }

    /// <summary>One date.</summary>
    public override DateOnly Draw(Source source) => DateOf(days.Draw(source));

    internal override IReadOnlyList<ulong>? PlainChoices(DateOnly value) => days.PlainChoices(DayOf(value));

    private Dates Leave(string word, Func<Day, bool> leave) => new($"{said}.{word}", bounds, [.. leaving, leave]);

    private string Word(string word, DateOnly date) => $"{said}.{word}({DayOf(date)})";

    private static int MondayZero(DayOfWeek weekday) => ((int)weekday + 6) % 7;

    internal static Day DayOf(DateOnly date) => new(date.DayNumber - Epoch);

    internal static DateOnly DateOf(Day day) => DateOnly.FromDayNumber((int)(day.Number + Epoch));
}
