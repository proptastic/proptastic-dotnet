using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Choices;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Domains;

/// <summary>Doubles and floats draw from their choices as every edition's do.</summary>
public class DoublesTests
{
    /// <summary>Any 64-bit choice's bound.</summary>
    private const string Any = "18446744073709551615";

    /// <summary>The fraction's bound, the whole unit.</summary>
    private const ulong Unit = 1UL << 53;

    /// <summary>What <paramref name="domain"/> draws from <paramref name="choices"/>, and the choices it took, with their bounds.</summary>
    private static (T Value, string Choices) Replayed<T>(Domain<T> domain, string choices)
    {
        var read = choices.Length == 0 ? [] : choices.Split(' ').Select(ulong.Parse).Select(choice => new Choice(choice, ulong.MaxValue));
        var source = Source.Replay([.. read]);
        return (source.Draw(domain), source.Choices.ToString());
    }

    private static List<T> Sampled<T>(Domain<T> domain, ulong seed, int count)
    {
        var source = Source.Random(seed);
        return [.. Enumerable.Range(0, count).Select(_ => source.Draw(domain))];
    }

    [Fact]
    public void Zero_is_a_whole_numbers_first_choices()
    {
        var (value, text) = Replayed(Doubles(), "");
        Assert.Equal(0UL, BitConverter.DoubleToUInt64Bits(value));
        Assert.Equal($"0/2 0/{Any} 0/1 0/1", text);
        Assert.Equal(-1.0, Replayed(Doubles(), "0 2").Value);
    }

    [Fact]
    public void The_second_kind_adds_sixteenths_away_from_zero()
    {
        Assert.Equal((1.1875, $"1/2 1/{Any} 3/15 0/1 0/1"), Replayed(Doubles(), "1 1 3"));
        Assert.Equal(-1.1875, Replayed(Doubles(), "1 2 3").Value);
        Assert.Equal(0.1875, Replayed(Doubles(), "1 0 3").Value);
    }

    [Fact]
    public void The_third_kind_is_anything_in_range_by_its_fraction()
    {
        Assert.Equal((-double.MaxValue, $"2/2 0/{Unit} 0/1 0/1"), Replayed(Doubles(), "2 0"));
        Assert.Equal(double.MaxValue, Replayed(Doubles(), $"2 {Unit}").Value);
        Assert.Equal(2.0, Replayed(Doubles().AtLeast(1.0).AtMost(3.0), $"2 {Unit / 2}").Value);
    }

    /// <summary>Decisions 145 and 157: the finite edges, in the contract's order, each a type's own.</summary>
    [Fact]
    public void The_finite_edges_are_the_contracts_in_order()
    {
        double[] drawn = [.. Enumerable.Range(0, 23).Select(index => Replayed(Doubles(), $"0 0 0 1 {index}").Value)];
        double[] edges =
        [
            0.1, -0.1, 0.2, -0.2, 0.3, -0.3, 1.15, -1.15, 0.29, -0.29, 4.35, -4.35, 0.5, -0.5, 1.5, 2.5, -2.5,
            0.49999999999999994, 9_007_199_254_740_992.0, 9_007_199_254_740_994.0, 2.2250738585072014E-308, 1.0e7, 0.001,
        ];
        Assert.Equal(edges, drawn);
        Assert.Equal($"0/2 0/{Any} 0/1 1/1 0/22", Replayed(Doubles(), "0 0 0 1 0").Choices);
        Assert.Equal(0.5, Math.BitIncrement(0.49999999999999994));
        float Float(int index) => Replayed(Floats(), $"0 0 0 1 {index}").Value;
        Assert.Equal(0.1f, Float(0));
        Assert.Equal(0.49999997f, Float(17));
        Assert.Equal(0.5f, MathF.BitIncrement(Float(17)));
        Assert.Equal(16_777_216f, Float(18));
        Assert.Equal(16_777_218f, Float(19));
        Assert.Equal(1.17549435E-38f, Float(20));
        Assert.Equal(0.001f, Float(22));
    }

    /// <summary>A range keeps the edges inside it, in order; a range with none draws no flag for them.</summary>
    [Fact]
    public void A_range_keeps_the_edges_inside_it_and_one_with_none_draws_no_flag()
    {
        var cents = Doubles().AtLeast(0.0).AtMost(1.0);
        double[] kept = [.. Enumerable.Range(0, 8).Select(index => Replayed(cents, $"0 0 1 {index}").Value)];
        Assert.Equal([0.1, 0.2, 0.3, 0.29, 0.5, 0.49999999999999994, 2.2250738585072014E-308, 0.001], kept);
        Assert.Equal("0/2 0/1 1/1 7/7", Replayed(cents, "0 0 1 9").Choices);
        var toHalf = Doubles().AtLeast(0.25).AtMost(0.5);
        Assert.Equal(0.5, Replayed(toHalf, "0 1 2").Value);
        Assert.Equal($"0/{Unit} 1/1 3/3", Replayed(toHalf, "0 1 9").Choices);
        Assert.Equal("0/2 0/1000", Replayed(Doubles().AtLeast(1_000.0).AtMost(2_000.0), "0 0 1").Choices);
        Assert.Equal("0/2 0/9223372036754775807", Replayed(Floats().AtLeast(1.0e8f), "0 0 1").Choices);
    }

    /// <summary>An edge stands in for the number drawn before it, so lowering its flag gives that number back.</summary>
    [Fact]
    public void An_edge_stands_in_for_the_number_before_it()
    {
        Assert.Equal(-0.2, Replayed(Doubles(), "0 4 0 1 3").Value);
        Assert.Equal(-2.0, Replayed(Doubles(), "0 4 0 0 3").Value);
        // The specials' flag comes first: set, it draws a special and no edge.
        Assert.True(double.IsNaN(Replayed(Doubles(), "0 4 1 0 1 3").Value));
    }

    /// <summary>At random, the finite edges come up one try in 16 where any is in range, each as likely.</summary>
    [Fact]
    public void At_random_an_edge_comes_up_about_one_try_in_16()
    {
        var money = new HashSet<double> { 0.1, -0.1, 0.2, -0.2, 0.3, -0.3, 1.15, -1.15, 0.29, -0.29, 4.35, -4.35 };
        var edges = Sampled(Doubles().Finite(), 0x5eed, 16_000).Count(money.Contains);
        Assert.InRange(edges, 450, 599);
    }

    [Fact]
    public void Unbounded_a_flag_after_the_number_draws_a_special()
    {
        double Special(int index) => Replayed(Doubles(), $"0 0 1 {index}").Value;
        Assert.True(double.IsNaN(Special(0)));
        Assert.Equal($"0/2 0/{Any} 1/1 0/4", Replayed(Doubles(), "0 0 1 0").Choices);
        Assert.Equal(double.PositiveInfinity, Special(1));
        Assert.Equal(double.NegativeInfinity, Special(2));
        Assert.Equal(BitConverter.DoubleToUInt64Bits(-0.0), BitConverter.DoubleToUInt64Bits(Special(3)));
        Assert.Equal(double.Epsilon, Special(4));
        Assert.Equal(float.Epsilon, Replayed(Floats(), "0 0 1 4").Value);
    }

    /// <summary>Finite or bounded, the flag after the number is the finite edges', not the specials'.</summary>
    [Fact]
    public void Finite_and_bounded_numbers_draw_no_special()
    {
        Assert.Equal((0.1, $"0/2 5/{Any} 1/1 0/22"), Replayed(Doubles().Finite(), "0 5 1"));
        Assert.Equal((0.001, "0/2 5/9223372036854775817 1/1 22/22"), Replayed(Doubles().AtLeast(-10.0), "0 5 1 22"));
    }

    [Fact]
    public void A_range_of_one_whole_number_draws_it_with_sixteenths()
    {
        var aroundOne = Doubles().AtLeast(0.5).AtMost(1.5);
        Assert.Equal((1.5, "0/1 0/0 8/15 0/1"), Replayed(aroundOne, "0 0 8"));
        Assert.Equal(1.125, Replayed(aroundOne, "0 0 2").Value);
        Assert.Equal(0.5, Replayed(aroundOne, "1 0").Value);
        // Past the range, it draws by its fraction instead.
        Assert.Equal((1.0, $"0/1 0/0 12/15 {Unit / 2}/{Unit} 0/1"), Replayed(aroundOne, $"0 0 12 {Unit / 2}"));
    }

    [Fact]
    public void A_range_with_no_whole_number_draws_by_its_fraction_alone()
    {
        Assert.Equal((0.25, $"0/{Unit} 0/1"), Replayed(Doubles().AtLeast(0.25).AtMost(0.75), "0"));
    }

    [Fact]
    public void A_whole_number_past_the_range_draws_by_its_fraction()
    {
        Assert.Equal(2.5, Replayed(Doubles().AtLeast(-0.5).AtMost(2.5), $"1 3 15 {Unit}").Value);
    }

    [Fact]
    public void A_float_draws_by_the_same_laws_in_its_own_range()
    {
        Assert.Equal((1.1875f, $"1/2 1/{Any} 3/15 0/1 0/1"), Replayed(Floats(), "1 1 3"));
        Assert.Equal(float.MaxValue, Replayed(Floats(), $"2 {Unit}").Value);
    }

    [Fact]
    public void Exclusive_bounds_are_the_next_number_in()
    {
        var above = Doubles().GreaterThan(0.0);
        Assert.Equal(double.Epsilon, Replayed(above, "2 0").Value);
        Assert.Equal(1.0, Replayed(above, "0").Value);
        Assert.Equal(-double.Epsilon, Replayed(Doubles().LessThan(0.0).AtLeast(-1.0), $"2 {Unit}").Value);
        var nearOne = Doubles().GreaterThan(-1.0).LessThan(1.0);
        Assert.Equal(1.0 - (Math.Pow(2, -52) / 2), Replayed(nearOne, $"2 {Unit}").Value);
        Assert.Equal(-1.0 + (Math.Pow(2, -52) / 2), Replayed(nearOne, "2 0").Value);
        Assert.Equal(1.0f + MathF.Pow(2, -23), Replayed(Floats().GreaterThan(1.0f).AtMost(2.0f), "2 0").Value);
        Assert.Equal(-2.0f + MathF.Pow(2, -23), Replayed(Floats().GreaterThan(-2.0f).AtMost(-1.5f), "2 0").Value);
    }

    [Fact]
    public void An_empty_range_is_refused_in_the_persons_words()
    {
        Assert.Equal(
            "proptastic: Doubles().AtLeast(2.0).AtMost(1.0) has no values, because 2.0 is above 1.0.\n"
            + "Swap the bounds, or drop one:\n  Doubles().AtLeast(1.0).AtMost(2.0)",
            Refusal(Doubles().AtLeast(2.0).AtMost(1.0)));
        Assert.StartsWith(
            "proptastic: Floats().Finite().AtLeast(float.NaN) has no values, because float.NaN is above 3.4028235E38f.",
            Refusal(Floats().Finite().AtLeast(float.NaN)),
            StringComparison.Ordinal);
        Assert.Contains("has no values", Refusal(Doubles().GreaterThan(1.0).LessThan(1.0)), StringComparison.Ordinal);
    }

    private static string? Refusal<T>(Domain<T> domain)
    {
        var source = Source.Replay([]);
        source.Draw(domain);
        return source.Refusal;
    }

    [Fact]
    public void At_random_specials_come_up_about_one_try_in_16()
    {
        var specials = Sampled(Doubles(), 21, 4000).Count(number => double.IsNaN(number) || double.IsInfinity(number) || number == double.Epsilon);
        Assert.InRange(specials, 150, 349);
        Assert.All(Sampled(Doubles().Finite(), 21, 2000), number => Assert.True(double.IsFinite(number)));
        var unit = Sampled(Floats().AtLeast(0.0f).LessThan(1.0f), 22, 2000);
        Assert.All(unit, number => Assert.InRange(number, 0.0f, MathF.BitDecrement(1.0f)));
        // The fraction's ends come up often, one try in 8 that draws by the fraction.
        Assert.True(unit.Count(number => number == 0.0f) > 100);
    }

    [Fact]
    public void A_range_of_one_number_draws_it()
    {
        Assert.Equal(1.5, Replayed(Doubles().AtLeast(1.5).AtMost(1.5), $"{Unit}").Value);
    }

    [Fact]
    public void At_random_a_fraction_is_mostly_between_its_ends()
    {
        var inside = Sampled(Doubles().AtLeast(0.25).AtMost(0.75), 23, 2000);
        Assert.True(inside.Count(number => number is > 0.25 and < 0.75) > 1500);
    }
}
