using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Proptastic.Sync;

/// <summary>
/// A value threads share, read and changed whole, which steps on threads see: each operation is a
/// point first on a schedule, named by where it's called, <c>paused before it reads at
/// Counter.cs:12</c>, so another thread may go on between a read and the write after it. Its
/// methods are named and return as <see cref="System.Threading.Volatile"/>'s and
/// <see cref="System.Threading.Interlocked"/>'s do, for code that would use those on a field.
/// </summary>
/// <remarks>
/// A lock is beneath it, not a processor's atomic instruction, so it holds any type, and no thread
/// sees its writes out of the order they were made. On a schedule that changes nothing, as only
/// one thread runs at a time; off one, it's slower than <c>Interlocked</c>.
/// </remarks>
/// <typeparam name="T">The value it holds.</typeparam>
/// <param name="initial">What it holds first.</param>
public sealed class Atomic<T>(T initial)
{
    private readonly System.Threading.Lock gate = new();
    private T held = initial;

    /// <summary>What it holds, as <c>Volatile.Read</c> gives it: <c>reads</c> on a schedule.</summary>
    public T Read([CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        Atomics.Point("reads", file, line);
        lock (gate)
        {
            return held;
        }
    }

    /// <summary>Holds <paramref name="value"/>, as <c>Volatile.Write</c> does: <c>writes</c> on a schedule.</summary>
    public void Write(T value, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        Atomics.Point("writes", file, line);
        lock (gate)
        {
            held = value;
        }
    }

    /// <summary>Holds <paramref name="value"/>, giving what it held, as <c>Interlocked.Exchange</c> does: <c>exchanges</c> on a schedule.</summary>
    public T Exchange(T value, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        Updated("exchanges", _ => value, (file, line)).Original;

    /// <summary>
    /// Holds <paramref name="value"/> if it holds <paramref name="comparand"/>, by
    /// <c>Equals</c>, giving what it held, as <c>Interlocked.CompareExchange</c> does:
    /// <c>compares and exchanges</c> on a schedule.
    /// </summary>
    public T CompareExchange(T value, T comparand, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        Updated("compares and exchanges", now => EqualityComparer<T>.Default.Equals(now, comparand) ? value : now, (file, line)).Original;

    /// <summary>Holds what <paramref name="next"/> makes of what it holds: what it held, and holds now. One point on a schedule, before it, as <paramref name="verb"/> says.</summary>
    internal (T Original, T Now) Updated(string verb, System.Func<T, T> next, (string File, int Line) at)
    {
        Atomics.Point(verb, at.File, at.Line);
        lock (gate)
        {
            var original = held;
            held = next(original);
            return (original, held);
        }
    }

    /// <summary>What it holds, as a value shows it, read without a point.</summary>
    public override string ToString()
    {
        lock (gate)
        {
            return held?.ToString() ?? "";
        }
    }
}

/// <summary>
/// An <see cref="Atomic{T}"/> of a number's arithmetic, as <see cref="System.Threading.Interlocked"/>'s:
/// each wraps on overflow and gives what it holds after, one point on a schedule before it, named
/// by its verb, <c>paused before it adds at Counter.cs:12</c>.
/// </summary>
public static class Atomics
{
    /// <summary>Adds <paramref name="value"/>, as <c>Interlocked.Add</c> does: what it holds after. <c>adds</c> on a schedule.</summary>
    public static T Add<T>(this Atomic<T> atomic, T value, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        where T : INumberBase<T>
    {
        System.ArgumentNullException.ThrowIfNull(atomic);
        return atomic.Updated("adds", now => unchecked(now + value), (file, line)).Now;
    }

    /// <summary>Adds one, as <c>Interlocked.Increment</c> does: what it holds after. <c>increments</c> on a schedule.</summary>
    public static T Increment<T>(this Atomic<T> atomic, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        where T : INumberBase<T>
    {
        System.ArgumentNullException.ThrowIfNull(atomic);
        return atomic.Updated("increments", now => unchecked(now + T.One), (file, line)).Now;
    }

    /// <summary>Takes one away, as <c>Interlocked.Decrement</c> does: what it holds after. <c>decrements</c> on a schedule.</summary>
    public static T Decrement<T>(this Atomic<T> atomic, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        where T : INumberBase<T>
    {
        System.ArgumentNullException.ThrowIfNull(atomic);
        return atomic.Updated("decrements", now => unchecked(now - T.One), (file, line)).Now;
    }

    /// <summary>A point before what <paramref name="verb"/> says at the caller's <paramref name="file"/> and <paramref name="line"/>, on the calling thread's schedule if it's on one: <c>reads at Counter.cs:12</c>.</summary>
    internal static void Point(string verb, string file, int line) =>
        Scheduling.Current?.Point($"{verb} at {Path.GetFileName(file.Replace('\\', '/'))}:{line}");
}
