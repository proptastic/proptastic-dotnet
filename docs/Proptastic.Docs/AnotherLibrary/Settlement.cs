// "A type from another library": a desk's settlement code, on NodaTime's dates.
using NodaTime;

namespace AnotherLibrary;

public static class Settlement
{
    // snippet: foreign-settle
    /// <summary>The next business day: a day on, and past a Saturday.</summary>
    public static LocalDate Settle(LocalDate trade)
    {
        var next = trade.PlusDays(1);
        if (next.DayOfWeek == IsoDayOfWeek.Saturday)
        {
            next = next.PlusDays(1);
        }
        return next;
    }
    // end snippet
}
