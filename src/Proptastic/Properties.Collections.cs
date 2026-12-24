namespace Proptastic;

// The collection domains: lists, sets and maps.
public static partial class Properties
{
    /// <summary>Lists of values drawn from <paramref name="elements"/>, shortest first.</summary>
    /// <typeparam name="T">What each element is.</typeparam>
    /// <param name="elements">The domain of each element.</param>
    /// <returns>The lists.</returns>
    public static Lists<T> Lists<T>(Domain<T> elements) => new(elements, new Sizing());

    /// <summary>Sets of distinct values drawn from <paramref name="elements"/>, smallest first.</summary>
    /// <typeparam name="T">What each element is.</typeparam>
    /// <param name="elements">The domain of each element.</param>
    /// <returns>The sets.</returns>
    public static Sets<T> Sets<T>(Domain<T> elements) => new(elements, new Sizing());

    /// <summary>Maps of distinct keys from <paramref name="keys"/>, each to a value from <paramref name="values"/>, smallest first.</summary>
    /// <typeparam name="TKey">What each key is.</typeparam>
    /// <typeparam name="TValue">What each value is.</typeparam>
    /// <param name="keys">The domain of each key.</param>
    /// <param name="values">The domain of each value.</param>
    /// <returns>The maps.</returns>
    public static Maps<TKey, TValue> Maps<TKey, TValue>(Domain<TKey> keys, Domain<TValue> values)
        where TKey : notnull => new(keys, values, new Sizing());
}
