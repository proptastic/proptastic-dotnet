using System.Collections.Generic;
using System.Linq;
using Proptastic.Sync;

namespace Proptastic.Stateful;

/// <summary>
/// The waits on a monitor a schedule knows of, <c>Monitor.Wait</c>'s: a thread that waits lets
/// the monitor go and can't go on until another pulses it, or, for a timed wait, until no thread
/// can go on, when its time runs out, as no time passes on a schedule. The waits it can only try
/// again, a semaphore's or an event's: a thread that tried and failed can't go on until another
/// thread moves, which may let it. And what a schedule's steps ran outside it, which a pass says
/// once.
/// </summary>
internal sealed partial class Control
{
    /// <summary>The monitor each thread waits on for a pulse, if any, and when it began, so a pulse wakes the longest waiting.</summary>
    internal List<(long Serial, string Name, int Since, bool Timed)?> Signal { get; } = Each<(long, string, int, bool)?>(threads);

    /// <summary>Which threads' timed waits ran out.</summary>
    internal List<bool> RanOut { get; } = Each<bool>(threads);

    /// <summary>What each thread tries again, if any: what it waits for, when it began, whether its wait is timed, and how many changes there were when it last tried.</summary>
    internal List<(string Name, int Since, bool Timed, int TriedAt)?> Tries { get; } = Each<(string, int, bool, int)?>(threads);

    /// <summary>How many times a thread moved, as a thread that tries again waits for another to.</summary>
    internal int Changes { get; private set; }

    /// <summary>What the steps ran outside the schedule, in the order met: <c>Parallel.ForAsync at Bank.cs:12</c>.</summary>
    internal List<string> Outside { get; } = [];

    /// <summary><paramref name="thread"/>, holding <paramref name="lockName"/>, lets it go and waits on it for a pulse; another thread goes on.</summary>
    internal void WaitOn(LockName lockName, int thread, bool timed)
    {
        if (Over)
        {
            return;
        }
        var name = Locks.Named(lockName);
        LetGo(lockName, thread);
        Events.Add(new Move.Detail(thread, "waits on " + name));
        Signal[thread] = (lockName.Serial, name, Tick(), timed);
        RanOut[thread] = false;
        Decide(null);
    }

    /// <summary>Wakes the thread waiting on <paramref name="lockName"/> longest, or, <paramref name="all"/>, each: each then takes it again once it's free.</summary>
    internal void Pulse(LockName lockName, bool all)
    {
        var waiting = Enumerable.Range(0, Signal.Count)
            .Where(thread => Signal[thread]?.Serial == lockName.Serial)
            .OrderBy(thread => Signal[thread]!.Value.Since)
            .Take(all ? Signal.Count : 1)
            .ToList();
        foreach (var thread in waiting)
        {
            Signal[thread] = null;
        }
    }

    /// <summary>
    /// <paramref name="thread"/> tried what <paramref name="lockName"/> names and failed: it waits
    /// for another thread to move, which may let it, or, <paramref name="timed"/>, until no thread
    /// can go on; another goes on. <paramref name="again"/> when it tried since it last waited,
    /// which is no move of its own.
    /// </summary>
    internal void TryAgain(LockName lockName, int thread, bool timed, bool again)
    {
        if (Over)
        {
            HandOn(thread);
            return;
        }
        var name = Locks.Named(lockName);
        if (!again)
        {
            Events.Add(new Move.Detail(thread, "waits for " + name));
        }
        var since = Tries[thread]?.Since ?? Tick();
        Tries[thread] = (name, since, timed, again ? Changes : Changes + 1);
        RanOut[thread] = false;
        Decide(null, !again);
    }

    /// <summary>Whether <paramref name="thread"/> tries again and no thread moved since it last tried.</summary>
    private bool Retrying(int thread) => Tries[thread] is { } tries && tries.TriedAt >= Changes;

    /// <summary><paramref name="what"/> ran outside the schedule: said once.</summary>
    internal void Unswitched(string what)
    {
        if (!Outside.Contains(what))
        {
            Outside.Add(what);
        }
    }

    /// <summary>With no thread to go on, the thread whose timed wait began first: its time runs out. None when no thread waits so.</summary>
    private int? TimedOut()
    {
        var timed = Enumerable.Range(0, Signal.Count)
            .Where(thread => Signal[thread] is { Timed: true } || Tries[thread] is { Timed: true })
            .OrderBy(thread => Signal[thread]?.Since ?? Tries[thread]!.Value.Since)
            .Cast<int?>()
            .FirstOrDefault();
        if (timed is { } thread)
        {
            Signal[thread] = null;
            Tries[thread] = null;
            RanOut[thread] = true;
        }
        return timed;
    }
}
