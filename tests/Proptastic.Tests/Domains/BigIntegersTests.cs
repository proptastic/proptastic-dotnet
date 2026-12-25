using System;
using System.Globalization;
using System.Linq;
using System.Numerics;
using Proptastic.Choices;
using Proptastic.Report;
using Proptastic.Tests.Isolation;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Domains;

/// <summary>Decisions 87 and 88: <c>BigIntegers()</c>, the contract's <c>bigint</c>, ported from Rust's tests choice for choice.</summary>
public class BigIntegersTests
{
    private const ulong Full = ulong.MaxValue;

    private static BigInteger Big(string text) => BigInteger.Parse(text, CultureInfo.InvariantCulture);

    /// <summary>What <paramref name="domain"/> draws from <paramref name="choices"/>, each <c>value/bound</c> or a bare value, and the choices it kept.</summary>
    private static (BigInteger Value, string Choices) Replayed(Domain<BigInteger> domain, string choices)
    {
        var source = Source.Replay([.. choices.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Choice)]);
        var value = source.Draw(domain);
        return (value, source.Choices.Text);
    }

    private static Choice Choice(string text)
    {
        var parts = text.Split('/');
        return new Choice(ulong.Parse(parts[0], CultureInfo.InvariantCulture), parts.Length > 1 ? ulong.Parse(parts[1], CultureInfo.InvariantCulture) : Full);
    }

    [Trait(Needs.Trait, Needs.NetTypes)]
    [Fact]
    public void Unbounded_it_draws_as_int128_does_choice_for_choice()
    {
        for (ulong seed = 0; seed < 40; seed++)
        {
            var wide = Enumerable.Range(0, 20).Select(draw => Source.Random(seed * 100 + (ulong)draw).Draw(BigIntegers()).ToString(CultureInfo.InvariantCulture));
            var narrow = Enumerable.Range(0, 20).Select(draw => Source.Random(seed * 100 + (ulong)draw).Draw(Integers<Int128>()).ToString(null, CultureInfo.InvariantCulture));
            Assert.Equal(narrow, wide);
        }
    }

    [Fact]
    public void Choice_zero_is_zero_then_out_the_positive_first()
    {
        BigInteger[] drawn = [.. Enumerable.Range(0, 5).Select(index => Replayed(BigIntegers(), $"0/{Full} {index}/{Full}").Value)];
        Assert.Equal([0, 1, -1, 2, -2], drawn);
        Assert.Equal((BigInteger)Int128.MaxValue, Replayed(BigIntegers(), $"{Full}/{Full} {Full - 2}/{Full}").Value);
        Assert.Equal((BigInteger)Int128.MinValue, Replayed(BigIntegers(), $"{Full}/{Full} {Full}/{Full}").Value);
    }

    [Fact]
    public void A_range_takes_a_choice_for_each_64_bits_and_no_more()
    {
        Assert.Equal((4, "4/9"), Replayed(BigIntegers().AtLeast(0).AtMost(9), "4/9"));
        var top = BigInteger.One << 200;
        var huge = BigIntegers().AtLeast(0).AtMost(top);
        var index = Enumerable.Range(0, 4).Aggregate(BigInteger.Zero, (number, _) => (number << 64) + 9);
        Assert.Equal((index, $"9/256 9/{Full} 9/{Full} 9/{Full}"), Replayed(huge, "9 9 9 9"));
        Assert.Equal((top, "256/256 0/0 0/0 0/0"), Replayed(huge, "300 9 9 9"));
    }

    [Theory]
    [InlineData("0/18446744073709551615 0/18446744073709551615", "0", null)]
    [InlineData("0/18446744073709551615 2/18446744073709551615", "-1", null)]
    [InlineData("18446744073709551615/18446744073709551615 18446744073709551613/18446744073709551615", "170141183460469231731687303715884105727", null)]
    [InlineData("18446744073709551615/18446744073709551615 18446744073709551615/18446744073709551615", "-170141183460469231731687303715884105728", null)]
    [InlineData("1/18446744073709551615 0/18446744073709551615", "18446744073709551616", "340282366920938463463374607431768211455")]
    [InlineData("1/1 5/5", "18446744073709551621", "18446744073709551621")]
    public void Every_wide_example_draws_its_value(string choices, string value, string? atMost)
    {
        var domain = atMost is null ? BigIntegers() : BigIntegers().AtLeast(0).AtMost(Big(atMost));
        Assert.Equal((Big(value), choices), Replayed(domain, choices));
    }

    [Fact]
    public void A_bound_past_int128_moves_the_other_end_a_ranges_width_beyond()
    {
        var width = (BigInteger)Int128.MaxValue - (BigInteger)Int128.MinValue;
        var low = BigInteger.One << 130;
        Assert.Equal(low, Replayed(BigIntegers().AtLeast(low), "0 0").Value);
        Assert.Equal(low + width, Replayed(BigIntegers().AtLeast(low), $"{Full} {Full}").Value);
        var high = -(BigInteger.One << 130);
        Assert.Equal(high, Replayed(BigIntegers().AtMost(high), "0 0").Value);
        Assert.Equal(high - width, Replayed(BigIntegers().AtMost(high), $"{Full} {Full}").Value);
        Assert.Equal((BigInteger)Int128.MaxValue, Replayed(BigIntegers().AtLeast(5), $"{Full} {Full}").Value);
        Assert.Equal((BigInteger)Int128.MinValue, Replayed(BigIntegers().AtMost(-5), $"{Full} {Full}").Value);
    }

    [Fact]
    public void A_range_without_zero_starts_at_the_end_nearest_it()
    {
        var above = BigIntegers().GreaterThan(9).AtMost(12);
        Assert.Equal([10, 11, 12, 12], Enumerable.Range(0, 4).Select(index => Replayed(above, $"{index}").Value));
        var below = BigIntegers().AtLeast(-12).LessThan(-9);
        Assert.Equal([-10, -11, -12], Enumerable.Range(0, 3).Select(index => Replayed(below, $"{index}").Value));
    }

    [Fact]
    public void A_range_wider_below_ends_below_and_one_wider_above_ends_above()
    {
        Assert.Equal([0, 1, -1, 2, -2, -3, -4, -5, -6], Enumerable.Range(0, 9).Select(index => Replayed(BigIntegers().AtLeast(-6).AtMost(2), $"{index}").Value));
        Assert.Equal([0, 1, -1, 2, -2, 3, 4, 5, 6], Enumerable.Range(0, 9).Select(index => Replayed(BigIntegers().AtLeast(-2).AtMost(6), $"{index}").Value));
    }

    [Fact]
    public void At_random_both_bounds_come_up_often()
    {
        var top = BigInteger.One << 100;
        var domain = BigIntegers().AtLeast(-top).AtMost(top * 2);
        var draws = Enumerable.Range(0, 3200).Select(draw => Source.Random((ulong)draw).Draw(domain)).ToList();
        Assert.InRange(draws.Count(number => number == -top), 120, 300);
        Assert.InRange(draws.Count(number => number == top * 2), 120, 300);
        Assert.All(draws, number => Assert.InRange(number, -top, top * 2));
    }

    [Fact]
    public void An_empty_range_is_refused_in_the_persons_words()
    {
        Assert.Equal(
            "proptastic: BigIntegers().AtLeast(5).AtMost(4) has no values, because 5 is above 4.\nSwap the bounds, or drop one:\n  BigIntegers().AtLeast(4).AtMost(5)",
            BigIntegers().AtLeast(5).AtMost(4).Refusal);
        Assert.Equal((7, "0/0"), Replayed(BigIntegers().AtLeast(7).AtMost(7), ""));
        Assert.Equal(((BigInteger)Int128.MinValue, "0/0"), Replayed(BigIntegers().AtMost((BigInteger)Int128.MinValue), "5 5"));
    }

    [Fact]
    public void Its_widths_are_those_within_its_bounds()
    {
        var domain = BigIntegers().AtLeast(0).AtMost(300);
        BigInteger[] widths = [.. domain.Widths(1).Select(limbs => domain.At(limbs[0]))];
        Assert.Equal([127, 128, 255, 256], widths);
    }

    [Fact]
    public void It_prints_in_decimal_and_pins_as_csharp_parses_one()
    {
        var number = BigInteger.One << 100;
        Assert.Equal("1267650600228229401496703205376", Shown.Of(number).Flat);
        Assert.Equal("BigInteger.Parse(\"1267650600228229401496703205376\")", Shown.Written(number)?.Flat);
        var failure = Assert.Throws<PropertyFailedException>(() =>
            ForAll(BigIntegers()).Seed(1).Check(number => Assert.True(number < 1000))).Message;
        Assert.Contains("pin it: .Example(BigInteger.Parse(\"1000\"))", failure, StringComparison.Ordinal);
    }

    public static TheoryData<ulong> Seeds => [.. Enumerable.Range(1, 8).Select(seed => (ulong)seed)];

    /// <summary>A number at least a bound shrinks to the bound from every seed, its limbs halved by parity.</summary>
    [Theory]
    [MemberData(nameof(Seeds))]
    public void A_number_at_least_a_bound_shrinks_to_the_bound(ulong seed)
    {
        var failure = Assert.Throws<PropertyFailedException>(() =>
            ForAll(BigIntegers()).Seed(seed).Check(number => Assert.True(number < 1000))).Message;
        Assert.Contains("pin it: .Example(BigInteger.Parse(\"1000\"))", failure, StringComparison.Ordinal);
    }
}
