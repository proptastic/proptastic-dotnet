using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Proptastic.Choices;
using Xunit;

namespace Proptastic.Tests.Domains.Calendar;

/// <summary>The calendar's arithmetic, days and edge classes, ported from Rust's tests, which hold Java's edition's printed figures.</summary>
public class CalendarTests
{
    private static readonly Day Earliest = Proptastic.Calendar.Earliest;
    private static readonly Day Latest = Proptastic.Calendar.Latest;
    private static readonly Func<Day, bool> Weekend = day => day.Weekday >= 5;

    private static Days DaysOf((Day? Low, Day? High) bounds, params Func<Day, bool>[] leaving) =>
        Days.Of("Dates()", bounds, leaving, (new Day(long.MinValue / 2), new Day(long.MaxValue / 2)));

    private static (string Day, string Choices) Replayed(Domain<Day> days, string choices)
    {
        var source = Source.Replay([.. choices.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(choice => new Choice(ulong.Parse(choice, CultureInfo.InvariantCulture), ulong.MaxValue))]);
        var day = source.Draw(days);
        return (day.ToString(), source.Choices.Text);
    }

    private static void Draws(Domain<Day> days, params (string Choices, string Wanted)[] goldens)
    {
        foreach (var (choices, wanted) in goldens)
        {
            Assert.Equal(wanted, Replayed(days, choices.Replace("max", ulong.MaxValue.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)).Day);
        }
    }

    /// <summary>Each class as Java's <c>CalendarEdges</c> prints it: its size, each member's day number times its place summed, and its first six.</summary>
    private static List<string> Classes(AllowedDays days) =>
        [.. CalendarEdges.Of(days, Proptastic.Calendar.Anchor).Select(members =>
            $"{members.Count} {members.Select((day, place) => (place + 1) * day.Number).Sum()} {string.Join(' ', members.Take(6))}")];

    [Fact]
    public void A_day_is_its_count_from_1970_and_back()
    {
        Assert.Equal(new Day(0), Day.Of(1970, 1, 1));
        Assert.Equal(new Day(-1), Day.Of(1969, 12, 31));
        Assert.Equal(new Day(11_323), Day.Of(2001, 1, 1));
        Assert.Equal(new Day(-25_567), Day.Of(1900, 1, 1));
        Assert.Equal(new Day(47_846), Day.Of(2100, 12, 31));
        Assert.Equal(new Day(11_016), Day.Of(2000, 2, 29));
        Assert.Equal(2, Day.Of(1600, 3, 1).Number - Day.Of(1600, 2, 28).Number);
        Assert.Equal(1, Day.Of(1900, 3, 1).Number - Day.Of(1900, 2, 28).Number);
        Assert.Equal(new Day(-719_468), Day.Of(0, 3, 1));
        Assert.Equal(new Day(-719_529), Day.Of(-1, 12, 31));
        Assert.Equal(73_414, Latest.Number - Earliest.Number + 1);
        for (long number = -800_000; number < 800_000; number += 997)
        {
            var (year, month, day) = new Day(number).Civil();
            Assert.Equal(new Day(number), Day.Of(year, month, day));
            Assert.InRange(day, 1, Proptastic.Calendar.MonthLength(year, month));
        }
        Assert.Equal((-1L, 12, 31), new Day(-719_529).Civil());
    }

    [Fact]
    public void A_day_is_written_as_javas_local_date_writes_it()
    {
        Assert.Equal("2001-01-01", Proptastic.Calendar.Anchor.ToString());
        Assert.Equal("0987-11-05", Day.Of(987, 11, 5).ToString());
        Assert.Equal("0000-01-01", Day.Of(0, 1, 1).ToString());
        Assert.Equal("+10000-01-01", Day.Of(10_000, 1, 1).ToString());
        Assert.Equal("-0001-02-28", Day.Of(-1, 2, 28).ToString());
        Assert.Equal("-12345-01-01", Day.Of(-12_345, 1, 1).ToString());
    }

    [Fact]
    public void The_days_of_the_week_count_from_monday_and_the_years_are_gregorian()
    {
        Assert.Equal(0, Proptastic.Calendar.Anchor.Weekday);
        Assert.Equal(3, new Day(0).Weekday);
        Assert.Equal(6, Day.Of(1969, 12, 28).Weekday);
        Assert.Equal(6, Proptastic.Calendar.Anchor.Plus(-1).Weekday);
        Assert.True(Proptastic.Calendar.IsLeapYear(2000) && Proptastic.Calendar.IsLeapYear(1600));
        Assert.False(Proptastic.Calendar.IsLeapYear(1900) || Proptastic.Calendar.IsLeapYear(2100));
        Assert.Equal([1992L, 1998, 2004, 2009, 2015, 2020, 2026], Enumerable.Range(1990, 41).Select(year => (long)year).Where(Proptastic.Calendar.HasWeek53));
    }

    [Fact]
    public void The_edge_classes_of_every_day_are_javas_editions()
    {
        Assert.Equal(
            [
                "2 -3288 2100-12-31 1900-01-01",
                "151 124082017 2000-02-29 2004-02-29 1996-02-29 2008-02-29 1992-02-29 2012-02-29",
                "49 13431150 2000-12-31 2004-12-31 1996-12-31 2008-12-31 1992-12-31 2012-12-31",
                "5878 190091766080 2000-02-29 2004-02-29 1996-02-29 2008-02-29 1992-02-29 2012-02-29",
                "288 504712092 1999-01-04 1999-01-03 1999-01-02 1999-01-01 1998-12-31 1998-12-30",
                "804 3567784146 2000-12-31 2001-03-31 2000-09-30 2001-06-30 2000-06-30 2001-09-30",
                "11 1308602 1970-01-01 1969-12-31 2038-01-19 2038-01-20 1999-08-22 1999-08-21",
            ],
            Classes(AllowedDays.Every(Earliest, Latest)));
    }

    [Fact]
    public void The_edge_classes_of_weekdays_are_javas_editions()
    {
        Assert.Equal(
            [
                "2 -3288 2100-12-31 1900-01-01",
                "108 62178340 2000-02-29 1996-02-29 2008-02-29 2012-02-29 1988-02-29 2016-02-29",
                "35 7996311 2004-12-31 1996-12-31 2008-12-31 1992-12-31 2012-12-31 1984-12-31",
                "4200 97025026117 2000-02-29 1996-02-29 2008-02-29 2012-02-29 1988-02-29 2016-02-29",
                "216 284200039 1999-01-04 1999-01-01 1998-12-31 1998-12-30 1998-12-29 1998-12-28",
                "575 1917514856 2000-06-30 2000-03-31 2001-12-31 1999-12-31 1999-09-30 1999-06-30",
                "5 294702 1970-01-01 1969-12-31 2038-01-19 2038-01-20 2036-02-07",
                "4824 127455918806 2000-02-29 1996-02-29 2008-02-29 2012-02-29 1988-02-29 2016-02-29",
                "20974 2410573351578 2008-02-29 1988-02-29 2016-02-29 1980-02-29 2036-02-29 1960-02-29",
                "23040 2907697900221 2000-02-29 1996-02-29 2008-02-29 2012-02-29 1988-02-29 2016-02-29",
            ],
            Classes(AllowedDays.Of(Earliest, Latest, day => day.Weekday < 5)));
    }

    [Fact]
    public void The_edge_classes_of_a_years_weekdays_are_javas_editions()
    {
        Assert.Equal(
            [
                "2 62090 2026-01-01 2026-12-31",
                "21 4786650 2026-01-29 2026-01-30 2026-03-30 2026-03-31 2026-04-29 2026-04-30",
                "4 208170 2026-12-28 2026-12-29 2026-12-30 2026-12-31",
                "4 207261 2026-03-31 2026-06-30 2026-09-30 2026-12-31",
                "24 6208171 2026-01-01 2026-01-30 2026-02-02 2026-02-27 2026-03-02 2026-03-31",
                "104 112995142 2026-01-02 2026-01-05 2026-01-09 2026-01-12 2026-01-16 2026-01-19",
                "113 133288076 2026-01-01 2026-01-02 2026-01-08 2026-01-09 2026-01-15 2026-01-16",
            ],
            Classes(AllowedDays.Of(Day.Of(2026, 1, 1), Day.Of(2026, 12, 31), day => day.Weekday < 5)));
    }

    [Fact]
    public void A_months_edges_are_javas_editions_where_it_has_them()
    {
        Assert.Equal(
            ["2 61599 2026-03-01 2026-03-31", "3 123254 2026-03-29 2026-03-30 2026-03-31", "1 20543 2026-03-31"],
            Classes(AllowedDays.Every(Day.Of(2026, 3, 1), Day.Of(2026, 3, 31))));
    }

    [Fact]
    public void Two_later_centuries_edges_are_javas_editions()
    {
        var later = Day.Of(2200, 1, 1);
        Assert.Equal(
            [
                "2 398844 2200-01-01 2400-12-31",
                "151 1464117539 2204-02-29 2208-02-29 2212-02-29 2216-02-29 2220-02-29 2224-02-29",
                "49 163764675 2204-12-31 2208-12-31 2212-12-31 2216-12-31 2220-12-31 2224-12-31",
                "5878 2293991728786 2204-02-29 2208-02-29 2212-02-29 2216-02-29 2220-02-29 2224-02-29",
                "288 5536406480 2201-12-28 2201-12-29 2201-12-30 2201-12-31 2202-01-01 2202-01-02",
                "804 43032616071 2200-03-31 2200-06-30 2200-09-30 2200-12-31 2201-03-31 2201-06-30",
            ],
            Classes(AllowedDays.Every(later, later.Plus(73_413))));
    }

    [Fact]
    public void Two_years_of_mondays_edges_are_javas_editions()
    {
        Assert.Equal(
            [
                "2 56243 2020-01-06 2021-12-27",
                "8 675140 2020-03-30 2020-06-29 2020-08-31 2020-11-30 2021-03-29 2021-05-31",
                "2 55886 2020-12-28 2021-01-04",
                "48 22045219 2020-01-06 2020-01-27 2020-02-03 2020-02-24 2020-03-02 2020-03-30",
                "104 102362260 2020-01-06 2020-01-13 2020-01-20 2020-01-27 2020-02-03 2020-02-10",
                "103 100387508 2020-01-06 2020-01-13 2020-01-20 2020-01-27 2020-02-03 2020-02-10",
            ],
            Classes(AllowedDays.Of(Day.Of(2020, 1, 1), Day.Of(2021, 12, 31), day => day.Weekday == 0)));
    }

    [Fact]
    public void The_edges_from_the_anchor_are_javas_editions()
    {
        Assert.Equal(
            [
                "2 34697 2001-01-01 2001-12-31",
                "29 5039633 2001-01-29 2001-01-30 2001-01-31 2001-03-29 2001-03-30 2001-03-31",
                "4 116860 2001-12-28 2001-12-29 2001-12-30 2001-12-31",
                "4 115951 2001-03-31 2001-06-30 2001-09-30 2001-12-31",
            ],
            Classes(AllowedDays.Every(Proptastic.Calendar.Anchor, Day.Of(2001, 12, 31))));
    }

    [Fact]
    public void Class_7_keeps_its_four_days_first_then_the_rollovers()
    {
        Assert.Equal(
            ["2038-01-19", "2038-01-20", "2019-04-06", "2019-04-07", "2036-02-07", "2038-11-20", "2038-11-21"],
            CalendarEdges.Of(AllowedDays.Every(Day.Of(2000, 1, 1), Latest), Proptastic.Calendar.Anchor)[6].Select(day => day.ToString()));
    }

    [Fact]
    public void A_day_draws_from_its_choices_as_javas_edition_does()
    {
        Draws(DaysOf((null, null)),
            ("", "2001-01-01"), ("0 1", "2001-01-02"), ("0 2", "2000-12-31"), ("0 3", "2001-01-03"), ("0 max", "1900-01-01"),
            ("1 0 0", "2100-12-31"), ("1 0 1", "1900-01-01"), ("1 1 0", "2000-02-29"), ("1 1 2", "1996-02-29"),
            ("1 3 5", "2012-02-29"), ("1 6 3", "2038-01-20"), ("0 73412", "1900-01-02"), ("0 73413", "1900-01-01"));
        Draws(DaysOf((null, null), Weekend),
            ("", "2001-01-01"), ("0 1", "2001-01-02"), ("0 2", "2000-12-29"), ("1 7 0", "2000-02-29"), ("1 8 3", "1980-02-29"),
            ("1 9 1", "1996-02-29"), ("0 max", "1900-01-01"));
        Draws(DaysOf((Day.Of(2026, 1, 1), Day.Of(2026, 12, 31))), ("", "2026-01-01"), ("0 2", "2026-01-03"), ("1 0 1", "2026-12-31"));
        Draws(DaysOf((null, Day.Of(1800, 1, 1))), ("", "1800-01-01"), ("0 1", "1799-12-31"), ("0 max", "1599-01-02"));
        Draws(DaysOf((Day.Of(2200, 1, 1), null)), ("", "2200-01-01"), ("0 2", "2200-01-03"));
        Assert.Equal("0/0 0/73413", Replayed(DaysOf((null, null)), "").Choices);
        Assert.Equal("1/1 1/6 2/150", Replayed(DaysOf((null, null)), "1 1 2").Choices);
    }

    [Fact]
    public void An_edge_and_a_plain_day_say_each_others_choices()
    {
        var all = DaysOf((null, null));
        var edge = Source.Replay([new(1, 1), new(1, 1), new(0, 0)]);
        edge.Draw(all);
        Assert.Equal("0/0 614/73413", new ChoiceSequence(edge.Typed.Plain!).Text);
        var drawn = Source.Replay([new(0, 1), new(614, ulong.MaxValue)]);
        Assert.Equal(Day.Of(2000, 2, 29), drawn.Draw(all));
        Assert.Equal("1/1 1/6 0/150", new ChoiceSequence(drawn.Typed.AsEdges!).Text);
        var other = Source.Replay([new(0, 1), new(5, ulong.MaxValue)]);
        other.Draw(all);
        Assert.Null(other.Typed.AsEdges);
        Assert.Equal([0UL, 614], all.PlainChoices(Day.Of(2000, 2, 29)));
        var weekdays = DaysOf((null, null), Weekend);
        Assert.Null(weekdays.PlainChoices(Day.Of(2001, 1, 6)));
        Assert.Equal([0UL, 7], weekdays.PlainChoices(Day.Of(2001, 1, 5)));
        Assert.Null(all.PlainChoices(Day.Of(1899, 12, 31)));
    }

    [Fact]
    public void The_nearest_allowed_day_is_the_earlier_of_two_as_near()
    {
        var first = Day.Of(2026, 1, 1);
        var thursdays = AllowedDays.Of(first, first.Plus(30), day => day.Weekday == 3);
        Assert.Equal(5UL, thursdays.Count);
        Assert.Equal(1UL, thursdays.Nearest(first.Plus(7)));
        Assert.Equal(0UL, thursdays.Nearest(first.Plus(3)));
        Assert.Equal(1UL, thursdays.Nearest(first.Plus(4)));
        Assert.Equal(0UL, thursdays.Nearest(first.Plus(-9)));
        Assert.Equal(4UL, thursdays.Nearest(first.Plus(99)));
        Assert.True(thursdays.Has(first.Plus(14)));
        Assert.False(thursdays.Has(first.Plus(15)));
        var mondaysAndWednesdays = AllowedDays.Of(first, first.Plus(30), day => day.Weekday is 0 or 2);
        var tuesday = Day.Of(2026, 1, 6);
        Assert.Equal(tuesday.Plus(-1), mondaysAndWednesdays.At(mondaysAndWednesdays.Nearest(tuesday)));
        var every = AllowedDays.Every(first, first.Plus(30));
        Assert.Equal(0UL, every.Nearest(first.Plus(-5)));
        Assert.Equal(30UL, every.Nearest(first.Plus(45)));
        Assert.False(every.Has(first.Plus(31)) || every.Has(first.Plus(-1)));
    }

    [Fact]
    public void A_range_with_no_day_or_too_many_to_list_is_refused()
    {
        Assert.Equal(
            "proptastic: Dates() has no values, because 2026-02-01 is after 2026-01-01.\nSwap the bounds, or drop one.",
            Assert.Throws<ArgumentException>(() => DaysOf((Day.Of(2026, 2, 1), Day.Of(2026, 1, 1)))).Message);
        Assert.Equal(
            "proptastic: Dates() lists the days it draws from, but its range has more than 100,000: bound it within 100,000 days",
            Assert.Throws<ArgumentException>(() => DaysOf((Earliest, Earliest.Plus(100_000)), Weekend)).Message);
        Assert.NotNull(DaysOf((Earliest, Earliest.Plus(99_999)), Weekend));
        Assert.Equal(
            "proptastic: Dates() leaves no day to draw between 2026-12-05 and 2026-12-06",
            Assert.Throws<ArgumentException>(() => DaysOf((Day.Of(2026, 12, 5), Day.Of(2026, 12, 6)), Weekend)).Message);
    }

    [Fact]
    public void An_unsaid_bound_is_the_windows_or_a_window_past_the_other_held_to_the_type()
    {
        Assert.Equal((Earliest, Latest), DaysOf((null, null)).Bounds);
        var after = Day.Of(2200, 1, 1);
        Assert.Equal(after.Plus(73_413), DaysOf((after, null)).Bounds.Max);
        var before = Day.Of(1800, 1, 1);
        Assert.Equal(before.Plus(-73_413), DaysOf((null, before)).Bounds.Min);
        var inside = Day.Of(2050, 1, 1);
        Assert.Equal((inside, Latest), DaysOf((inside, null)).Bounds);
        var held = (Day.Of(-9_999, 1, 1), Day.Of(9_999, 12, 31));
        Assert.Equal(held.Item2, Days.Of("Dates()", (Day.Of(9_990, 1, 1), null), [], held).Bounds.Max);
    }
}
