using System;
using Proptastic.Choices;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Laws;

/// <summary>A law's later draws, again or near the one before, choice by choice (decision 171, E33).</summary>
public class AgainTests
{
    private static readonly Domain<int> Digits = Integers().AtLeast(0).AtMost(9);

    /// <summary>What <paramref name="choices"/> draw as a law's <c>a</c> then <c>b</c>, and the choices they take.</summary>
    private static (int A, int B, string Took) Drawn(string choices, Domain<int>? domain = null)
    {
        var first = new Again<int>(domain ?? Digits, null);
        var second = new Again<int>(domain ?? Digits, first);
        var source = Source.Replay(ChoiceSequence.Parse(choices).Choices);
        var a = source.Draw(first);
        var b = source.Draw(second);
        return (a, b, source.Choices.Text);
    }

    [Fact]
    public void The_first_draw_is_drawn_on_its_own()
    {
        Assert.Equal((7, 0, "7/9 0/1 0/1 0/9"), Drawn("7/9"));
    }

    [Fact]
    public void A_copy_takes_no_choices_of_its_own()
    {
        Assert.Equal((7, 7, "7/9 1/1"), Drawn("7/9 1/1"));
    }

    [Fact]
    public void A_drawn_one_is_on_its_own()
    {
        Assert.Equal((7, 3, "7/9 0/1 0/1 3/9"), Drawn("7/9 0/1 0/1 3/9"));
    }

    /// <summary>
    /// Bit 61 set, so the nudge: of the one choice, index 0, then up, then k of at most
    /// 63 - lz(9) = 3: 7 + 2^1 is 9, and 7 + 2^2 passes 9 and is held to it.
    /// </summary>
    [Fact]
    public void A_nudge_moves_a_choice_by_a_power_of_two()
    {
        var asks = 1UL << 61;
        Assert.Equal((7, 9, $"7/9 0/1 1/1 {asks}/{long.MaxValue} 0/0 1/1 1/3"), Drawn($"7/9 0/1 1/1 {asks}/{long.MaxValue} 0/0 1/1 1/3"));
        Assert.Equal(9, Drawn($"7/9 0/1 1/1 {asks}/{long.MaxValue} 0/0 1/1 2/3").B);
        Assert.Equal(3, Drawn($"7/9 0/1 1/1 {asks}/{long.MaxValue} 0/0 0/1 2/3").B);
        Assert.Equal(0, Drawn($"7/9 0/1 1/1 {asks}/{long.MaxValue} 0/0 0/1 3/3").B);
    }

    /// <summary>No leaf of an integer has a neighbour, so a hint asking one is nudged: index, way and step all 0, one up.</summary>
    [Fact]
    public void A_hint_no_leaf_takes_is_a_nudge()
    {
        Assert.Equal((7, 8, $"7/9 0/1 1/1 0/{long.MaxValue} 0/0 1/1 0/3"), Drawn("7/9 0/1 1/1 0/9223372036854775807 0/0 1/1"));
    }

    /// <summary>A value that took no choices has none to move, so its nudge draws none either.</summary>
    [Fact]
    public void A_value_with_no_choices_is_nudged_to_itself()
    {
        var always = Domain(_ => 5);
        var first = new Again<int>(always, null);
        var source = Source.Replay(ChoiceSequence.Parse($"0/1 1/1 {1UL << 61}/{long.MaxValue}").Choices);
        Assert.Equal((5, 5, $"0/1 1/1 {1UL << 61}/{long.MaxValue}"), (source.Draw(first), source.Draw(new Again<int>(always, first)), source.Choices.Text));
    }

    /// <summary>A hint a leaf takes is remembered, so a copy of a near string is the near string.</summary>
    [Fact]
    public void A_near_draws_hint_is_copied_with_it()
    {
        var letters = Strings().From("aA");
        var first = new Again<string>(letters, null);
        var second = new Again<string>(letters, first);
        var third = new Again<string>(letters, second);
        var source = Source.Replay(ChoiceSequence.Parse($"1/1 0/1 0/1 0/1 1/1 0/{long.MaxValue} 1/1").Choices);
        Assert.Equal(("a", "A", "A"), (source.Draw(first), source.Draw(second), source.Draw(third)));
    }

    [Fact]
    public void Shrinking_toward_zero_draws_each_on_its_own()
    {
        var source = Source.Replay([]);
        var first = new Again<int>(Digits, null);
        Assert.Equal((0, 0, "0/9 0/1 0/1 0/9"), (source.Draw(first), source.Draw(new Again<int>(Digits, first)), source.Choices.Text));
    }

    [Fact]
    public void A_later_draws_plain_choices_are_its_domains_after_two_unset_flags()
    {
        var first = new Again<int>(Digits, null);
        Assert.Equal(("5", "0 0 5"), (string.Join(' ', first.PlainChoices(5)!), string.Join(' ', new Again<int>(Digits, first).PlainChoices(5)!)));
    }

    private sealed record Pair(int Number, string Text);

    /// <summary>A domain made from others draws its leaves from the same source, so its first leaf with a neighbour takes the hint.</summary>
    [Fact]
    public void A_domain_made_from_others_passes_the_hint_to_its_leaves()
    {
        var letters = Strings().From("aA").OfLength(1);
        Domain<object>[] made =
        [
            letters.Map(text => (object)$"<{text}>"),
            Domain(Digits, letters, (number, text) => (object)new Pair(number, text)),
            Digits.FlatMap(_ => letters).Map(text => (object)text),
            OneOf(letters, letters).Map(text => (object)text),
            letters.Filter(_ => true).Map(text => (object)text),
        ];
        foreach (var domain in made)
        {
            var plain = Source.Replay([]).Draw(domain);
            var near = Source.Hinted(new Drawn([], [0]));
            Assert.Equal((domain.Shape, plain.ToString()!.Replace("a", "A", StringComparison.Ordinal).Replace("PAir", "Pair", StringComparison.Ordinal), true), (domain.Shape, near.Draw(domain).ToString(), near.TookEveryHint));
        }
    }

    [Fact]
    public void Each_draw_says_its_shape()
    {
        var first = new Again<int>(Digits, null);
        Assert.Equal((Digits.Shape, $"again({Digits.Shape})"), (first.Shape, new Again<int>(Digits, first).Shape));
    }
}
