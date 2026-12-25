using System.Runtime.CompilerServices;
using Proptastic.Sync.Portable;

namespace Proptastic.Sync;

// A number's arithmetic on .NET Standard 2.1, which has no generic math: Arithmetic<T> is each
// number type's, as Atomic.Numbers.Net.cs's is .NET 10's.
public static partial class Atomics
{
    /// <summary>Adds <paramref name="value"/>, as <c>Interlocked.Add</c> does: what it holds after. <c>adds</c> on a schedule.</summary>
    public static T Add<T>(this Atomic<T> atomic, T value, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        where T : struct
    {
        System.ArgumentNullException.ThrowIfNull(atomic);
        return atomic.Updated("adds", now => Arithmetic<T>.Add(now, value), (file, line)).Now;
    }

    /// <summary>Adds one, as <c>Interlocked.Increment</c> does: what it holds after. <c>increments</c> on a schedule.</summary>
    public static T Increment<T>(this Atomic<T> atomic, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        where T : struct
    {
        System.ArgumentNullException.ThrowIfNull(atomic);
        return atomic.Updated("increments", now => Arithmetic<T>.Add(now, Arithmetic<T>.One), (file, line)).Now;
    }

    /// <summary>Takes one away, as <c>Interlocked.Decrement</c> does: what it holds after. <c>decrements</c> on a schedule.</summary>
    public static T Decrement<T>(this Atomic<T> atomic, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        where T : struct
    {
        System.ArgumentNullException.ThrowIfNull(atomic);
        return atomic.Updated("decrements", now => Arithmetic<T>.Subtract(now, Arithmetic<T>.One), (file, line)).Now;
    }
}
