using System;
using System.Linq;
using Proptastic.Explain;
using Proptastic.Report;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Explain;

/// <summary>Which draws, and which parts of them, mattered to a failure (decisions 60, 192 and 197).</summary>
public class ExplainTests
{
    private static string[] Facts(Action property) => Assert.Throws<PropertyFailedException>(property).Report().Split('\n')[1..];

    [Fact]
    public void A_draw_that_fails_for_any_value_is_named_and_its_parts_are_kept()
    {
        var facts = Facts(() => ForAll(Integers(), Lists(Integers()).OfSize(2)).Seed(1).Check((limit, xs) => Assert.True(limit < 5)));
        Assert.Equal(["  shrunk counterexample: limit = 5, xs = [0, 0]", "          fails for any: xs"], facts[..2]);
    }

    [Fact]
    public void A_draw_that_mattered_only_at_its_simplest_value_isnt_named()
    {
        var facts = Facts(() => ForAll(Integers().AtLeast(0).AtMost(100)).Seed(1).Check(wait => Assert.True(wait < 9)));
        Assert.Equal("  shrunk counterexample: wait = 9", facts[0]);
        Assert.DoesNotContain(facts, fact => fact.Contains("fails for any", StringComparison.Ordinal));
    }

    [Fact]
    public void A_tuples_field_that_didnt_matter_is_left_out()
    {
        var facts = Facts(() => ForAll(Domain(Integers(), Integers(), (first, second) => (first, second))).Seed(1)
            .Check(pair => Assert.True(pair.second < 6)));
        Assert.Equal(["  shrunk counterexample: pair = (_, 6)", "                 pin it: .Example((0, 6))"], facts);
    }

    [Fact]
    public void A_records_property_that_didnt_matter_is_left_out_by_name()
    {
        var facts = Facts(() => ForAll(Domain(Integers(), Strings(), (x, name) => new Point(x, name))).Seed(1)
            .Check(point => Assert.True(point.X < 3)));
        Assert.Equal(
            ["  shrunk counterexample: point = Point { X = 3, Name = _ }", "                 pin it: .Example(new Point(3, \"\"))"],
            facts);
    }

    [Fact]
    public void Parts_that_matter_only_together_are_all_kept()
    {
        var facts = Facts(() => ForAll(Lists(Integers().AtLeast(0).AtMost(100)).OfSize(2)).Seed(1)
            .Check(xs => Assert.True(xs[0] >= 50 && xs[1] >= 50)));
        Assert.Equal("  shrunk counterexample: xs = [0, 0]", facts[0]);
    }

    /// <summary>A release, <c>1.0</c>, drawn from two numbers.</summary>
    private static Domain<Release> Releases() =>
        Any<Release>().With(release => release.Major, Integers().AtLeast(0).AtMost(5)).With(release => release.Minor, Integers().AtLeast(0).AtMost(5));

    [Fact]
    public void An_item_mapped_from_a_part_that_mattered_is_kept()
    {
        // Only the minor didn't matter, but [_] would say "0.0" fails too (decision 217).
        var facts = Facts(() => ForAll(Lists(Releases().Map(release => $"{release.Major}.{release.Minor}"))).Seed(0x5eed)
            .Check(versions => Assert.All(versions, version => Assert.StartsWith("0", version, StringComparison.Ordinal))));
        Assert.Equal("  shrunk counterexample: versions = [\"1.0\"]", facts[0]);
    }

    [Fact]
    public void An_item_a_domain_makes_from_two_parts_is_kept()
    {
        var releases = Domain(Integers().AtLeast(0).AtMost(5), Integers().AtLeast(0).AtMost(5), Booleans(), (major, minor, preview) => ($"{major}.{minor}", preview));
        var facts = Facts(() => ForAll(Lists(releases)).Seed(0x5eed)
            .Check(pairs => Assert.True(pairs.Count == 0 || pairs[0].Item1.StartsWith('0') || pairs[0].Item2)));
        Assert.Equal("  shrunk counterexample: pairs = [(\"1.0\", false)]", facts[0]);
    }

    [Fact]
    public void A_sum_of_two_parts_is_kept_and_a_part_beside_it_left_out()
    {
        var sums = Domain(Integers().AtLeast(0).AtMost(5), Integers().AtLeast(0).AtMost(5), Booleans(), (one, two, flag) => (one + two, flag));
        var facts = Facts(() => ForAll(Lists(sums)).Seed(0x5eed).Check(pairs => Assert.True(pairs.Count == 0 || pairs[0].Item1 < 1)));
        Assert.Equal("  shrunk counterexample: pairs = [(1, _)]", facts[0]);
    }

    [Fact]
    public void A_records_property_shown_as_drawn_is_still_left_out()
    {
        var facts = Facts(() => ForAll(Lists(Releases())).Seed(0x5eed).Check(releases => Assert.All(releases, release => Assert.Equal(0, release.Major))));
        Assert.Equal("  shrunk counterexample: releases = [Release { Major = 1, Minor = _ }]", facts[0]);
    }

    [Fact]
    public void A_lists_elements_are_left_out_as_before()
    {
        var facts = Facts(() => ForAll(Lists(Integers()).OfSize(2)).Seed(0x5eed).Check(xs => Assert.True(xs[1] < 5)));
        Assert.Equal("  shrunk counterexample: xs = [_, 5]", facts[0]);
    }

    [Fact]
    public void A_mapped_numbers_elements_are_left_out_as_before()
    {
        var facts = Facts(() => ForAll(Lists(Integers().AtLeast(0).AtMost(100).Map(wait => wait * 2)).OfSize(3)).Seed(0x5eed)
            .Check(waits => Assert.True(waits.Sum() < 18)));
        Assert.Equal("  shrunk counterexample: waits = [_, _, 18]", facts[0]);
    }

    [Fact]
    public void An_item_made_only_from_parts_that_didnt_matter_is_left_out_whole()
    {
        var facts = Facts(() => ForAll(Lists(Releases().Map(release => $"{release.Major}.{release.Minor}")), Integers()).Seed(0x5eed)
            .Check((versions, other) => Assert.Empty(versions)));
        Assert.StartsWith("  shrunk counterexample: versions = [_]", facts[0], StringComparison.Ordinal);
    }

    [Fact]
    public void An_item_reads_as_the_failure_prints_it()
    {
        var nested = new Items("[", [new Text("0"), new Items("Order { ", [new Field("Quantity = ", new Text("15"))], " }")], "]");
        Assert.Equal("0", Elision.Item(nested, [0]));
        Assert.Equal("Quantity = 15", Elision.Item(nested, [1, 0]));
        Assert.Equal("15", Elision.Item(nested, [1, 0, 0]));
        Assert.Equal(nested.Flat, Elision.Item(nested, []));
        Assert.Null(Elision.Item(nested, [2]));
        Assert.Null(Elision.Item(nested, [0, 0]));
    }

    [Fact]
    public void No_redraws_say_nothing()
    {
        var redrawing = new Redrawing(_ => throw new InvalidOperationException("never tried"), [], 0x5eed, 0) { Drawn = _ => null };
        Assert.Empty(Draws.Free(redrawing, Spans.None));
        Assert.Empty(Parts.Elided(redrawing, ([], Spans.None), []));
    }

    [Fact]
    public void A_draw_with_no_name_is_said_by_its_place()
    {
        Assert.Equal("the value", Draws.Named([0], [null]));
        Assert.Equal("value 2 of 3, c", Draws.Named([1, 2], ["a", null, "c"]));
    }

    [Fact]
    public void A_discarded_parameter_names_no_draw_and_the_failure_says_how_to_name_it()
    {
        var facts = Facts(() => ForAll(Integers(), Integers().AtLeast(0)).Seed(1).Check((_, _) => Assert.Fail()));
        Assert.Equal(
            [
                "  shrunk counterexample: 0, 0",
                "          fails for any: value 1 of 2, value 2 of 2",
                "                 pin it: .Example(0, 0)",
                "  ! value 1 of 2 has no name: name it in the check's parameters, or name its domain with .Named(\"…\")",
            ],
            facts);
    }

    [Fact]
    public void A_named_domain_names_a_discarded_draw()
    {
        var facts = Facts(() => ForAll(Integers().Named("low"), Integers()).Seed(1).Check((_, high) => Assert.True(high < 5)));
        Assert.Equal(
            ["  shrunk counterexample: low = 0, high = 5", "          fails for any: low", "                 pin it: .Example(/* low */ 0, /* high */ 5)"],
            facts);
    }

    [Fact]
    public void The_line_for_a_draw_with_no_name_names_one_fails_for_any_names_first()
    {
        Assert.Equal("value 2 of 3", Draws.Unnamed([1], [null, null, "c"]));
        Assert.Equal("value 1 of 3", Draws.Unnamed([2], [null, "b", "c"]));
        Assert.Null(Draws.Unnamed([], ["a", "b"]));
        Assert.Null(Draws.Unnamed([0], [null]));
    }

    [Fact]
    public void Half_the_redraws_counted_are_enough()
    {
        var redrawing = new Redrawing(_ => Outcome.Passed, [], 0, 20) { Drawn = _ => null };
        Assert.True(redrawing.Enough(10));
        Assert.False(redrawing.Enough(9));
        Assert.True((redrawing with { Redraws = 3 }).Enough(2));
        Assert.False((redrawing with { Redraws = 3 }).Enough(1));
    }

    public sealed record Point(int X, string Name);

    public sealed record Release(int Major, int Minor);
}
