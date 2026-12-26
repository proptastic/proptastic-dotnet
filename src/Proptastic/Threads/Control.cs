using System.Collections.Generic;
using System.Linq;
using Proptastic.Sync;

namespace Proptastic.Stateful;

/// <summary>One step as a thread took it: which thread, which of its steps, from 1, when it started on the schedule's clock, and how it went.</summary>
internal sealed record Call(int Thread, int Number, int Start, Took Took)
{
    /// <summary>When it returned, on the schedule's clock.</summary>
    internal int End { get; init; }

    /// <summary>The thread of a step taken before the threads.</summary>
    internal const int First = -1;
}

/// <summary>How a schedule ended before every thread was done.</summary>
internal enum Stop
{
    /// <summary>No thread could go on, and some weren't done.</summary>
    Deadlock,

    /// <summary>A thread didn't come back to a point.</summary>
    Stuck,

    /// <summary>proptastic's own: the steps ran differently on the same schedule.</summary>
    Error,

    /// <summary>A thread's step failed.</summary>
    Failed,

    /// <summary>A step taken first failed.</summary>
    FirstFailed,

    /// <summary>An invariant broke after a step taken first.</summary>
    FirstBroke,

    /// <summary>A spawned thread's code threw where no task holds what it throws.</summary>
    SpawnFailed,
}

/// <summary>How a schedule stopped: why, and what it says.</summary>
internal sealed record Stopped(Stop Why, string Message = "")
{
    /// <summary>For a step's own failure, which thread, from 0.</summary>
    internal int Thread { get; init; }

    /// <summary>For a step's own failure or a broken invariant, which of the thread's steps, or the first steps, from 1.</summary>
    internal int Number { get; init; }

    /// <summary>For a step's own failure, what it threw.</summary>
    internal System.Exception? Thrown { get; init; }

    /// <summary>For a broken invariant, which, from 0.</summary>
    internal int Invariant { get; init; }
}

/// <summary>One thing a thread did, as its column shows it.</summary>
internal abstract record Move(int Thread)
{
    /// <summary>The thread started its <paramref name="Number"/>th step, from 1.</summary>
    internal sealed record Started(int Thread, int Number) : Move(Thread);

    /// <summary>A detail of the step the thread is in: <c>paused before it takes "London"</c>.</summary>
    internal sealed record Detail(int Thread, string Text) : Move(Thread);

    /// <summary>How the thread's step ended: <c>skipped</c>, <c>threw TooMuch: 60 is too much</c>.</summary>
    internal sealed record Ended(int Thread, string Text) : Move(Thread);

    /// <summary>The thread took a lock, <c>locks</c>, or let it go, <c>unlocks</c>, named as the schedule names it.</summary>
    internal sealed record Held(int Thread, string Verb, string Lock) : Move(Thread);
}

/// <summary>
/// What one schedule knows of the locks its threads take: each lock's name, in the order the
/// schedule met it, and which thread holds it. Two met by one schedule under one name are
/// numbered, <c>"account" #2</c>, so a failure tells them apart.
/// </summary>
internal sealed class Locks
{
    private readonly Dictionary<long, string> names = [];
    private readonly Dictionary<string, int> counts = [];
    private readonly List<(long Serial, string Name)> met = [];
    private readonly Dictionary<long, int> holders = [];

    /// <summary><paramref name="lockName"/>'s name, given it the first time the schedule meets it: numbered when another lock it met has that name.</summary>
    internal string Named(LockName lockName)
    {
        if (names.TryGetValue(lockName.Serial, out var name))
        {
            return name;
        }
        var same = counts.GetValueOrDefault(lockName.Called) + 1;
        counts[lockName.Called] = same;
        name = same == 1 ? lockName.Called : $"{lockName.Called} #{same}";
        met.Add((lockName.Serial, name));
        names[lockName.Serial] = name;
        return name;
    }

    /// <summary>Whether no thread holds the lock <paramref name="serial"/>. A lock isn't reentrant: the thread holding it can't take it again.</summary>
    internal bool Free(long serial) => !holders.ContainsKey(serial);

    internal void Take(long serial, int thread) => holders[serial] = thread;

    internal bool Holds(long serial, int thread) => holders.TryGetValue(serial, out var holder) && holder == thread;

    /// <summary><paramref name="thread"/> lets go of the lock <paramref name="serial"/>: whether it held it.</summary>
    internal bool LetGo(long serial, int thread) => Holds(serial, thread) && holders.Remove(serial);

    /// <summary>The locks <paramref name="thread"/> holds, in the order the schedule met them: <c>"London" and "Paris"</c>, or <c>nothing</c>.</summary>
    internal string HeldBy(int thread)
    {
        var held = met.Where(lockMet => Holds(lockMet.Serial, thread)).Select(lockMet => lockMet.Name).ToList();
        return held.Count == 0 ? "nothing" : string.Join(" and ", held);
    }
}

/// <summary>
/// One schedule's state: which thread runs, which are done or waiting for a lock, what they did,
/// and how it ended. Only the thread holding the schedule's lock reads or changes it, and a point
/// is a pick of which thread goes on, so the same picks are the same run, every time (decision 39).
/// A thread in the middle of a step when the schedule ends another way finishes its step, one at a
/// time, every lock it asks for given at once; only once a thread is stuck are the others left
/// waiting, with it, for good, as .NET can't stop a thread.
/// </summary>
internal sealed partial class Control(int threads, Explorer explorer)
{
    /// <summary>The thread whose turn it is: once the schedule is over, to finish its step.</summary>
    internal int? Running { get; set; }

    internal List<bool> Done { get; } = Each<bool>(threads);

    /// <summary>The lock each thread waits for, if any.</summary>
    internal List<(long Serial, string Name)?> Waits { get; } = Each<(long, string)?>(threads);

    /// <summary>Which threads are in the middle of a step.</summary>
    internal List<bool> InStep { get; } = Each<bool>(threads);

    internal Locks Locks { get; } = new();

    internal List<Move> Events { get; } = [];

    internal List<Call> Calls { get; } = [];

    internal Explorer Explorer => explorer;

    /// <summary>Each thread's per-thread state, one entry for each of <paramref name="count"/> threads.</summary>
    private static List<T> Each<T>(int count) => [.. new T[count]];

    /// <summary>When each step started and returned, in the order things happened.</summary>
    private int clock;

    /// <summary>Every pick made, so a thread that reaches no point for long is seen to be stuck.</summary>
    internal int Moves { get; private set; }

    /// <summary>What a preemption at the running thread's point says under its step, <c>paused before it takes "London"</c> or <c>paused at an await</c>: none before a step.</summary>
    internal string PausedAt { get; set; } = "";

    internal bool Over { get; private set; }

    /// <summary>Whether the threads still in a step are left waiting for good, as one is stuck.</summary>
    internal bool Left { get; private set; }

    internal Stopped? Ended { get; private set; }

    /// <summary>
    /// Picks the thread to go on, <paramref name="from"/> the running one when it could go on too:
    /// a preemption if it's another. With no thread to go on, the schedule is over: a deadlock if
    /// some aren't done.
    /// </summary>
    internal void Decide(int? from, bool changed = true)
    {
        Moves++;
        if (changed)
        {
            Changes++;
        }
        var options = Options(from);
        if (options.Count == 0 && TimedOut() is { } woken)
        {
            options = [woken];
        }
        if (options.Count == 0)
        {
            End(StepsDone ? null : new Stopped(Stop.Deadlock, Deadlock));
            return;
        }
        if (explorer.Choose(options.Count, from is not null) is not { } pick)
        {
            End(new Stopped(Stop.Error, Explorer.Differently));
            return;
        }
        Run(options[pick], from);
    }

    /// <summary>The threads that could go on, neither done nor waiting for a lock: <paramref name="from"/> first, when it's running and could.</summary>
    private List<int> Options(int? from)
    {
        var others = Enumerable.Range(0, Done.Count).Where(thread => thread != from && !Done[thread] && Waits[thread] is null && Signal[thread] is null && !Retrying(thread));
        return [.. from is { } running ? [running] : System.Array.Empty<int>(), .. others];
    }

    /// <summary><c>deadlock: thread 1 holds "London", waits for "NewYork"; thread 2 holds "NewYork", waits for "London"</c>.</summary>
    internal string Deadlock =>
        "deadlock: " + string.Join("; ", Enumerable.Range(0, Waits.Count)
            .Where(thread => Waits[thread] is not null || Signal[thread] is not null || Tries[thread] is not null)
            .Select(thread => $"{Name(thread)} holds {Locks.HeldBy(thread)}, " + WaitsFor(thread)));

    /// <summary>What <paramref name="thread"/> waits for: <c>waits for "London"</c>, <c>waits on monitor of Box.gate</c>.</summary>
    private string WaitsFor(int thread) =>
        Waits[thread] is { } waits ? "waits for " + waits.Name
        : Signal[thread] is { } signal ? "waits on " + signal.Name
        // a thread that waits and isn't waiting for a lock or a signal is trying one
        : "waits for " + Tries[thread]!.Value.Name;

    /// <summary><paramref name="next"/> goes on, saying where <paramref name="from"/>, the thread that was running, paused, if it could have gone on.</summary>
    private void Run(int next, int? from)
    {
        Running = next;
        var paused = PausedAt;
        PausedAt = "";
        if (from is { } running && running != next && paused.Length > 0)
        {
            Events.Add(new Move.Detail(running, paused));
        }
    }

    /// <summary>The clock's time now, which then moves on.</summary>
    internal int Tick() => clock++;

    /// <summary>The threads left for good: the stuck one, and those in a step, waiting for good with it.</summary>
    internal HashSet<int> LeftBehind =>
        Left ? [.. Enumerable.Range(0, InStep.Count).Where(thread => InStep[thread]), .. Running is { } running ? [running] : System.Array.Empty<int>()] : [];

    /// <summary>Whether the schedule is over and its threads are out of their steps, or left.</summary>
    internal bool Finished => Over && (Left || !InStep.Contains(true));

    /// <summary>The schedule is over, <paramref name="why"/> if not every thread finished; said once. The threads in a step finish it one at a time, unless one is stuck.</summary>
    internal void End(Stopped? why)
    {
        if (Over)
        {
            return;
        }
        Ended = why;
        Over = true;
        if (why?.Why == Stop.Stuck)
        {
            Left = true;
        }
        else
        {
            HandOn(Running);
        }
    }

    /// <summary>Once the schedule is over, the turn goes to the next thread still in a step after <paramref name="thread"/>, round to it: none when no thread is.</summary>
    internal void HandOn(int? thread)
    {
        Moves++;
        var count = InStep.Count;
        var start = (thread ?? count - 1) + 1;
        Running = Enumerable.Range(start, count).Select(place => place % count).Where(next => InStep[next]).Cast<int?>().FirstOrDefault();
    }

    /// <summary>No thread came back to a point in <paramref name="wait"/>: the running one is stuck, which ends the schedule unless it was over, and the threads still in a step are left.</summary>
    internal void Leave(System.TimeSpan wait)
    {
        if (Running is { } running)
        {
            End(new Stopped(Stop.Stuck, Schedules.StuckMessage(Name(running), wait)));
        }
        Left = true;
    }

    /// <summary>
    /// The step <paramref name="call"/> says ended, the clock's time now its end: whether the
    /// schedule goes on, as it doesn't after the step's own failure, nor once it's over, when the
    /// turn goes to the next thread still in a step.
    /// </summary>
    internal bool StepEnded(Call call)
    {
        if (Over)
        {
            HandOn(call.Thread);
            return false;
        }
        if (call.Took.Ending == Stateful.Ended.Failed)
        {
            End(new Stopped(Stop.Failed) { Thread = call.Thread, Number = call.Number, Thrown = call.Took.Thrown });
            return false;
        }
        if (call.Took.Shown is { } text)
        {
            Events.Add(new Move.Ended(call.Thread, text));
        }
        Calls.Add(call with { End = Tick() });
        return true;
    }

    /// <summary><paramref name="thread"/> starts its <paramref name="number"/>th step: the clock's time now.</summary>
    internal int Started(int thread, int number)
    {
        Events.Add(new Move.Started(thread, number));
        return Tick();
    }

    /// <summary><paramref name="thread"/> takes <paramref name="lockName"/> if it's free; else it waits for it, and another thread goes on. Null while it waits.</summary>
    internal Taken? Take(LockName lockName, int thread)
    {
        if (Over)
        {
            return Taken.Over;
        }
        var name = Locks.Named(lockName);
        if (!Locks.Free(lockName.Serial))
        {
            Events.Add(new Move.Detail(thread, "waits for " + name));
            Waits[thread] = (lockName.Serial, name);
            Decide(null);
            return null;
        }
        Locks.Take(lockName.Serial, thread);
        Events.Add(new Move.Held(thread, "locks", name));
        return Taken.Held;
    }

    /// <summary><paramref name="thread"/> takes <paramref name="lockName"/> if it's free, and doesn't wait when it isn't.</summary>
    internal Taken TryTake(LockName lockName, int thread)
    {
        if (Over)
        {
            return Taken.Over;
        }
        var name = Locks.Named(lockName);
        if (!Locks.Free(lockName.Serial))
        {
            return Taken.Busy;
        }
        Locks.Take(lockName.Serial, thread);
        Events.Add(new Move.Held(thread, "locks", name));
        return Taken.Held;
    }

    /// <summary><paramref name="thread"/> lets go of <paramref name="lockName"/>, and each thread waiting for it can go on to try again: whether it held it.</summary>
    internal bool LetGo(LockName lockName, int thread)
    {
        if (Over)
        {
            return Locks.Holds(lockName.Serial, thread);
        }
        if (!Locks.LetGo(lockName.Serial, thread))
        {
            return false;
        }
        for (var waiting = 0; waiting < Waits.Count; waiting++)
        {
            if (Waits[waiting]?.Serial == lockName.Serial)
            {
                Waits[waiting] = null;
            }
        }
        Events.Add(new Move.Held(thread, "unlocks", Locks.Named(lockName)));
        return true;
    }
}
