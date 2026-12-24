using System.Collections.Generic;
using System.Linq;
using Proptastic.Sync;

namespace Proptastic.Stateful;

/// <summary>
/// The waits on a monitor a schedule knows of, <c>Monitor.Wait</c>'s: a thread that waits lets
/// the monitor go and can't go on until another pulses it, or, for a timed wait, until no thread
/// can go on, when its time runs out, as no time passes on a schedule. And what a schedule's steps
/// ran outside it, which a pass says once.
/// </summary>
internal sealed partial class Control
{
    /// <summary>The monitor each thread waits on for a pulse, if any, and when it began, so a pulse wakes the longest waiting.</summary>
    internal (long Serial, string Name, int Since, bool Timed)?[] Signal { get; } = new (long, string, int, bool)?[threads];

    /// <summary>Which threads' timed waits ran out.</summary>
    internal bool[] RanOut { get; } = new bool[threads];

    /// <summary>What the steps ran outside the schedule, in the order met: <c>Task.Run at Bank.cs:12</c>.</summary>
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
        var waiting = Enumerable.Range(0, Signal.Length)
            .Where(thread => Signal[thread]?.Serial == lockName.Serial)
            .OrderBy(thread => Signal[thread]!.Value.Since)
            .Take(all ? Signal.Length : 1)
            .ToList();
        foreach (var thread in waiting)
        {
            Signal[thread] = null;
        }
    }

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
        var timed = Enumerable.Range(0, Signal.Length)
            .Where(thread => Signal[thread] is { Timed: true })
            .OrderBy(thread => Signal[thread]!.Value.Since)
            .Cast<int?>()
            .FirstOrDefault();
        if (timed is { } thread)
        {
            Signal[thread] = null;
            RanOut[thread] = true;
        }
        return timed;
    }
}
