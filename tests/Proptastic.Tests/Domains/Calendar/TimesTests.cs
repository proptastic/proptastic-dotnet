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
/// <c>Times()</c> as <see cref="TimeOnly"/>, held to what Java's edition draws from the same
/// choices, as Rust's tests are, each nanosecond floored to its 100 ns tick (N2).
/// </summary>
public class TimesTests
{
    private const string Max = "18446744073709551615";

    private static readonly TimeOnly HalfPastNine = new(9, 30, 15, 500);

    private static (TimeOnly Time, string Choices) Replayed(Domain<TimeOnly> domain, string choices)
    {
        var source = Source.Replay([.. choices.Replace("max", Max, StringComparison.Ordinal).Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(choice => new Choice(ulong.Parse(choice, CultureInfo.InvariantCulture), ulong.MaxValue))]);
        var time = source.Draw(domain);
        return (time, source.Choices.Text);
    }

    /// <summary>Each golden's choices, after the edge's choice, 0, as every domain here has an edge in range.</summary>
    private static void Draws(Domain<TimeOnly> domain, params (string Choices, string Wanted)[] goldens)
    {
        foreach (var (choices, wanted) in goldens)
        {
            Assert.Equal(wanted, Shown.Of(Replayed(domain, $"0 {choices}".TrimEnd()).Time).Flat);
        }
    }

    [Trait(Needs.Trait, Needs.NetTypes)]
    [Fact]
    public void A_time_draws_from_its_choices_as_javas_edition_does_floored_to_its_tick()
    {
        Draws(Times(), ("", "00:00"), ("1", "00:00:01"), ("0 1 5", "00:00"), ("0 1 100", "00:00:00.000000100"), ("max", "23:59:59"),
            ("max 1 max", "23:59:59.999999900"), ("3600 1 250000000", "01:00:00.250"));
        Draws(Times().Every(TimeSpan.FromMinutes(15)), ("", "00:00"), ("1", "00:15"), ("2", "00:30"), ("max", "23:45"));
        Draws(Times().AtLeast(HalfPastNine), ("", "09:30:15.500"), ("0 1 300", "09:30:15.500000300"), ("1", "09:30:16"), ("max", "23:59:59"));
        Draws(Times().AtMost(HalfPastNine), ("", "00:00"), ("max", "09:30:15"), ("max 1 max", "09:30:15.500"));
    }

    [Trait(Needs.Trait, Needs.NetTypes)]
    [Fact]
    public void A_bound_takes_its_whole_tick_and_a_strict_one_the_tick_beside_it()
    {
        Assert.Equal(new TimeOnly(HalfPastNine.Ticks + 1), Replayed(Times().GreaterThan(HalfPastNine), "0").Time);
        Assert.Equal(new TimeOnly(HalfPastNine.Ticks - 1), Replayed(Times().LessThan(HalfPastNine), $"0 {Max} 1 {Max}").Time);
        Assert.Equal("0/0 34215/34215 1/1 500000099/500000099", Replayed(Times().AtMost(HalfPastNine), $"0 {Max} 1 {Max}").Choices);
        Assert.Equal(
            "proptastic: Times().GreaterThan(23:59:59.999999900) has no values, because no time of day is later than 23:59:59.999999900.",
            Assert.Throws<ArgumentException>(() => Times().GreaterThan(TimeOnly.MaxValue)).Message);
        Assert.Equal(
            "proptastic: Times().LessThan(00:00) has no values, because no time of day is sooner than 00:00.",
            Assert.Throws<ArgumentException>(() => Times().LessThan(TimeOnly.MinValue)).Message);
        Assert.Equal(new TimeOnly(1), Replayed(Times().GreaterThan(TimeOnly.MinValue), "0").Time);
        Assert.Equal(new TimeOnly(TimeOnly.MaxValue.Ticks - 1), Replayed(Times().LessThan(TimeOnly.MaxValue), $"0 {Max} 1 {Max}").Time);
    }

    [Fact]
    public void Swapped_bounds_are_refused_saying_each_as_it_was_given()
    {
        Assert.Equal(
            "proptastic: Times().AtLeast(10:00).AtMost(09:00) has no values, because 10:00 is after 09:00.\nSwap the bounds, or drop one.",
            Assert.Throws<ArgumentException>(() => Times().AtLeast(new TimeOnly(10, 0, 0)).AtMost(new TimeOnly(9, 0, 0))).Message);
    }

    [Trait(Needs.Trait, Needs.NetTypes)]
    [Fact]
    public void A_step_must_divide_a_day()
    {
        Assert.Equal(
            "proptastic: Times().Every(00:07:00) takes a step that divides a day, so its grid is the same every day: 00:07:00 doesn't",
            Assert.Throws<ArgumentException>(() => Times().Every(TimeSpan.FromMinutes(7))).Message);
        Assert.Throws<ArgumentException>(() => Times().Every(TimeSpan.FromMinutes(-15)));
        Assert.Equal(TimeOnly.MinValue, Replayed(Times().Every(TimeSpan.FromDays(1)), "").Time);
        Assert.Equal(new TimeOnly(0, 0, 1, 500), Replayed(Times().Every(TimeSpan.FromMilliseconds(1_500)), "0 1").Time);
    }

    [Trait(Needs.Trait, Needs.NetTypes)]
    [Fact]
    public void The_edges_are_the_times_where_clocks_and_rounding_break()
    {
        string[] edges = [.. Enumerable.Range(0, 12).Select(index => Shown.Of(Replayed(Times(), $"1 {index}").Time).Flat)];
        Assert.Equal(
            ["00:00", "00:00:00.000000500", "00:00:00.000500", "00:59:59", "11:59:59", "12:00", "12:59:59", "13:00", "23:59:59",
                "23:59:59.999500", "23:59:59.999999500", "23:59:59.999999900"],
            edges);
        Assert.Equal("1/1 11/11", Replayed(Times(), "1 11").Choices);
        Assert.Equal([0UL, 43_200, 0], Times().PlainChoices(new TimeOnly(12, 0, 0)));
        Assert.Equal([0UL, 3_600, 1, 250_000_000], Times().PlainChoices(new TimeOnly(1, 0, 0, 250)));
        var source = Source.Replay([new(1, 1), new(5, 11)]);
        source.Draw(Times());
        Assert.Equal("0/0 43200/86399 0/1", new ChoiceSequence(source.Typed.Plain!).Text);
        var last = Source.Replay([new(1, 1), new(11, 11)]);
        last.Draw(Times());
        Assert.Equal("0/0 86399/86399 1/1 999999900/999999999", new ChoiceSequence(last.Typed.Plain!).Text);
        Assert.Null(Times().AtLeast(new TimeOnly(12, 0, 0)).PlainChoices(new TimeOnly(1, 0, 0)));
    }

    [Trait(Needs.Trait, Needs.NetTypes)]
    [Fact]
    public void A_bound_or_a_grid_keeps_the_edges_on_it()
    {
        var afternoon = Times().AtLeast(new TimeOnly(12, 0, 0));
        Assert.Equal(new TimeOnly(12, 0, 0), Replayed(afternoon, "1 0").Time);
        Assert.Equal("1/1 6/6", Replayed(afternoon, "1 99").Choices);
        var hours = Times().Every(TimeSpan.FromHours(1));
        Assert.Equal([TimeOnly.MinValue, new(12, 0, 0), new(13, 0, 0)], Enumerable.Range(0, 3).Select(index => Replayed(hours, $"1 {index}").Time));
        Assert.Equal("5/36000 0/1", Replayed(Times().AtLeast(new TimeOnly(1, 0, 0)).AtMost(new TimeOnly(11, 0, 0)), "5").Choices);
        Assert.Equal(new TimeOnly(13, 0, 0), Replayed(Times().Every(TimeSpan.FromMinutes(15)), "1 2").Time);
    }

    [Fact]
    public void At_random_about_one_time_in_five_is_an_edge()
    {
        TimeOnly[] edges = [.. Enumerable.Range(0, 12).Select(index => Replayed(Times(), $"1 {index}").Time)];
        var drawn = Enumerable.Range(0, 10_000).Select(draw => Source.Random(0x5eed + (ulong)draw).Draw(Times()));
        Assert.InRange(drawn.Count(time => edges.Contains(time)), 1_850, 2_250);
    }

    [Trait(Needs.Trait, Needs.NetTypes)]
    [Fact]
    public void A_time_is_shown_as_iso_writes_it_and_pinned_as_its_constructor()
    {
        Assert.Equal("09:30:15.500", Shown.Of(HalfPastNine).Flat);
        Assert.Equal("new TimeOnly(9, 30, 15, 500)", Shown.Written(HalfPastNine)?.Flat);
        Assert.Equal("new TimeOnly(9, 30, 0)", Shown.Written(new TimeOnly(9, 30, 0))?.Flat);
        Assert.Equal("new TimeOnly(9, 30, 15)", Shown.Written(new TimeOnly(9, 30, 15))?.Flat);
        Assert.Equal("new TimeOnly(0, 0, 0, 0, 1)", Shown.Written(new TimeOnly(10))?.Flat);
        Assert.Equal("new TimeOnly(863999999999)", Shown.Written(TimeOnly.MaxValue)?.Flat);
    }

    [Trait(Needs.Trait, Needs.NetTypes)]
    [Fact]
    public void A_failure_shrinks_toward_midnight_and_is_pinned_as_its_constructor()
    {
        using var own = OwnFoldersAttribute.Fresh();
        var failure = Assert.Throws<PropertyFailedException>(() =>
            ForAll(Times()).Seed(0x5eed).Check(time => Assert.True(time < new TimeOnly(12, 0, 0)))).Message;
        Assert.Contains("time = 12:00\n", failure, StringComparison.Ordinal);
        Assert.Contains(".Example(new TimeOnly(12, 0, 0))", failure, StringComparison.Ordinal);
    }
}
