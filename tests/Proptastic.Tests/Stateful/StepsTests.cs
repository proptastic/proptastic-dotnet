using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Stateful;

/// <summary>A purse: what's in it, and what was paid in.</summary>
public sealed class Purse
{
    public long Cents { get; set; }

    public long PaidIn { get; set; }
}

/// <summary>What a stateful test's failure says, and how its steps run (decision 32).</summary>
public class StepsTests
{
    /// <summary>What a step pays or spends.</summary>
    internal static Domain<long> Cents() => Integers<long>().AtLeast(1).AtMost(100);

    /// <summary>A purse that pays in and spends, its spending unchecked, so it can go into debt.</summary>
    internal static Steps<Purse> APurse() =>
        Steps(() => new Purse())
            .Step("pay", Cents(), (purse, cents) =>
            {
                purse.Cents += cents;
                purse.PaidIn += cents;
            })
            .Step("spend", Cents(), (purse, cents) => purse.Cents -= cents)
            .Invariant("never in debt", purse => purse.Cents >= 0);

    /// <summary>What checking <paramref name="property"/>, seeded 0x5eed, throws.</summary>
    internal static string Failure<TState>(StatefulProperty<TState> property, string test) =>
        Assert.Throws<PropertyFailedException>(() => property.Seed(0x5eed).Check(test)).Message;

    [Fact]
    public void A_broken_invariant_shrinks_to_the_fewest_steps_and_pins_them()
    {
        Assert.Equal(
            """
            invariant "never in debt" broke after step 1: spend(1)

            Broken failed after 1 try (seed 0x5eed)
              shrunk steps: 1. spend(1)
                    pin it: .Example(Step("spend", 1L))  // typed pins come from [StepBuilder]
            """,
            Failure(ForAll(APurse()), "Broken"));
    }

    [Fact]
    public void An_assume_in_a_step_skips_that_step_not_the_try()
    {
        var taken = new List<string>();
        var careful = Steps(() => new Purse())
            .Step("pay", Cents(), (purse, cents) =>
            {
                purse.Cents += cents;
                taken.Add($"pay {cents}");
            })
            .Step("spend", Cents(), (purse, cents) =>
            {
                Assume(purse.Cents >= cents);
                purse.Cents -= cents;
                taken.Add($"spend {cents}");
            })
            .Invariant("never in debt", purse => purse.Cents >= 0);
        ForAll(careful).Example(Step("pay", 5L), Step("spend", 10L), Step("spend", 5L)).Tries(0).Check("Pinned");
        Assert.Equal(["pay 5", "spend 5"], taken);
        ForAll(careful).Seed(0x5eed).Check("Drawn");
    }

    [Fact]
    public void A_bug_that_needs_two_steps_keeps_both()
    {
        var twice = Steps(() => new Purse())
            .Step("pay", Integers<long>().AtLeast(1).AtMost(60), (purse, cents) => purse.Cents += cents)
            .Invariant("at most a dollar", purse => purse.Cents <= 100);
        Assert.Equal(
            """
            invariant "at most a dollar" broke after step 2: pay(60)

            Twice failed after 1 try (seed 0x5eed)
              shrunk steps:
                1. pay(41)
                2. pay(60)
              pin it:
                .Example(Step("pay", 41L), Step("pay", 60L))
                // typed pins come from [StepBuilder]
            """,
            Failure(ForAll(twice), "Twice"));
    }

    [Fact]
    public void A_step_whose_precondition_doesn_t_hold_is_skipped_and_isn_t_listed()
    {
        var taken = 0;
        Steps<Purse> Spending(long atLeast) =>
            Steps(() => new Purse())
                .Step("pay", Cents(), (purse, cents) => purse.Cents += cents)
                .Step("spend", Cents(), (purse, cents) =>
                {
                    // PT0014 is wrong here: the test counts the steps of all the runs, so shares the local on purpose
#pragma warning disable PT0014
                    taken++;
#pragma warning restore PT0014
                    purse.Cents -= cents;
                })
                .When(purse => purse.Cents >= atLeast)
                .Invariant("never in debt", purse => purse.Cents >= 0);
        ForAll(Spending(100)).Tries(50).Seed(1).Check();
        Assert.NotEqual(0, taken);
        var pinned = ForAll(Spending(5)).Tries(0)
            .Example(Step("spend", 5L), Step("pay", 5L), Step("spend", 5L))
            .Example(Step("spend", 1L), Step("pay", 5L), Step("pay", 5L), Step("spend", 11L));
        Assert.Equal(
            """
            invariant "never in debt" broke after step 3: spend(11)

            Pinned failed on example 2 of 2
              steps:
                1. pay(5)
                2. pay(5)
                3. spend(11)
            """,
            Failure(pinned, "Pinned"));
    }

    [Fact]
    public void Every_invariant_is_checked_at_the_start()
    {
        var indebted = Steps(() => new Purse { Cents = -1 })
            .Step("pay", Cents(), (purse, cents) => purse.Cents += cents)
            .Invariant("paid in", purse => purse.PaidIn >= 0)
            .Invariant("never in debt", purse => purse.Cents >= 0);
        Assert.Equal(
            """
            invariant "never in debt" broke at the start

            Start failed after 1 try (seed 0x5eed)
              shrunk steps: (none: it failed at the start)
                    pin it: .Example()
            """,
            Failure(ForAll(indebted), "Start"));
    }

    [Fact]
    public void A_failed_assertion_in_a_step_failed_and_another_exception_threw()
    {
        var asserting = Steps(() => new Purse())
            .Step("spend", Cents(), (purse, cents) => Assert.True(cents <= purse.Cents, $"{cents} is too much"));
        Assert.StartsWith("1 is too much\nstep 1 failed: spend(1)\n\n", Failure(ForAll(asserting), "Asserting"), StringComparison.Ordinal);
        var throwing = Steps(() => new Purse())
            .Step("spend", Cents(), (purse, cents) =>
            {
                if (cents > purse.Cents)
                {
                    throw new InvalidOperationException($"{cents} is too much");
                }
            });
        var failure = Assert.Throws<PropertyFailedException>(() => ForAll(throwing).Seed(0x5eed).Check());
        Assert.StartsWith("InvalidOperationException: 1 is too much\nstep 1 threw: spend(1)\n\n", failure.Message, StringComparison.Ordinal);
        Assert.Equal("1 is too much", Assert.IsType<InvalidOperationException>(failure.InnerException?.InnerException).Message);
    }

    [Fact]
    public void A_step_s_own_failure_is_its_bug_so_shrinking_keeps_to_it()
    {
        var two = Steps(() => new Purse())
            .Step("pay", Cents(), (purse, cents) => purse.Cents += cents)
            .Step("spend", Cents(), (purse, cents) =>
            {
                if (purse.Cents > 0)
                {
                    throw new InvalidOperationException("spent too soon");
                }
            })
            .Invariant("under a dollar", purse => purse.Cents < 100);
        var failure = Failure(ForAll(two).Example(Step("pay", 1L), Step("spend", 1L)).Tries(0), "Kept");
        Assert.StartsWith("InvalidOperationException: spent too soon\nstep 2 threw: spend(1)", failure, StringComparison.Ordinal);
    }

    [Fact]
    public void The_state_is_shown_after_the_last_step_where_its_type_says_it()
    {
        var shown = Steps(() => new Counted(0))
            .Step("spend", Cents(), (purse, cents) => purse.Count -= cents)
            .Invariant("never in debt", purse => purse.Count >= 0);
        Assert.Contains("  shrunk steps: 1. spend(1)    ← Counted { Count = -1 }\n", Failure(ForAll(shown), "Shown"), StringComparison.Ordinal);
        Assert.DoesNotContain("←", Failure(ForAll(APurse()), "NotShown"), StringComparison.Ordinal);
    }

    [Fact]
    public void A_step_takes_each_of_its_arguments_or_none()
    {
        var ledger = Steps(() => new Dictionary<string, long>())
            .Step("deposit", Cents(), Cents(), (balances, paid, spent) =>
                balances["alice"] = balances.GetValueOrDefault("alice") + paid - spent)
            .Step("clear", balances => balances.Clear())
            .Invariant("never in debt", balances => balances.Values.All(cents => cents >= 0));
        var pinned = ForAll(ledger).Tries(0).Example(Step("clear"), Step("deposit", 1L, 2L));
        Assert.Equal(
            """
            invariant "never in debt" broke after step 2: deposit(1, 2)

            Ledger failed on example 1 of 1
              steps:
                1. clear()
                2. deposit(1, 2)
            """,
            Failure(pinned, "Ledger"));
    }

    [Fact]
    public void Steps_of_every_arity_take_their_arguments_in_order()
    {
        var seen = new List<string>();
        var every = Steps(() => seen)
            .Step("three", Cents(), Cents(), Cents(), (said, a, b, c) => said.Add($"{a}{b}{c}"))
            .Step("four", Cents(), Cents(), Cents(), Cents(), (said, a, b, c, d) => said.Add($"{a}{b}{c}{d}"))
            .Step("five", Cents(), Cents(), Cents(), Cents(), Cents(), (said, a, b, c, d, e) => said.Add($"{a}{b}{c}{d}{e}"))
            .Step("six", Cents(), Cents(), Cents(), Cents(), Cents(), Cents(), (said, a, b, c, d, e, f) => said.Add($"{a}{b}{c}{d}{e}{f}"));
        ForAll(every).Tries(0)
            .Example(Step("three", 1L, 2L, 3L), Step("four", 1L, 2L, 3L, 4L), Step("five", 1L, 2L, 3L, 4L, 5L), Step("six", 1L, 2L, 3L, 4L, 5L, 6L))
            .Check();
        Assert.Equal(["123", "1234", "12345", "123456"], seen);
    }

    [Fact]
    public void Mistakes_in_building_steps_are_said_when_they_run()
    {
        string Refused(StatefulProperty<Purse> property) => Assert.Throws<ArgumentException>(() => property.Check()).Message;
        Assert.Equal("proptastic: Steps(…) needs at least one .Step(…) to take", Refused(ForAll(Steps(() => new Purse()))));
        Assert.Equal(
            "proptastic: .When(…) is the precondition of the step before it: put it after a .Step(…)",
            Refused(ForAll(Steps(() => new Purse()).When(_ => true).Step("pay", Cents(), (_, _) => { }))));
        Assert.Equal(
            "proptastic: there's a step called \"pay\" already: a pin names a step by its name",
            Refused(ForAll(APurse().Step("pay", purse => { }))));
        Assert.Equal("proptastic: there's no step called \"save\"", Refused(ForAll(APurse()).Example(Step("save"))));
        Assert.Equal(
            "proptastic: step \"pay\" takes (long), and the example gives (int): write each argument as its type, such as 1L",
            Refused(ForAll(APurse()).Example(Step("pay", 1))));
        Assert.Equal(
            "proptastic: an example of these steps is Step(name, arguments…), such as Step(\"deposit\", \"alice\", 1L): 1",
            Refused(ForAll(APurse()).Example(1)));
    }

    [Fact]
    public void A_run_counts_as_a_try_and_starts_a_new_state()
    {
        var starts = 0;
        var counted = Steps(() =>
        {
            starts++;
            return new Purse();
        })
            .Step("pay", Cents(), (purse, cents) => purse.Cents += cents);
        ForAll(counted).Tries(20).Seed(1).Check();
        // 20 tries, then the 10 of them the nondeterministic check runs again
        Assert.Equal(30, starts);
    }

    /// <summary>A count whose record says its text.</summary>
    private sealed record Counted(long Count)
    {
        public long Count { get; set; } = Count;
    }
}
