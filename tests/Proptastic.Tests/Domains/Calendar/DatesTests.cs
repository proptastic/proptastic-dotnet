using System;
using System.Globalization;
using System.Linq;
using Proptastic.Choices;
using Proptastic.Report;
using Proptastic.Tests.Isolation;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Domains.Calendar;

/// <summary><c>Dates()</c> as <see cref="DateOnly"/>, held to what Java's edition draws from the same choices, as Rust's tests are.</summary>
public class DatesTests
{
    private static string Replayed(Domain<DateOnly> domain, string choices) =>
        Source.Replay([.. choices.Replace("max", ulong.MaxValue.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(choice => new Choice(ulong.Parse(choice, CultureInfo.InvariantCulture), ulong.MaxValue))])
            .Draw(domain).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static void Draws(Domain<DateOnly> domain, params (string Choices, string Wanted)[] goldens)
    {
        foreach (var (choices, wanted) in goldens)
        {
            Assert.Equal(wanted, Replayed(domain, choices));
        }
    }

    private static string Failure(Domain<DateOnly> domain, Func<DateOnly, bool> fails)
    {
        using var own = OwnFoldersAttribute.Fresh();
        return Assert.Throws<PropertyFailedException>(() =>
            ForAll(domain).Seed(0x5eed).Tries(2_000).Check(day => Assert.False(fails(day)))).Message;
    }

    private static Dates Weekdays() => Dates().Excluding(DayOfWeek.Saturday, DayOfWeek.Sunday);

    [Fact]
    public void A_date_draws_from_its_choices_as_javas_edition_does()
    {
        Draws(Dates(), ("", "2001-01-01"), ("0 1", "2001-01-02"), ("0 2", "2000-12-31"), ("0 max", "1900-01-01"),
            ("1 0 0", "2100-12-31"), ("1 1 2", "1996-02-29"), ("1 6 3", "2038-01-20"), ("0 73413", "1900-01-01"));
        Draws(Dates().AtLeast(new(2026, 1, 1)).AtMost(new(2026, 12, 31)), ("", "2026-01-01"), ("0 2", "2026-01-03"), ("1 0 1", "2026-12-31"));
        Draws(Dates().AtMost(new(1800, 1, 1)), ("", "1800-01-01"), ("0 1", "1799-12-31"), ("0 max", "1599-01-02"));
        Draws(Dates().AtLeast(new(2200, 1, 1)), ("", "2200-01-01"), ("0 2", "2200-01-03"));
        Draws(Dates().GreaterThan(new(2001, 1, 1)).LessThan(new(2001, 2, 1)), ("", "2001-01-02"), ("0 1", "2001-01-03"), ("1 0 1", "2001-01-31"));
    }

    [Fact]
    public void A_refined_date_draws_from_its_choices_as_javas_edition_does()
    {
        Draws(Weekdays(), ("", "2001-01-01"), ("0 2", "2000-12-29"), ("1 7 0", "2000-02-29"), ("1 8 3", "1980-02-29"),
            ("1 9 1", "1996-02-29"), ("0 max", "1900-01-01"));
        Draws(Dates().On(DayOfWeek.Monday), ("", "2001-01-01"), ("0 1", "2001-01-08"), ("0 2", "2000-12-25"), ("1 0 1", "1900-01-01"));
        Draws(Dates().Excluding(new DateOnly(2001, 1, 1), new DateOnly(2000, 12, 31)),
            ("", "2001-01-02"), ("0 2", "2000-12-30"), ("1 7 0", "2000-02-29"), ("1 8 0", "2001-01-02"));
        Draws(Dates().Excluding(day => day.Day == 1), ("", "2000-12-31"), ("0 1", "2001-01-02"), ("0 2", "2000-12-30"), ("1 7 0", "2000-02-29"));
        Draws(Weekdays().On(DayOfWeek.Monday, DayOfWeek.Friday), ("", "2001-01-01"), ("0 1", "2001-01-05"), ("0 2", "2000-12-29"), ("0 3", "2001-01-08"));
    }

    [Fact]
    public void Each_shape_of_weekdays_leaves_out_the_same_days()
    {
        string[] Drawn(Domain<DateOnly> domain) =>
            [.. Enumerable.Range(0, 300).Select(draw => Source.Random(0x5eed + (ulong)draw).Draw(domain).ToString("O", CultureInfo.InvariantCulture))];
        var wanted = Drawn(Weekdays());
        Assert.All(wanted, day => Assert.True(DateOnly.Parse(day, CultureInfo.InvariantCulture).DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)));
        Assert.Equal(wanted, Drawn(Dates().Excluding(day => day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)));
        Assert.Equal(wanted, Drawn(Dates().On(DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday)));
    }

    [Trait(Needs.Trait, Needs.NetTypes)]
    [Fact]
    public void A_failure_shrinks_toward_the_anchor_among_the_allowed_days_and_is_pinned_as_its_constructor()
    {
        var mondays = Failure(Dates().Excluding(new DateOnly(2001, 1, 1)).On(DayOfWeek.Monday), _ => true);
        Assert.Contains("day = 2000-12-25\n", mondays, StringComparison.Ordinal);
        Assert.Contains(".Example(new DateOnly(2000, 12, 25))", mondays, StringComparison.Ordinal);
        Assert.Contains("day = 2000-02-29\n", Failure(Dates(), day => day is { Month: 2, Day: 29 }), StringComparison.Ordinal);
        Assert.Contains("day = 2050-01-01\n", Failure(Dates(), day => day.Year >= 2050), StringComparison.Ordinal);
    }

    [Fact]
    public void Every_bound_the_type_holds_is_taken_and_none_past_it()
    {
        Assert.Equal("0001-01-01", Replayed(Dates().AtMost(DateOnly.MinValue), ""));
        Assert.Equal("9999-12-31", Replayed(Dates().AtLeast(DateOnly.MaxValue), ""));
        Assert.Equal("9999-12-31", Replayed(Dates().AtLeast(DateOnly.MaxValue.AddDays(-1)), "0 1"));
        Assert.Equal(
            "proptastic: Dates().GreaterThan(9999-12-31) has no values, because no date is later than 9999-12-31.",
            Assert.Throws<ArgumentException>(() => Dates().GreaterThan(DateOnly.MaxValue)).Message);
        Assert.Equal(
            "proptastic: Dates().LessThan(0001-01-01) has no values, because no date is sooner than 0001-01-01.",
            Assert.Throws<ArgumentException>(() => Dates().LessThan(DateOnly.MinValue)).Message);
    }

    [Fact]
    public void Bounds_with_no_day_between_or_a_refinement_too_wide_or_leaving_none_are_refused()
    {
        Assert.Equal(
            "proptastic: Dates().AtLeast(2001-01-02).AtMost(2001-01-01) has no values, because 2001-01-02 is after 2001-01-01.\nSwap the bounds, or drop one.",
            Assert.Throws<ArgumentException>(() => Dates().AtLeast(new(2001, 1, 2)).AtMost(new(2001, 1, 1))).Message);
        Assert.Equal(
            "proptastic: Dates().AtLeast(1700-01-01).On(…) lists the days it draws from, but its range has more than 100,000: bound it within 100,000 days",
            Assert.Throws<ArgumentException>(() => Dates().AtLeast(new(1700, 1, 1)).On(DayOfWeek.Monday)).Message);
        Dates Saturday() => Dates().AtLeast(new(2001, 1, 6)).AtMost(new(2001, 1, 6));
        Assert.Equal(
            "proptastic: Dates().AtLeast(2001-01-06).AtMost(2001-01-06).Excluding(…) leaves no day to draw between 2001-01-06 and 2001-01-06",
            Assert.Throws<ArgumentException>(() => Saturday().Excluding(DayOfWeek.Saturday)).Message);
        Assert.Equal("2001-01-06", Replayed(Saturday().On(DayOfWeek.Saturday), ""));
    }

    [Trait(Needs.Trait, Needs.NetTypes)]
    [Fact]
    public void A_dates_plain_choices_are_its_offset_from_the_anchor_and_it_is_shown_as_iso_writes_it()
    {
        Assert.Equal([0UL, 1], Dates().PlainChoices(new DateOnly(2001, 1, 2)));
        Assert.Null(Weekdays().PlainChoices(new DateOnly(2001, 1, 6)));
        Assert.Equal("2000-02-29", Shown.Of(new DateOnly(2000, 2, 29)).Flat);
        Assert.Equal("new DateOnly(2000, 2, 29)", Shown.Written(new DateOnly(2000, 2, 29))?.Flat);
    }
}
