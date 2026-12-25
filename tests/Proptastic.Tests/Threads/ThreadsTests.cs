using System;
using Proptastic.Sync;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Threads;

/// <summary>A counter whose add reads, then writes, with a point between where another thread may go on.</summary>
public sealed class Tally
{
    public int Count { get; set; }

    /// <summary>Adds one, unguarded: two threads can both read the same count.</summary>
    public int Add()
    {
        var read = Count;
        Switch.Here(); // the tally's point
        Count = read + 1;
        return Count;
    }

    public override string ToString() => $"Tally({Count})";
}

/// <summary>A counter that guards its add with a lock of proptastic's.</summary>
public sealed class GuardedTally
{
    private readonly Lock guard = Lock("tally");

    public int Count { get; private set; }

    public int Add()
    {
        using (guard.EnterScope())
        {
            var read = Count;
            Switch.Here();
            Count = read + 1;
            return Count;
        }
    }
}

/// <summary>Two cities' accounts, each transfer taking one city's lock, then the other's.</summary>
public sealed class Cities
{
    internal readonly Lock London = Lock("London");
    internal readonly Lock NewYork = Lock("NewYork");

    /// <summary>Takes <paramref name="first"/>, then <paramref name="second"/>, and lets both go.</summary>
    internal static void Both(Lock first, Lock second)
    {
        using (first.EnterScope())
        using (second.EnterScope())
        {
        }
    }
}

/// <summary>An account whose withdraw checks the balance, then takes it, with a point between.</summary>
public sealed class Account
{
    public long Balance { get; set; } = 100;

    public bool Withdraw(long amount)
    {
        if (Balance < amount)
        {
            return false;
        }
        Switch.Here(); // the account's point
        Balance -= amount;
        return true;
    }
}

/// <summary>What steps on threads fail with and print (decisions 39, 40, 109 and 111).</summary>
public class ThreadsTests
{
    /// <summary>Where the account's withdraw has its point, as a preemption there names it.</summary>
    private static readonly int AccountPoint = LineOf("// the account's point");

    /// <summary>The line of this file that holds <paramref name="marker"/>, from 1.</summary>
    private static int LineOf(string marker, [System.Runtime.CompilerServices.CallerFilePath] string file = "") =>
        Array.FindIndex(System.IO.File.ReadAllLines(file), line => line.Contains(marker, StringComparison.Ordinal)) + 1;

    internal static string Failure<TState>(ThreadedProperty<TState> property, string test) =>
        Assert.Throws<PropertyFailedException>(() => property.Seed(0x5eed).Check(test)).Message;

    [Fact]
    public void Locks_taken_in_opposite_orders_deadlock_and_say_who_holds_what()
    {
        var cities = Steps(() => new Cities())
            .Step("east", cities => Cities.Both(cities.London, cities.NewYork))
            .Step("west", cities => Cities.Both(cities.NewYork, cities.London));
        var pinned = ForAll(cities).Threads(2).Example(Thread(Step("east")), Thread(Step("west"))).Tries(0);
        Assert.Equal(
            """
            deadlock: thread 1 holds "London", waits for "NewYork"; thread 2 holds "NewYork", waits for "London"

            Deadlock failed on example 1 of 1
              steps:
                thread 1                                thread 2
                1. east()
                     locks "London"
                     paused before it takes "NewYork"
                                                        1. west()
                                                             locks "NewYork"
                                                             waits for "London"
                     waits for "NewYork"
            """,
            Failure(pinned, "Deadlock"));
    }

    [Fact]
    public void An_invariant_the_threads_break_fails_with_their_interleaving()
    {
        var account = Steps(() => new Account())
            .Step("withdraw", Integers<long>().AtLeast(1).AtMost(100), (account, amount) => account.Withdraw(amount))
            .Invariant("never overdrawn", account => account.Balance >= 0);
        Assert.Equal(
            $$"""
            invariant "never overdrawn" broke after the threads' steps

            Overdrawn failed after 8 tries (seed 0x5eed)
              shrunk steps:
                thread 1                                           thread 2
                1. withdraw(1)
                     paused before it reaches ThreadsTests.cs:{{AccountPoint}}
                                                                   1. withdraw(100)
              pin it:
                .Example(Thread(Step("withdraw", 1L)), Thread(Step("withdraw", 100L)))
                // typed pins come from [StepBuilder]
            """,
            Failure(ForAll(account).Threads(2), "Overdrawn"));
    }

    [Fact]
    public void A_step_s_own_failure_names_its_thread()
    {
        var account = Steps(() => new Account())
            .Step("withdraw", Integers<long>().AtLeast(1).AtMost(100), (account, amount) => Assert.True(account.Withdraw(amount), $"{amount} is too much"));
        var pinned = ForAll(account).Threads(2).Example(Thread(Step("withdraw", 60L)), Thread(Step("withdraw", 60L))).Tries(0);
        Assert.Equal(
            """
            60 is too much
            step 1 of thread 2 failed: withdraw(60)

            Own failed on example 1 of 1
              steps:
                thread 1          thread 2
                1. withdraw(60)
                                  1. withdraw(60)
            """,
            Failure(pinned, "Own"));
    }

    [Fact]
    public void Steps_taken_first_are_shown_and_pinned_before_the_threads()
    {
        var account = Steps(() => new Account { Balance = 0 })
            .Step("deposit", Integers<long>().AtLeast(1).AtMost(100), (account, amount) => account.Balance += amount)
            .Step("withdraw", Integers<long>().AtLeast(1).AtMost(100), (account, amount) => Record(account.Withdraw(amount)))
            .Invariant("never overdrawn", account => account.Balance >= 0);
        var pinned = ForAll(account).Threads(2)
            .Example(First(Step("deposit", 100L)), Thread(Step("withdraw", 60L)), Thread(Step("withdraw", 60L)))
            .Tries(0);
        Assert.Equal(
            $$"""
            invariant "never overdrawn" broke after the threads' steps

            First failed on example 1 of 1
              steps:
                first
                1. deposit(100)
                thread 1                                           thread 2
                1. withdraw(60)
                     paused before it reaches ThreadsTests.cs:{{AccountPoint}}
                                                                   1. withdraw(60)
                                                                      → true
                   → true
            """,
            Failure(pinned, "First"));
    }

    [Fact]
    public void A_guarded_counter_passes()
    {
        var tally = Steps(() => new GuardedTally()).Step("add", tally => Record(tally.Add()));
        ForAll(tally).Threads(2).Tries(20).Seed(1).Check();
    }

    [Fact]
    public void A_thread_that_doesn_t_come_back_is_stuck()
    {
        var sleepy = Steps(() => new Account()).Step("nap", _ => System.Threading.Thread.Sleep(2000));
        using var shorter = Proptastic.Stateful.Schedules.Stuck(TimeSpan.FromMilliseconds(300));
        var pinned = ForAll(sleepy).Threads(1).Example(Thread(Step("nap"))).Tries(0);
        Assert.Equal(
            """
            thread 1 didn't come back to proptastic in 300 ms: it's waiting on something proptastic doesn't schedule (a lock not from Proptastic.Sync, a semaphore, a sleep, another thread), or it never ends. Take its locks from Proptastic.Sync. It's left running, holding the state, as .NET can't stop a thread

            Stuck failed on example 1 of 1
              steps:
                thread 1
                1. nap()
            """,
            Failure(pinned, "Stuck"));
    }
}
