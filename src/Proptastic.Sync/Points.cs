using System.Threading;

namespace Proptastic.Sync;

/// <summary>
/// What this assembly's types call so that steps on threads can switch inside the code under
/// test: .NET code can't be rewritten without an agent, so the code takes these types in place of
/// .NET's own, and each calls the schedule here before what it does. proptastic's steps on threads
/// set it on each thread of its own that takes a schedule's steps; nothing else does, so off a
/// schedule there are none, and each type does the plain thing for the cost of one look at a
/// thread-static.
/// </summary>
internal interface IPoints
{
    /// <summary>A point before what <paramref name="at"/> says, <c>reaches Account.cs:12</c>, which a preemption there names, <c>paused before it reaches Account.cs:12</c>.</summary>
    void Point(string at);

    /// <summary>Takes <paramref name="name"/>, a point first, waiting while another thread holds it.</summary>
    Taken Lock(LockName name);

    /// <summary>Tries to take <paramref name="name"/>, a point first, and while another thread holds it, waits as <paramref name="waiting"/> says, as <see cref="Until"/> does: a timed <c>TryEnter</c> tries until no thread can go on.</summary>
    Taken TryLock(LockName name, Waiting waiting);

    /// <summary>
    /// Tries <paramref name="attempt"/>, a point first that <paramref name="verb"/> and
    /// <paramref name="name"/> name, <c>takes Bank.gate</c>, until it's done, as the schedule can
    /// only try again what a semaphore's count or an event says: between tries, waits for another
    /// thread to move, which may let it. Whether it was done, as, <see cref="Waiting.Timed"/>, the
    /// time ran out first once no thread could go on, or, <see cref="Waiting.Once"/>, it was tried
    /// once.
    /// </summary>
    bool Until(LockName name, string verb, Waiting waiting, System.Func<bool> attempt);

    /// <summary>Lets <paramref name="name"/> go, so a thread waiting for it can go on: whether this thread held it on the schedule.</summary>
    bool Unlock(LockName name);

    /// <summary>
    /// Lets <paramref name="name"/>, which this thread holds, go, and waits on it until another
    /// thread pulses it, or, <paramref name="timed"/>, until no thread can go on; then takes it
    /// again: how that went, and whether it was pulsed, as a timed wait whose time ran out wasn't.
    /// </summary>
    Taken Wait(LockName name, bool timed, out bool pulsed);

    /// <summary>Wakes the thread waiting on <paramref name="name"/> longest, or, <paramref name="all"/>, each.</summary>
    void Pulse(LockName name, bool all);

    /// <summary>
    /// Starts <paramref name="work"/> as a thread of the schedule's own, which it picks among the
    /// others from the next point on: on a thread of proptastic's, or, where there's a
    /// <paramref name="host"/>, on the thread it starts with what it's given. Its name, <c>spawned 1</c>.
    /// </summary>
    string Spawn(System.Func<System.Threading.Tasks.Task> work, System.Action<System.Action>? host);

    /// <summary>What <paramref name="what"/> says ran outside the schedule, <c>Parallel.ForAsync at Bank.cs:12</c>, which the next pass says once.</summary>
    void Unswitched(string what);
}

/// <summary>Where the code under test finds the points of the schedule its thread takes steps on.</summary>
internal static class Scheduling
{
    /// <summary>The points of the schedule the calling thread takes steps on: none off one.</summary>
    [System.ThreadStatic]
    private static IPoints? current;

    internal static IPoints? Current
    {
        get => current;
        set => current = value;
    }
}

/// <summary>
/// Where a step that awaits goes on after each await, as proptastic takes one: an await inside it
/// stays there, though the code says <c>ConfigureAwait(false)</c>, so the rest of the step is still
/// its own, what it records and the points it reaches.
/// </summary>
internal abstract class StepContext : SynchronizationContext
{
}

/// <summary>A wait on a schedule that's over, which can't end: the step it's in is let go, unfinished, as the schedule's failure is said already.</summary>
internal sealed class Abandoned : System.Exception
{
}

/// <summary>How long a wait on a schedule waits, where no time passes.</summary>
internal enum Waiting
{
    /// <summary>Not at all: a timeout of zero, one try.</summary>
    Once,

    /// <summary>Until no thread can go on, when its time runs out.</summary>
    Timed,

    /// <summary>For good: when no thread can go on, it's a deadlock.</summary>
    Untimed,
}

/// <summary>
/// A wait with no other thread to end it, as a step taken alone meets one: <c>waits for
/// Handover.none</c>. The step it's in throws it, so an order of the steps that has it wait so is one
/// that doesn't fit, rather than one that hangs.
/// </summary>
internal sealed class Blocked(string message) : System.Exception(message)
{
}

/// <summary>How a lock asked of a schedule went.</summary>
internal enum Taken
{
    /// <summary>The schedule gave it: the caller takes its own lock too.</summary>
    Held,

    /// <summary>Another thread holds it.</summary>
    Busy,

    /// <summary>The schedule is over: the thread finishes its step without the lock, which a thread left waiting may hold.</summary>
    Over,
}

/// <summary>A lock as a schedule knows it: a serial no other lock in the process has, and what it's called.</summary>
internal sealed class LockName
{
    private static long serials;

    /// <summary>A lock called <paramref name="called"/>: <c>"account"</c>, quoted, for one given a name, or <c>Lock made at Account.cs:9</c>.</summary>
    internal LockName(string called)
    {
        Serial = Interlocked.Increment(ref serials);
        Called = called;
    }

    internal long Serial { get; }

    /// <summary>What a failure calls it.</summary>
    internal string Called { get; }
}
