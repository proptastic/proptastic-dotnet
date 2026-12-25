using System.Numerics;
using System.Runtime.CompilerServices;

namespace Proptastic.Sync;

// A number's arithmetic on .NET 10, by its generic math; Portable/Atomic.Numbers.cs is the same
// on .NET Standard 2.1, which has none.
public static partial class Atomics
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
}
