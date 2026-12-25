using System.Collections.Generic;

namespace Proptastic;

/// <summary>
/// Lists of values drawn from a domain, shortest first: made by <c>Lists(…)</c>. Each element past
/// the least is a choice of 1 then the element's own, and the list ends with a 0: so a
/// counterexample shrinks by dropping elements.
/// </summary>
/// <typeparam name="T">What each element is.</typeparam>
public sealed class Lists<T> : Sized<List<T>, Lists<T>>
{
    private readonly Domain<T> elements;

    internal Lists(Domain<T> elements, Sizing sizing)
        : base(sizing)
    {
        this.elements = elements;
    }

    internal override string? Refusal => Sizing.Refusal ?? elements.Refusal;

    internal override string Shape => $"Lists({elements.Shape}){Sizing.Shape}";

    internal override Lists<T> Resized(Sizing sizing) => new(elements, sizing);

    /// <summary>
    /// In a list's span, its least elements, then one more for each flag that comes up, to its
    /// most: each element in its own span, from its flag where it has one.
    /// </summary>
    /// <param name="source">The try's choices.</param>
    /// <returns>The list.</returns>
    public override List<T> Draw(Source source)
    {
        System.ArgumentNullException.ThrowIfNull(source);
        var depth = source.Sizing();
        var list = source.Open(Label.List);
        var drawn = new List<T>();
        while (drawn.Count < Sizing.Least)
        {
            drawn.Add(source.Draw(elements, Label.Element));
        }
        while (drawn.Count < Sizing.Most)
        {
            var flag = source.Mark;
            if (!source.Flag(Sizing.More))
            {
                break;
            }
            drawn.Add(source.Draw(elements, Label.Element, flag));
        }
        source.Close(list);
        source.Sized(depth, Label.List, drawn.Count);
        return drawn;
    }
}

/// <summary>
/// Sets of distinct values drawn from a domain, smallest first: made by <c>Sets(…)</c>. A value
/// drawn again is dropped; a set that can't reach its least size discards the try.
/// </summary>
/// <typeparam name="T">What each element is.</typeparam>
public sealed class Sets<T> : Sized<HashSet<T>, Sets<T>>
{
    private readonly Domain<T> elements;

    internal Sets(Domain<T> elements, Sizing sizing)
        : base(sizing)
    {
        this.elements = elements;
    }

    internal override string? Refusal => Sizing.Refusal ?? elements.Refusal;

    internal override string Shape => $"Sets({elements.Shape}){Sizing.Shape}";

    internal override Sets<T> Resized(Sizing sizing) => new(elements, sizing);

    /// <summary>
    /// In a set's span, values until it has its least, then one more for each flag that comes up,
    /// to its most: each in an element's span, from its flag where it has one.
    /// </summary>
    /// <param name="source">The try's choices.</param>
    /// <returns>The set.</returns>
    public override HashSet<T> Draw(Source source)
    {
        System.ArgumentNullException.ThrowIfNull(source);
        var depth = source.Sizing();
        var set = source.Open(Label.Set);
        var drawn = new HashSet<T>();
        var draws = 0;
        while (drawn.Count < Sizing.Least && Reaching.Reaches(draws++, Sizing.Least, "Sets(…)", source))
        {
            drawn.Add(source.Draw(elements, Label.Element));
        }
        while (drawn.Count >= Sizing.Least && drawn.Count < Sizing.Most)
        {
            var flag = source.Mark;
            if (!source.Flag(Sizing.More))
            {
                break;
            }
            drawn.Add(source.Draw(elements, Label.Element, flag));
        }
        source.Close(set);
        source.Sized(depth, Label.Set, drawn.Count);
        return drawn;
    }
}

/// <summary>
/// Maps of distinct keys, each to a value, smallest first: made by <c>Maps(…)</c>. Each entry
/// draws its key, then its value; a key drawn again keeps its first value.
/// </summary>
/// <typeparam name="TKey">What each key is.</typeparam>
/// <typeparam name="TValue">What each value is.</typeparam>
public sealed class Maps<TKey, TValue> : Sized<Dictionary<TKey, TValue>, Maps<TKey, TValue>>
    where TKey : notnull
{
    private readonly Domain<TKey> keys;
    private readonly Domain<TValue> values;

    internal Maps(Domain<TKey> keys, Domain<TValue> values, Sizing sizing)
        : base(sizing)
    {
        (this.keys, this.values) = (keys, values);
    }

    internal override string? Refusal => Sizing.Refusal ?? keys.Refusal ?? values.Refusal;

    internal override string Shape => $"Maps({keys.Shape},{values.Shape}){Sizing.Shape}";

    internal override Maps<TKey, TValue> Resized(Sizing sizing) => new(keys, values, sizing);

    /// <summary>
    /// In a map's span, entries until it has its least, then one more for each flag that comes up,
    /// to its most: each in an entry's span, from its flag where it has one.
    /// </summary>
    /// <param name="source">The try's choices.</param>
    /// <returns>The map.</returns>
    public override Dictionary<TKey, TValue> Draw(Source source)
    {
        System.ArgumentNullException.ThrowIfNull(source);
        var depth = source.Sizing();
        var map = source.Open(Label.Map);
        var drawn = new Dictionary<TKey, TValue>();
        var draws = 0;
        while (drawn.Count < Sizing.Least && Reaching.Reaches(draws++, Sizing.Least, "Maps(…)", source))
        {
            Entry(source, source.Mark, drawn);
        }
        while (drawn.Count >= Sizing.Least && drawn.Count < Sizing.Most)
        {
            var flag = source.Mark;
            if (!source.Flag(Sizing.More))
            {
                break;
            }
            Entry(source, flag, drawn);
        }
        source.Close(map);
        source.Sized(depth, Label.Map, drawn.Count);
        return drawn;
    }

    /// <summary>One entry, in its span from <paramref name="from"/>: its key then its value, kept unless the key is there already.</summary>
    private void Entry(Source source, int from, Dictionary<TKey, TValue> drawn)
    {
        var entry = source.Open(Label.Entry, from);
        var key = source.Draw(keys);
        var value = source.Draw(values);
        drawn.TryAdd(key, value);
        source.Close(entry);
    }
}

/// <summary>Whether a collection may draw again for its least.</summary>
internal static class Reaching
{
    /// <summary>
    /// Whether a collection may draw again for its least, having drawn <paramref name="draws"/>
    /// values toward <paramref name="least"/> distinct ones: once past 10 for each and 100 more
    /// (Java's), it rejects the try, <paramref name="by"/> the domain that couldn't, and may not.
    /// </summary>
    internal static bool Reaches(int draws, int least, string by, Source source)
    {
        if (draws > 10 * least + 100)
        {
            source.Reject(by);
            return false;
        }
        return true;
    }
}
