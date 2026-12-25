using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Proptastic.Portable;

// .NET's immutable collections, which .NET Standard 2.1 lacks and Unity doesn't ship: the
// operations the library does on them, each a copy, as the library's are small. Internal, in
// the library's namespace, so a test on .NET 10 sees .NET's.

/// <summary>Makes <see cref="ImmutableList{T}"/>s.</summary>
internal static class ImmutableList
{
    /// <summary>A list of <paramref name="items"/>.</summary>
    public static ImmutableList<T> Create<T>(ReadOnlySpan<T> items) => new(items.ToArray());
}

/// <summary>A list no one changes: each change is a new list.</summary>
/// <typeparam name="T">What it holds.</typeparam>
[CollectionBuilder(typeof(ImmutableList), nameof(ImmutableList.Create))]
internal sealed class ImmutableList<T> : IReadOnlyList<T>
{
    private readonly T[] items;

    internal ImmutableList(T[] items) => this.items = items;

    /// <inheritdoc/>
    public int Count => items.Length;

    /// <summary>Whether it holds nothing.</summary>
    public bool IsEmpty => items.Length == 0;

    /// <inheritdoc/>
    public T this[int index] => items[index];

    /// <summary>The place of the first item <paramref name="test"/> holds for, or -1.</summary>
    public int FindIndex(Predicate<T> test) => Array.FindIndex(items, test);

    /// <summary>This list and <paramref name="item"/> after it.</summary>
    public ImmutableList<T> Add(T item) => new([.. items, item]);

    /// <summary>This list with <paramref name="item"/> at <paramref name="index"/>.</summary>
    public ImmutableList<T> SetItem(int index, T item)
    {
        var copy = (T[])items.Clone();
        copy[index] = item;
        return new(copy);
    }

    /// <inheritdoc/>
    public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)items).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>Makes <see cref="ImmutableArray{T}"/>s.</summary>
internal static class ImmutableArray
{
    /// <summary>An array of <paramref name="items"/>.</summary>
    public static ImmutableArray<T> Create<T>(ReadOnlySpan<T> items) => new(items.ToArray());

    /// <summary>An array of <paramref name="items"/>.</summary>
    public static ImmutableArray<T> ToImmutableArray<T>(this IEnumerable<T> items) => new([.. items]);
}

/// <summary>An array no one changes.</summary>
/// <typeparam name="T">What it holds.</typeparam>
[CollectionBuilder(typeof(ImmutableArray), nameof(ImmutableArray.Create))]
internal readonly struct ImmutableArray<T> : IReadOnlyList<T>
{
    private readonly T[]? items;

    internal ImmutableArray(T[] items) => this.items = items;

    private T[] Items => items ?? [];

    /// <summary>How many it holds.</summary>
    public int Length => Items.Length;

    /// <inheritdoc/>
    public int Count => Items.Length;

    /// <inheritdoc/>
    public T this[int index] => Items[index];

    /// <inheritdoc/>
    public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)Items).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>A dictionary no one changes: each change is a new dictionary.</summary>
/// <typeparam name="TKey">Its keys.</typeparam>
/// <typeparam name="TValue">Its values.</typeparam>
internal sealed class ImmutableDictionary<TKey, TValue> : IReadOnlyDictionary<TKey, TValue>
    where TKey : notnull
{
    private readonly Dictionary<TKey, TValue> items;

    private ImmutableDictionary(Dictionary<TKey, TValue> items) => this.items = items;

    /// <summary>The one with nothing in it.</summary>
    public static ImmutableDictionary<TKey, TValue> Empty { get; } = new([]);

    /// <inheritdoc/>
    public int Count => items.Count;

    /// <inheritdoc/>
    public IEnumerable<TKey> Keys => items.Keys;

    /// <inheritdoc/>
    public IEnumerable<TValue> Values => items.Values;

    /// <inheritdoc/>
    public TValue this[TKey key] => items[key];

    /// <summary>This dictionary with <paramref name="value"/> at <paramref name="key"/>.</summary>
    public ImmutableDictionary<TKey, TValue> SetItem(TKey key, TValue value) => new(new(items) { [key] = value });

    /// <inheritdoc/>
    public bool ContainsKey(TKey key) => items.ContainsKey(key);

    /// <inheritdoc/>
    public bool TryGetValue(TKey key, out TValue value) => items.TryGetValue(key, out value!);

    /// <inheritdoc/>
    public IEnumerator<KeyValuePair<TKey, TValue>> GetEnumerator() => items.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
