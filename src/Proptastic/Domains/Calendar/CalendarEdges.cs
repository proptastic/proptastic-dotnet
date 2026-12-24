using System;
using System.Collections.Generic;
using System.Linq;

namespace Proptastic;

/// <summary>The calendar's edge classes, in the contract's order (<c>calendar.edgeClasses</c>, decisions 80 and 161).</summary>
internal static class CalendarEdges
{
    /// <summary>How many years around the anchor classes 2 to 7 look in, so a huge range stays quick.</summary>
    private const long Years = 401;

    /// <summary>Where 32-bit seconds turn: the epoch, and 2038-01-19T03:14:08Z.</summary>
    private static readonly Day[] SecondsTurn = [Day.Of(1969, 12, 31), Day.Of(1970, 1, 1), Day.Of(2038, 1, 19), Day.Of(2038, 1, 20)];

    /// <summary>
    /// Where counters rolled over, or will (decision 161): either side of GPS's week number rolling
    /// over in 1999 and 2019; the day NTP's 32-bit seconds since 1900 run out; and either side of
    /// GPS's third rollover.
    /// </summary>
    private static readonly Day[] Rollovers =
    [
        Day.Of(1999, 8, 21), Day.Of(1999, 8, 22), Day.Of(2019, 4, 6), Day.Of(2019, 4, 7), Day.Of(2036, 2, 7),
        Day.Of(2038, 11, 20), Day.Of(2038, 11, 21),
    ];

    private static readonly int[] QuarterMonths = [3, 6, 9, 12];

    /// <summary>
    /// Each class that has a member among <paramref name="days"/>, in the contract's order, its
    /// members nearest <paramref name="anchor"/> first, any 29 February before the rest.
    /// </summary>
    internal static List<List<Day>> Of(AllowedDays days, Day anchor)
    {
        var near = days.At(days.Nearest(anchor)).Civil().Year;
        var first = Math.Max(days.First.Civil().Year, near - Years / 2);
        var last = Math.Min(days.Last.Civil().Year, near + Years / 2);
        var years = Range(first, last).ToList();
        List<SortedSet<Day>> classes =
        [
            days.Kept([days.First, days.Last]),
            days.Kept(years.SelectMany(LeapDays)),
            days.Kept(years.Where(Calendar.IsLeapYear).Select(year => Day.Of(year, 12, 31))),
            days.Kept(years.SelectMany(MonthEnds)),
            Seams(days, years),
            days.Kept(years.SelectMany(QuarterEnds)),
        ];
        if (days.Listed is { } listed)
        {
            classes.AddRange(Business(listed));
        }
        var ordered = classes.Select(members => LeapDaysFirst(NearestFirst(members, anchor))).ToList();
        ordered.Insert(6, [.. NearestFirst(days.Kept(SecondsTurn), anchor), .. NearestFirst(days.Kept(Rollovers), anchor)]);
        return [.. ordered.Where(members => members.Count > 0)];
    }

    private static IEnumerable<long> Range(long first, long last)
    {
        for (var year = first; year <= last; year++)
        {
            yield return year;
        }
    }

    /// <summary>A leap year's 29 February and the days either side, and a non-leap century year's 28 February and 1 March.</summary>
    private static IEnumerable<Day> LeapDays(long year) => (Calendar.IsLeapYear(year), year % 100 == 0) switch
    {
        (true, _) => [Day.Of(year, 2, 28), Day.Of(year, 2, 29), Day.Of(year, 3, 1)],
        (false, true) => [Day.Of(year, 2, 28), Day.Of(year, 3, 1)],
        _ => [],
    };

    /// <summary>The 29th to the 31st of each month that has them, which adding a month clamps.</summary>
    private static IEnumerable<Day> MonthEnds(long year) =>
        Enumerable.Range(1, 12).SelectMany(month =>
            Enumerable.Range(29, Math.Max(0, Calendar.MonthLength(year, month) - 28)).Select(day => Day.Of(year, month, day)));

    /// <summary>The last day of each quarter.</summary>
    private static IEnumerable<Day> QuarterEnds(long year) =>
        QuarterMonths.Select(month => Day.Of(year, month, Calendar.MonthLength(year, month)));

    /// <summary>28 December to 4 January around each year with an ISO week 53; around every year if none has one.</summary>
    private static SortedSet<Day> Seams(AllowedDays days, List<long> years)
    {
        static IEnumerable<Day> Around(long year) => Enumerable.Range(0, 8).Select(after => Day.Of(year, 12, 28).Plus(after));
        var longYears = days.Kept(years.Where(Calendar.HasWeek53).SelectMany(Around));
        return longYears.Count > 0 ? longYears : days.Kept(years.SelectMany(Around));
    }

    /// <summary>
    /// The edges a business calendar adds once days are left out: each month's first and last
    /// allowed days; the allowed days either side of a run of left-out days; and the allowed days
    /// whose next day, or the day after, is left out or in the next month.
    /// </summary>
    private static SortedSet<Day>[] Business(List<Day> days)
    {
        SortedSet<Day> monthEnds = [];
        SortedSet<Day> aroundGaps = [];
        SortedSet<Day> settling = [];
        for (var at = 0; at < days.Count; at++)
        {
            var day = days[at];
            var firstOfMonth = at == 0 || !SameMonth(days[at - 1], day);
            var lastOfMonth = at + 1 == days.Count || !SameMonth(days[at + 1], day);
            if (firstOfMonth || lastOfMonth)
            {
                monthEnds.Add(day);
            }
            if (at > 0 && day.Number - days[at - 1].Number > 1)
            {
                aroundGaps.Add(days[at - 1]);
                aroundGaps.Add(day);
            }
            if (Crosses(days, day))
            {
                settling.Add(day);
            }
        }
        return [monthEnds, aroundGaps, settling];
    }

    private static bool SameMonth(Day one, Day other) =>
        one.Civil() is var (year, month, _) && other.Civil() is var (otherYear, otherMonth, _) && year == otherYear && month == otherMonth;

    /// <summary>Whether the day after <paramref name="day"/>, or the one after that, is left out or in the next month.</summary>
    private static bool Crosses(List<Day> days, Day day)
    {
        var last = days[^1];
        for (var ahead = 1; ahead <= 2; ahead++)
        {
            var next = day.Plus(ahead);
            if (next > last)
            {
                return false;
            }
            if (days.BinarySearch(next) < 0 || next.Civil().Month != day.Civil().Month)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary><paramref name="members"/> nearest <paramref name="anchor"/> first, the earlier of two as near.</summary>
    private static List<Day> NearestFirst(SortedSet<Day> members, Day anchor) =>
        [.. members.OrderBy(day => Math.Abs(day.Number - anchor.Number)).ThenBy(day => day.Number)];

    /// <summary><paramref name="members"/> with any 29 February first, each part still nearest the anchor first.</summary>
    private static List<Day> LeapDaysFirst(List<Day> members) => [.. members.OrderBy(day => !day.IsLeapDay)];
}
