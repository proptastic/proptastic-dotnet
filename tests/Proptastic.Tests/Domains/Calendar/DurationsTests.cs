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
/// <c>Durations()</c> as <see cref="TimeSpan"/>, signed as Java's are, ported from Rust's tests,
/// each nanosecond floored to its 100 ns tick (N2).
/// </summary>
public class DurationsTests
{
    private const string Max = "18446744073709551615";

    private static readonly TimeSpan Longest = TimeSpan.FromDays(73_414) - TimeSpan.FromTicks(1);

    private static (TimeSpan Length, string Choices) Replayed(Domain<TimeSpan> domain, string choices)
    {
        var source = Source.Replay([.. choices.Replace("max", Max, StringComparison.Ordinal).Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(choice => new Choice(ulong.Parse(choice, CultureInfo.InvariantCulture), ulong.MaxValue))]);
        var length = source.Draw(domain);
        return (length, source.Choices.Text);
    }

    private static string Failure(Domain<TimeSpan> domain, Func<TimeSpan, bool> fails)
    {
        using var own = OwnFoldersAttribute.Fresh();
        return Assert.Throws<PropertyFailedException>(() =>
            ForAll(domain).Seed(0x5eed).Tries(2_000).Check(length => Assert.False(fails(length)))).Message;
    }

    [Fact]
    public void A_length_draws_its_seconds_outwards_from_zero_then_its_fraction()
    {
        Assert.Equal(TimeSpan.Zero, Replayed(Durations(), "").Length);
        Assert.Equal(TimeSpan.FromSeconds(1), Replayed(Durations(), "0 1").Length);
        Assert.Equal(TimeSpan.FromSeconds(-1), Replayed(Durations(), "0 2").Length);
        Assert.Equal(TimeSpan.FromSeconds(3), Replayed(Durations(), "0 5").Length);
        Assert.Equal(TimeSpan.FromSeconds(3) + TimeSpan.FromTicks(7), Replayed(Durations(), "0 5 1 700").Length);
        Assert.Equal(TimeSpan.FromSeconds(3), Replayed(Durations(), "0 5 1 99").Length);
        Assert.Equal(TimeSpan.FromSeconds(-1) + TimeSpan.FromTicks(7), Replayed(Durations(), "0 2 1 700").Length);
        Assert.Equal(-TimeSpan.FromDays(73_414) + TimeSpan.FromTicks(1), Replayed(Durations(), "0 max").Length);
        Assert.Equal("0/0 0/12685939199 0/1", Replayed(Durations(), "").Choices);
        Assert.Equal("1/1 3/10", Replayed(Durations(), "1 3").Choices);
        Assert.Equal(Longest, Replayed(Durations().AtLeast(TimeSpan.Zero), "0 max 1 max").Length);
    }

    [Fact]
    public void The_edges_go_either_way_the_shortest_first_and_one_unit_is_a_tick()
    {
        TimeSpan[] edges = [.. Enumerable.Range(0, 11).Select(index => Replayed(Durations(), $"1 {index}").Length)];
        Assert.Equal(
            [TimeSpan.Zero, TimeSpan.FromTicks(1), TimeSpan.FromTicks(-1), TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(-1),
                TimeSpan.FromHours(23), TimeSpan.FromHours(-23), TimeSpan.FromDays(1), TimeSpan.FromDays(-1), TimeSpan.FromHours(25),
                TimeSpan.FromHours(-25)],
            edges);
        var day = Durations().AtLeast(TimeSpan.FromHours(1)).AtMost(TimeSpan.FromHours(24));
        Assert.Equal([TimeSpan.FromHours(23), TimeSpan.FromDays(1)], Enumerable.Range(0, 2).Select(index => Replayed(day, $"1 {index}").Length));
        var none = Durations().AtLeast(TimeSpan.FromSeconds(2)).AtMost(TimeSpan.FromSeconds(3));
        Assert.Equal("0/1 0/1", Replayed(none, "").Choices);
    }

    [Fact]
    public void An_edge_says_the_choices_its_value_is_drawn_from_plainly()
    {
        Assert.Equal([0UL, 2 * 23 * 3_600 - 1, 0], Durations().PlainChoices(TimeSpan.FromHours(23)));
        Assert.Equal([0UL, 9, 1, 700], Durations().PlainChoices(TimeSpan.FromSeconds(5) + TimeSpan.FromTicks(7)));
        Assert.Null(Durations().PlainChoices(Longest + TimeSpan.FromTicks(1)));
        var source = Source.Replay([new(1, 1), new(5, 10)]);
        Assert.Equal(TimeSpan.FromHours(23), source.Draw(Durations()));
        Assert.Equal("0/0 165599/12685939199 0/1", new ChoiceSequence(source.Typed.Plain!).Text);
        var minusTick = Source.Replay([new(1, 1), new(2, 10)]);
        Assert.Equal(TimeSpan.FromTicks(-1), minusTick.Draw(Durations()));
        Assert.Equal("0/0 2/12685939199 1/1 999999900/999999999", new ChoiceSequence(minusTick.Typed.Plain!).Text);
    }

    [Fact]
    public void Bounds_take_their_whole_tick_and_strict_ones_the_tick_beside()
    {
        var open = Durations().GreaterThan(TimeSpan.FromSeconds(1)).LessThan(TimeSpan.FromSeconds(2));
        var drawn = Enumerable.Range(0, 3_000).Select(draw => Source.Random(0x5eed + (ulong)draw).Draw(open)).ToList();
        Assert.All(drawn, length => Assert.True(length > TimeSpan.FromSeconds(1) && length < TimeSpan.FromSeconds(2)));
        Assert.Equal(TimeSpan.FromSeconds(1) + TimeSpan.FromTicks(1), Replayed(open, "").Length);
        Assert.Equal(TimeSpan.FromSeconds(2) - TimeSpan.FromTicks(1), Replayed(open, "0 1 max").Length);
        Assert.Equal(TimeSpan.MaxValue, Replayed(Durations().AtMost(TimeSpan.MaxValue).AtLeast(TimeSpan.MaxValue), "0 0 1 max").Length);
        Assert.Equal(TimeSpan.MinValue, Replayed(Durations().AtLeast(TimeSpan.MinValue).AtMost(TimeSpan.MinValue), "0 0").Length);
        Assert.Equal(
            "proptastic: Durations().AtLeast(PT6S).AtMost(PT5S) has no values, because PT6S is after PT5S.\nSwap the bounds, or drop one.",
            Assert.Throws<ArgumentException>(() => Durations().AtLeast(TimeSpan.FromSeconds(6)).AtMost(TimeSpan.FromSeconds(5))).Message);
        Assert.Throws<ArgumentException>(() => Durations().GreaterThan(TimeSpan.Zero).LessThan(TimeSpan.FromTicks(1)));
        Assert.Contains("because no length is longer than", Assert.Throws<ArgumentException>(() => Durations().GreaterThan(TimeSpan.MaxValue)).Message, StringComparison.Ordinal);
        Assert.Contains("because no length is shorter than", Assert.Throws<ArgumentException>(() => Durations().LessThan(TimeSpan.MinValue)).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_failure_shrinks_toward_zero_or_the_bound_and_off_an_edge()
    {
        var any = Failure(Durations(), _ => true);
        Assert.Contains("length = PT0S\n", any, StringComparison.Ordinal);
        Assert.Contains(".Example(TimeSpan.Zero)", any, StringComparison.Ordinal);
        var tooLong = Failure(Durations(), length => length > TimeSpan.FromHours(2));
        Assert.Contains("length = PT2H1S\n", tooLong, StringComparison.Ordinal);
        Assert.Contains(".Example(TimeSpan.FromSeconds(7201))", tooLong, StringComparison.Ordinal);
        var bounded = Failure(Durations().AtLeast(TimeSpan.FromMilliseconds(250)), _ => true);
        Assert.Contains("length = PT0.25S\n", bounded, StringComparison.Ordinal);
        Assert.Contains(".Example(TimeSpan.FromMilliseconds(250))", bounded, StringComparison.Ordinal);
    }

    [Fact]
    public void A_length_is_shown_as_javas_duration_writes_it()
    {
        (long Seconds, uint Nanos, string Java)[] shown =
        [
            (0, 0, "PT0S"), (0, 1, "PT0.000000001S"), (1, 0, "PT1S"), (0, 500_000_000, "PT0.5S"), (5, 300, "PT5.0000003S"),
            (60, 0, "PT1M"), (90, 0, "PT1M30S"), (3_600, 0, "PT1H"), (3_660, 0, "PT1H1M"), (3_601, 0, "PT1H1S"), (90_000, 0, "PT25H"),
            (3_661, 250_000_000, "PT1H1M1.25S"), (-1, 0, "PT-1S"), (-90, 0, "PT-1M-30S"), (-3_600, 0, "PT-1H"),
            (-1, 500_000_000, "PT-0.5S"), (-2, 500_000_000, "PT-1.5S"), (-1, 999_999_999, "PT-0.000000001S"),
            (-61, 500_000_000, "PT-1M-0.5S"), (-3_601, 0, "PT-1H-1S"),
        ];
        Assert.All(shown, each => Assert.Equal(each.Java, new Lapse(each.Seconds, each.Nanos).ToString()));
        Assert.Equal("PT-0.0000001S", Shown.Of(TimeSpan.FromTicks(-1)).Flat);
        Assert.Equal("TimeSpan.FromTicks(-1)", Shown.Written(TimeSpan.FromTicks(-1))?.Flat);
        Assert.Equal("TimeSpan.FromSeconds(-90)", Shown.Written(TimeSpan.FromSeconds(-90))?.Flat);
    }

    [Fact]
    public void A_lengths_parts_count_a_nanosecond_on_and_back()
    {
        var second = Lapse.Whole(1);
        Assert.Equal(new Lapse(1, 1), second.Step(true));
        Assert.Equal(new Lapse(0, 999_999_999), second.Step(false));
        Assert.Equal(new Lapse(-3, 999_999_995), new Lapse(2, 5).Negated());
        Assert.Equal(new Lapse(2, 5), new Lapse(2, 5).Negated().Negated());
        Assert.Equal(new Lapse(-1, 999_999_900), Lapse.Of(TimeSpan.FromTicks(-1)));
        Assert.Equal(TimeSpan.FromTicks(-1), new Lapse(-1, 999_999_999).ToTimeSpan());
        Assert.Equal(new Lapse(-5, 100), new Lapse(-5, 1).Ceiled);
        Assert.Equal(Lapse.Whole(-4), new Lapse(-5, 999_999_901).Ceiled);
        Assert.Equal(new Lapse(-5, 200), new Lapse(-5, 200).Ceiled);
    }
}
