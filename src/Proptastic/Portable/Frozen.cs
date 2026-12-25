using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace Proptastic.Portable;

/// <summary>Makes <see cref="FrozenDictionary{TKey, TValue}"/>s.</summary>
internal static class FrozenDictionary
{
    /// <summary>A dictionary of <paramref name="items"/>, each by the key <paramref name="key"/> gives it.</summary>
    public static FrozenDictionary<TKey, TValue> ToFrozenDictionary<TKey, TValue>(this IEnumerable<TValue> items, Func<TValue, TKey> key)
        where TKey : notnull => new(items.ToDictionary(key));
}

/// <summary>
/// .NET's dictionary made once and read after, which .NET Standard 2.1 lacks: a dictionary no one
/// changes. Internal, in the library's namespace, so a test on .NET 10 sees .NET's.
/// </summary>
/// <typeparam name="TKey">Its keys.</typeparam>
/// <typeparam name="TValue">Its values.</typeparam>
internal sealed class FrozenDictionary<TKey, TValue>(Dictionary<TKey, TValue> items) : IReadOnlyDictionary<TKey, TValue>
    where TKey : notnull
{
    /// <inheritdoc/>
    public int Count => items.Count;

    /// <inheritdoc/>
    public IEnumerable<TKey> Keys => items.Keys;

    /// <inheritdoc/>
    public IEnumerable<TValue> Values => items.Values;

    /// <inheritdoc/>
    public TValue this[TKey key] => items[key];

    /// <inheritdoc/>
    public bool ContainsKey(TKey key) => items.ContainsKey(key);

    /// <inheritdoc/>
    public bool TryGetValue(TKey key, out TValue value) => items.TryGetValue(key, out value!);

    /// <inheritdoc/>
    public IEnumerator<KeyValuePair<TKey, TValue>> GetEnumerator() => items.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
