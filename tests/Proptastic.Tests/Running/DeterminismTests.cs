using System;
using System.Collections.Generic;
using System.IO;
using Proptastic.Choices;
using Proptastic.Report;
using Proptastic.Running;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Running;

/// <summary><c>nondeterministic</c>: the same choices run again, warning when they don't agree (decision 160).</summary>
public class DeterminismTests
{
    private const string Header = "proptastic: A_property ran differently from the same choices (seed 0x5eed)\n";

    private const string Hints =
        "  ! look for the clock, hash codes, threads of its own, or state an earlier try left\n"
        + "  ! or say why it's fine: .Allow(\"nondeterministic\", \"…\")\n";

    private static Choice[] Untyped(int number) => [new Choice((ulong)number, ulong.MaxValue)];

    private static long First(Choice[] drawn) => (long)drawn[0].Value;

    private static Again Again(Func<Choice[], Exception?> attempt, bool may = true) =>
        new("A_property", may, attempt, (one, other) => one.Message == other.Message, (new Seed(0x5eed), []));

    private static string Stderr(Action run)
    {
        using var err = new StringWriter();
        using (Printed.To(TextWriter.Null, err))
        {
            run();
        }
        return err.ToString().ReplaceLineEndings("\n");
    }

    [Fact]
    public void A_failure_that_shrinks_alike_each_time_warns_of_nothing()
    {
        var said = Stderr(() => Assert.Throws<PropertyFailedException>(
            () => ForAll(Lists(Integers())).Seed(0x5eed).Check(numbers => Assert.True(numbers.Count < 5, "too long: " + numbers.Count))));
        Assert.Equal("", said);
    }

    [Fact]
    public void The_tries_run_again_are_spread_evenly()
    {
        Assert.Empty(Determinism.Spread(0));
        Assert.Equal([0, 1, 2], Determinism.Spread(3));
        Assert.Equal([0, 1, 2, 3, 4, 5, 6, 7, 8, 9], Determinism.Spread(10));
        Assert.Equal([1, 4, 7, 10, 13, 16, 19, 22, 25, 28], Determinism.Spread(30));
        Assert.Equal([0, 1, 2, 3, 4, 6, 7, 8, 9, 10], Determinism.Spread(11));
    }

    [Fact]
    public void Two_runs_differ_when_one_passes_or_they_fail_otherwise()
    {
        var one = new InvalidOperationException("one");
        var other = new InvalidOperationException("other");
        static bool Same(Exception first, Exception second) => first.Message == second.Message;
        Assert.Null(Determinism.Differs(null, null, Same));
        Assert.Equal("passed, then failed", Determinism.Differs(null, one, Same));
        Assert.Equal("failed, then passed", Determinism.Differs(one, null, Same));
        Assert.Null(Determinism.Differs(one, new InvalidOperationException("one"), Same));
        Assert.Equal("failed, then failed otherwise", Determinism.Differs(one, other, Same));
    }

    [Fact]
    public void A_passing_try_that_fails_when_run_again_warns_once()
    {
        var checks = new Determinism();
        for (var number = 1; number <= 30; number++)
        {
            checks.Passed(number, Untyped(number));
        }
        var ran = new List<long>();
        var said = Stderr(() => checks.AfterTries(Again(drawn =>
        {
            ran.Add(First(drawn));
            return First(drawn) >= 11 ? new InvalidOperationException("no") : null;
        })));
        // the tries kept are 1 to 30, so the 2nd, 5th, 8th and 11th go before one fails
        Assert.Equal([2L, 5L, 8L, 11L], ran);
        Assert.Equal(Header + "  ! nondeterministic: try 11 passed, then failed when run again from the same choices\n" + Hints, said);
        Assert.Equal("", Stderr(() => checks.AfterTries(Again(drawn => null))));
    }

    [Fact]
    public void The_rerun_line_is_a_fact_under_the_header() =>
        Assert.StartsWith(
            Header + "  rerun: PROPTASTIC_SEED=x\n  ! nondeterministic: try 3 passed",
            Determinism.Warning("A_property", new Seed(0x5eed), "try 3 passed, then failed", [new Fact("rerun", "PROPTASTIC_SEED=x")]).ReplaceLineEndings("\n"),
            StringComparison.Ordinal);

    [Fact]
    public void Many_tries_keep_ones_spread_over_them_all()
    {
        var checks = new Determinism();
        for (var number = 1; number <= 5_000; number++)
        {
            checks.Passed(number, Untyped(number));
        }
        var ran = new List<long>();
        checks.AfterTries(Again(drawn =>
        {
            ran.Add(First(drawn));
            return null;
        }));
        // kept every 4th, from the 1st: 1,250 of them, the 10 picked spread over all 5,000
        Assert.Equal([249L, 749L, 1_249L, 1_749L, 2_249L, 2_749L, 3_249L, 3_749L, 4_249L, 4_749L], ran);
    }

    [Fact]
    public void Every_tenth_candidate_runs_again_up_to_ten()
    {
        var checks = new Determinism();
        var ran = new List<long>();
        var deterministic = Again(drawn =>
        {
            ran.Add(First(drawn));
            return new InvalidOperationException("same");
        });
        for (var candidate = 1; candidate <= 500; candidate++)
        {
            checks.Candidate(Untyped(candidate), new InvalidOperationException("same"), deterministic);
        }
        Assert.Equal([10L, 20L, 30L, 40L, 50L, 60L, 70L, 80L, 90L, 100L], ran);
    }

    [Fact]
    public void A_candidate_that_passes_when_run_again_warns()
    {
        var checks = new Determinism();
        var said = Stderr(() =>
        {
            for (var candidate = 1; candidate <= 30; candidate++)
            {
                checks.Candidate(Untyped(candidate), new InvalidOperationException("x"), Again(drawn => null));
            }
        });
        Assert.Equal(
            Header + "  ! nondeterministic: a candidate while shrinking failed, then passed when run again from the same choices\n" + Hints,
            said);
    }

    [Fact]
    public void Allowed_or_out_of_budget_nothing_runs_again()
    {
        var checks = new Determinism();
        checks.Passed(1, Untyped(1));
        var ran = 0;
        var counted = Again(
            drawn =>
            {
                ran++;
                return new InvalidOperationException("x");
            },
            may: false);
        for (var candidate = 1; candidate <= 10; candidate++)
        {
            checks.Candidate(Untyped(candidate), null, counted);
        }
        checks.AfterTries(counted);
        Assert.Equal(0, ran);
    }

    [Fact]
    public void A_property_that_counts_its_runs_warns_and_still_passes()
    {
        var calls = 0;
        var said = Stderr(() => ForAll(Integers()).Seed(0x5eed).Tries(100).Check(number => Assert.True(++calls <= 100), "Counts"));
        Assert.Contains("proptastic: Counts ran differently from the same choices (seed 0x5eed)", said, StringComparison.Ordinal);
        Assert.Contains("  ! nondeterministic: try 6 passed, then failed when run again from the same choices", said, StringComparison.Ordinal);
        Assert.Contains(".Allow(\"nondeterministic\", \"…\")", said, StringComparison.Ordinal);
    }

    [Fact]
    public void A_deterministic_property_runs_at_most_ten_more_checks_and_says_nothing()
    {
        var checks = 0;
        Assert.Equal("", Stderr(() => ForAll(Integers()).Seed(0x5eed).Tries(100).Check(number => checks++)));
        Assert.Equal(110, checks);
        checks = 0;
        ForAll(Integers()).Seed(0x5eed).Tries(4).Check(number => checks++);
        Assert.Equal(8, checks);
    }

    [Fact]
    public void Allowed_the_tries_arent_run_again()
    {
        var calls = 0;
        var said = Stderr(() => ForAll(Integers())
            .Seed(0x5eed)
            .Tries(100)
            .Allow("nondeterministic", "it counts on purpose")
            .Check(number => Assert.True(++calls <= 100)));
        Assert.Equal("", said);
        Assert.Equal(100, calls);
    }

    [Fact]
    public void A_try_far_into_many_is_named_by_its_number()
    {
        var checks = new Determinism();
        for (var number = 1; number <= 5_000; number++)
        {
            checks.Passed(number, Untyped(number));
        }
        // the picks are tries 249, 749, … 2,249, then 2,749, the first to fail
        var said = Stderr(() => checks.AfterTries(Again(drawn => First(drawn) >= 2_500 ? new InvalidOperationException("no") : null)));
        Assert.Contains("  ! nondeterministic: try 2,749 passed, then failed", said, StringComparison.Ordinal);
    }

    /// <summary>
    /// A check that fails on a big number the first time it sees it, but not again: the first
    /// failure stays failing, so shrinking goes on, and a candidate run again passes or fails
    /// otherwise.
    /// </summary>
    private static string ShrunkWithACandidateThat(bool passes)
    {
        var calls = new Dictionary<int, int>();
        int? first = null;
        return Stderr(() => Assert.Throws<PropertyFailedException>(() => ForAll(Integers().AtLeast(0).AtMost(1_000_000)).Seed(0x5eed).Check(number =>
        {
            var seen = calls[number] = calls.GetValueOrDefault(number) + 1;
            if (number < 1_000)
            {
                return;
            }
            first ??= number;
            if (seen > 1 && number != first)
            {
                if (passes)
                {
                    return;
                }
                throw new ArgumentException("not the same failure");
            }
            throw new InvalidOperationException("too big");
        })));
    }

    [Fact]
    public void A_candidate_that_passes_when_run_again_warns_while_shrinking() =>
        Assert.Contains(
            "  ! nondeterministic: a candidate while shrinking failed, then passed when run again from the same choices",
            ShrunkWithACandidateThat(passes: true),
            StringComparison.Ordinal);

    [Fact]
    public void A_candidate_that_fails_otherwise_when_run_again_warns_too() =>
        Assert.Contains(
            "  ! nondeterministic: a candidate while shrinking failed, then failed otherwise when run again from the same choices",
            ShrunkWithACandidateThat(passes: false),
            StringComparison.Ordinal);
}
