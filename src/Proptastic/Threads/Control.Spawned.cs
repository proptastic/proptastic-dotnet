using System.Collections.Generic;
using System.Linq;

namespace Proptastic.Stateful;

/// <summary>
/// The threads a schedule's steps start, by <c>Task.Run</c>, the thread pool, a thread of their
/// own or <c>Parallel</c>: each joins the schedule beside the threads that take steps, its column
/// headed <c>spawned 1</c>, and the schedule goes on until it's done too. Once every thread that
/// takes steps is done and no spawned one can go on, the schedule is over, not deadlocked: a spawned
/// thread left waiting is let go where it is, as one a step never waited for.
/// </summary>
internal sealed partial class Control
{
    /// <summary>How many threads take steps; those after them are spawned.</summary>
    internal int Steps { get; } = threads;

    /// <summary>The thread of proptastic's own each spawned thread runs on, by its place after the threads that take steps: none for a <c>Thread</c> the code made.</summary>
    internal List<Hand?> SpawnedHands { get; } = [];

    /// <summary>A thread <paramref name="by"/> spawned, running on <paramref name="hand"/> or one of its own: in the middle of its work, from now on one the schedule picks among. Its place.</summary>
    internal int Spawn(int by, Hand? hand)
    {
        var thread = Done.Count;
        Done.Add(false);
        Waits.Add(null);
        InStep.Add(true);
        Signal.Add(null);
        RanOut.Add(false);
        Tries.Add(null);
        SpawnedHands.Add(hand);
        Events.Add(new Move.Detail(thread, "spawned by " + Name(by)));
        return thread;
    }

    /// <summary><c>thread 1</c>, or past the threads that take steps, one they spawned, <c>spawned 1</c>.</summary>
    internal string Name(int thread) => Interleaving.Header(thread, Steps);

    /// <summary>The spawned <paramref name="thread"/> is done: another thread goes on, or, once the schedule is over, the turn goes to the next thread still in its work.</summary>
    internal void SpawnEnded(int thread)
    {
        InStep[thread] = false;
        Done[thread] = true;
        if (Over)
        {
            HandOn(thread);
            return;
        }
        Decide(null);
    }

    /// <summary>
    /// The spawned <paramref name="thread"/> threw <paramref name="thrown"/> from code no task
    /// holds, as from the thread pool or a thread of its own, which ends a .NET process: the
    /// schedule fails with it.
    /// </summary>
    internal void SpawnFailed(int thread, System.Exception thrown)
    {
        InStep[thread] = false;
        Done[thread] = true;
        if (Over)
        {
            HandOn(thread);
            return;
        }
        End(new Stopped(Stop.SpawnFailed, Name(thread)) { Thread = thread, Thrown = thrown });
    }

    /// <summary>Whether every thread that takes steps is done, so a schedule with no thread to go on is over rather than deadlocked.</summary>
    private bool StepsDone => Done.Take(Steps).All(done => done);
}
