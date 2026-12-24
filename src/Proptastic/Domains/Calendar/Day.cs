using System;

namespace Proptastic;

/// <summary>
/// A day, by how many days it is after 1 January 1970, in the proleptic Gregorian calendar: so any
/// date type converts to one and back, and the arithmetic is on whole numbers.
/// </summary>
internal readonly record struct Day(long Number) : IComparable<Day>
{
    /// <summary>Days from 0000-03-01 to 1970-01-01, which the civil arithmetic counts from.</summary>
    private const long EpochShift = 719_468;

    /// <summary>Days in a 400-year era, which repeats.</summary>
    private const long Era = 146_097;

    /// <summary>The day <paramref name="day"/> of <paramref name="month"/> in <paramref name="year"/>, each in its range.</summary>
    internal static Day Of(long year, int month, int day)
    {
        var shifted = month <= 2 ? year - 1 : year;
        var era = FloorDivide(shifted, 400);
        var yearOfEra = shifted - era * 400;
        var fromMarch = (month + 9) % 12;
        var dayOfYear = (153 * fromMarch + 2) / 5 + day - 1;
        var dayOfEra = yearOfEra * 365 + yearOfEra / 4 - yearOfEra / 100 + dayOfYear;
        return new Day(era * Era + dayOfEra - EpochShift);
    }

    /// <summary>Its year, month and day of the month.</summary>
    internal (long Year, int Month, int Day) Civil()
    {
        var shifted = Number + EpochShift;
        var era = FloorDivide(shifted, Era);
        var dayOfEra = shifted - era * Era;
        var yearOfEra = (dayOfEra - dayOfEra / 1_460 + dayOfEra / 36_524 - dayOfEra / 146_096) / 365;
        var dayOfYear = dayOfEra - (365 * yearOfEra + yearOfEra / 4 - yearOfEra / 100);
        var fromMarch = (5 * dayOfYear + 2) / 153;
        var day = (int)(dayOfYear - (153 * fromMarch + 2) / 5 + 1);
        var month = (int)(fromMarch < 10 ? fromMarch + 3 : fromMarch - 9);
        return (yearOfEra + era * 400 + (month <= 2 ? 1 : 0), month, day);
    }

    /// <summary>Its day of the week, Monday 0 to Sunday 6, as ISO 8601 counts from Monday.</summary>
    internal int Weekday => (int)(((Number + 3) % 7 + 7) % 7);

    /// <summary>The day <paramref name="days"/> after this one, or before it if negative.</summary>
    internal Day Plus(long days) => new(Number + days);

    /// <summary>Whether it's 29 February.</summary>
    internal bool IsLeapDay => Civil() is { Month: 2, Day: 29 };

    public int CompareTo(Day other) => Number.CompareTo(other.Number);

    public static bool operator <(Day left, Day right) => left.Number < right.Number;

    public static bool operator >(Day left, Day right) => left.Number > right.Number;

    public static bool operator <=(Day left, Day right) => left.Number <= right.Number;

    public static bool operator >=(Day left, Day right) => left.Number >= right.Number;

    /// <summary>
    /// As Java's <c>LocalDate</c> writes it (decision 117), <c>2001-01-01</c>: the year in at least
    /// four digits, after <c>-</c> when it's before year 0, and <c>+</c> when it's past 9999.
    /// </summary>
    public override string ToString()
    {
        var (year, month, day) = Civil();
        var sign = year < 0 ? "-" : year >= 10_000 ? "+" : "";
        return FormattableString.Invariant($"{sign}{Math.Abs(year):0000}-{month:00}-{day:00}");
    }

    private static long FloorDivide(long number, long by) => number >= 0 ? number / by : -((-number + by - 1) / by);
}

/// <summary>The calendar's constants and rules (the contract's <c>calendar</c>).</summary>
internal static class Calendar
{
    /// <summary>What a counterexample shrinks toward: Monday 1 January 2001 (<c>calendar.anchor</c>).</summary>
    internal static readonly Day Anchor = Day.Of(2001, 1, 1);

    /// <summary>The first day of the window an unbounded date is drawn from (<c>calendar.window.atLeast</c>).</summary>
    internal static readonly Day Earliest = Day.Of(1900, 1, 1);

    /// <summary>The last day of the window (<c>calendar.window.atMost</c>).</summary>
    internal static readonly Day Latest = Day.Of(2100, 12, 31);

    /// <summary>How often a date is one of its calendar edges (<c>calendar.edgeShare</c>).</summary>
    internal const double EdgeShare = 0.2;

    /// <summary>Whether <paramref name="year"/> has a 29 February.</summary>
    internal static bool IsLeapYear(long year) => year % 4 == 0 && (year % 100 != 0 || year % 400 == 0);

    /// <summary>How many days <paramref name="month"/> of <paramref name="year"/> has.</summary>
    internal static int MonthLength(long year, int month) => month switch
    {
        2 => IsLeapYear(year) ? 29 : 28,
        4 or 6 or 9 or 11 => 30,
        _ => 31,
    };

    /// <summary>Whether <paramref name="year"/>'s ISO week-year has a week 53.</summary>
    internal static bool HasWeek53(long year)
    {
        var starts = Day.Of(year, 1, 1).Weekday;
        return starts == 3 || (starts == 2 && IsLeapYear(year));
    }
}
