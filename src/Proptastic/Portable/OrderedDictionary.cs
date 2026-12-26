using System;
using System.Collections;
using System.Collections.Generic;

namespace Proptastic.Portable;

/// <summary>
/// .NET 9's dictionary that keeps its keys in the order they were added, which .NET Standard 2.1
/// lacks: the operations the library does on it. Internal, in the library's namespace, so a test
/// on .NET 10 sees .NET's.
/// </summary>
/// <typeparam name="TKey">Its keys.</typeparam>
/// <typeparam name="TValue">Its values.</typeparam>
internal sealed class OrderedDictionary<TKey, TValue> : IReadOnlyDictionary<TKey, TValue>
    where TKey : notnull
{
    private readonly Dictionary<TKey, int> places = [];
    private readonly List<KeyValuePair<TKey, TValue>> items = [];

    /// <inheritdoc/>
    public int Count => items.Count;

    /// <inheritdoc/>
    public IEnumerable<TKey> Keys => items.ConvertAll(item => item.Key);

    /// <inheritdoc/>
    public IEnumerable<TValue> Values => items.ConvertAll(item => item.Value);

    /// <summary>The value at <paramref name="key"/>; set, a new key goes last.</summary>
    public TValue this[TKey key]
    {
        get => items[places[key]].Value;
        set
        {
            if (places.TryGetValue(key, out var place))
            {
                items[place] = new(key, value);
                return;
            }
            Add(key, value);
        }
    }

    /// <summary>Adds <paramref name="value"/> at <paramref name="key"/>, last; throws if it's there.</summary>
    public void Add(TKey key, TValue value)
    {
        places.Add(key, items.Count);
        items.Add(new(key, value));
    }

    /// <summary>Adds <paramref name="value"/> at <paramref name="key"/>, last, where it isn't there: whether it was added.</summary>
    public bool TryAdd(TKey key, TValue value)
    {
        if (places.ContainsKey(key))
        {
            return false;
        }
        Add(key, value);
        return true;
    }

    /// <summary>The key and value <paramref name="index"/>th in order.</summary>
    public KeyValuePair<TKey, TValue> GetAt(int index) => items[index];

    /// <inheritdoc/>
    public bool ContainsKey(TKey key) => places.ContainsKey(key);

    /// <inheritdoc/>
    public bool TryGetValue(TKey key, out TValue value)
    {
        if (places.TryGetValue(key, out var place))
        {
            value = items[place].Value;
            return true;
        }
        // .NET Standard 2.1's IReadOnlyDictionary doesn't say value may be null when it's
        // false, so this can't either: a caller reads value only when it's true
        value = default!;
        return false;
    }

    /// <inheritdoc/>
    public IEnumerator<KeyValuePair<TKey, TValue>> GetEnumerator() => items.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>.NET 5's read-only set, which .NET Standard 2.1 lacks: no type a Unity project has implements it.</summary>
/// <typeparam name="T">What it holds.</typeparam>
internal interface IReadOnlySet<T> : IReadOnlyCollection<T>
{
    /// <summary>Whether it holds <paramref name="item"/>.</summary>
    bool Contains(T item);
}
