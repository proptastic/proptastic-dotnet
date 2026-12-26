using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Proptastic.Sync;

namespace Proptastic.Stateful;

/// <summary>How long a thread of steps may go without reaching a point before it's stuck, and what a failure says of one.</summary>
internal static class Schedules
{
    private static readonly AsyncLocal<TimeSpan?> Shorter = new();

    /// <summary>10 seconds (decision 39), or shorter in proptastic's own tests of a stuck one.</summary>
    internal static TimeSpan StuckAfter => Shorter.Value ?? TimeSpan.FromSeconds(10);

    /// <summary>Thread waits shortened to <paramref name="wait"/> in what follows, until disposed.</summary>
    internal static IDisposable Stuck(TimeSpan wait)
    {
        var outer = Shorter.Value;
        Shorter.Value = wait;
        return new Restore(() => Shorter.Value = outer);
    }

    /// <summary><paramref name="thread"/>, <c>thread 1</c>, which didn't come back to a point in <paramref name="wait"/>, said so.</summary>
    internal static string StuckMessage(string thread, TimeSpan wait) =>
        $"{thread} didn't come back to proptastic in {Shown(wait)}: it's waiting on something proptastic doesn't schedule "
        + "(a wait the build step doesn't know, as a blocking collection's, or code it didn't rewrite), or it never ends. "
        + "It's left running, holding the state, as .NET can't stop a thread";

    /// <summary><c>10 seconds</c>, or <c>300 ms</c> short of a whole second.</summary>
    internal static string Shown(TimeSpan wait) =>
        wait.Ticks % TimeSpan.TicksPerSecond == 0
            ? $"{(long)wait.TotalSeconds} seconds"
            : ((long)wait.TotalMilliseconds).ToString(CultureInfo.InvariantCulture) + " ms";

    private sealed class Restore(Action restore) : IDisposable
    {
        public void Dispose() => restore();
    }
}

/// <summary>
/// One schedule as its threads share it: its <see cref="Control"/>, under the lock each thread
/// waits on for its turn. The threads pass a baton: only the one whose turn it is runs, the
/// others waiting at a point proptastic sees.
/// </summary>
internal sealed class Shared(Control control, Hands hands)
{
    /// <summary>The threads its spawned threads run on.</summary>
    internal Hands Hands => hands;

    private readonly object turn = new();

    /// <summary>Changes or reads the schedule under its lock, waking every thread waiting on it after.</summary>
    internal T Locked<T>(Func<Control, T> body)
    {
        lock (turn)
        {
            try
            {
                return body(control);
            }
            finally
            {
                Monitor.PulseAll(turn);
            }
        }
    }

    internal void Locked(Action<Control> body) => Locked(held =>
    {
        body(held);
        return 0;
    });

    /// <summary>Picks the thread to go on, from <paramref name="me"/>, then waits until it's its turn: whether it is, as it isn't once the schedule is over.</summary>
    internal bool Decide(int me)
    {
        Locked(held => held.Decide(me));
        return Turned(me);
    }

    /// <summary>Waits until it's <paramref name="me"/>'s turn: whether it is, as it isn't once the schedule is over.</summary>
    internal bool Turned(int me)
    {
        lock (turn)
        {
            while (control.Running != me && !control.Over)
            {
                Monitor.Wait(turn);
            }
            return !control.Over;
        }
    }

    /// <summary>
    /// Waits, in the middle of <paramref name="me"/>'s step, until it's its turn: whether the
    /// schedule is still on. Once it's over, the turn comes round to finish the step, unless the
    /// threads are left, when it waits for good.
    /// </summary>
    internal bool Within(int me)
    {
        lock (turn)
        {
            while (control.Running != me || control.Left)
            {
                Monitor.Wait(turn);
            }
            return !control.Over;
        }
    }

    /// <summary>
    /// Waits for the schedule to end and its threads to finish their steps, in tenths of
    /// <paramref name="wait"/>: ten in a row with no thread reaching a point is a thread stuck,
    /// which ends the schedule, or, once it's over, leaves the threads still in a step.
    /// </summary>
    internal void Awaited(TimeSpan wait)
    {
        lock (turn)
        {
            var (moves, tenths) = (control.Moves, 0);
            while (!control.Finished)
            {
                var woken = Monitor.Wait(turn, wait / 10);
                (moves, tenths) = control.Moves > moves ? (control.Moves, 0) : (moves, tenths + (woken ? 0 : 1));
                if (tenths == 10)
                {
                    control.Leave(wait);
                    Monitor.PulseAll(turn);
                }
            }
        }
    }
}

/// <summary>A thread taking one schedule's steps: the schedule, and which thread it is, from 0. It's the points <c>Proptastic.Sync</c>'s types call on that thread.</summary>
internal sealed class Worker(Shared shared, int thread) : IPoints
{
    /// <summary>What a step that awaits waits for when nothing it awaits is done: <c>waits for what it awaits</c>.</summary>
    private static readonly LockName WhatItAwaits = new("what it awaits");

    /// <summary>What a thread's column says where it went no further than an await, and another thread ran.</summary>
    internal const string AtAnAwait = "paused at an await";

    /// <summary>Its steps, in order, a point before each but the first, once it's its turn; then it's done. It stops at a point once the schedule is over.</summary>
    internal void TakeAll(IReadOnlyList<Func<Took>> jobs)
    {
        Scheduling.Current = this;
        try
        {
            TakeEach(jobs);
        }
        finally
        {
            Scheduling.Current = null;
        }
    }

    /// <summary>Its steps, once it's its turn, a point before each but the first; then it's done, unless the schedule ended first.</summary>
    private void TakeEach(IReadOnlyList<Func<Took>> jobs)
    {
        if (!shared.Turned(thread))
        {
            return;
        }
        for (var index = 0; index < jobs.Count; index++)
        {
            if ((index > 0 && !shared.Decide(thread)) || !Take(index + 1, jobs[index]))
            {
                return;
            }
        }
        shared.Locked(control =>
        {
            control.Done[thread] = true;
            control.Decide(null);
        });
    }

    /// <summary>Its <paramref name="number"/>th step, timed on the schedule's clock: whether the schedule goes on.</summary>
    private bool Take(int number, Func<Took> job)
    {
        var start = shared.Locked(control =>
        {
            control.InStep[thread] = true;
            return control.Started(thread, number);
        });
        var took = job();
        return shared.Locked(control =>
        {
            control.InStep[thread] = false;
            return control.StepEnded(new Call(thread, number, start, took));
        });
    }

    public void Point(string at) => Paused("paused before it " + at);

    public string Spawn(Func<Task> work, Action<Action>? host)
    {
        var (spawned, name, hand) = shared.Locked(control =>
        {
            var hand = host is null ? shared.Hands.Taken(1)[0] : null;
            var spawned = control.Spawn(thread, hand);
            return (spawned, control.Name(spawned), hand);
        });
        var worker = new Worker(shared, spawned);
        Action run = () => worker.Spawned(work);
        if (hand is null)
        {
            // a hand is taken only where there's no host, so with none taken there's a host
            host!(run);
        }
        else
        {
            hand.Give(run);
        }
        return name;
    }

    /// <summary>
    /// Runs <paramref name="work"/>, a spawned thread's, once it's its turn, its awaits going on
    /// here: then it's done. Work let go as the schedule ends goes no further; what it throws
    /// otherwise fails the schedule, as no task holds it.
    /// </summary>
    private void Spawned(Func<Task> work)
    {
        Scheduling.Current = this;
        try
        {
            shared.Within(thread);
            Awaiting.Run(work);
            shared.Locked(control => control.SpawnEnded(thread));
        }
        catch (Abandoned)
        {
            shared.Locked(control => control.SpawnEnded(thread));
        }
        // What the spawned code threw is the schedule's failure, whatever it is.
#pragma warning disable CA1031
        catch (Exception thrown)
#pragma warning restore CA1031
        {
            shared.Locked(control => control.SpawnFailed(thread, thrown));
        }
        finally
        {
            Scheduling.Current = null;
        }
    }

    /// <summary>A point as a step that awaits goes on after an await, which a preemption there names, <c>paused at an await</c>.</summary>
    internal void Resumes() => Paused(AtAnAwait);

    /// <summary>A point, which a preemption there names <paramref name="detail"/>.</summary>
    private void Paused(string detail)
    {
        shared.Locked(control =>
        {
            if (control.Over)
            {
                control.HandOn(thread);
                return;
            }
            control.PausedAt = detail;
            control.Decide(thread);
        });
        shared.Within(thread);
    }

    public Taken Lock(LockName name)
    {
        Point(shared.Locked(control => "takes " + control.Locks.Named(name)));
        while (true)
        {
            if (shared.Locked(control => control.Take(name, thread)) is { } taken)
            {
                return taken;
            }
            shared.Within(thread);
        }
    }

    public Taken TryLock(LockName name, Waiting waiting)
    {
        var taken = Taken.Busy;
        Until(name, "tries to take", waiting, () => (taken = shared.Locked(control => control.TryTake(name, thread))) != Taken.Busy);
        return taken;
    }

    public bool Until(LockName name, string verb, Waiting waiting, Func<bool> attempt)
    {
        Point(shared.Locked(control => verb + " " + control.Locks.Named(name)));
        if (waiting == Waiting.Once)
        {
            return attempt();
        }
        // Once the schedule is over, nothing it schedules will let it: a wait that went on would wait for good.
        return Retried(name, waiting == Waiting.Timed, attempt) ?? throw new Abandoned();
    }

    /// <summary>
    /// Whether a step that awaits has what it awaits, <paramref name="ready"/>, before no thread
    /// can go on: in the meantime the others run. False once the schedule is over, or no thread
    /// could go on, when the step waits for it for real, as for a timer or a socket.
    /// </summary>
    internal bool Awaits(Func<bool> ready) => !shared.Locked(control => control.Over) && Retried(WhatItAwaits, true, ready) == true;

    /// <summary>
    /// Tries <paramref name="attempt"/> until it's done, waiting between tries for another thread to
    /// move: whether it was done, or, <paramref name="timed"/>, the time ran out first. Null once the
    /// schedule is over.
    /// </summary>
    private bool? Retried(LockName name, bool timed, Func<bool> attempt)
    {
        var again = false;
        while (!attempt())
        {
            shared.Locked(control => control.TryAgain(name, thread, timed, again));
            if (!shared.Within(thread))
            {
                return null;
            }
            if (shared.Locked(control => control.RanOut[thread]))
            {
                return false;
            }
            again = true;
        }
        shared.Locked(control => control.Tries[thread] = null);
        return true;
    }

    public bool Unlock(LockName name) => shared.Locked(control => control.LetGo(name, thread));

    public Taken Wait(LockName name, bool timed, out bool pulsed)
    {
        shared.Locked(control => control.WaitOn(name, thread, timed));
        // Once the schedule is over, nothing will pulse it: a wait that went on would wait again.
        if (!shared.Within(thread))
        {
            throw new Abandoned();
        }
        pulsed = shared.Locked(control => !control.RanOut[thread]);
        return Lock(name);
    }

    public void Pulse(LockName name, bool all) => shared.Locked(control => control.Pulse(name, all));

    public void Unswitched(string what) => shared.Locked(control => control.Unswitched(what));
}

/// <summary>
/// A thread of proptastic's own that steps on threads run on, kept for the next schedule once one
/// is over, as starting a thread for each of up to 1,000 schedules a try would be slow.
/// </summary>
internal sealed class Hand
{
    private readonly Queue<Action> queued = new();
    private bool retired;

    internal Hand()
    {
        Thread = new Thread(Serve) { IsBackground = true, Name = "proptastic" };
        Thread.Start();
    }

    internal Thread Thread { get; }

    /// <summary>Runs <paramref name="work"/> on this thread once what it was given before has run.</summary>
    internal void Give(Action work)
    {
        lock (queued)
        {
            queued.Enqueue(work);
            Monitor.PulseAll(queued);
        }
    }

    /// <summary>Ends its thread once it has run what it was given.</summary>
    internal void Retire()
    {
        lock (queued)
        {
            retired = true;
            Monitor.PulseAll(queued);
        }
    }

    private void Serve()
    {
        while (Next() is { } work)
        {
            work();
        }
    }

    private Action? Next()
    {
        lock (queued)
        {
            while (queued.Count == 0 && !retired)
            {
                Monitor.Wait(queued);
            }
            return queued.Count == 0 ? null : queued.Dequeue();
        }
    }
}

/// <summary>The threads no schedule is using.</summary>
/// <param name="most">The most idle threads it keeps: those past it end, so a burst of checks at once leaves no crowd of threads behind.</param>
internal sealed class Hands(int most)
{
    /// <summary>The pool every property's schedules take their threads from: it keeps twice the machine's cores.</summary>
    internal static readonly Hands Shared = new(2 * Environment.ProcessorCount);

    private readonly List<Hand> idle = [];

    /// <summary>How many threads it holds.</summary>
    internal int Count
    {
        get
        {
            lock (idle)
            {
                return idle.Count;
            }
        }
    }

    /// <summary><paramref name="count"/> threads for a schedule: idle ones, then new ones.</summary>
    internal List<Hand> Taken(int count)
    {
        List<Hand> kept;
        lock (idle)
        {
            kept = idle.TakeLast(count).ToList();
            idle.RemoveRange(idle.Count - kept.Count, kept.Count);
        }
        return [.. kept, .. Enumerable.Range(0, count - kept.Count).Select(_ => new Hand())];
    }

    /// <summary>The threads of a schedule that's over, kept for the next, but those <paramref name="left"/>: a thread that doesn't come back can't be stopped, so it's left running.</summary>
    internal void Kept(IReadOnlyList<Hand?> hands, ISet<int> left)
    {
        List<Hand> spare;
        lock (idle)
        {
            idle.AddRange(hands.Where((hand, index) => !left.Contains(index)).OfType<Hand>());
            spare = idle.Skip(most).ToList();
            idle.RemoveRange(idle.Count - spare.Count, spare.Count);
        }
        foreach (var hand in spare)
        {
            hand.Retire();
        }
    }
}
