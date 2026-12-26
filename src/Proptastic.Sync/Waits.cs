using System;
using System.Threading;
using System.Threading.Tasks;

namespace Proptastic.Sync;

// The rewritten code passes a call's own arguments, then its caller to name what it waits on: the
// caller comes last, after a cancellation token, as each call is the .NET one with one more.
#pragma warning disable CA1068

/// <summary>
/// The waits proptastic's build step rewrites to call these in place of .NET's: a semaphore's, an
/// event's, a countdown's, a wait handle's and a reader-writer lock's. On a schedule, each tries
/// without waiting, and where that fails, waits for another thread to move, which may let it, then
/// tries again; a timed wait's time runs out once no thread can go on, as no time passes there, and
/// an untimed one no thread can let is a deadlock. Off a schedule, each is the plain call.
/// </summary>
public static partial class Points
{
    /// <summary>In place of <c>semaphore.Wait()</c>.</summary>
    public static void SemaphoreWait(SemaphoreSlim semaphore, object? owner) =>
        _ = Until(semaphore, new Asked(owner, "takes", Timeout.Infinite, default), Acquired, () => Plain(semaphore.Wait));

    /// <summary>In place of <c>semaphore.Wait(cancellationToken)</c>.</summary>
    public static void SemaphoreWait(SemaphoreSlim semaphore, CancellationToken cancellationToken, object? owner) =>
        _ = Until(semaphore, new Asked(owner, "takes", Timeout.Infinite, cancellationToken), Acquired, () => Plain(() => semaphore.Wait(cancellationToken)));

    /// <summary>In place of <c>semaphore.Wait(millisecondsTimeout)</c>.</summary>
    public static bool SemaphoreWait(SemaphoreSlim semaphore, int millisecondsTimeout, object? owner) =>
        Until(semaphore, new Asked(owner, "takes", millisecondsTimeout, default), Acquired, () => semaphore.Wait(millisecondsTimeout));

    /// <summary>In place of <c>semaphore.Wait(timeout)</c>.</summary>
    public static bool SemaphoreWait(SemaphoreSlim semaphore, TimeSpan timeout, object? owner) =>
        Until(semaphore, new Asked(owner, "takes", Milliseconds(timeout), default), Acquired, () => semaphore.Wait(timeout));

    /// <summary>In place of <c>semaphore.Wait(millisecondsTimeout, cancellationToken)</c>.</summary>
    public static bool SemaphoreWait(SemaphoreSlim semaphore, int millisecondsTimeout, CancellationToken cancellationToken, object? owner) =>
        Until(semaphore, new Asked(owner, "takes", millisecondsTimeout, cancellationToken), Acquired, () => semaphore.Wait(millisecondsTimeout, cancellationToken));

    /// <summary>In place of <c>semaphore.Wait(timeout, cancellationToken)</c>.</summary>
    public static bool SemaphoreWait(SemaphoreSlim semaphore, TimeSpan timeout, CancellationToken cancellationToken, object? owner) =>
        Until(semaphore, new Asked(owner, "takes", Milliseconds(timeout), cancellationToken), Acquired, () => semaphore.Wait(timeout, cancellationToken));

    /// <summary>In place of <c>semaphore.WaitAsync()</c>: on a schedule it waits there, then gives a task done already.</summary>
    public static Task SemaphoreWaitAsync(SemaphoreSlim semaphore, object? owner)
    {
        if (!Scheduled(semaphore))
        {
            return semaphore.WaitAsync();
        }
        SemaphoreWait(semaphore, owner);
        return Task.CompletedTask;
    }

    /// <summary>In place of <c>semaphore.WaitAsync(cancellationToken)</c>.</summary>
    public static Task SemaphoreWaitAsync(SemaphoreSlim semaphore, CancellationToken cancellationToken, object? owner)
    {
        if (!Scheduled(semaphore))
        {
            return semaphore.WaitAsync(cancellationToken);
        }
        SemaphoreWait(semaphore, cancellationToken, owner);
        return Task.CompletedTask;
    }

    /// <summary>In place of <c>semaphore.WaitAsync(millisecondsTimeout)</c>.</summary>
    public static Task<bool> SemaphoreWaitAsync(SemaphoreSlim semaphore, int millisecondsTimeout, object? owner) =>
        Scheduled(semaphore) ? Task.FromResult(SemaphoreWait(semaphore, millisecondsTimeout, owner)) : semaphore.WaitAsync(millisecondsTimeout);

    /// <summary>In place of <c>semaphore.WaitAsync(timeout)</c>.</summary>
    public static Task<bool> SemaphoreWaitAsync(SemaphoreSlim semaphore, TimeSpan timeout, object? owner) =>
        Scheduled(semaphore) ? Task.FromResult(SemaphoreWait(semaphore, timeout, owner)) : semaphore.WaitAsync(timeout);

    /// <summary>In place of <c>semaphore.WaitAsync(millisecondsTimeout, cancellationToken)</c>.</summary>
    public static Task<bool> SemaphoreWaitAsync(SemaphoreSlim semaphore, int millisecondsTimeout, CancellationToken cancellationToken, object? owner) =>
        Scheduled(semaphore)
            ? Task.FromResult(SemaphoreWait(semaphore, millisecondsTimeout, cancellationToken, owner))
            : semaphore.WaitAsync(millisecondsTimeout, cancellationToken);

    /// <summary>In place of <c>semaphore.WaitAsync(timeout, cancellationToken)</c>.</summary>
    public static Task<bool> SemaphoreWaitAsync(SemaphoreSlim semaphore, TimeSpan timeout, CancellationToken cancellationToken, object? owner) =>
        Scheduled(semaphore)
            ? Task.FromResult(SemaphoreWait(semaphore, timeout, cancellationToken, owner))
            : semaphore.WaitAsync(timeout, cancellationToken);

    /// <summary>In place of <c>set.Wait()</c> on a <see cref="ManualResetEventSlim"/>.</summary>
    public static void EventWait(ManualResetEventSlim set, object? owner) =>
        _ = Until(set, new Asked(owner, "waits for", Timeout.Infinite, default), IsSet, () => Plain(set.Wait));

    /// <summary>In place of <c>set.Wait(cancellationToken)</c>.</summary>
    public static void EventWait(ManualResetEventSlim set, CancellationToken cancellationToken, object? owner) =>
        _ = Until(set, new Asked(owner, "waits for", Timeout.Infinite, cancellationToken), IsSet, () => Plain(() => set.Wait(cancellationToken)));

    /// <summary>In place of <c>set.Wait(millisecondsTimeout)</c>.</summary>
    public static bool EventWait(ManualResetEventSlim set, int millisecondsTimeout, object? owner) =>
        Until(set, new Asked(owner, "waits for", millisecondsTimeout, default), IsSet, () => set.Wait(millisecondsTimeout));

    /// <summary>In place of <c>set.Wait(timeout)</c>.</summary>
    public static bool EventWait(ManualResetEventSlim set, TimeSpan timeout, object? owner) =>
        Until(set, new Asked(owner, "waits for", Milliseconds(timeout), default), IsSet, () => set.Wait(timeout));

    /// <summary>In place of <c>set.Wait(millisecondsTimeout, cancellationToken)</c>.</summary>
    public static bool EventWait(ManualResetEventSlim set, int millisecondsTimeout, CancellationToken cancellationToken, object? owner) =>
        Until(set, new Asked(owner, "waits for", millisecondsTimeout, cancellationToken), IsSet, () => set.Wait(millisecondsTimeout, cancellationToken));

    /// <summary>In place of <c>set.Wait(timeout, cancellationToken)</c>.</summary>
    public static bool EventWait(ManualResetEventSlim set, TimeSpan timeout, CancellationToken cancellationToken, object? owner) =>
        Until(set, new Asked(owner, "waits for", Milliseconds(timeout), cancellationToken), IsSet, () => set.Wait(timeout, cancellationToken));

    /// <summary>In place of <c>countdown.Wait()</c>.</summary>
    public static void CountdownWait(CountdownEvent countdown, object? owner) =>
        _ = Until(countdown, new Asked(owner, "waits for", Timeout.Infinite, default), IsSet, () => Plain(countdown.Wait));

    /// <summary>In place of <c>countdown.Wait(cancellationToken)</c>.</summary>
    public static void CountdownWait(CountdownEvent countdown, CancellationToken cancellationToken, object? owner) =>
        _ = Until(countdown, new Asked(owner, "waits for", Timeout.Infinite, cancellationToken), IsSet, () => Plain(() => countdown.Wait(cancellationToken)));

    /// <summary>In place of <c>countdown.Wait(millisecondsTimeout)</c>.</summary>
    public static bool CountdownWait(CountdownEvent countdown, int millisecondsTimeout, object? owner) =>
        Until(countdown, new Asked(owner, "waits for", millisecondsTimeout, default), IsSet, () => countdown.Wait(millisecondsTimeout));

    /// <summary>In place of <c>countdown.Wait(timeout)</c>.</summary>
    public static bool CountdownWait(CountdownEvent countdown, TimeSpan timeout, object? owner) =>
        Until(countdown, new Asked(owner, "waits for", Milliseconds(timeout), default), IsSet, () => countdown.Wait(timeout));

    /// <summary>In place of <c>countdown.Wait(millisecondsTimeout, cancellationToken)</c>.</summary>
    public static bool CountdownWait(CountdownEvent countdown, int millisecondsTimeout, CancellationToken cancellationToken, object? owner) =>
        Until(countdown, new Asked(owner, "waits for", millisecondsTimeout, cancellationToken), IsSet, () => countdown.Wait(millisecondsTimeout, cancellationToken));

    /// <summary>In place of <c>countdown.Wait(timeout, cancellationToken)</c>.</summary>
    public static bool CountdownWait(CountdownEvent countdown, TimeSpan timeout, CancellationToken cancellationToken, object? owner) =>
        Until(countdown, new Asked(owner, "waits for", Milliseconds(timeout), cancellationToken), IsSet, () => countdown.Wait(timeout, cancellationToken));

    /// <summary>In place of <c>handle.WaitOne()</c>.</summary>
    public static bool HandleWaitOne(WaitHandle handle, object? owner) =>
        Until(handle, new Asked(owner, "waits for", Timeout.Infinite, default), Signalled, () => handle.WaitOne());

    /// <summary>In place of <c>handle.WaitOne(millisecondsTimeout)</c>.</summary>
    public static bool HandleWaitOne(WaitHandle handle, int millisecondsTimeout, object? owner) =>
        Until(handle, new Asked(owner, "waits for", millisecondsTimeout, default), Signalled, () => handle.WaitOne(millisecondsTimeout));

    /// <summary>In place of <c>handle.WaitOne(timeout)</c>.</summary>
    public static bool HandleWaitOne(WaitHandle handle, TimeSpan timeout, object? owner) =>
        Until(handle, new Asked(owner, "waits for", Milliseconds(timeout), default), Signalled, () => handle.WaitOne(timeout));

    /// <summary>In place of <c>handle.WaitOne(millisecondsTimeout, exitContext)</c>.</summary>
    public static bool HandleWaitOne(WaitHandle handle, int millisecondsTimeout, bool exitContext, object? owner) =>
        Until(handle, new Asked(owner, "waits for", millisecondsTimeout, default), Signalled, () => handle.WaitOne(millisecondsTimeout, exitContext));

    /// <summary>In place of <c>handle.WaitOne(timeout, exitContext)</c>.</summary>
    public static bool HandleWaitOne(WaitHandle handle, TimeSpan timeout, bool exitContext, object? owner) =>
        Until(handle, new Asked(owner, "waits for", Milliseconds(timeout), default), Signalled, () => handle.WaitOne(timeout, exitContext));

    /// <summary>In place of <c>WaitHandle.WaitAll(waitHandles)</c>.</summary>
    public static bool WaitAll(WaitHandle[] waitHandles, object? owner) =>
        Until(waitHandles, new Asked(owner, "waits for", Timeout.Infinite, default), AllSignalled, () => WaitHandle.WaitAll(waitHandles));

    /// <summary>In place of <c>WaitHandle.WaitAll(waitHandles, millisecondsTimeout)</c>.</summary>
    public static bool WaitAll(WaitHandle[] waitHandles, int millisecondsTimeout, object? owner) =>
        Until(waitHandles, new Asked(owner, "waits for", millisecondsTimeout, default), AllSignalled, () => WaitHandle.WaitAll(waitHandles, millisecondsTimeout));

    /// <summary>In place of <c>WaitHandle.WaitAll(waitHandles, timeout)</c>.</summary>
    public static bool WaitAll(WaitHandle[] waitHandles, TimeSpan timeout, object? owner) =>
        Until(waitHandles, new Asked(owner, "waits for", Milliseconds(timeout), default), AllSignalled, () => WaitHandle.WaitAll(waitHandles, timeout));

    /// <summary>In place of <c>WaitHandle.WaitAny(waitHandles)</c>.</summary>
    public static int WaitAny(WaitHandle[] waitHandles, object? owner) => WaitAny(waitHandles, Timeout.Infinite, owner);

    /// <summary>In place of <c>WaitHandle.WaitAny(waitHandles, millisecondsTimeout)</c>.</summary>
    public static int WaitAny(WaitHandle[] waitHandles, int millisecondsTimeout, object? owner)
    {
        var signalled = WaitHandle.WaitTimeout;
        var done = Until(
            waitHandles,
            new Asked(owner, "waits for", millisecondsTimeout, default),
            handles => (signalled = WaitHandle.WaitAny(handles, 0)) != WaitHandle.WaitTimeout,
            () => (signalled = WaitHandle.WaitAny(waitHandles, millisecondsTimeout)) != WaitHandle.WaitTimeout);
        return done ? signalled : WaitHandle.WaitTimeout;
    }

    /// <summary>In place of <c>WaitHandle.WaitAny(waitHandles, timeout)</c>.</summary>
    public static int WaitAny(WaitHandle[] waitHandles, TimeSpan timeout, object? owner) =>
        Scheduled(waitHandles) ? WaitAny(waitHandles, Milliseconds(timeout), owner) : WaitHandle.WaitAny(waitHandles, timeout);

    /// <summary>In place of <c>held.EnterReadLock()</c>.</summary>
    public static void EnterReadLock(ReaderWriterLockSlim held, object? owner) =>
        _ = Until(held, new Asked(owner, "takes", Timeout.Infinite, default), ToRead, () => Plain(held.EnterReadLock));

    /// <summary>In place of <c>held.EnterWriteLock()</c>.</summary>
    public static void EnterWriteLock(ReaderWriterLockSlim held, object? owner) =>
        _ = Until(held, new Asked(owner, "takes", Timeout.Infinite, default), ToWrite, () => Plain(held.EnterWriteLock));

    /// <summary>In place of <c>held.EnterUpgradeableReadLock()</c>.</summary>
    public static void EnterUpgradeableReadLock(ReaderWriterLockSlim held, object? owner) =>
        _ = Until(held, new Asked(owner, "takes", Timeout.Infinite, default), ToUpgrade, () => Plain(held.EnterUpgradeableReadLock));

    /// <summary>In place of <c>held.TryEnterReadLock(millisecondsTimeout)</c>.</summary>
    public static bool TryEnterReadLock(ReaderWriterLockSlim held, int millisecondsTimeout, object? owner) =>
        Until(held, new Asked(owner, "takes", millisecondsTimeout, default), ToRead, () => held.TryEnterReadLock(millisecondsTimeout));

    /// <summary>In place of <c>held.TryEnterReadLock(timeout)</c>.</summary>
    public static bool TryEnterReadLock(ReaderWriterLockSlim held, TimeSpan timeout, object? owner) =>
        Until(held, new Asked(owner, "takes", Milliseconds(timeout), default), ToRead, () => held.TryEnterReadLock(timeout));

    /// <summary>In place of <c>held.TryEnterWriteLock(millisecondsTimeout)</c>.</summary>
    public static bool TryEnterWriteLock(ReaderWriterLockSlim held, int millisecondsTimeout, object? owner) =>
        Until(held, new Asked(owner, "takes", millisecondsTimeout, default), ToWrite, () => held.TryEnterWriteLock(millisecondsTimeout));

    /// <summary>In place of <c>held.TryEnterWriteLock(timeout)</c>.</summary>
    public static bool TryEnterWriteLock(ReaderWriterLockSlim held, TimeSpan timeout, object? owner) =>
        Until(held, new Asked(owner, "takes", Milliseconds(timeout), default), ToWrite, () => held.TryEnterWriteLock(timeout));

    /// <summary>In place of <c>held.TryEnterUpgradeableReadLock(millisecondsTimeout)</c>.</summary>
    public static bool TryEnterUpgradeableReadLock(ReaderWriterLockSlim held, int millisecondsTimeout, object? owner) =>
        Until(held, new Asked(owner, "takes", millisecondsTimeout, default), ToUpgrade, () => held.TryEnterUpgradeableReadLock(millisecondsTimeout));

    /// <summary>In place of <c>held.TryEnterUpgradeableReadLock(timeout)</c>.</summary>
    public static bool TryEnterUpgradeableReadLock(ReaderWriterLockSlim held, TimeSpan timeout, object? owner) =>
        Until(held, new Asked(owner, "takes", Milliseconds(timeout), default), ToUpgrade, () => held.TryEnterUpgradeableReadLock(timeout));

    /// <summary>
    /// On a schedule, tries <paramref name="attempt"/> on <paramref name="held"/>, a point first
    /// saying <paramref name="asked"/>'s verb and its name, again each time another thread moves,
    /// until it's done, or <paramref name="asked"/>'s token is cancelled, or, for a timeout neither
    /// infinite nor zero, no thread can go on: whether it was done. Off a schedule, <paramref name="plain"/>.
    /// </summary>
    private static bool Until<T>(T held, Asked asked, Func<T, bool> attempt, Func<bool> plain)
        where T : class
    {
        if (On(held) is not { } scheduling)
        {
            return plain();
        }
        var cancellationToken = asked.CancellationToken;
        return scheduling.Until(Named(held, asked.Owner), asked.Verb, For(asked.MillisecondsTimeout), () =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            return attempt(held);
        });
    }

    /// <summary>
    /// A wait as the code under test asks it: the object whose field holds what it waits on, which
    /// names it, what it says it does, <c>takes</c> or <c>waits for</c>, how long it waits, and the
    /// token that cancels it.
    /// </summary>
    private readonly struct Asked
    {
        internal Asked(object? owner, string verb, int millisecondsTimeout, CancellationToken cancellationToken)
        {
            Owner = owner;
            Verb = verb;
            MillisecondsTimeout = millisecondsTimeout;
            CancellationToken = cancellationToken;
        }

        internal object? Owner { get; }

        internal string Verb { get; }

        internal int MillisecondsTimeout { get; }

        internal CancellationToken CancellationToken { get; }
    }

    /// <summary>Whether this thread takes steps on a schedule, <paramref name="held"/> not null.</summary>
    private static bool Scheduled(object held) => On(held) is not null;

    /// <summary>The schedule this thread takes steps on, <paramref name="held"/> not null; null off one.</summary>
    private static IPoints? On(object held)
    {
        ArgumentNullException.ThrowIfNull(held);
        return Scheduling.Current;
    }

    /// <summary><paramref name="timeout"/> as a wait on a schedule reads it, where no time passes: infinite, zero, or neither.</summary>
    private static int Milliseconds(TimeSpan timeout)
    {
        if (timeout == Timeout.InfiniteTimeSpan)
        {
            return Timeout.Infinite;
        }
        ArgumentOutOfRangeException.ThrowIfLessThan(timeout, TimeSpan.Zero);
        return timeout == TimeSpan.Zero ? 0 : 1;
    }

    /// <summary>Runs <paramref name="wait"/>, a plain wait that gives nothing: true.</summary>
    private static bool Plain(Action wait)
    {
        wait();
        return true;
    }

    private static bool Acquired(SemaphoreSlim semaphore) => semaphore.Wait(0);

    private static bool IsSet(ManualResetEventSlim set) => set.IsSet;

    private static bool IsSet(CountdownEvent countdown) => countdown.IsSet;

    private static bool Signalled(WaitHandle handle) => handle.WaitOne(0);

    private static bool AllSignalled(WaitHandle[] handles) => WaitHandle.WaitAll(handles, 0);

    private static bool ToRead(ReaderWriterLockSlim held) => held.TryEnterReadLock(0);

    private static bool ToWrite(ReaderWriterLockSlim held) => held.TryEnterWriteLock(0);

    private static bool ToUpgrade(ReaderWriterLockSlim held) => held.TryEnterUpgradeableReadLock(0);
}
