namespace Proptastic;

// Calendar dates, times and the moments between them.
public static partial class Properties
{
    /// <summary>
    /// Calendar dates, from 1 January 1900 to 31 December 2100 unless bounded, about one try in
    /// five a calendar edge: a leap day, a month end, the ISO week-year's seam, a quarter end. A
    /// failure shrinks toward Monday 1 January 2001, or the allowed day nearest it.
    /// </summary>
    /// <returns>The dates.</returns>
    /// <example>
    /// <code>
    /// ForAll(Dates())
    ///     .Check(date => Assert.Equal(date, DateOnly.FromDayNumber(date.DayNumber)));
    /// </code>
    /// </example>
    public static Dates Dates() => Proptastic.Dates.All();
}
