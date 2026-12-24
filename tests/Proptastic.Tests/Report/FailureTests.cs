using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using static Proptastic.Proptastic;

namespace Proptastic.Tests.Report;

/// <summary>What a failure prints: the test's name, the draws' names, the pin line, and nothing on a pass.</summary>
public class FailureTests
{
    private static string Failure(Action property) => Assert.Throws<PropertyFailedException>(property).Message;

    [Fact]
    public void The_header_names_the_test_and_its_seed()
    {
        var failure = Failure(() => ForAll(Integers()).Seed(0x5eed).Check(number => Assert.True(number < 100)));
        Assert.StartsWith("The_header_names_the_test_and_its_seed failed after ", failure, StringComparison.Ordinal);
        Assert.Contains("(seed 0x5eed)", failure, StringComparison.Ordinal);
    }

    [Fact]
    public void Each_draw_is_named_by_its_parameter_and_the_pin_comments_each()
    {
        var failure = Failure(() => ForAll(Integers(), Lists(Integers())).Seed(1)
            .Check((limit, xs) => Assert.True(xs.Count <= limit)));
        Assert.Equal(
            ["  shrunk counterexample: limit = -1, xs = []", "                 pin it: .Example(/* limit */ -1, /* xs */ [])"],
            failure.Split('\n')[1..]);
    }

    [Fact]
    public void A_pinned_example_runs_before_the_random_tries()
    {
        var tried = new List<int>();
        ForAll(Integers()).Example(-1).Example(7).Tries(1).Check(tried.Add);
        Assert.Equal([-1, 7], tried.Take(2));
    }

    [Fact]
    public void The_check_s_own_exception_is_kept_under_the_failure()
    {
        var failure = Assert.Throws<PropertyFailedException>(
            () => ForAll(Integers()).Seed(1).Check(number => throw new InvalidOperationException("no " + number)));
        Assert.Equal("no 0", Assert.IsType<InvalidOperationException>(failure.InnerException).Message);
    }

    [Fact]
    public void A_shrink_keeps_to_the_failure_it_found()
    {
        var failure = Failure(() => ForAll(Integers()).Seed(1).Check(number =>
        {
            Assert.True(number is < 10 or > 1_000);
            Assert.True(number < 5_000, "far");
        }));
        Assert.Contains("number = 10\n", failure + "\n", StringComparison.Ordinal);
    }

    [Fact]
    public void A_value_with_no_literal_is_shown_and_has_no_pin()
    {
        var failure = Failure(() => ForAll(Integers().Map(number => new Uri("http://x/" + number))).Seed(1).Check(uri => Assert.Fail()));
        Assert.Equal(["  shrunk counterexample: uri = http://x/0"], failure.Split('\n')[1..]);
    }

    [Fact]
    public void A_record_prints_as_csharp_prints_one_and_pins_by_its_constructor()
    {
        var failure = Failure(() => ForAll(Domain(Integers(), Strings(), (x, name) => new Point(x, name))).Seed(1)
            .Check(point => Assert.True(point.X < 3)));
        Assert.Equal(
            ["  shrunk counterexample: point = Point { X = 3, Name = \"\" }", "                 pin it: .Example(new Point(3, \"\"))"],
            failure.Split('\n')[1..]);
    }

    [Fact]
    public void A_property_that_holds_returns()
    {
        ForAll(Lists(Integers())).Seed(1).Check(xs => Assert.Equal(xs.Count, xs.ToArray().Length));
    }

    [Fact]
    public void The_same_seed_finds_the_same_failure()
    {
        string Run() => Failure(() => ForAll(Lists(Strings())).Seed(7).Check(texts => Assert.True(texts.Count < 3)));
        Assert.Equal(Run(), Run());
    }

    internal sealed record Point(int X, string Name);
}
