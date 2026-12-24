using System;
using System.Globalization;
using System.Linq;
using Proptastic.Choices;
using Proptastic.Report;
using Proptastic.Tests.Isolation;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Domains.Calendar;

/// <summary>
/// <c>DateTimes()</c> and <c>Instants()</c>, held to what Java's edition draws from the same
/// choices, as Rust's tests are, each nanosecond floored to its 100 ns tick (N2).
/// </summary>
public class DateTimesTests
{
    private const string Max = "18446744073709551615";

    private static readonly DateTimeOffset Anchor = new(2001, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static (T Value, string Choices) Replayed<T>(Domain<T> domain, string choices)
    {
        var source = Source.Replay([.. choices.Replace("max", Max, StringComparison.Ordinal).Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(choice => new Choice(ulong.Parse(choice, CultureInfo.InvariantCulture), ulong.MaxValue))]);
        var value = source.Draw(domain);
        return (value, source.Choices.Text);
    }

    private static void Draws<T>(Domain<T> domain, params (string Choices, string Wanted)[] goldens)
    {
        foreach (var (choices, wanted) in goldens)
        {
            Assert.Equal(wanted, Shown.Of(Replayed(domain, choices).Value).Flat);
        }
    }

    private static string Failure<T>(Domain<T> domain, Func<T, bool> fails)
    {
        using var own = OwnFoldersAttribute.Fresh();
        return Assert.Throws<PropertyFailedException>(() =>
            ForAll(domain).Seed(0x5eed).Tries(2_000).Check(at => Assert.False(fails(at)))).Message;
    }

    [Fact]
    public void A_date_time_draws_from_its_choices_as_javas_edition_does()
    {
        Draws(DateTimes(), ("", "2001-01-01T00:00"), ("0 1 3600", "2001-01-02T01:00"), ("0 2 7 1 900", "2000-12-31T00:00:07.000000900"),
            ("0 2 7 1 9", "2000-12-31T00:00:07"), ("1 1 0 5", "2000-02-29T00:00:05"), ("0 0 max", "2001-01-01T23:59:59"));
        var bounded = DateTimes().AtLeast(new DateTime(2026, 3, 1, 10, 0, 0, 500)).AtMost(new DateTime(2026, 3, 2, 9, 0, 0));
        Draws(bounded, ("", "2026-03-01T10:00:00.500"), ("0 0 max", "2026-03-01T23:59:59"), ("0 0 1", "2026-03-01T10:00:01"),
            ("0 0 0 1 700", "2026-03-01T10:00:00.500000700"), ("0 1 0", "2026-03-02T00:00"), ("0 1 max", "2026-03-02T09:00"),
            ("0 1 max 1 max", "2026-03-02T09:00"));
        var hourly = DateTimes().AtLeast(new DateTime(2026, 3, 1, 10, 30, 0)).Every(TimeSpan.FromHours(1));
        Draws(hourly, ("", "2026-03-01T11:00"), ("0 0 1", "2026-03-01T12:00"), ("0 1 0", "2026-03-02T00:00"));
    }

    [Fact]
    public void A_low_bound_off_the_grid_moves_to_its_next_point_or_the_next_midnight()
    {
        var late = DateTimes().AtLeast(new DateTime(2026, 3, 1, 23, 0, 1)).Every(TimeSpan.FromHours(1));
        Assert.Equal(new DateTime(2026, 3, 2), Replayed(late, "").Value);
        var onIt = DateTimes().AtLeast(new DateTime(2026, 3, 1, 1, 0, 0)).Every(TimeSpan.FromHours(1));
        Assert.Equal(new DateTime(2026, 3, 1, 1, 0, 0), Replayed(onIt, "").Value);
    }

    [Fact]
    public void A_date_times_plain_choices_are_its_days_then_its_times()
    {
        Assert.Equal([0UL, 0, 5, 0], DateTimes().PlainChoices(new DateTime(2001, 1, 1, 0, 0, 5)));
        Assert.Equal([0UL, 1, 5, 1, 700], DateTimes().PlainChoices(new DateTime(2001, 1, 2, 0, 0, 5).AddTicks(7)));
        Assert.Null(DateTimes().PlainChoices(new DateTime(1800, 1, 1)));
        var day = new DateTime(2026, 3, 1);
        var bounded = DateTimes().AtLeast(day.AddSeconds(60)).AtMost(day.AddDays(2).AddSeconds(60));
        Assert.Null(bounded.PlainChoices(day.AddSeconds(59)));
        Assert.Equal([0UL, 0, 1, 0], bounded.PlainChoices(day.AddSeconds(61)));
        Assert.Equal([0UL, 1, 59, 0], bounded.PlainChoices(day.AddDays(1).AddSeconds(59)));
        Assert.Null(bounded.PlainChoices(day.AddDays(2).AddSeconds(61)));
    }

    [Fact]
    public void A_low_bound_after_the_high_is_refused_and_a_bound_on_one_tick_draws_it()
    {
        var day = new DateTime(2026, 3, 1);
        Assert.Equal(
            "proptastic: DateTimes().AtLeast(2026-03-01T00:01:01).AtMost(2026-03-01T00:01) has no values, because 2026-03-01T00:01:01 is after 2026-03-01T00:01.\nSwap the bounds, or drop one.",
            Assert.Throws<ArgumentException>(() => DateTimes().AtLeast(day.AddSeconds(61)).AtMost(day.AddSeconds(60))).Message);
        Assert.Equal(day.AddSeconds(60), Replayed(DateTimes().AtLeast(day.AddSeconds(60)).AtMost(day.AddSeconds(60)), "").Value);
        Assert.Equal(
            "proptastic: DateTimes().Every(00:00:07) takes a step that divides a day, so its grid is the same every day: 00:00:07 doesn't",
            Assert.Throws<ArgumentException>(() => DateTimes().Every(TimeSpan.FromSeconds(7))).Message);
    }

    [Fact]
    public void An_instant_draws_from_its_choices_as_javas_edition_does()
    {
        Draws(Instants(), ("", "2001-01-01T00:00:00Z"), ("0 1 3600", "2001-01-02T01:00:00Z"), ("1 6 3 0", "2038-01-20T00:00:00Z"),
            ("0 2 7 1 900", "2000-12-31T00:00:07.000000900Z"), ("0 max", "1900-01-01T00:00:00Z"));
        Assert.Equal(Anchor, Replayed(Instants(), "").Value);
        Assert.Equal(TimeSpan.Zero, Replayed(Instants(), "0 1 3600").Value.Offset);
    }

    [Fact]
    public void A_bound_is_said_in_utc_and_a_strict_one_is_the_tick_beside_it()
    {
        Assert.Equal(Anchor.AddTicks(1), Replayed(Instants().GreaterThan(Anchor), "").Value);
        Assert.Equal(Anchor.AddTicks(1), Replayed(Instants().GreaterThan(Anchor.ToOffset(TimeSpan.FromHours(2))), "").Value);
        Assert.Equal(Anchor.AddTicks(-1), Replayed(Instants().LessThan(Anchor).AtLeast(Anchor.AddSeconds(-1)), $"0 0 0 1 {Max}").Value);
        Assert.Equal(
            "proptastic: Instants().AtLeast(2001-01-01T00:00:00Z).AtMost(2000-12-31T23:59:59Z) has no values, because 2001-01-01T00:00 is after 2000-12-31T23:59:59.\nSwap the bounds, or drop one.",
            Assert.Throws<ArgumentException>(() => Instants().AtLeast(Anchor).AtMost(Anchor.AddSeconds(-1))).Message);
        Assert.Equal(
            "proptastic: Instants().GreaterThan(9999-12-31T23:59:59.999999900Z) has no values, because none is later than 9999-12-31T23:59:59.999999900Z.",
            Assert.Throws<ArgumentException>(() => Instants().GreaterThan(DateTimeOffset.MaxValue)).Message);
        Assert.Equal(
            "proptastic: Instants().LessThan(0001-01-01T00:00:00Z) has no values, because none is sooner than 0001-01-01T00:00:00Z.",
            Assert.Throws<ArgumentException>(() => Instants().LessThan(DateTimeOffset.MinValue)).Message);
        Assert.Equal(DateTimeOffset.MinValue, Replayed(Instants().AtMost(DateTimeOffset.MinValue), "").Value);
        Assert.Equal(DateTimeOffset.MaxValue, Replayed(Instants().AtLeast(DateTimeOffset.MaxValue), $"0 0 {Max} 1 {Max}").Value);
    }

    [Fact]
    public void An_instant_on_a_grid_is_a_whole_number_of_steps_from_midnight_utc()
    {
        var minutes = Instants().Every(TimeSpan.FromMinutes(1)).AtLeast(Anchor.AddSeconds(30));
        Assert.Equal(Anchor.AddSeconds(60), Replayed(minutes, "").Value);
        Assert.Equal(Anchor.AddSeconds(120), Replayed(minutes, "0 0 1").Value);
        Assert.Equal([0UL, 0, 1], minutes.PlainChoices(Anchor.AddSeconds(120)));
    }

    [Fact]
    public void Each_is_shown_as_java_writes_it_and_pinned_as_its_constructor()
    {
        var early = new DateTimeOffset(1969, 12, 31, 23, 59, 54, TimeSpan.Zero).AddTicks(9_999_997);
        Assert.Equal("1969-12-31T23:59:54.999999700Z", Shown.Of(early).Flat);
        Assert.Equal($"new DateTimeOffset({early.Ticks}, TimeSpan.Zero)", Shown.Written(early)?.Flat);
        Assert.Equal("1970-01-01T00:00:01.000250Z", Shown.Of(DateTimeOffset.UnixEpoch.AddTicks(10_002_500)).Flat);
        Assert.Equal("new DateTimeOffset(2001, 1, 1, 9, 30, 15, 500, TimeSpan.Zero)", Shown.Written(new DateTimeOffset(2001, 1, 1, 9, 30, 15, 500, TimeSpan.Zero))?.Flat);
        Assert.Equal("2001-01-01T00:00:00Z", Shown.Of(new DateTimeOffset(2001, 1, 1, 2, 0, 0, TimeSpan.FromHours(2))).Flat);
        Assert.Equal("2001-01-01T09:30:15.500", Shown.Of(new DateTime(2001, 1, 1, 9, 30, 15, 500)).Flat);
        Assert.Equal("new DateTime(2001, 1, 1, 9, 30, 15, 500, 250)", Shown.Written(new DateTime(2001, 1, 1, 9, 30, 15, 500, 250))?.Flat);
        Assert.Equal("new DateTime(2001, 1, 1, 0, 0, 0)", Shown.Written(new DateTime(2001, 1, 1))?.Flat);
    }

    [Fact]
    public void A_failure_shrinks_toward_2001_and_is_pinned_as_its_constructor()
    {
        var instant = Failure(Instants(), _ => true);
        Assert.Contains("at = 2001-01-01T00:00:00Z\n", instant, StringComparison.Ordinal);
        Assert.Contains(".Example(new DateTimeOffset(2001, 1, 1, 0, 0, 0, TimeSpan.Zero))", instant, StringComparison.Ordinal);
        var late = Failure(DateTimes(), at => at.Year >= 2050);
        Assert.Contains("at = 2050-01-01T00:00\n", late, StringComparison.Ordinal);
        Assert.Contains(".Example(new DateTime(2050, 1, 1, 0, 0, 0))", late, StringComparison.Ordinal);
    }
}
