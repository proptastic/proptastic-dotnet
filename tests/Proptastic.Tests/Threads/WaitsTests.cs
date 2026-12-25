using System;
using System.Collections.Concurrent;
using System.Threading;
using Proptastic.Stateful;
using Proptastic.Tests.Isolation;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Threads;

/// <summary>A count guarded the plain way by .NET's waits: a semaphore, a reader-writer lock, an auto-reset event.</summary>
public sealed class Guards : IDisposable
{
    private readonly SemaphoreSlim semaphore = new(1);
    private readonly ReaderWriterLockSlim readers = new();
    private readonly AutoResetEvent turn = new(true);
    private int count;

    public int BySemaphore()
    {
        semaphore.Wait();
        try
        {
            return Bumped();
        }
        finally
        {
            semaphore.Release();
        }
    }

    public int ByWriteLock()
    {
        readers.EnterWriteLock();
        try
        {
            return Bumped();
        }
        finally
        {
            readers.ExitWriteLock();
        }
    }

    public int ByEvent()
    {
        turn.WaitOne();
        try
        {
            return Bumped();
        }
        finally
        {
            turn.Set();
        }
    }

    public void Dispose()
    {
        semaphore.Dispose();
        readers.Dispose();
        turn.Dispose();
    }

    private int Bumped()
    {
        var read = Volatile.Read(ref count);
        Volatile.Write(ref count, read + 1);
        return read + 1;
    }
}

/// <summary>A one-shot hand-over by an event, a countdown of two, and a barrier of two.</summary>
public sealed class Handover : IDisposable
{
    private readonly ManualResetEventSlim ready = new();
    private readonly CountdownEvent both = new(2);
    private readonly Barrier meeting = new(2);
    private readonly SemaphoreSlim none = new(0);
    private int value;

    public void Put()
    {
        Volatile.Write(ref value, 7);
        ready.Set();
    }

    public int Take()
    {
        ready.Wait();
        return Volatile.Read(ref value);
    }

    public void Arrive() => both.Signal();

    public bool AllArrived() => both.Wait(TimeSpan.FromSeconds(30));

    public void Meet() => meeting.SignalAndWait();

    /// <summary>Waits for a semaphore nothing releases.</summary>
    public void Starve() => none.Wait();

    /// <summary>A timed wait for a semaphore nothing releases, which gives up.</summary>
    public bool StarveSoon() => none.Wait(50);

    public void Dispose()
    {
        ready.Dispose();
        both.Dispose();
        meeting.Dispose();
        none.Dispose();
    }
}

/// <summary>A count guarded by a lock taken both by <c>lock</c>, held as an object, and by its scope.</summary>
public sealed class LockedTwoWays
{
    private readonly Proptastic.Sync.Lock own = new();

    // A System.Threading.Lock held as an object, as code that predates the type does: what the
    // test is about, so CS9216 is right to warn and wrong to fail it.
#pragma warning disable CS9216
    private readonly object plain = new System.Threading.Lock();
#pragma warning restore CS9216
    private int count;

    public int ByStatement()
    {
        lock (own)
        {
            return Bumped();
        }
    }

    public int ByScope()
    {
        using (own.EnterScope())
        {
            return Bumped();
        }
    }

    public int ByPlainStatement()
    {
        lock (plain)
        {
            return Bumped();
        }
    }

    public int ByPlainScope()
    {
        using (((System.Threading.Lock)plain).EnterScope())
        {
            return Bumped();
        }
    }

    private int Bumped()
    {
        var read = Volatile.Read(ref count);
        Volatile.Write(ref count, read + 1);
        return read + 1;
    }
}

/// <summary>A lock held across a point, and a timed try for it.</summary>
public sealed class Patient
{
    private readonly object gate = new();
    private int held;

    public void Hold()
    {
        lock (gate)
        {
            Volatile.Write(ref held, 1);
            Volatile.Write(ref held, 0);
        }
    }

    public bool TryFor()
    {
        if (!Monitor.TryEnter(gate, 1000))
        {
            return false;
        }
        Monitor.Exit(gate);
        return true;
    }
}

/// <summary>.NET's waits, rewritten by the build step, as steps on threads see them: each tried again as other threads move, a timed one running out once none can.</summary>
public sealed class WaitsTests
{
    [Fact]
    public void A_semaphore_a_write_lock_and_an_event_each_guard_a_count_on_every_schedule()
    {
        ForAll(Steps(() => new Guards()).Step("hit", guards => Record(guards.BySemaphore()))).Threads(2).Example(Thread(Step("hit"), Step("hit")), Thread(Step("hit"))).Tries(0).Check();
        ForAll(Steps(() => new Guards()).Step("hit", guards => Record(guards.ByWriteLock()))).Threads(2).Example(Thread(Step("hit"), Step("hit")), Thread(Step("hit"))).Tries(0).Check();
        ForAll(Steps(() => new Guards()).Step("hit", guards => Record(guards.ByEvent()))).Threads(2).Example(Thread(Step("hit"), Step("hit")), Thread(Step("hit"))).Tries(0).Check();
    }

    [Trait(Needs.Trait, Needs.SwitchPoints)]
    [Fact]
    public void A_take_waits_for_the_event_a_put_sets() =>
        ForAll(Steps(() => new Handover()).Step("put", handover => handover.Put()).Step("take", handover => Record(handover.Take())))
            .Threads(2)
            .Example(Thread(Step("take")), Thread(Step("put")))
            .Tries(0)
            .Check();

    [Trait(Needs.Trait, Needs.SwitchPoints)]
    [Fact]
    public void A_countdown_and_a_barrier_wait_for_the_other_thread_on_every_schedule()
    {
        var steps = Steps(() => new Handover())
            .Step("arrive", handover =>
            {
                handover.Arrive();
                Assert.True(handover.AllArrived());
            })
            .Step("meet", handover => handover.Meet());
        var both = StatefulProperty<Handover>.Pinning(steps, [Step("arrive"), Step("meet")]).Steps!;
        var run = new Threaded<Handover>([], [both, both]);
        var explorer = new Explorer(2);
        do
        {
            Assert.Null(OnThreads.Schedule(steps, run, explorer, Hands.Shared).Ended);
        }
        while (explorer.Next());
    }

    [Trait(Needs.Trait, Needs.SwitchPoints)]
    [Fact]
    public void A_semaphore_nothing_releases_is_a_deadlock_named_by_its_field() =>
        Assert.StartsWith(
            "deadlock: thread 1 holds nothing, waits for Handover.none",
            ThreadsTests.Failure(
                ForAll(Steps(() => new Handover()).Step("starve", handover => handover.Starve())).Threads(1).Example(Thread(Step("starve"))).Tries(0),
                "Starved"),
            StringComparison.Ordinal);

    [Fact]
    public void A_timed_wait_nothing_releases_runs_out() =>
        ForAll(Steps(() => new Handover()).Step("starve", handover => Assert.False(handover.StarveSoon())))
            .Threads(2)
            .Example(Thread(Step("starve")), Thread(Step("starve")))
            .Tries(0)
            .Check();

    [Trait(Needs.Trait, Needs.SwitchPoints)]
    [Fact]
    public void A_barrier_short_of_a_thread_is_a_deadlock() =>
        Assert.StartsWith(
            "deadlock: thread 1 holds nothing, waits for Handover.meeting",
            ThreadsTests.Failure(
                ForAll(Steps(() => new Handover()).Step("meet", handover => handover.Meet())).Threads(1).Example(Thread(Step("meet"))).Tries(0),
                "Alone"),
            StringComparison.Ordinal);

    [Fact]
    public void A_timed_try_for_a_lock_waits_while_another_thread_can_let_it_go() =>
        ForAll(Steps(() => new Patient()).Step("hold", patient => patient.Hold()).Step("try", patient => Assert.True(patient.TryFor())))
            .Threads(2)
            .Example(Thread(Step("hold")), Thread(Step("try")))
            .Tries(0)
            .Check();

    [Fact]
    public void Lock_on_a_lock_held_as_an_object_takes_the_lock_itself()
    {
        ForAll(Steps(() => new LockedTwoWays()).Step("statement", locked => Record(locked.ByStatement())).Step("scope", locked => Record(locked.ByScope())))
            .Threads(2)
            .Example(Thread(Step("statement")), Thread(Step("scope")))
            .Tries(0)
            .Check();
        ForAll(Steps(() => new LockedTwoWays()).Step("statement", locked => Record(locked.ByPlainStatement())).Step("scope", locked => Record(locked.ByPlainScope())))
            .Threads(2)
            .Example(Thread(Step("statement")), Thread(Step("scope")))
            .Tries(0)
            .Check();
    }

    [Trait(Needs.Trait, Needs.SwitchPoints)]
    [Fact]
    public void A_first_step_that_waits_on_what_no_step_gives_is_a_deadlock() =>
        Assert.StartsWith(
            "deadlock: step 1 of the first steps, starve(), waits for Handover.none, which no step can give, as the first steps run one at a time, before the threads'",
            ThreadsTests.Failure(
                ForAll(Steps(() => new Handover()).Step("starve", handover => handover.Starve()).Step("put", handover => handover.Put()))
                    .Threads(1)
                    .Example(First(Step("starve")), Thread(Step("put")))
                    .Tries(0),
                "FirstStarved"),
            StringComparison.Ordinal);

    [Fact]
    public void A_first_step_that_waits_for_good_fails_stuck_rather_than_hang()
    {
        using var shorter = Proptastic.Stateful.Schedules.Stuck(TimeSpan.FromMilliseconds(300));
        var waits = Steps(() => new BlockingCollection<int>())
            .Step("take", queue => Record(queue.Take()))
            .Step("put", queue => queue.Add(1));
        Assert.StartsWith(
            "step 1 of the first steps didn't come back to proptastic in 300 ms: take(). The first steps run one at a time, before the threads'",
            ThreadsTests.Failure(ForAll(waits).Threads(1).Example(First(Step("take")), Thread(Step("put"))).Tries(0), "FirstWaits"),
            StringComparison.Ordinal);
    }
}
