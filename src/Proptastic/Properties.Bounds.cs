using System;
using System.Globalization;

namespace Proptastic;

// The size and length bounds: Lists(Integers()).OfSize(AtLeast(1), AtMost(50)). Number bounds
// are methods on the number domains: Integers().AtLeast(0).
public static partial class Properties
{
    /// <summary><paramref name="n"/> or more, for a size or a length: <c>Lists(Integers()).OfSize(AtLeast(1))</c>.</summary>
    /// <param name="n">The least size.</param>
    /// <returns>The bound.</returns>
    /// <example>
    /// <code>
    /// ForAll(Lists(Integers()).OfSize(AtLeast(1), AtMost(50)))
    ///     .Check(xs => Assert.InRange(xs.Count, 1, 50));
    /// </code>
    /// </example>
    public static Bound AtLeast(int n) => new(true, n);

    /// <summary><paramref name="n"/> or fewer, for a size or a length: <c>Strings().OfLength(AtMost(8))</c>.</summary>
    /// <param name="n">The most size.</param>
    /// <returns>The bound.</returns>
    /// <example>
    /// <code>
    /// ForAll(Strings().OfLength(AtMost(8)))
    ///     .Check(text => Assert.True(text.EnumerateRunes().Count() &lt;= 8));
    /// </code>
    /// </example>
    public static Bound AtMost(int n) => new(false, n);

    /// <summary>More than <paramref name="n"/>, for a size or a length: <c>Sets(Integers()).OfSize(GreaterThan(1))</c>.</summary>
    /// <param name="n">The size every one is above.</param>
    /// <returns>The bound.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Where <paramref name="n"/> is <see cref="int.MaxValue"/>, as no size is more.</exception>
    /// <example>
    /// <code>
    /// ForAll(Lists(Integers()).OfSize(GreaterThan(0)))
    ///     .Check(xs => Assert.NotEmpty(xs));
    /// </code>
    /// </example>
    public static Bound GreaterThan(int n) =>
        n < int.MaxValue
            ? new(true, n + 1)
            : throw new ArgumentOutOfRangeException(nameof(n), n, $"proptastic: GreaterThan({n.ToString(CultureInfo.InvariantCulture)}) has no sizes, as none is more.");

    /// <summary>Fewer than <paramref name="n"/>, for a size or a length: <c>Lists(Booleans()).OfSize(LessThan(4))</c>.</summary>
    /// <param name="n">The size every one is below.</param>
    /// <returns>The bound.</returns>
    /// <example>
    /// <code>
    /// ForAll(Sets(Integers()).OfSize(LessThan(10)))
    ///     .Check(set => Assert.True(set.Count &lt; 10));
    /// </code>
    /// </example>
    public static Bound LessThan(int n) => new(false, n == int.MinValue ? n : n - 1);
}
