using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace Proptastic.Sync;

// A System.Threading.Lock is passed as an object here only as a key, to name it and count how
// many times a thread holds it: never to lock it by Monitor, which CS9216 warns of.
#pragma warning disable CS9216

/// <summary>
/// What proptastic's build step rewrites plain code to call, so steps on threads switch inside it:
/// a point before an <c>Interlocked</c> or <c>Volatile</c> call and a volatile field's read or
/// write, <c>Monitor</c>'s and <c>System.Threading.Lock</c>'s calls in place of theirs, and an
/// await that stays on its step's thread. Each is a point on a schedule and the plain call
/// anywhere else. A person never writes them; made for the rewritten code, so they may change in
/// any release.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static partial class Points
{
    /// <summary>The monitors and locks this thread holds on a schedule: how many times, and whether it holds the real one too, as it doesn't once the schedule is over.</summary>
    [ThreadStatic]
    private static Dictionary<object, (int Depth, bool Real)>? holdings;

    private static readonly ConditionalWeakTable<object, LockName> Names = [];

    /// <summary>Whether an await here goes on where it was: on a schedule, or inside a step that awaits.</summary>
    private static bool Kept => Scheduling.Current is not null || SynchronizationContext.Current is StepContext;

    private static Dictionary<object, (int Depth, bool Real)> Holdings => holdings ??= new(ReferenceEqualityComparer.Instance);

    /// <summary>A point before what <paramref name="at"/> says, <c>increments at Counter.cs:12</c>.</summary>
    public static void Point(string at) => Scheduling.Current?.Point(at);

    /// <summary>Says <paramref name="what"/>, <c>Parallel.ForAsync at Bank.cs:12</c>, ran outside the schedule, which its pass says once.</summary>
    public static void Unswitched(string what) => Scheduling.Current?.Unswitched(what);

    /// <summary>In place of <c>Monitor.Enter(monitor)</c>.</summary>
    public static void MonitorEnter(object monitor, object? owner)
    {
        if (AsLock(monitor, owner))
        {
            return;
        }
        if (Entered(monitor, owner, (points, name) => points.Lock(name)) is null or Taken.Held)
        {
            Monitor.Enter(monitor);
        }
    }

    /// <summary>In place of <c>Monitor.Enter(monitor, ref lockTaken)</c>, which <c>lock</c> compiles to.</summary>
    public static void MonitorEnter(object monitor, ref bool lockTaken, object? owner)
    {
        if (AsLock(monitor, owner))
        {
            lockTaken = true;
            return;
        }
        if (Entered(monitor, owner, (points, name) => points.Lock(name)) is null or Taken.Held)
        {
            Monitor.Enter(monitor, ref lockTaken);
            return;
        }
        lockTaken = true;
    }

    /// <summary>In place of <c>Monitor.TryEnter(monitor)</c>.</summary>
    public static bool MonitorTryEnter(object monitor, object? owner) =>
        TriedAsLock(monitor, owner, 0) ?? Tried(monitor, owner, Waiting.Once) ?? Monitor.TryEnter(monitor);

    /// <summary>In place of <c>Monitor.TryEnter(monitor, ref lockTaken)</c>.</summary>
    public static void MonitorTryEnter(object monitor, ref bool lockTaken, object? owner) => lockTaken = MonitorTryEnter(monitor, owner);

    /// <summary>In place of <c>Monitor.TryEnter(monitor, millisecondsTimeout)</c>: on a schedule it tries until no thread can go on, as no time passes there.</summary>
    public static bool MonitorTryEnter(object monitor, int millisecondsTimeout, object? owner) =>
        TriedAsLock(monitor, owner, millisecondsTimeout) ?? Tried(monitor, owner, For(millisecondsTimeout)) ?? Monitor.TryEnter(monitor, millisecondsTimeout);

    /// <summary>In place of <c>Monitor.TryEnter(monitor, timeout)</c>: on a schedule it tries until no thread can go on.</summary>
    public static bool MonitorTryEnter(object monitor, TimeSpan timeout, object? owner) =>
        TriedAsLock(monitor, owner, timeout) ?? Tried(monitor, owner, For(timeout)) ?? Monitor.TryEnter(monitor, timeout);

    /// <summary>
    /// Takes <paramref name="monitor"/> as the lock it is, where it's a
    /// <see cref="System.Threading.Lock"/> or proptastic's <see cref="Lock"/>, which <c>lock</c>
    /// on one held as an object would take as a monitor, a second lock beside its own: whether it
    /// was one.
    /// </summary>
    private static bool AsLock(object monitor, object? owner)
    {
        switch (monitor)
        {
#if NET
            case System.Threading.Lock held:
                LockEnter(held, owner);
                return true;
#endif
            case Lock own:
                own.Enter();
                return true;
            default:
                return false;
        }
    }

    /// <summary>Tries to take <paramref name="monitor"/> as the lock it is, in <paramref name="millisecondsTimeout"/>, where it's one: whether it did. Null where it isn't.</summary>
    private static bool? TriedAsLock(object monitor, object? owner, int millisecondsTimeout) => monitor switch
    {
#if NET
        System.Threading.Lock held => LockTryEnter(held, millisecondsTimeout, owner),
#endif
        Lock own => own.TryEnter(millisecondsTimeout),
        _ => null,
    };

    /// <summary>Tries to take <paramref name="monitor"/> as the lock it is, in <paramref name="timeout"/>, where it's one.</summary>
    private static bool? TriedAsLock(object monitor, object? owner, TimeSpan timeout) => monitor switch
    {
#if NET
        System.Threading.Lock held => LockTryEnter(held, timeout, owner),
#endif
        Lock own => own.TryEnter(timeout),
        _ => null,
    };

    /// <summary>Takes <paramref name="monitor"/> on a schedule, as <paramref name="waiting"/> says, and the real one where the schedule gave it: whether it did. Null off a schedule.</summary>
    private static bool? Tried(object monitor, object? owner, Waiting waiting) =>
        Entered(monitor, owner, (points, name) => waiting == Waiting.Untimed ? points.Lock(name) : points.TryLock(name, waiting)) switch
        {
            null => null,
            Taken.Held => Monitor.TryEnter(monitor),
            Taken.Busy => false,
            _ => true,
        };

    /// <summary>In place of <c>Monitor.TryEnter(monitor, millisecondsTimeout, ref lockTaken)</c>.</summary>
    public static void MonitorTryEnter(object monitor, int millisecondsTimeout, ref bool lockTaken, object? owner) =>
        lockTaken = MonitorTryEnter(monitor, millisecondsTimeout, owner);

    /// <summary>In place of <c>Monitor.TryEnter(monitor, timeout, ref lockTaken)</c>.</summary>
    public static void MonitorTryEnter(object monitor, TimeSpan timeout, ref bool lockTaken, object? owner) =>
        lockTaken = MonitorTryEnter(monitor, timeout, owner);

    /// <summary>In place of <c>Monitor.Exit(monitor)</c>.</summary>
    public static void MonitorExit(object monitor)
    {
        switch (monitor)
        {
#if NET
            case System.Threading.Lock held:
                LockExit(held);
                return;
#endif
            case Lock own:
                own.Exit();
                return;
        }
        if (Exited(monitor) is false)
        {
            return;
        }
        Monitor.Exit(monitor);
    }

    /// <summary>In place of <c>Monitor.Wait(monitor)</c>: on a schedule it lets the monitor go and waits for a pulse there.</summary>
    public static bool MonitorWait(object monitor) => Waited(monitor, false) ?? Monitor.Wait(monitor);

    /// <summary>In place of <c>Monitor.Wait(monitor, millisecondsTimeout)</c>: on a schedule its time runs out once no thread can go on.</summary>
    public static bool MonitorWait(object monitor, int millisecondsTimeout) =>
        Waited(monitor, millisecondsTimeout != Timeout.Infinite) ?? Monitor.Wait(monitor, millisecondsTimeout);

    /// <summary>In place of <c>Monitor.Wait(monitor, timeout)</c>.</summary>
    public static bool MonitorWait(object monitor, TimeSpan timeout) =>
        Waited(monitor, timeout != Timeout.InfiniteTimeSpan) ?? Monitor.Wait(monitor, timeout);

    /// <summary>In place of <c>Monitor.Pulse(monitor)</c>.</summary>
    public static void MonitorPulse(object monitor) => Pulsed(monitor, false);

    /// <summary>In place of <c>Monitor.PulseAll(monitor)</c>.</summary>
    public static void MonitorPulseAll(object monitor) => Pulsed(monitor, true);

    /// <summary><paramref name="millisecondsTimeout"/> as a wait on a schedule reads it, where no time passes: infinite, zero, or neither.</summary>
    internal static Waiting For(int millisecondsTimeout)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(millisecondsTimeout, Timeout.Infinite);
        return millisecondsTimeout switch
        {
            0 => Waiting.Once,
            Timeout.Infinite => Waiting.Untimed,
            _ => Waiting.Timed,
        };
    }

    /// <summary><paramref name="timeout"/> as a wait on a schedule reads it.</summary>
    internal static Waiting For(TimeSpan timeout) => For(Milliseconds(timeout));

    /// <summary>In place of <c>Thread.Sleep(millisecondsTimeout)</c>: on a schedule a point, as no time passes there.</summary>
    public static void Sleep(int millisecondsTimeout, string at)
    {
        if (Scheduling.Current is { } points)
        {
            points.Point(at);
            return;
        }
        Thread.Sleep(millisecondsTimeout);
    }

    /// <summary>In place of <c>Thread.Sleep(timeout)</c>: on a schedule a point.</summary>
    public static void Sleep(TimeSpan timeout, string at)
    {
        if (Scheduling.Current is { } points)
        {
            points.Point(at);
            return;
        }
        Thread.Sleep(timeout);
    }

    /// <summary>In place of <c>task.ConfigureAwait(continueOnCapturedContext)</c>: inside a step, the await goes on on its step's thread, so the rest of the step stays its own, and on a schedule.</summary>
    public static ConfiguredTaskAwaitable ConfigureAwait(Task task, bool continueOnCapturedContext)
    {
        ArgumentNullException.ThrowIfNull(task);
        return task.ConfigureAwait(continueOnCapturedContext || Kept);
    }

    /// <summary>In place of <c>task.ConfigureAwait(continueOnCapturedContext)</c> on a task of a result.</summary>
    public static ConfiguredTaskAwaitable<T> ConfigureAwait<T>(Task<T> task, bool continueOnCapturedContext)
    {
        ArgumentNullException.ThrowIfNull(task);
        return task.ConfigureAwait(continueOnCapturedContext || Kept);
    }

    /// <summary>
    /// On a schedule, takes <paramref name="held"/> as <paramref name="ask"/> asks the schedule,
    /// the first time this thread takes it, and counts again a time it takes it while holding it,
    /// with no point, as both monitors and locks let it: how the schedule answered, or null off one.
    /// </summary>
    private static Taken? Entered(object held, object? owner, Func<IPoints, LockName, Taken> ask)
    {
        ArgumentNullException.ThrowIfNull(held);
        if (Scheduling.Current is not { } points)
        {
            return null;
        }
        if (Holdings.TryGetValue(held, out var holding))
        {
            Holdings[held] = (holding.Depth + 1, holding.Real);
            return holding.Real ? Taken.Held : Taken.Over;
        }
        var taken = ask(points, Named(held, owner));
        if (taken != Taken.Busy)
        {
            Holdings[held] = (1, taken == Taken.Held);
        }
        return taken;
    }

    /// <summary>On a schedule, lets go of <paramref name="held"/> once, and the schedule's hold of it the last time: whether to let go of the real one too, or null off a schedule or for one taken off it.</summary>
    private static bool? Exited(object held)
    {
        ArgumentNullException.ThrowIfNull(held);
        if (Scheduling.Current is not { } points || !Holdings.TryGetValue(held, out var holding))
        {
            return null;
        }
        if (holding.Depth > 1)
        {
            Holdings[held] = (holding.Depth - 1, holding.Real);
            return holding.Real;
        }
        Holdings.Remove(held);
        points.Unlock(Named(held, null));
        return holding.Real;
    }

    /// <summary>On a schedule, lets go of <paramref name="monitor"/> entirely, waits on it for a pulse, and takes it again as many times: whether it was pulsed. Null off a schedule.</summary>
    private static bool? Waited(object monitor, bool timed)
    {
        ArgumentNullException.ThrowIfNull(monitor);
        if (Scheduling.Current is not { } points || !Holdings.TryGetValue(monitor, out var holding))
        {
            return null;
        }
        for (var depth = holding.Real ? holding.Depth : 0; depth > 0; depth--)
        {
            Monitor.Exit(monitor);
        }
        // Let go for real now, so a wait abandoned as the schedule ends leaves nothing to let go.
        Holdings[monitor] = (holding.Depth, false);
        var real = points.Wait(Named(monitor, null), timed, out var pulsed) == Taken.Held;
        for (var depth = real ? holding.Depth : 0; depth > 0; depth--)
        {
            Monitor.Enter(monitor);
        }
        Holdings[monitor] = (holding.Depth, real);
        return pulsed;
    }

    /// <summary>Pulses <paramref name="monitor"/>: on a schedule, the schedule's waits on it, after the real pulse checks this thread holds it.</summary>
    private static void Pulsed(object monitor, bool all)
    {
        ArgumentNullException.ThrowIfNull(monitor);
        if (Scheduling.Current is not { } points || !Holdings.TryGetValue(monitor, out var holding))
        {
            Pulse(monitor, all);
            return;
        }
        if (holding.Real)
        {
            Pulse(monitor, all);
        }
        points.Pulse(Named(monitor, null), all);
    }

    private static void Pulse(object monitor, bool all)
    {
        if (all)
        {
            Monitor.PulseAll(monitor);
        }
        else
        {
            Monitor.Pulse(monitor);
        }
    }

    /// <summary>The schedule's name for <paramref name="held"/>, given the first time it's met, by the field of <paramref name="owner"/> that holds it where one does.</summary>
    private static LockName Named(object held, object? owner) =>
        Names.GetValue(held, _ => new LockName(Called(held, owner)));

    /// <summary>
    /// <c>monitor of Transfers.London</c>, by the field of <paramref name="owner"/>'s type, or its
    /// base types, that holds <paramref name="held"/>; else by its type, <c>monitor of Account</c>.
    /// A <see cref="System.Threading.Lock"/>, a semaphore, an event or another of .NET's waits is
    /// named by its field alone, <c>Account.guard</c>, or its type, <c>SemaphoreSlim</c>.
    /// </summary>
    internal static string Called(object held, object? owner)
    {
        var prefix = held is ThreadingLock or Lock or SemaphoreSlim or ManualResetEventSlim or CountdownEvent or Barrier or WaitHandle or ReaderWriterLockSlim or WaitHandle[]? ""
            : "monitor of ";
        if (owner is not null && !ReferenceEquals(owner, held) && (Captured(held, owner, 3) ?? Holder(held, owner)) is { } field)
        {
            return prefix + field;
        }
        return prefix + (held as Type ?? held.GetType()).Name;
    }

    /// <summary><c>Transfers.London</c>: the field of <paramref name="owner"/>, a type for its static fields, that holds <paramref name="held"/>.</summary>
    private static string? Holder(object held, object owner)
    {
        const BindingFlags declared = BindingFlags.DeclaredOnly | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        var statics = owner is Type;
        for (var type = owner as Type ?? owner.GetType(); type is not null && type != typeof(object); type = type.BaseType)
        {
            foreach (var field in type.GetFields(declared))
            {
                if (Holds(field, statics ? null : owner, held))
                {
                    return type.Name + "." + Plain(field.Name);
                }
            }
        }
        return null;
    }

    /// <summary>
    /// Where <paramref name="owner"/> is a closure the compiler made for a lambda, as F#'s
    /// <c>lock london (fun () -&gt; …)</c> takes it in one: the local it captured that is
    /// <paramref name="held"/>, <c>london</c>, or the field of what it captured that holds it,
    /// <c>Transfers.london</c>, through closures nested <paramref name="depth"/> deep at most.
    /// </summary>
    private static string? Captured(object held, object owner, int depth)
    {
        var type = owner.GetType();
        if (depth == 0 || owner is Type || !(type.Name.Contains('@', StringComparison.Ordinal) || type.Name.StartsWith('<')))
        {
            return null;
        }
        foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).Where(field => !field.FieldType.IsValueType))
        {
            var captured = field.GetValue(owner);
            if (ReferenceEquals(captured, held))
            {
                return Plain(field.Name);
            }
            if (captured is not null && (Holder(held, captured) ?? Captured(held, captured, depth - 1)) is { } name)
            {
                return name;
            }
        }
        return null;
    }

    /// <summary>Whether <paramref name="field"/>, static or of <paramref name="owner"/>, holds <paramref name="held"/>: an instance's field only where there's an owner.</summary>
    private static bool Holds(FieldInfo field, object? owner, object held) =>
        !field.FieldType.IsValueType && !field.FieldType.ContainsGenericParameters && (field.IsStatic || owner is not null)
        && ReferenceEquals(field.GetValue(field.IsStatic ? null : owner), held);

    /// <summary>A field's name as written: a property's backing field, <c>&lt;London&gt;k__BackingField</c>, as its property, <c>London</c>.</summary>
    private static string Plain(string field) =>
        field.StartsWith('<') && field.IndexOf('>', StringComparison.Ordinal) is var end and > 1 ? field[1..end] : field;
}

/// <summary>
/// Marks an assembly proptastic's build step rewrote so steps on threads switch inside it, as
/// <c>.Threads(n)</c> checks of its tests before it runs. Made for the rewritten code.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class SwitchPointsAttribute : Attribute
{
}
