// The calendar "How sure is a pass?" checks, its rule missing a case, and the rule whole.
namespace HowSure;

// snippet: how-sure-calendar
// snippet: calendar
/// <summary>Which years have a 29 February.</summary>
public static class Calendar
{
    /// <summary>
    /// Every fourth year is a leap year, but a century isn't.
    /// </summary>
    public static bool IsLeap(int year) => year % 4 == 0 && year % 100 != 0;
}
// end snippet
// end snippet

// snippet: how-sure-fixed
/// <summary>Which years have a 29 February, the rule whole.</summary>
public static class FixedCalendar
{
    /// <summary>
    /// Every fourth year, but not a century, unless it's every 400th.
    /// </summary>
    public static bool IsLeap(int year) =>
        year % 4 == 0 && (year % 100 != 0 || year % 400 == 0);
}
// end snippet
