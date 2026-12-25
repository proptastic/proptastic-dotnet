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

    [Fact]
    public void A_run_that_rejects_nearly_every_try_gives_up_naming_Assume()
    {
        var failure = Assert.Throws<PropertyFailedException>(
            () => ForAll(Integers()).Seed(1).Tries(10).Allow("filter", "this is the run that gives up").Check(number => Assume(number == 7), "Seven")).Message;
        Assert.Equal(
            "proptastic: Seven gave up after 101 tries: Assume rejected 101 of them. Draw values it holds for, or loosen it.",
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
            "proptastic: SevenBySkip gave up after 101 tries: Assert.Skip rejected 101 of them. Draw values it holds for, or loosen it.",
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
