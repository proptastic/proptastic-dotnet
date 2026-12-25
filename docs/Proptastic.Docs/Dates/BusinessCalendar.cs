// Business days: every day but the weekend and the holidays the calendar is given.
namespace Desk;

// snippet: business-calendar
public record BusinessCalendar(
    IReadOnlySet<DayOfWeek> Weekend, IReadOnlySet<DateOnly> Holidays)
{
    public bool IsBusinessDay(DateOnly day) =>
        !Weekend.Contains(day.DayOfWeek) && !Holidays.Contains(day);

    /// <summary>
    /// The day itself if it's a business day, else the next one.
    /// </summary>
    public DateOnly Following(DateOnly day)
    {
        var next = day;
        while (!IsBusinessDay(next))
        {
            next = next.AddDays(1);
        }
        return next;
    }

    /// <summary>
    /// Following, unless that leaves the month: then the business day before.
    /// </summary>
    public DateOnly ModifiedFollowing(DateOnly day)
    {
        var next = Following(day);
        if (next.Month == day.Month)
        {
            return next;
        }
        var before = day.AddDays(-1);
        while (!IsBusinessDay(before))
        {
            before = before.AddDays(-1);
        }
        return before;
    }

    /// <summary>
    /// <c>days</c> business days after <c>day</c>; before it when negative.
    /// </summary>
    public DateOnly PlusBusinessDays(DateOnly day, int days)
    {
        var step = Math.Sign(days);
        var at = day;
        for (int left = Math.Abs(days); left > 0;)
        {
            at = at.AddDays(step);
            if (IsBusinessDay(at))
            {
                left--;
            }
        }
        return at;
    }

    /// <summary>
    /// The business days in [from, to), negative when to is before from.
    /// </summary>
    public int BusinessDaysBetween(DateOnly from, DateOnly until)
    {
        if (until < from)
        {
            return -BusinessDaysBetween(until, from);
        }
        int count = 0;
        for (var day = from; day < until; day = day.AddDays(1))
        {
            if (IsBusinessDay(day))
            {
                count++;
            }
        }
        return count;
    }
}
// end snippet
