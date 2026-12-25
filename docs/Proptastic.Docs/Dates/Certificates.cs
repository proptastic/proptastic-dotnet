// A certificate's expiry, as the 2012 code worked it out, and as DateOnly does.
namespace Desk;

public static class Certificates
{
    // snippet: valid-to
    /// <summary>
    /// A year after it's issued: the same day and month, a year on.
    /// </summary>
    public static DateOnly ValidTo(DateOnly issued)
    {
        var nextYear = issued.Year + 1;
        return new DateOnly(nextYear, issued.Month, issued.Day);
    }
    // end snippet

    public static DateOnly ValidToFixed(DateOnly issued) => issued.AddYears(1);
}
