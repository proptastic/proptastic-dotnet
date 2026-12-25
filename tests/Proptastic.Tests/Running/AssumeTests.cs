using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json.Nodes;
using Proptastic.Running;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Running;

/// <summary><c>Assume</c>: a try whose input the check rejects is discarded, never a failure.</summary>
public class AssumeTests
{
    private static string Kept => Settings.Said("PROPTASTIC_DIR")!;

    private static JsonNode Event() =>
        JsonNode.Parse(File.ReadAllText(Assert.Single(Directory.GetFiles(Path.Combine(Kept, "events")))))!;

    [Fact]
    public void A_rejected_try_is_discarded_and_the_tries_go_on()
    {
        var checkedOdd = 0;
        ForAll(Integers()).Seed(1).Tries(50).Allow("nondeterministic", "counts its checks").Check(
            number =>
            {
                Assume(number % 2 != 0);
                checkedOdd++;
            },
            "Odd");
        Assert.Equal(50, checkedOdd);
        Assert.Equal(50, (int)Event()["tries"]!);
        Assert.True((int)Event()["discarded"]! > 0);
    }

    [Fact]
    public void A_failure_shrinks_past_the_inputs_it_rejects()
    {
        var failure = Assert.Throws<PropertyFailedException>(() => ForAll(Integers()).Seed(1).Check(
            number =>
            {
                Assume(number % 2 != 0);
                Assert.True(number < 100);
            },
            "Odd")).Message;
        Assert.Contains("shrunk counterexample: number = 101", failure, StringComparison.Ordinal);
    }

    /// <summary>What a run that gave up shows of building values that meet it, after the line that says so.</summary>
    private const string Combined =
        "Build values that meet it, in place of discarding the rest: combine domains so every value qualifies, as in\n"
        + "  ForAll(Domain(Integers(), Integers(), (a, b) => (Math.Min(a, b), Math.Max(a, b))))";

    [Fact]
    public void A_run_that_gave_up_says_its_share_and_how_many_were_checked()
    {
        var calls = 0;
        var failure = Assert.Throws<PropertyFailedException>(
            () => ForAll(Integers()).Seed(1).Tries(100).Allow("filter", "this is the run that gives up").Check(
                number => Assume(++calls == 1),
                "Rare")).Message;
        Assert.StartsWith(
            "proptastic: Rare gave up after 1,002 tries: Assume rejected 100% of them (1,001), so only 1 was checked.\n",
            failure,
            StringComparison.Ordinal);
    }

    [Fact]
    public void The_example_a_run_that_gave_up_shows_compiles_and_draws_ordered_pairs() =>
        ForAll(Domain(Integers(), Integers(), (a, b) => (Math.Min(a, b), Math.Max(a, b)))).Tries(20).Check(pair => Assert.True(pair.Item1 <= pair.Item2));

    [Fact]
    public void A_run_that_rejects_nearly_every_try_gives_up_naming_Assume()
    {
        var failure = Assert.Throws<PropertyFailedException>(
            () => ForAll(Integers()).Seed(1).Tries(10).Allow("filter", "this is the run that gives up").Check(number => Assume(number == 7), "Seven")).Message;
        Assert.Equal(
            "proptastic: Seven gave up after 101 tries: Assume rejected 100% of them (101), so only 0 were checked.\n" + Combined,
            failure);
    }

    [Fact]
    public void A_pinned_example_it_rejects_is_skipped()
    {
        var ran = 0;
        ForAll(Integers()).Example(0).Seed(1).Tries(3).Allow("nondeterministic", "counts its checks").Check(
            number =>
            {
                Assume(number != 0);
                ran++;
            },
            "NonZero");
        Assert.Equal(3, ran);
    }

    [Fact]
    public void Outside_a_check_it_throws_on_a_false_condition_only()
    {
        Assume(true);
        Assert.ThrowsAny<Exception>(() => Assume(false));
    }

    [Fact]
    public void XUnits_own_assumption_discards_a_try_as_Assume_does()
    {
        var checkedOdd = 0;
        ForAll(Integers()).Seed(1).Tries(50).Allow("nondeterministic", "counts its checks").Check(
            number =>
            {
                Assert.SkipUnless(number % 2 != 0, "odd numbers only");
                checkedOdd++;
            },
            "OddBySkip");
        Assert.Equal(50, checkedOdd);
        Assert.True((int)Event()["discarded"]! > 0);
    }

    [Fact]
    public void A_run_xunits_assumption_rejects_gives_up_naming_it()
    {
        var failure = Assert.Throws<PropertyFailedException>(
            () => ForAll(Integers()).Seed(1).Tries(10).Allow("filter", "this is the run that gives up")
                .Check(number => Assert.SkipUnless(number == 7, "seven only"), "SevenBySkip")).Message;
        Assert.Equal(
            "proptastic: SevenBySkip gave up after 101 tries: Assert.Skip rejected 100% of them (101), so only 0 were checked.\n" + Combined,
            failure);
    }

    [Fact]
    public void XUnits_assumption_in_a_step_discards_the_try()
    {
        var steps = Steps(() => new List<int>())
            .Step("add", Integers(), (list, number) =>
            {
                Assert.SkipWhen(number == 0, "not zero");
                list.Add(number);
            })
            .Invariant("no zeros", list => !list.Contains(0));
        ForAll(steps).Seed(1).Tries(20).Check();
    }
}
