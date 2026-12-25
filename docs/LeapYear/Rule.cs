namespace LeapYear;

// snippet: how-sure-cases
/// <summary>The rule's four cases: the kinds of year it tells apart.</summary>
public enum YearKind
{
    Common,
    Leap,
    Century,
    Every400th,
}

public static class Rule
{
    /// <summary>Which case a year is, written as the rule is said.</summary>
    public static YearKind Decide(int year)
    {
        if (year % 400 == 0)
        {
            return YearKind.Every400th;
        }
        if (year % 100 == 0)
        {
            return YearKind.Century;
        }
        return year % 4 == 0 ? YearKind.Leap : YearKind.Common;
    }

    /// <summary>Whether a year of the case is a leap year.</summary>
    public static bool IsLeap(YearKind found) =>
        found is YearKind.Leap or YearKind.Every400th;

    /// <summary>The case as the rule says it.</summary>
    public static string About(YearKind found) => found switch
    {
        YearKind.Common => "not a multiple of 4",
        YearKind.Leap => "a multiple of 4, not of 100",
        YearKind.Century => "a multiple of 100, not of 400",
        _ => "a multiple of 400",
    };
    // end snippet

    /// <summary>A case's name as an outcome: <c>every-400th</c>.</summary>
    public static string Label(YearKind found) => found switch
    {
        YearKind.Every400th => "every-400th",
        _ => found.ToString().ToLowerInvariant(),
    };
}
