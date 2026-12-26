using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Threads;

/// <summary>
/// A counter whose add awaits between its read and its write. Its count is in a box of .NET's,
/// whose field the build step doesn't rewrite, so the await is the one point a schedule sees.
/// </summary>
public sealed class Store
{
    private readonly StrongBox<int> count = new(0);

    public int Count
    {
        get => count.Value;
        set => count.Value = value;
    }

    /// <summary>Adds one, unguarded: two threads can both read the same count.</summary>
    public async Task<int> AddAsync()
    {
        var read = count.Value;
        await Task.Yield();
        count.Value = read + 1;
        return count.Value;
    }

    public override string ToString() => $"Store({Count})";
}

/// <summary>Steps that await: taken to their end before the next, their awaits a point on threads.</summary>
public sealed class AwaitingTests
{
    [Fact]
    public void A_step_that_awaits_goes_on_on_the_thread_that_took_it()
    {
        var steps = Steps(() => new Store())
            .StepAsync("add", async store =>
            {
                var thread = Environment.CurrentManagedThreadId;
                await Task.Yield();
                await Task.Delay(1);
                Assert.Equal(thread, Environment.CurrentManagedThreadId);
                await store.AddAsync();
            })
            .Invariant("one at a time", store => store.Count >= 0);
        ForAll(steps).Tries(20).Check();
    }

    [Fact]
    public void A_step_that_awaits_fails_after_its_await_as_any_step_fails()
    {
        var steps = Steps(() => new Store())
            .StepAsync("add", Integers().AtLeast(1).AtMost(9), async (store, amount) =>
            {
                await Task.Yield();
                Assert.True(amount < 5, $"{amount} is too much");
            });
        var message = Assert.Throws<PropertyFailedException>(() => ForAll(steps).Seed(0x5eed).Check("Awaited")).Message;
        Assert.StartsWith("5 is too much\nstep 1 failed: add(5)\n\n", message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_step_that_throws_before_its_first_await_threw()
    {
        var steps = Steps(() => new Store())
            .StepAsync("add", store => throw new InvalidOperationException("closed"));
        var message = Assert.Throws<PropertyFailedException>(() => ForAll(steps).Seed(0x5eed).Check("Closed")).Message;
        Assert.StartsWith("InvalidOperationException: closed\nstep 1 threw: add()\n\n", message, StringComparison.Ordinal);
    }

    [Fact]
    public void On_threads_a_step_that_awaits_may_be_preempted_at_its_await() =>
        Assert.Equal(
            """
            no order of the threads' steps, one at a time, gives what they saw
              they saw:       thread 1: add() → 1
                              thread 2: add() → 1
              one at a time:  add() → 1, then add() → 2
              thread 1's add() → 1 began before thread 2's add() and ended after it

            Raced failed after 1 try (seed 0x5eed)
              shrunk steps:
                thread 1                  thread 2
                1. add()
                     paused at an await
                                          1. add()
                                             → 1
                   → 1
              pin it:
                .Example(Thread(Step("add")), Thread(Step("add")))
                // typed pins come from [StepBuilder]
            """,
            ThreadsTests.Failure(ForAll(Steps(() => new Store()).StepAsync("add", async store => Record(await store.AddAsync()))).Threads(2), "Raced"));
}

/// <summary>Accounts opened and paid into by methods that return tasks.</summary>
[StepBuilder]
public interface IAccounts
{
    [Handle("account")]
    Task<int> OpenAsync();

    ValueTask PayAsync([Handle("account")] int account, long amount);
}

/// <summary>Accounts whose payment checks the amount only after its await.</summary>
public sealed class Accounts : IAccounts
{
    private readonly System.Collections.Generic.List<long> balances = [];

    public async Task<int> OpenAsync()
    {
        await Task.Yield();
        balances.Add(0);
        return balances.Count - 1;
    }

    public async ValueTask PayAsync(int account, long amount)
    {
        await Task.Yield();
        Assert.True(amount < 50, $"{amount} is too much");
        balances[account] += amount;
    }
}

/// <summary>Steps a step builder writes for methods that return tasks: each awaited, as <c>.StepAsync</c> takes one.</summary>
public sealed class AwaitedBuiltTests
{
    [Fact]
    public void A_step_builder_awaits_a_method_that_returns_a_task_and_keeps_what_it_gives()
    {
        var steps = AccountsSteps.Steps(() => new Accounts()).OpenAsync().PayAsync(Integers<long>().AtLeast(1).AtMost(100));
        var message = Assert.Throws<PropertyFailedException>(() => ForAll(steps).Seed(0x5eed).Check("Overpaid")).Message;
        Assert.StartsWith("50 is too much\nstep 2 failed: PayAsync(account1, 50)\n", message, StringComparison.Ordinal);
        Assert.Contains("1. var account1 = OpenAsync()", message, StringComparison.Ordinal);
        Assert.Contains(".Example(OpenAsync(), PayAsync(Account(1), 50L))", message, StringComparison.Ordinal);
    }
}
