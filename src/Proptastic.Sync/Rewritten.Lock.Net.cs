using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;

namespace Proptastic.Sync;

// A System.Threading.Lock is passed as an object here only as a key, to name it and count how
// many times a thread holds it: never to lock it by Monitor, which CS9216 warns of.
#pragma warning disable CS9216

// What rewritten code calls in place of .NET 10's System.Threading.Lock and ConfigureAwaitOptions,
// which .NET Standard 2.1 has neither of, so no code built for it calls these.
public static partial class Points
{
    /// <summary>The scopes <see cref="EnterScope"/> gave this thread, innermost last: the lock, and whether the schedule had it.</summary>
    [ThreadStatic]
    private static Stack<(System.Threading.Lock Held, bool Scheduled)>? scopes;

    /// <summary>In place of <c>held.Enter()</c> on a <see cref="System.Threading.Lock"/>.</summary>
    public static void LockEnter(System.Threading.Lock held, object? owner)
    {
        ArgumentNullException.ThrowIfNull(held);
        if (Entered(held, owner, (points, name) => points.Lock(name)) is null or Taken.Held)
        {
            held.Enter();
        }
    }

    /// <summary>In place of <c>held.TryEnter()</c>.</summary>
    public static bool LockTryEnter(System.Threading.Lock held, object? owner) => LockTried(held, owner, Waiting.Once) ?? held.TryEnter();

    /// <summary>In place of <c>held.TryEnter(millisecondsTimeout)</c>: on a schedule it tries until no thread can go on.</summary>
    public static bool LockTryEnter(System.Threading.Lock held, int millisecondsTimeout, object? owner) =>
        LockTried(held, owner, For(millisecondsTimeout)) ?? held.TryEnter(millisecondsTimeout);

    /// <summary>In place of <c>held.TryEnter(timeout)</c>: on a schedule it tries until no thread can go on.</summary>
    public static bool LockTryEnter(System.Threading.Lock held, TimeSpan timeout, object? owner) =>
        LockTried(held, owner, For(timeout)) ?? held.TryEnter(timeout);

    /// <summary>Takes <paramref name="held"/> on a schedule, as <paramref name="waiting"/> says, and the real one where the schedule gave it: whether it did. Null off a schedule.</summary>
    private static bool? LockTried(System.Threading.Lock held, object? owner, Waiting waiting)
    {
        ArgumentNullException.ThrowIfNull(held);
        return Entered(held, owner, (points, name) => waiting == Waiting.Untimed ? points.Lock(name) : points.TryLock(name, waiting)) switch
        {
            null => null,
            Taken.Held => held.TryEnter(),
            Taken.Busy => false,
            _ => true,
        };
    }

    /// <summary>In place of <c>held.Exit()</c>.</summary>
    public static void LockExit(System.Threading.Lock held)
    {
        ArgumentNullException.ThrowIfNull(held);
        if (Exited(held) is not false)
        {
            held.Exit();
        }
    }

    /// <summary>In place of <c>held.EnterScope()</c>, which <c>lock</c> on a <see cref="System.Threading.Lock"/> compiles to.</summary>
    public static System.Threading.Lock.Scope EnterScope(System.Threading.Lock held, object? owner)
    {
        ArgumentNullException.ThrowIfNull(held);
        var taken = Entered(held, owner, (points, name) => points.Lock(name));
        (scopes ??= new()).Push((held, taken is not null));
        return taken is null or Taken.Held ? held.EnterScope() : default;
    }

    /// <summary>In place of a scope's <c>Dispose()</c>: lets go of the lock the innermost scope took.</summary>
    public static void ExitScope(ref System.Threading.Lock.Scope scope)
    {
        if (scopes is not { Count: > 0 } open)
        {
            scope.Dispose();
            return;
        }
        var (held, scheduled) = open.Pop();
        if (!scheduled || Exited(held) is not false)
        {
            scope.Dispose();
        }
    }

    /// <summary>In place of <c>task.ConfigureAwait(options)</c>.</summary>
    public static ConfiguredTaskAwaitable ConfigureAwait(Task task, ConfigureAwaitOptions options)
    {
        ArgumentNullException.ThrowIfNull(task);
        return task.ConfigureAwait(Kept ? options | ConfigureAwaitOptions.ContinueOnCapturedContext : options);
    }

    /// <summary>In place of <c>task.ConfigureAwait(options)</c> on a task of a result.</summary>
    public static ConfiguredTaskAwaitable<T> ConfigureAwait<T>(Task<T> task, ConfigureAwaitOptions options)
    {
        ArgumentNullException.ThrowIfNull(task);
        return task.ConfigureAwait(Kept ? options | ConfigureAwaitOptions.ContinueOnCapturedContext : options);
    }
}
