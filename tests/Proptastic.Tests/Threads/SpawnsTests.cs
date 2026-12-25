using System;
using System.Threading;
using System.Threading.Tasks;
using Proptastic.Tests.Isolation;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Threads;

/// <summary>A count the code bumps on threads it starts itself, the plain way.</summary>
public sealed class Spawner : IDisposable
{
    private readonly object gate = new();
    private readonly SemaphoreSlim never = new(0);
    private int count;

    public int Count => Volatile.Read(ref count);

    /// <summary>Bumps it here and on a task at once: a read, then a write, each whole.</summary>
    public int TornByTask()
    {
        var other = Task.Run(Torn);
        Torn();
        other.Wait();
        return Count;
    }

    /// <summary>Bumps it here and on a task at once, whole each time.</summary>
    public int WholeByTask()
    {
        var other = Task.Run(() => Interlocked.Increment(ref count));
        Interlocked.Increment(ref count);
        return other.Result > 0 ? Count : -1;
    }

    /// <summary>Bumps it on a thread of its own and on the pool, waiting for both.</summary>
    public int ByThreadAndPool()
    {
        using var pooled = new CountdownEvent(1);
        var thread = new Thread(() => Interlocked.Increment(ref count));
        thread.Start();
        ThreadPool.QueueUserWorkItem(_ =>
        {
            Interlocked.Increment(ref count);
            pooled.Signal();
        });
        thread.Join();
        pooled.Wait();
        return Count;
    }

    /// <summary>Bumps it in a loop of four, torn.</summary>
    public int TornByLoop()
    {
        Parallel.For(0, 4, _ => Torn());
        return Count;
    }

    /// <summary>Bumps it in a loop of four, whole.</summary>
    public int WholeByLoop()
    {
        Parallel.For(0, 4, _ => Interlocked.Increment(ref count));
        return Count;
    }

    /// <summary>Awaits a task that bumps it.</summary>
    public async Task<int> Awaits()
    {
        await Task.Run(() => Interlocked.Increment(ref count));
        return Count;
    }

    /// <summary>Starts work that waits for good on a semaphore, and doesn't wait for it.</summary>
    public void Forgets() => _ = Task.Run(() => never.Wait());

    /// <summary>Starts pool work that throws.</summary>
    public static void Throws() => ThreadPool.QueueUserWorkItem(_ => throw new InvalidOperationException("from the pool"));

    /// <summary>Holds the gate while it waits for a task that takes it.</summary>
    public void Deadlocks()
    {
        lock (gate)
        {
            Task.Run(() =>
            {
                lock (gate)
                {
                }
            }).Wait();
        }
    }

    public void Dispose() => never.Dispose();

    private void Torn()
    {
        var read = Volatile.Read(ref count);
        Volatile.Write(ref count, read + 1);
    }
}

/// <summary>Threads the code starts, by <c>Task.Run</c>, the pool, a thread of its own or <c>Parallel</c>, each a thread of the schedule's own.</summary>
public sealed class SpawnsTests
{
    [Trait(Needs.Trait, Needs.SwitchPoints)]
    [Fact]
    public void A_race_with_a_task_the_step_started_is_found_in_its_own_column()
    {
        var failure = ThreadsTests.Failure(
            ForAll(Steps(() => new Spawner()).Step("bump", spawner => Record(spawner.TornByTask()))).Threads(1).Example(Thread(Step("bump"))).Tries(0),
            "TornByTask");
        Assert.StartsWith("no order of the threads' steps, one at a time, gives what they saw", failure, StringComparison.Ordinal);
        Assert.Contains("spawned by thread 1", failure, StringComparison.Ordinal);
        Assert.Matches(@"thread 1\s+spawned 1", failure);
    }

    [Trait(Needs.Trait, Needs.SwitchPoints)]
    [Fact]
    public void Work_on_tasks_threads_the_pool_and_loops_holds_on_every_schedule_when_whole()
    {
        ForAll(Steps(() => new Spawner()).Step("bump", spawner => Record(spawner.WholeByTask()))).Threads(1).Example(Thread(Step("bump"), Step("bump"))).Tries(0).Check();
        ForAll(Steps(() => new Spawner()).Step("bump", spawner => Record(spawner.ByThreadAndPool()))).Threads(1).Example(Thread(Step("bump"), Step("bump"))).Tries(0).Check();
        ForAll(Steps(() => new Spawner()).Step("bump", spawner => Record(spawner.WholeByLoop()))).Threads(1).Example(Thread(Step("bump"), Step("bump"))).Tries(0).Check();
        ForAll(Steps(() => new Spawner()).StepAsync("bump", async spawner => Record(await spawner.Awaits()))).Threads(1).Example(Thread(Step("bump"), Step("bump"))).Tries(0).Check();
    }

    [Trait(Needs.Trait, Needs.SwitchPoints)]
    [Fact]
    public void A_race_inside_a_parallel_loop_is_found() =>
        Assert.StartsWith(
            "no order of the threads' steps, one at a time, gives what they saw",
            ThreadsTests.Failure(
                ForAll(Steps(() => new Spawner()).Step("bump", spawner => Record(spawner.TornByLoop()))).Threads(1).Example(Thread(Step("bump"))).Tries(0),
                "TornByLoop"),
            StringComparison.Ordinal);

    [Fact]
    public void Work_no_step_waits_for_is_let_go_once_the_steps_are_done() =>
        ForAll(Steps(() => new Spawner()).Step("forget", spawner => spawner.Forgets())).Threads(2).Example(Thread(Step("forget")), Thread(Step("forget"))).Tries(0).Check();

    [Trait(Needs.Trait, Needs.SwitchPoints)]
    [Fact]
    public void A_throw_from_pool_work_fails_the_schedule_as_it_would_end_the_process() =>
        Assert.StartsWith(
            "from the pool\nspawned 1 threw where no task holds what it throws, which ends a .NET process",
            ThreadsTests.Failure(
                ForAll(Steps(() => new Spawner()).Step("throw", _ => Spawner.Throws())).Threads(1).Example(Thread(Step("throw"))).Tries(0),
                "Throws"),
            StringComparison.Ordinal);

    [Trait(Needs.Trait, Needs.SwitchPoints)]
    [Fact]
    public void A_step_holding_a_lock_a_task_it_waits_for_takes_is_a_deadlock() =>
        Assert.StartsWith(
            "deadlock: thread 1 holds monitor of Spawner.gate, waits for spawned 1; spawned 1 holds nothing, waits for monitor of Spawner.gate",
            ThreadsTests.Failure(
                ForAll(Steps(() => new Spawner()).Step("deadlock", spawner => spawner.Deadlocks())).Threads(1).Example(Thread(Step("deadlock"))).Tries(0),
                "Deadlocks"),
            StringComparison.Ordinal);
}
