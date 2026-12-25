// The round-trip page's code: money written as people write it, and times and dates as text.
using System.Globalization;

namespace Patterns;

/// <summary>Amounts of money as people write them: 12.34 for 1234 cents.</summary>
public static class Money
{
    // snippet: money
    public static string Format(int cents) =>
        string.Create(CultureInfo.InvariantCulture, $"{cents / 100}.{cents % 100}");

    public static int Parse(string text) =>
        (int)(decimal.Parse(text, CultureInfo.InvariantCulture) * 100);
    // end snippet
}

/// <summary>A time and a date written as text and read back.</summary>
public static class Stamps
{
    // snippet: stamps
    public static string Time(TimeOnly time) =>
        time.ToString("hh:mm", CultureInfo.InvariantCulture);

    public static TimeOnly ReadTime(string text) =>
        TimeOnly.ParseExact(text, "hh:mm", CultureInfo.InvariantCulture);

    public static string Date(DateOnly date)
    {
        var year = ISOWeek.GetYear(date.ToDateTime(TimeOnly.MinValue));
        var monthAndDay = date.ToString("MM-dd", CultureInfo.InvariantCulture);
        return $"{year:0000}-{monthAndDay}";
    }

    public static DateOnly ReadDate(string text) =>
        DateOnly.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture);
    // end snippet
}
