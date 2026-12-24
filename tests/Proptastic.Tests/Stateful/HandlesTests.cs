using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Choices;
using Proptastic.Stateful;
using Xunit;
using static Proptastic.Properties;
using static Proptastic.Tests.Stateful.StepsTests;

namespace Proptastic.Tests.Stateful;

/// <summary>A bank of accounts, each its place in <c>Balances</c>, and those closed.</summary>
public sealed class Bank
{
    public List<long> Balances { get; } = [];

    public HashSet<int> Closed { get; } = [];
}

/// <summary>Values a step makes that later steps use (decision 105).</summary>
public class HandlesTests
{
    private static readonly Handles<int> Accounts = Handles<int>("account");

    /// <summary>A bank whose withdrawals aren't checked, so an account can go below zero.</summary>
    private static Steps<Bank> ABank() =>
        Steps(() => new Bank())
            .Step("open", bank =>
            {
                bank.Balances.Add(0);
                Accounts.Keep(bank.Balances.Count - 1);
            })
            .Step("deposit", Accounts, Cents(), (bank, account, cents) => bank.Balances[account] += cents)
            .Step("withdraw", Accounts, Cents(), (bank, account, cents) => bank.Balances[account] -= cents)
            .Invariant("no balance below zero", bank => bank.Balances.All(cents => cents >= 0));

    /// <summary>A bank that opens accounts two at a time, and closes them, a deposit into one closed failing.</summary>
    private static Steps<Bank> PairsOpened() =>
        Steps(() => new Bank())
            .Step("openTwo", bank =>
            {
                bank.Balances.AddRange([0, 0]);
                Accounts.Keep(bank.Balances.Count - 2);
                Accounts.Keep(bank.Balances.Count - 1);
            })
            .Step("close", Accounts, (bank, account) =>
            {
                bank.Closed.Add(account);
                Accounts.Drop(account);
            })
            .Step("deposit", Accounts, Cents(), (bank, account, cents) =>
            {
                Assert.DoesNotContain(account, bank.Closed);
                bank.Balances[account] += cents;
            })
            .Invariant("at most a dollar", bank => bank.Balances.All(cents => cents <= 100));

    [Fact]
    public void A_handle_is_shown_by_the_step_that_kept_it_and_pinned_by_its_number()
    {
        Assert.Equal(
            """
            invariant "no balance below zero" broke after step 2: withdraw(account1, 1)

            Kept failed after 5 tries (seed 0x5eed)
              shrunk steps:
                1. var account1 = open()
                2. withdraw(account1, 1)
              pin it:
                .Example(Step("open"), Step("withdraw", Handle("account", 1), 1L))
                // typed pins come from [StepBuilder]
            """,
            Failure(ForAll(ABank()), "Kept"));
    }

    [Fact]
    public void A_pinned_handle_is_its_own_run_s_and_a_step_whose_handle_isn_t_kept_is_skipped()
    {
        var pinned = ForAll(ABank()).Tries(0).Example(
            Step("withdraw", Handle("account", 1), 5L),
            Step("open"),
            Step("withdraw", Handle("account", 2), 5L),
            Step("deposit", Handle("account", 1), 5L),
            Step("withdraw", Handle("account", 1), 6L));
        Assert.Equal(
            """
            invariant "no balance below zero" broke after step 3: withdraw(account1, 6)

            Pinned failed on example 1 of 1
              steps:
                1. var account1 = open()
                2. deposit(account1, 5)
                3. withdraw(account1, 6)
            """,
            Failure(pinned, "Pinned"));
    }

    [Fact]
    public void A_step_that_keeps_several_says_so_and_one_dropped_isn_t_drawn()
    {
        var pinned = ForAll(PairsOpened()).Tries(0).Example(
            Step("openTwo"),
            Step("close", Handle("account", 2)),
            Step("deposit", Handle("account", 2), 101L),
            Step("deposit", Handle("account", 1), 101L));
        Assert.EndsWith(
            """
              steps:
                1. openTwo()  // keeps account1, account2
                2. close(account2)
                3. deposit(account1, 101)
            """,
            Failure(pinned, "Several"),
            StringComparison.Ordinal);
        var failure = Failure(ForAll(PairsOpened()).Tries(30), "Dropped");
        Assert.StartsWith("invariant \"at most a dollar\"", failure, StringComparison.Ordinal);
    }

    [Fact]
    public void Handles_of_one_name_hold_one_type()
    {
        var numbers = Handles<int>("account");
        var names = Handles<string>("account");
        var mixed = Steps(() => new Bank())
            .Step("open", _ => numbers.Keep(1))
            .Step("use", names, (_, _) => { });
        var pinned = ForAll(mixed).Tries(0).Example(Step("open"), Step("use", Handle("account", 1)));
        Assert.StartsWith(
            "proptastic: the handles \"account\" hold int, and a step draws them as string: give each name one type\nstep 2 failed: use(account1)\n\n",
            Failure(pinned, "Mixed"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Handles_are_named_as_a_word_a_number_can_follow()
    {
        var misnamed = Steps(() => new Bank()).Step("use", Handles<int>("account1"), (_, _) => { });
        Assert.Equal(
            "proptastic: handles are named as a word a number can follow, such as \"account\": \"account1\"",
            Assert.Throws<ArgumentException>(() => ForAll(misnamed).Check()).Message);
        Assert.All(["a", "account", "open_", "a1b"], word => Assert.Matches(Handles<int>.Word(), word));
        Assert.All(["", "1a", "a-b", "a1", "é"], other => Assert.DoesNotMatch(Handles<int>.Word(), other));
    }

    [Fact]
    public void A_pin_gives_a_handle_where_the_step_draws_one()
    {
        Assert.Equal(
            "proptastic: step \"deposit\" takes (KeptHandle, long), and the example gives (int, long): write each argument as its type, such as 1L",
            Assert.Throws<ArgumentException>(() => ForAll(ABank()).Example(Step("deposit", 1, 5L)).Check()).Message);
    }

    [Fact]
    public void A_pool_keeps_drops_and_tells_what_a_step_kept()
    {
        Assert.Equal(5, Accounts.Keep(5));
        var pool = new Pool();
        var (kept, thrown) = pool.Taken(() =>
        {
            Accounts.Keep(7);
            Accounts.Keep(8);
            Accounts.Keep(7);
            Accounts.Drop(7);
            Handles<int>("other").Drop(7);
        });
        Assert.Null(thrown);
        Assert.Equal([Handle("account", 1), Handle("account", 2), Handle("account", 3)], kept);
        Assert.Equal([2], pool.Live("account"));
        Assert.Equal(8, pool.Value(Handle("account", 2))?.Value);
        Assert.Null(pool.Value(Handle("account", 1)));
        Assert.Null(pool.Value(Handle("account", 4)));
        var (none, skipped) = pool.Taken(() => throw new NotLive());
        Assert.Empty(none);
        Assert.IsType<NotLive>(skipped);
        Assert.Equal("account2", Handle("account", 2).ToString());
    }

    [Fact]
    public void A_try_drawing_as_it_goes_takes_at_most_fifty_steps_spanned_as_any_drawn()
    {
        var every = Steps(() => new List<int>()).Step("count", Accounts, (counts, _) => counts.Add(1));
        var flags = string.Join(" ", Enumerable.Repeat("1/1 0/0 0/0", 60));
        var script = new Script<List<int>>(Source.Replay(ChoiceSequence.Parse(flags).Choices));
        Play.Of(every, script);
        Assert.Equal("50 steps", script.ToString());
        var source = Source.Spanned(ChoiceSequence.Parse("1/1 0/0 0/0 0/1").Choices);
        Play.Of(every, new Script<List<int>>(source));
        Assert.Equal("draw[0,4){steps[0,4){step[0,3){argument[2,3)}}}", source.Typed.Spans.Text);
    }
}
