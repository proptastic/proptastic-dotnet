using System;
using System.Globalization;
using System.Linq;
using Proptastic.Choices;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Domains;

/// <summary>Decision 154: <c>Numerals()</c>, ported from Rust's tests choice for choice.</summary>
public class NumeralsTests
{
    private const string Any = "18446744073709551615";

    private static (string Text, string Choices) Replayed(string choices)
    {
        var source = Source.Replay([.. choices.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(choice => new Choice(ulong.Parse(choice, CultureInfo.InvariantCulture), ulong.MaxValue))]);
        var text = source.Draw(Numerals());
        return (text, source.Choices.Text);
    }

    [Fact]
    public void A_plain_numeral_is_a_whole_number_and_perhaps_a_fraction()
    {
        Assert.Equal(("0", $"0/0 0/{Any} 0/1"), Replayed(""));
        Assert.Equal("-1", Replayed("0 2").Text);
        Assert.Equal(("2.509", $"0/0 3/{Any} 1/1 2/2 5/9 0/9 9/9"), Replayed("0 3 1 2 5 0 9"));
        Assert.Equal("1.7", Replayed("0 1 1 0 7").Text);
        Assert.Equal("-2.9", Replayed("0 4 1 0 9").Text);
    }

    [Fact]
    public void The_edges_are_the_contracts_in_order()
    {
        string[] edges = [.. Enumerable.Range(0, 18).Select(at => Replayed($"1 {at}").Text)];
        Assert.Equal(
            ["-", "+", ".", "1.", ".5", "-0", "00", "1e5", "0x1F", "0X80000000", "1L", "NaN", "Infinity", " 1 ", "1_000", "١٢٣", "１", "²"],
            edges);
        Assert.Equal("1/1 17/17", Replayed("1 99").Choices);
        Assert.Equal(["-0", "00"], edges.Where(edge => long.TryParse(edge, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _)));
    }

    [Fact]
    public void Only_text_the_plain_path_draws_has_plain_choices()
    {
        var domain = new Numerals();
        Assert.Equal([0UL, 0, 0], domain.PlainChoices("0"));
        Assert.Equal([0UL, 2, 0], domain.PlainChoices("-1"));
        Assert.Equal([0UL, 3, 1, 2, 5, 0, 9], domain.PlainChoices("2.509"));
        foreach (var text in Numerals.EdgeTexts.Concat(["+5", "1.2345", "1.x", "1.2x", "007", "1.", ""]))
        {
            Assert.Null(domain.PlainChoices(text));
        }
    }

    [Fact]
    public void At_random_edges_come_up_one_try_in_8_and_fractions_one_plain_try_in_4()
    {
        var drawn = Enumerable.Range(0, 16_000).Select(draw => Source.Random(0x5eed + (ulong)draw).Draw(Numerals())).ToList();
        var edges = drawn.Count(text => Numerals.EdgeTexts.Contains(text));
        Assert.InRange(edges, 1_800, 2_250);
        var fractions = drawn.Count(text => text.Contains('.', StringComparison.Ordinal) && !Numerals.EdgeTexts.Contains(text));
        Assert.InRange(fractions, 3_200, 3_800);
    }

    [Fact]
    public void A_failure_shrinks_toward_zero()
    {
        var failure = Assert.Throws<PropertyFailedException>(() =>
            ForAll(Numerals()).Seed(1).Check(text => Assert.Fail("fails for any"))).Message;
        Assert.Contains("counterexample: text = \"0\"", failure, StringComparison.Ordinal);
    }
}
