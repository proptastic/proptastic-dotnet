// A spreadsheet importer's date conversion, as code under test would write it.
namespace Desk;

/// <summary>Which day a sheet's serial 0 is: the importer's own setting.</summary>
public enum DateSystem
{
    Excel1900,
    Excel1904,
}

public static class Cells
{
    private static readonly DateTime DayZero1900 = new(1899, 12, 30);
    private static readonly DateTime DayZero1904 = new(1904, 1, 1);
    private const double MillisADay = 86_400_000;

    public static double ToSerial(DateTime time, DateSystem system)
    {
        long millis = (time - Zero(system)).Ticks / TimeSpan.TicksPerMillisecond;
        return millis / MillisADay;
    }

    public static DateTime FromSerial(double serial, DateSystem system) =>
        Zero(system).AddMilliseconds(Math.Round(serial * MillisADay));

    private static DateTime Zero(DateSystem system) =>
        system == DateSystem.Excel1900 ? DayZero1900 : DayZero1904;

    // snippet: import-export
    private static readonly DateOnly March1900 = new(1900, 3, 1);

    /// <summary>
    /// The date of a 1900-system cell: Excel's serial 1 is 1 January 1900.
    /// </summary>
    public static DateOnly ImportDate(double serial)
    {
        var day = (int)Math.Floor(serial);
        return day < 61
            ? new DateOnly(1899, 12, 31).AddDays(day)
            : new DateOnly(1899, 12, 30).AddDays(day);
    }

    /// <summary>
    /// A date's 1900-system serial, a day lower before March 1900.
    /// </summary>
    public static double ExportDate(DateOnly day)
    {
        var zero = new DateOnly(1899, 12, 30);
        if (day < March1900)
        {
            zero = zero.AddDays(1);
        }
        return day.DayNumber - zero.DayNumber;
    }
    // end snippet
}
