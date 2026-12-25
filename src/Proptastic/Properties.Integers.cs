#if NET
using System.Numerics;
#else
using System;
#endif

namespace Proptastic;

// The integer domains: every width .NET has.
public static partial class Properties
{
    /// <summary>
    /// Every <c>int</c>; bound it with <c>AtLeast</c>, <c>AtMost</c>, <c>GreaterThan</c> and
    /// <c>LessThan</c>. A failure shrinks toward 0, or the bound nearest it.
    /// </summary>
    /// <returns>The integers.</returns>
    /// <example>
    /// <code>
    /// ForAll(Integers(), Integers())
    ///     .Check((a, b) => Assert.Equal(a + b, b + a));
    /// </code>
    /// </example>
    public static Integers<int> Integers() => new("Integers()");

    /// <summary>Every value of the integer type <typeparamref name="T"/>: <c>Integers&lt;long&gt;()</c>.</summary>
    /// <typeparam name="T">Any of .NET's fixed-width integers.</typeparam>
    /// <returns>The integers.</returns>
    public static Integers<T> Integers<T>()
#if NET
        where T : IBinaryInteger<T>, IMinMaxValue<T>
#else
        where T : struct
#endif
        => new($"Integers<{typeof(T).Name}>()");
}
