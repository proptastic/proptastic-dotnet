using System;
using System.Globalization;
using System.Linq;
using System.Numerics;
using Proptastic.Choices;
using Proptastic.Report;
using Proptastic.Tests.Isolation;
using Xunit;
using static Proptastic.Properties;
#if PROPTASTIC_PORTABLE
using Int128 = Proptastic.Portable.Int128;
#endif

namespace Proptastic.Tests.Domains;

/// <summary>Decisions 82 and 158: <c>Decimals()</c>, ported from Rust's tests, whose goldens are Java's edition's.</summary>
public class DecimalsTests
{
    private static decimal D(string text) => decimal.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);

    private static (decimal Value, string Choices) Replayed(Domain<decimal> domain, string choices)
    {
        var source = Source.Replay([.. choices.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(choice => new Choice(ulong.Parse(choice, CultureInfo.InvariantCulture), ulong.MaxValue))]);
        var value = source.Draw(domain);
        return (value, source.Choices.Text);
    }

    private static string Drawn(Domain<decimal> domain, string choices) => Replayed(domain, choices).Value.ToString(CultureInfo.InvariantCulture);

    /// <summary>What <paramref name="property"/> reports, run with folders of its own, so it replays nothing another left.</summary>
    private static string Failure(Action property)
    {
        using var own = OwnFoldersAttribute.Fresh();
        return Assert.Throws<PropertyFailedException>(property).Message;
    }

    private static decimal[] Sampled(Domain<decimal> domain, int count) =>
        [.. Enumerable.Range(0, count).Select(draw => Source.Random(0x5eed + (ulong)draw).Draw(domain))];

    [Theory]
    [InlineData("", "0")]
    [InlineData("0 2 1", "0.01")]
    [InlineData("0 2 2", "-0.01")]
    [InlineData("1 0 0 0", "0.0000000000")]
    [InlineData("1 1 1 3", "0.25")]
    [InlineData("1 2 1 3", "0.0000000002")]
    [InlineData("1 3 0 4", "-2.0")]
    [InlineData("0 10 18446744073709551615", "-922337203.6854775808")]
    [InlineData("0 0 18446744073709551614", "-9223372036854775807")]
    public void A_decimal_draws_from_its_choices_as_javas_edition_does(string choices, string wanted)
    {
        Assert.Equal(wanted, Drawn(Decimals(), choices));
    }

    [Fact]
    public void Places_and_bounds_draw_as_javas_edition_does()
    {
        var cents = Decimals().Places(2);
        string[] centChoices = ["1 1 2 5", "1 0 1 1", "0 5 7"];
        Assert.Equal(["0.03", "0.00", "0.04"], centChoices.Select(choices => Drawn(cents, choices)));
        var bounded = Decimals().AtLeast(0).AtMost(1000).Places(2);
        string[] boundedChoices = ["", "0 1 3", "0 2 18446744073709551615", "1 1 0 7"];
        Assert.Equal(["0", "0.3", "1000.00", "7.5"], boundedChoices.Select(choices => Drawn(bounded, choices)));
        Assert.Equal("0/0 0/10 0/18446744073709551615", Replayed(Decimals(), "").Choices);
    }

    [Fact]
    public void Places_bound_the_scale_and_the_bounds_hold()
    {
        var amounts = Sampled(Decimals().AtLeast(-5).AtMost(5).Places(2), 2_000);
        Assert.All(amounts, amount => Assert.True(amount.Scale <= 2 && amount >= -5 && amount <= 5, amount.ToString(CultureInfo.InvariantCulture)));
        Assert.Contains(amounts, amount => amount.Scale == 0);
        Assert.Contains(amounts, amount => amount.Scale == 2);
    }

    [Fact]
    public void The_edges_are_ties_zero_at_the_most_places_and_one_value_at_two_scales()
    {
        var domain = Decimals().Places(2);
        Assert.Equal("0.00", domain.Edge(0, D("7"), 0).ToString(CultureInfo.InvariantCulture));
        Assert.Equal("0.75", domain.Edge(1, D("0.7"), 0).ToString(CultureInfo.InvariantCulture));
        Assert.Equal("0.07", domain.Edge(2, D("7"), 0).ToString(CultureInfo.InvariantCulture));
        Assert.Equal("0.70", domain.Edge(3, D("0.7"), 0).ToString(CultureInfo.InvariantCulture));
        Assert.Equal("0.07", domain.Edge(1, D("0.07"), 0).ToString(CultureInfo.InvariantCulture));
        Assert.Equal("0.07", domain.Edge(3, D("0.07"), 0).ToString(CultureInfo.InvariantCulture));
        Assert.Equal("1", Decimals().AtMost(1).Places(2).Edge(1, D("1"), 0).ToString(CultureInfo.InvariantCulture));
        var amounts = Sampled(domain, 5_000);
        Assert.Contains(amounts, amount => amount == 0 && amount.Scale == 2);
        Assert.Contains(amounts, amount => amount.Scale > 0 && BigInteger.Abs((BigInteger)Mantissa(amount)) % 10 == 5);
    }

    private static Int128 Mantissa(decimal value) => Proptastic.Decimals.Mantissa(value);

    [Fact]
    public void The_later_edges_are_ties_further_along_below_negative_and_a_hundred_times()
    {
        var four = Decimals().Places(4);
        Assert.Equal("1.205", Drawn(four, "1 4 1 23 0"));
        Assert.Equal("1.2005", Drawn(four, "1 4 1 23 1"));
        Assert.Equal("1/1 4/7 1/4 23/18446744073709551615 1/1", Replayed(four, "1 4 1 23 1").Choices);
        Assert.Equal("1.2499", Drawn(four, "1 5 1 23"));
        Assert.Equal("1/1 5/7 1/4 23/18446744073709551615", Replayed(four, "1 5 1 23 1").Choices);
        Assert.Equal("-1.25", Drawn(four, "1 6 1 23"));
        Assert.Equal("1200", Drawn(four, "1 7 1 23"));
        Assert.Equal("100", Drawn(four, "1 7 0 1"));
        var cents = Decimals().Places(2);
        Assert.Equal("1/1 4/7 1/2 23/18446744073709551615", Replayed(cents, "1 4 1 23 1").Choices);
        Assert.Equal("1.2", Drawn(cents, "1 4 1 23"));
        Assert.Equal("1.24", Drawn(cents, "1 5 1 23"));
        Assert.Equal("0.12", Drawn(cents, "1 5 2 23"));
        var three = Decimals().Places(3);
        Assert.Equal("1/1 4/7 1/3 23/18446744073709551615 0/0", Replayed(three, "1 4 1 23 5").Choices);
        Assert.Equal("1.205", Drawn(three, "1 4 1 23"));
        var most = Decimals().Places(28);
        Assert.Equal("9223372036854775807", Drawn(most, $"1 4 0 {ulong.MaxValue - 2} 26"));
        Assert.Equal("9223372036854775807", Drawn(most, $"1 5 0 {ulong.MaxValue - 2}"));
        Assert.Equal("0.3", Drawn(Decimals().AtLeast(0).Places(2), "1 6 1 3"));
        Assert.Equal("1.2", Drawn(Decimals().AtMost(10).Places(2), "1 7 1 23"));
    }

    [Fact]
    public void An_edge_says_the_choices_its_value_is_drawn_from_plainly()
    {
        var domain = Decimals().Places(2);
        Assert.Equal([0UL, 2, 49], domain.PlainChoices(D("0.25")));
        Assert.Null(domain.PlainChoices(D("0.250")));
        Assert.Null(Decimals().AtLeast(1).Places(2).PlainChoices(0));
        var fewest = Decimals().AtLeast(D("0.01")).AtMost(D("0.02")).Places(3);
        Assert.Equal([0UL, 0, 0], fewest.PlainChoices(D("0.01")));
        Assert.Null(fewest.PlainChoices(0));
        Assert.Equal([0UL, 1, 5], fewest.PlainChoices(D("0.015")));
    }

    [Fact]
    public void Bounds_past_64_bits_or_with_no_values_are_refused()
    {
        var past = Decimals().AtMost(D("1e27")).Refusal!;
        Assert.Contains("past 64 bits", past, StringComparison.Ordinal);
        Assert.Contains("Decimals().AtMost(1000000000000000000000000000m)", past, StringComparison.Ordinal);
        Assert.Contains("past 64 bits at 0 places", Decimals().AtLeast(D("-1e27")).Refusal, StringComparison.Ordinal);
        Assert.Contains("has no values with at most 2 places", Decimals().AtLeast(D("0.001")).AtMost(D("0.002")).Places(2).Refusal, StringComparison.Ordinal);
        Assert.Contains("at most 28", Decimals().Places(29).Refusal, StringComparison.Ordinal);
        Assert.Null(Decimals().Places(28).Refusal);
        Assert.Contains("past 64 bits at 0 places", Decimals().AtMost(decimal.MaxValue).Refusal, StringComparison.Ordinal);
        Assert.Equal("-9223372036854775808", Drawn(Decimals().Places(0).AtLeast(long.MinValue), "0 0 18446744073709551615"));
    }

    [Fact]
    public void The_shares_are_the_catalogues()
    {
        var drawn = Sampled(Decimals().Places(2), 40_000);
        var counts = new int[5];
        foreach (var amount in drawn)
        {
            var lastDigit = BigInteger.Abs((BigInteger)Mantissa(amount)) % 10;
            var kind = amount == 0 ? 0 : amount.Scale == 0 ? 1 : lastDigit == 5 ? 2 : amount.Scale == 1 ? 3 : 4;
            counts[kind]++;
        }
        double[] java = [9.1, 26.0, 6.5, 24.5, 34.0];
        Assert.All(counts.Zip(java), pair => Assert.InRange(100.0 * pair.First / drawn.Length, pair.Second - 1, pair.Second + 1));
    }

    [Fact]
    public void A_decimal_is_shown_with_its_places_and_written_as_a_literal_that_keeps_them()
    {
        Assert.Equal("1.50", Shown.Of(D("1.50")).Flat);
        Assert.Equal("1.50m", Shown.Written(D("1.50"))?.Flat);
        Assert.Equal("-0.0000000002m", Shown.Written(D("-0.0000000002"))?.Flat);
    }

    [Fact]
    public void A_failure_shrinks_to_fewer_places_then_toward_zero()
    {
        var any = Failure(() => ForAll(Decimals()).Seed(0x5eed).Check(amount => Assert.Fail("any")));
        Assert.Contains("counterexample: amount = 0\n", any, StringComparison.Ordinal);
        Assert.Contains(".Example(0m)", any, StringComparison.Ordinal);
        // From a plain draw, as Rust's test of the same name finds from its seed.
        var start = Source.Spanned([new Choice(0, 0), new Choice(1, 10), new Choice(3_650_111_344_368_818_069, ulong.MaxValue)]);
        start.Draw(Decimals());
        var shrunk = Shrinker.Shrink(start.Typed, candidate =>
        {
            var source = Source.Spanned(candidate);
            return source.Draw(Decimals()) > D("2.5") ? Ran.Failing(source.Typed) : Ran.Passing(source.Drew);
        });
        Assert.Equal("3", Source.Replay(shrunk.Choices.Choices).Draw(Decimals()).ToString(CultureInfo.InvariantCulture));
    }

    [Fact]
    public void A_bound_is_rounded_into_the_range_at_each_number_of_places()
    {
        (string, string) Ends(Decimals domain)
        {
            var drawn = Sampled(domain, 2_000);
            return (drawn.Min().ToString(CultureInfo.InvariantCulture), drawn.Max().ToString(CultureInfo.InvariantCulture));
        }
        Assert.Equal("1.5", Ends(Decimals().AtLeast(D("1.50")).AtMost(2).Places(1)).Item1);
        Assert.Equal("1.6", Ends(Decimals().AtLeast(D("1.55")).AtMost(2).Places(1)).Item1);
        Assert.Equal("1.6", Ends(Decimals().GreaterThan(D("1.50")).AtMost(2).Places(1)).Item1);
        Assert.Equal("1.5", Ends(Decimals().AtLeast(1).AtMost(D("1.50")).Places(1)).Item2);
        Assert.Equal("1.5", Ends(Decimals().AtLeast(1).AtMost(D("1.55")).Places(1)).Item2);
        Assert.Equal("1.4", Ends(Decimals().AtLeast(1).LessThan(D("1.50")).Places(1)).Item2);
        Assert.Equal(("1.1", "1.9"), Ends(Decimals().GreaterThan(1).LessThan(2).Places(1)));
        Assert.Equal(1m, Replayed(Decimals().AtLeast(1).AtMost(1).Places(0), "0 0 7").Value);
    }

    [Fact]
    public void A_value_is_held_within_its_bounds_inclusive_or_not_and_its_places()
    {
        var closed = Decimals().AtLeast(1).AtMost(2).Places(2);
        Assert.Equal(1, closed.Held(D("1")));
        Assert.Equal(200, closed.Held(D("2.00")));
        Assert.Null(closed.Held(D("0.99")));
        Assert.Null(closed.Held(D("2.01")));
        Assert.Null(closed.Held(D("1.001")));
        var open = Decimals().GreaterThan(1).LessThan(2).Places(2);
        Assert.Null(open.Held(D("1")));
        Assert.Null(open.Held(D("2")));
        Assert.Equal(101, open.Held(D("1.01")));
        Assert.Null(Decimals().Held(decimal.MaxValue));
    }
}
