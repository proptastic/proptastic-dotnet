using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Proptastic.Stateful;
using Proptastic.Sync;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Threads;

/// <summary>A counter written the plain way: no type of proptastic's, only what .NET has.</summary>
public sealed class PlainCounter
{
    private readonly object gate = new();
    private int count;

    /// <summary>Reads, then writes, each whole, with nothing holding the two together.</summary>
    public int Torn()
    {
        var read = Volatile.Read(ref count);
        Volatile.Write(ref count, read + 1); // the plain torn write
        return read + 1;
    }

    /// <summary>Reads and writes under <c>lock</c>.</summary>
    public int Guarded()
    {
        lock (gate)
        {
            var read = Volatile.Read(ref count);
            Volatile.Write(ref count, read + 1);
            return read + 1;
        }
    }

    /// <summary>Adds one whole.</summary>
    public int Whole() => Interlocked.Increment(ref count);
}

/// <summary>Two cities' accounts guarded the plain way, each transfer taking one city's, then the other's.</summary>
public sealed class PlainCities
{
    private readonly object london = new();
    private readonly System.Threading.Lock newYork = new();

    public void Westward()
    {
        lock (london)
        {
            lock (newYork)
            {
            }
        }
    }

    public void Eastward()
    {
        lock (newYork)
        {
            lock (london)
            {
            }
        }
    }
}

/// <summary>A one-slot box: a take waits, by <c>Monitor.Wait</c>, until a put pulses it.</summary>
public sealed class Box
{
    private readonly object gate = new();
    private readonly Queue<int> held = [];

    public void Put(int value)
    {
        lock (gate)
        {
            held.Enqueue(value);
            Monitor.Pulse(gate);
        }
    }

    public int Take()
    {
        lock (gate)
        {
            while (held.Count == 0)
            {
                Monitor.Wait(gate);
            }
            return held.Dequeue();
        }
    }

    /// <summary>A take that gives up once no thread can put: -1.</summary>
    public int TakeSoon()
    {
        lock (gate)
        {
            return held.Count > 0 || Monitor.Wait(gate, 1) ? held.Dequeue() : -1;
        }
    }
}

/// <summary>
/// Plain code, rewritten by proptastic's build step as this assembly is: its <c>lock</c>s,
/// <c>Monitor</c>, <c>System.Threading.Lock</c>, <c>Interlocked</c>, <c>Volatile</c> and
/// <c>ConfigureAwait</c> are points steps on threads see, and what runs outside the schedule is
/// said.
/// </summary>
public sealed class RewrittenTests
{
    private static readonly int TornWrite = Array.FindIndex(
        System.IO.File.ReadAllLines(Here()), line => line.Contains("// the plain torn write", StringComparison.Ordinal)) + 1;

    private static string Here([System.Runtime.CompilerServices.CallerFilePath] string file = "") => file;

    [Fact]
    public void This_assembly_is_rewritten() =>
        Assert.True(typeof(RewrittenTests).Assembly.IsDefined(typeof(SwitchPointsAttribute)));

    [Fact]
    public void A_read_then_a_write_in_plain_code_is_a_race_named_where_it_paused() =>
        Assert.Contains(
            $"paused before it writes at RewrittenTests.cs:{TornWrite}",
            ThreadsTests.Failure(ForAll(Steps(() => new PlainCounter()).Step("hit", counter => Record(counter.Torn()))).Threads(2), "PlainTorn"),
            StringComparison.Ordinal);

    [Fact]
    public void A_plain_field_read_then_written_in_the_code_under_test_is_a_race_named_where_it_paused() =>
        Assert.Matches(
            @"paused before it writes Ledger\.count at Ledger\.cs:\d+",
            ThreadsTests.Failure(
                ForAll(Steps(() => new SwitchedSample.Ledger()).Step("bump", ledger => Record(ledger.Bump())))
                    .Threads(2)
                    .Example(Thread(Step("bump")), Thread(Step("bump")))
                    .Tries(0),
                "PlainField"));

    [Fact]
    public void A_plain_lock_and_interlocked_hold_on_every_schedule()
    {
        ForAll(Steps(() => new PlainCounter()).Step("hit", counter => Record(counter.Guarded()))).Threads(2).Tries(20).Check();
        ForAll(Steps(() => new PlainCounter()).Step("hit", counter => Record(counter.Whole()))).Threads(2).Tries(20).Check();
    }

    [Fact]
    public void Plain_locks_taken_in_opposite_orders_deadlock_named_by_their_fields() =>
        Assert.StartsWith(
            "deadlock: thread 1 holds monitor of PlainCities.london, waits for PlainCities.newYork; "
            + "thread 2 holds PlainCities.newYork, waits for monitor of PlainCities.london",
            ThreadsTests.Failure(
                ForAll(Steps(() => new PlainCities()).Step("west", cities => cities.Westward()).Step("east", cities => cities.Eastward()))
                    .Threads(2)
                    .Example(Thread(Step("west")), Thread(Step("east"))),
                "PlainDeadlock"),
            StringComparison.Ordinal);

    [Fact]
    public void A_wait_goes_on_once_another_thread_pulses() =>
        ForAll(Steps(() => new Box()).Step("put", box => box.Put(1)).Step("take", box => Record(box.Take())))
            .Threads(2)
            .Example(Thread(Step("take")), Thread(Step("put")))
            .Tries(0)
            .Check();

    [Fact]
    public void A_wait_no_thread_pulses_is_a_deadlock()
    {
        Assert.StartsWith(
            "deadlock: thread 1 holds nothing, waits on monitor of Box.gate",
            ThreadsTests.Failure(ForAll(Steps(() => new Box()).Step("take", box => Record(box.Take()))).Threads(1).Example(Thread(Step("take"))).Tries(0), "Waits"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void A_timed_wait_no_thread_pulses_runs_out() =>
        ForAll(Steps(() => new Box()).Step("take", box => Assert.Equal(-1, box.TakeSoon())))
            .Threads(2)
            .Example(Thread(Step("take")), Thread(Step("take")))
            .Tries(0)
            .Check();

    [Fact]
    public void An_await_past_configure_await_false_stays_on_the_schedule() =>
        Assert.Contains(
            "waits for what it awaits",
            ThreadsTests.Failure(
                ForAll(Steps(() => new Store()).StepAsync("add", async store =>
                {
                    var read = store.Count;
                    await Task.Yield();
                    await Task.Delay(1).ConfigureAwait(false);
                    store.Count = read + 1;
                    Record(store.Count);
                })).Threads(2).Example(Thread(Step("add")), Thread(Step("add"))).Tries(0),
                "Configured"),
            StringComparison.Ordinal);

    [Fact]
    public void What_runs_outside_the_schedule_a_pass_says()
    {
        var steps = Steps(() => new PlainCounter()).Step("hit", counter => Parallel.For(0, 1, (_, _) => counter.Whole()));
        var run = new Threaded<PlainCounter>([], [[StatefulProperty<PlainCounter>.Pinning(steps, [Step("hit")]).Steps![0]]]);
        var searched = new Searched(1, []);
        OnThreads.Play(steps, run, searched);
        searched.Counted();
        Assert.EndsWith(" · outside the schedules: Parallel.For at RewrittenTests.cs:" + Line("Parallel.For(0, 1, (_, _)"), searched.Claim(), StringComparison.Ordinal);
    }

    [Fact]
    public void Steps_on_threads_refuse_tests_the_build_step_didnt_rewrite_unless_it_was_told_not_to()
    {
        var plain = typeof(Assert).Assembly;
        Assert.Equal(
            "proptastic: steps on threads switch inside plain code as proptastic's build step rewrites it, and xunit.v3.assert "
            + "wasn't rewritten: run the tests from a build, with dotnet test, not published or trimmed; or set "
            + "<ProptasticRewrite>false</ProptasticRewrite> to switch only at Proptastic.Sync's locks and atomics",
            Rewriting.Refusal(plain));
        Assert.Null(Rewriting.Refusal(typeof(RewrittenTests).Assembly));
    }

    private static int Line(string marker) =>
        Array.FindIndex(System.IO.File.ReadAllLines(Here()), line => line.Contains(marker, StringComparison.Ordinal)
            && !line.Contains("Line(", StringComparison.Ordinal)) + 1;
}
