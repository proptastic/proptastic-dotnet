using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Proptastic.Running;
using Proptastic.Stateful;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Running;

/// <summary><c>.Exhaustively()</c>: every value the draws can take, once each, simplest first (decisions 47, 196 and 198).</summary>
public class ExhaustivelyTests
{
    private static string[] Printed(Action property)
    {
        using var @out = new StringWriter();
        using (Proptastic.Running.Printed.To(@out, TextWriter.Null))
        {
            property();
        }
        return @out.ToString().ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }

    [Fact]
    public void Every_pair_runs_once_simplest_first()
    {
        var seen = new List<string>();
        ForAll(Booleans(), Elements("a", "b", "c")).Exhaustively().Allow("nondeterministic", "counts its checks").Check((flag, letter) => seen.Add(flag + letter));
        Assert.Equal(6, seen.Distinct().Count());
        Assert.Equal(6, seen.Count);
        Assert.Equal("Falsea", seen[0]);
    }

    [Fact]
    public void A_bounded_number_is_each_number_in_its_range()
    {
        var seen = new List<int>();
        ForAll(Integers().AtLeast(1).AtMost(50)).Exhaustively().Allow("nondeterministic", "counts its checks").Check(seen.Add);
        Assert.Equal(Enumerable.Range(1, 50), seen.Order());
    }

    /// <summary>So a random pass, which counts its domains' ways for its hint, never counts far for nothing.</summary>
    [Fact]
    public void Draws_with_too_many_values_are_told_by_the_first_few()
    {
        Assert.Equal((100, 100), Counted(Integers().AtLeast(0).AtMost(99)));
        Assert.Equal((null, 1), Counted(Integers().AtLeast(0).AtMost(100)));
        Assert.Equal((null, 1), Counted(Integers<long>()));
        var (ways, drew) = Counted(Lists(Booleans()));
        Assert.Null(ways);
        // each element adds its flag's other way and its own
        Assert.InRange(drew, 2, 99);
    }

    /// <summary>How many ways <paramref name="domain"/> draws, null past 100, and how many draws it took to tell.</summary>
    private static (int? Ways, int Drew) Counted<T>(Domain<T> domain)
    {
        var drew = 0;
        var every = Exhaustive.Every(
            source =>
            {
                drew++;
                return [source.Draw(domain)];
            },
            100);
        return (every?.Count, drew);
    }

    [Fact]
    public void The_first_failing_value_fails_and_shrinks()
    {
        var failure = Assert.Throws<PropertyFailedException>(
            () => ForAll(Integers().AtLeast(1).AtMost(10)).Exhaustively().Check(number => Assert.True(number < 7))).Message;
        Assert.Contains("number = 7\n", failure, StringComparison.Ordinal);
    }

    [Fact]
    public void Draws_with_too_many_values_are_refused()
    {
        var refused = Assert.Throws<ArgumentException>(() => ForAll(Lists(Integers())).Exhaustively().Check(numbers => { }, "Lists"));
        Assert.Equal("Lists: .Exhaustively() runs every value, but its draws have more than 100,000: bound them, or draw them at random", refused.Message);
    }

    [Fact]
    public void The_most_is_one_hundred_thousand_values()
    {
        var ran = 0;
        ForAll(Integers().AtLeast(1).AtMost(100_000)).Exhaustively().Allow("nondeterministic", "counts its checks").Check(number => ran++);
        Assert.Equal(100_000, ran);
        Assert.Throws<ArgumentException>(() => ForAll(Integers().AtLeast(1).AtMost(100_001)).Exhaustively().Check(number => { }));
    }

    [Fact]
    public void A_domain_that_goes_on_growing_is_refused_without_counting_it()
    {
        Assert.Throws<ArgumentException>(() => ForAll(Sets(Integers())).Exhaustively().Check(set => { }));
        var tried = 0;
        ForAll(Sets(Integers())).Tries(40_000).Seed(0x5eed).Allow("nondeterministic", "counts its checks").Check(set => tried++);
        Assert.Equal(40_000, tried);
    }

    [Fact]
    public void Require_is_exact_over_every_value()
    {
        var failure = Assert.Throws<PropertyFailedException>(
            () => ForAll(Integers().AtLeast(1).AtMost(20)).Exhaustively().Check(number => Require(10, number == 1, "one"))).Message;
        Assert.Contains("too rare: \"one\" in 1 of 20 tries (5%), needs 10%", failure, StringComparison.Ordinal);
    }

    [Fact]
    public void The_simplest_comes_first()
    {
        var seen = new List<(int, bool)>();
        ForAll(Integers().AtLeast(-2).AtMost(2), Booleans()).Exhaustively().Allow("nondeterministic", "counts its checks").Check((number, flag) => seen.Add((number, flag)));
        Assert.Equal((0, false), seen[0]);
        Assert.Equal(10, seen.Count);
    }

    [Fact]
    public void A_pass_of_every_value_says_the_ways_it_ran()
    {
        Assert.Equal(["Flags passed all 2 ways it draws"], Printed(() => ForAll(Booleans()).Exhaustively().Check(flag => { }, "Flags")));
        Assert.Equal("p passed the 1 way it draws", Exhaustive.Passed("p", 1, 0));
        Assert.Equal("p passed all 1,000 ways it draws · 3 discarded", Exhaustive.Passed("p", 1000, 3));
    }

    [Fact]
    public void A_random_pass_over_few_ways_says_how_to_check_them_all()
    {
        Assert.Equal(
            ["Bytes passed 300 tries · this draws 258 ways: .Exhaustively() checks them all"],
            Printed(() => ForAll(OneOf(Integers().AtLeast(0).AtMost(255), Elements(0, 255))).Tries(300).Check(number => { }, "Bytes")));
        Assert.Equal("p passed 1 try · this draws 1 way: .Exhaustively() checks them all", Exhaustive.Hint("p", 1, 1));
    }

    [Fact]
    public void A_random_pass_over_more_ways_than_it_tried_says_nothing()
    {
        Assert.Empty(Printed(() => ForAll(Integers()).Tries(50).Check(number => { }, "Many")));
    }

    [Theory]
    [InlineData(100_000, true)]
    [InlineData(100_001, false)]
    public void A_random_pass_hints_only_at_what_exhaustively_runs(int ways, bool hints)
    {
        var printed = Printed(() => ForAll(Integers().AtLeast(1).AtMost(ways)).Tries(100_001).Check(number => { }, "Ways"));

        Assert.Equal(hints ? ["Ways passed 100,001 tries · this draws 100,000 ways: .Exhaustively() checks them all"] : [], printed);
    }

    [Fact]
    public void Steps_have_no_word_to_run_every_way_so_no_hint()
    {
        var steps = Steps(() => new int[1]).Step("add", total => total[0]++);
        var here = typeof(ExhaustivelyTests).Assembly;

        Assert.False(ForAll(steps).Asked(here, ("Steps", "", 0), steps).HintsExhaustively);
        Assert.False(ForAll(steps).Threads(2).Asked(here, ("Threads", "", 0), new Searched(2, []), null).HintsExhaustively);
    }
}
