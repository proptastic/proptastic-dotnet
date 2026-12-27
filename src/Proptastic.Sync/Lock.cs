using System.IO;
using System.Runtime.CompilerServices;

namespace Proptastic.Sync;

/// <summary>
/// .NET's <see cref="System.Threading.Lock"/>, which steps on threads see: <c>EnterScope</c>,
/// <c>Enter</c>, <c>TryEnter</c> and <c>Exit</c> read and work as its, and anywhere but on a
/// schedule it's that lock. On a schedule, taking it is a point where another thread may go on, a
/// thread asking for it while another holds it waits while another runs, and a deadlock among such
/// locks is found and named. It isn't reentrant on a schedule: taking it again on the thread that
/// holds it is a deadlock there. A failure names it by where it was made, <c>Lock made at
/// Account.cs:9</c>, or by the name <c>Properties.Lock("account")</c> gave it.
/// </summary>
/// <remarks>
/// C#'s <c>lock</c> statement takes a <see cref="System.Threading.Lock"/> by its scope, but any
/// other object by <see cref="System.Threading.Monitor"/>, which a schedule doesn't see: take this
/// one with <c>using (account.EnterScope()) { … }</c>.
/// </remarks>
public sealed class Lock
{
    private readonly ThreadingLock real = new();

    /// <summary>A lock named by where it's made, <c>Lock made at Account.cs:9</c>: <paramref name="file"/> and <paramref name="line"/> are the caller's.</summary>
    public Lock([CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        : this(new LockName($"Lock made at {Path.GetFileName(file.Replace('\\', '/'))}:{line}"))
    {
    }

    internal Lock(LockName name) => Name = name;

    internal LockName Name { get; }

    /// <summary>Whether the calling thread holds it.</summary>
    public bool IsHeldByCurrentThread => real.IsHeldByCurrentThread;

    /// <summary>Takes it, waiting while another thread holds it. On a schedule, a point first, and the wait is the schedule's.</summary>
    public void Enter()
    {
        if (Scheduling.Current is not { } points || points.Lock(Name) == Taken.Held)
        {
            real.Enter();
        }
    }

    /// <summary>Takes it if no thread holds it, without waiting: whether it did. On a schedule, a point first.</summary>
    public bool TryEnter() => Scheduling.Current is { } scheduling ? Tried(scheduling, Waiting.Once) : real.TryEnter();

    /// <summary>A timed try, as <c>Monitor.TryEnter</c> on it held as an object asks: on a schedule, it tries until no thread can go on.</summary>
    internal bool TryEnter(int millisecondsTimeout) =>
        Scheduling.Current is { } scheduling ? Tried(scheduling, Points.For(millisecondsTimeout)) : real.TryEnter(millisecondsTimeout);

    /// <summary>A timed try, as <c>Monitor.TryEnter</c> on it held as an object asks.</summary>
    internal bool TryEnter(System.TimeSpan timeout) =>
        Scheduling.Current is { } scheduling ? Tried(scheduling, Points.For(timeout)) : real.TryEnter(timeout);

    private bool Tried(IPoints scheduling, Waiting waiting) =>
        (waiting == Waiting.Untimed ? scheduling.Lock(Name) : scheduling.TryLock(Name, waiting)) switch
        {
            Taken.Held => real.TryEnter(),
            Taken.Busy => false,
            _ => true,
        };

    /// <summary>Lets it go.</summary>
    public void Exit()
    {
        // On a schedule that's over, a thread finishing its step went on without its own lock.
        if (Scheduling.Current is not { } points || points.Unlock(Name))
        {
            real.Exit();
        }
    }

    /// <summary>Takes it until the scope is disposed: <c>using (account.EnterScope()) { … }</c>.</summary>
    public Scope EnterScope()
    {
        Enter();
        return new Scope(this);
    }

    /// <summary>A lock held until disposed.</summary>
    public readonly ref struct Scope
    {
        private readonly Lock held;

        internal Scope(Lock held) => this.held = held;

        /// <summary>Lets the lock go.</summary>
        public void Dispose() => held.Exit();
    }
}

/// <summary>Points where steps on threads may switch, beside a lock's own.</summary>
public static class Switch
{
    /// <summary>
    /// A point where, on a schedule, another thread may go on: between a read and the write after
    /// it, say. Anywhere else it does nothing. A preemption there is named by where it's called,
    /// <c>paused before it reaches Account.cs:12</c>.
    /// </summary>
    public static void Here([CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        Scheduling.Current?.Point($"reaches {Path.GetFileName(file.Replace('\\', '/'))}:{line}");
}
