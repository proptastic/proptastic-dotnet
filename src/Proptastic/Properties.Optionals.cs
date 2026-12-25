namespace Proptastic;

// Optional values, as C# writes them: T? for a struct and for a class alike.
public static partial class Properties
{
    /// <summary>
    /// <c>null</c> first, then a value from <paramref name="values"/>: <c>Optionals(Integers())</c>
    /// draws an <c>int?</c>. A failure shrinks to <c>null</c> if it can.
    /// </summary>
    /// <typeparam name="T">A value type, such as <c>int</c> or a struct of your own.</typeparam>
    /// <param name="values">The domain of each value there is.</param>
    /// <returns>The optional values.</returns>
    /// <example>
    /// <code>
    /// ForAll(Optionals(Integers()))
    ///     .Check(n => Assert.Equal(n ?? 0, n.GetValueOrDefault()));
    /// </code>
    /// </example>
    public static Domain<T?> Optionals<T>(Domain<T> values)
        where T : struct => new Optionals<T, T?>(values, value => value, null);

    /// <summary>
    /// <c>null</c> first, then a value from <paramref name="values"/>: <c>Optionals(Strings())</c>
    /// draws a <c>string?</c>. A failure shrinks to <c>null</c> if it can.
    /// </summary>
    /// <typeparam name="T">A reference type, such as <c>string</c> or a record of your own.</typeparam>
    /// <param name="values">The domain of each value there is.</param>
    /// <param name="_">
    /// Unused, and never given: C# can't tell two methods apart by their constraints alone, so this
    /// tells this one, for a class, from the one for a struct, and a call picks by the type drawn.
    /// </param>
    /// <returns>The optional values.</returns>
    public static Domain<T?> Optionals<T>(Domain<T> values, T? _ = null)
        where T : class => new Optionals<T, T?>(values, value => value, null);
}
