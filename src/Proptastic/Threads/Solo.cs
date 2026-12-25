using System;
using System.Collections.Generic;
using Proptastic.Sync;

namespace Proptastic.Stateful;

/// <summary>
/// The points of a thread that takes steps alone, as the first steps and the steps taken again one
/// at a time are: no other thread runs, so a point is nothing, and a wait that only another thread
/// could end throws <see cref="Blocked"/> rather than wait for good, as a timed one runs out.
/// </summary>
internal sealed class Solo : IPoints
{
    private readonly HashSet<long> held = [];

    public void Point(string at)
    {
    }

    public Taken Lock(LockName name) => held.Add(name.Serial) ? Taken.Held : throw new Blocked("waits for " + name.Called);

    public Taken TryLock(LockName name, Waiting waiting) =>
        held.Add(name.Serial) ? Taken.Held
        : waiting == Waiting.Untimed ? throw new Blocked("waits for " + name.Called)
        : Taken.Busy;

    public bool Until(LockName name, string verb, Waiting waiting, Func<bool> attempt) =>
        attempt() || (waiting == Waiting.Untimed ? throw new Blocked("waits for " + name.Called) : false);

    public bool Unlock(LockName name) => held.Remove(name.Serial);

    public Taken Wait(LockName name, bool timed, out bool pulsed)
    {
        if (!timed)
        {
            throw new Blocked("waits on " + name.Called);
        }
        pulsed = false;
        return Taken.Held;
    }

    public void Pulse(LockName name, bool all)
    {
    }

    /// <summary>Takes <paramref name="work"/> here and now, to its end: alone, one order of a thread and another is one after the other.</summary>
    public string Spawn(Func<System.Threading.Tasks.Task> work, Action<Action>? host)
    {
        Awaiting.Run(work);
        return "spawned";
    }

    public void Unswitched(string what)
    {
    }
}
