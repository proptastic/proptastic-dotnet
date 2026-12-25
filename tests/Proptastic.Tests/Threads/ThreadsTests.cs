using System;
using System.IO;
using Proptastic.Running;
using Proptastic.Sync;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Threads;

/// <summary>A counter whose add reads, then writes, with a point between where another thread may go on.</summary>
public sealed class Tally
{
    public int Count { get; set; } // the tally's count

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

/// <summary>
/// A counter the build step gives no point: its count is in a box of .NET's, whose field it doesn't
/// rewrite, so the one point is <c>Switch.Here()</c>'s, as a person puts one where none is seen.
/// </summary>
public sealed class Slot
{
    private readonly System.Runtime.CompilerServices.StrongBox<int> count = new(0);

    /// <summary>Adds one, unguarded, with a point of its own between the read and the write.</summary>
    public int Add()
    {
        var read = count.Value;
        Switch.Here(); // the slot's point
        count.Value = read + 1;
        return count.Value;
    }
}

/// <summary>A counter compared by its count, as a record is, so the steps one at a time must leave the count the threads left.</summary>
public sealed record Tallied
{
    public int Count { get; set; } // the tallied's count

    /// <summary>Adds one, unguarded.</summary>
    public void Add()
    {
        var read = Count;
        Switch.Here(); // the tallied's point
        Count = read + 1;
    }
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
    public long Balance { get; set; } = 100; // the account's balance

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
    /// <summary>Where each state's field is, as the build step's point at it names it, and where the slot's <c>Switch.Here()</c> is.</summary>
    private static readonly int TallyCount = LineOf("// the tally's count");
    private static readonly int TalliedCount = LineOf("// the tallied's count");
    private static readonly int AccountBalance = LineOf("// the account's balance");
    private static readonly int SlotPoint = LineOf("// the slot's point");

    /// <summary>The line of this file that holds <paramref name="marker"/>, from 1.</summary>
    private static int LineOf(string marker, [System.Runtime.CompilerServices.CallerFilePath] string file = "") =>
        Array.FindIndex(System.IO.File.ReadAllLines(file), line => line.Contains(marker, StringComparison.Ordinal)) + 1;

    internal static string Failure<TState>(ThreadedProperty<TState> property, string test) =>
        Assert.Throws<PropertyFailedException>(() => property.Seed(0x5eed).Check(test)).Message;

    [Fact]
    public void Answers_no_order_gives_fail_and_say_what_the_threads_saw()
    {
        var tally = Steps(() => new Tally()).Step("add", tally => Record(tally.Add()));
        Assert.Equal(
            $$"""
            no order of the threads' steps, one at a time, gives what they saw
              they saw:       thread 1: add() → 2
                              thread 2: add() → 2
              one at a time:  add() → 1
              thread 1's add() → 2 began before thread 2's add() and ended after it

            Lost failed after 2 tries (seed 0x5eed)
              shrunk steps:
                thread 1                                                        thread 2
                1. add()
                     paused before it reads Tally.Count at ThreadsTests.cs:{{TallyCount}}
                                                                                1. add()
                                                                                   → 2
                   → 2
              pin it:
                .Example(Thread(Step("add")), Thread(Step("add")))
                // typed pins come from [StepBuilder]
            """,
            Failure(ForAll(tally).Threads(2), "Lost"));
    }

    [Fact]
    public void A_point_of_switch_here_is_named_where_it_s_called()
    {
        var slot = Steps(() => new Slot()).Step("add", slot => Record(slot.Add()));
        Assert.Contains(
            $"paused before it reaches ThreadsTests.cs:{SlotPoint}",
            Failure(ForAll(slot).Threads(2).Example(Thread(Step("add")), Thread(Step("add"))).Tries(0), "Reaches"),
            StringComparison.Ordinal);
    }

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
                thread 1                                                            thread 2
                1. withdraw(1)
                     paused before it reads Account.Balance at ThreadsTests.cs:{{AccountBalance}}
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
            no order of the threads' steps, one at a time, gives what they saw
              they saw:       thread 1: withdraw(60) → true
                              thread 2: withdraw(60) → true
              one at a time:  withdraw(60) → true, then withdraw(60) → false
              thread 1's withdraw(60) → true began before thread 2's withdraw(60) and ended after it

            First failed on example 1 of 1
              steps:
                first
                1. deposit(100)
                thread 1                                                             thread 2
                1. withdraw(60)
                     paused before it writes Account.Balance at ThreadsTests.cs:{{AccountBalance}}
                                                                                     1. withdraw(60)
                                                                                        → true
                   → true
            """,
            Failure(pinned, "First"));
    }

    [Fact]
    public void A_step_that_throws_is_an_ending_the_steps_one_at_a_time_must_give()
    {
        var account = Steps(() => new Account())
            .Step("withdraw", Integers<long>().AtLeast(1).AtMost(100), (account, amount) =>
            {
                if (!account.Withdraw(amount))
                {
                    throw new InvalidOperationException($"{amount} is too much");
                }
            });
        var pinned = ForAll(account).Threads(2)
            .Example(Thread(Step("withdraw", 60L)), Thread(Step("withdraw", 60L)))
            .Tries(0);
        Assert.Equal(
            $$"""
            no order of the threads' steps, one at a time, gives what they saw
              they saw:       thread 1: withdraw(60)
                              thread 2: withdraw(60)
              one at a time:  withdraw(60), then withdraw(60) → threw InvalidOperationException: 60 is too much
              thread 1's withdraw(60) began before thread 2's withdraw(60) and ended after it

            Threw failed on example 1 of 1
              steps:
                thread 1                                                             thread 2
                1. withdraw(60)
                     paused before it writes Account.Balance at ThreadsTests.cs:{{AccountBalance}}
                                                                                     1. withdraw(60)
            """,
            Failure(pinned, "Threw"));
    }

    [Fact]
    public void A_guarded_counter_passes_and_says_what_it_searched()
    {
        var tally = Steps(() => new GuardedTally()).Step("add", tally => Record(tally.Add()));
        using var @out = new StringWriter();
        using (Printed.To(@out, TextWriter.Null))
        {
            ForAll(tally).Threads(2).Tries(20).Seed(1).Check();
        }
        var told = @out.ToString().ReplaceLineEndings("\n").Split('\n');
        Assert.Matches(@"^passed on 2 threads, 20 runs \(every schedule with up to \d+ preemptions?: [\d,]+\) · no deadlock · each fits an order of its steps, one at a time$", told[0]);
        Assert.StartsWith("  how sure: 0 of 20 runs failed, so under ", told[1], StringComparison.Ordinal);
    }

    [Fact]
    public void A_thread_that_doesn_t_come_back_is_stuck()
    {
        var sleepy = Steps(() => new Account()).Step("nap", _ => new System.Collections.Concurrent.BlockingCollection<int>().TryTake(out var _, 2000));
        using var shorter = Proptastic.Stateful.Schedules.Stuck(TimeSpan.FromMilliseconds(300));
        var pinned = ForAll(sleepy).Threads(1).Example(Thread(Step("nap"))).Tries(0);
        Assert.Equal(
            """
            thread 1 didn't come back to proptastic in 300 ms: it's waiting on something proptastic doesn't schedule (a wait the build step doesn't know, as a blocking collection's, or code it didn't rewrite), or it never ends. It's left running, holding the state, as .NET can't stop a thread

            Stuck failed on example 1 of 1
              steps:
                thread 1
                1. nap()
            """,
            Failure(pinned, "Stuck"));
    }

    [Fact]
    public void A_state_compared_by_its_type_must_end_as_the_threads_left_it()
    {
        var tallied = Steps(() => new Tallied()).Step("add", tallied => tallied.Add());
        var pinned = ForAll(tallied).Threads(2).Example(Thread(Step("add")), Thread(Step("add"))).Tries(0);
        Assert.Equal(
            $$"""
            no order of the threads' steps, one at a time, gives what they saw
              they saw:          thread 1: add()
                                 thread 2: add()
              one at a time:     add(), then add(), and the state ends as Tallied { Count = 2 }
              the threads left:  Tallied { Count = 1 }
              thread 1's add() began before thread 2's add() and ended after it
            
            Left failed on example 1 of 1
              steps:
                thread 1                                                           thread 2
                1. add()
                     paused before it writes Tallied.Count at ThreadsTests.cs:{{TalliedCount}}
                                                                                   1. add()
            """,
            Failure(pinned, "Left"));
    }
}
