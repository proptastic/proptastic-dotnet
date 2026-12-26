using System.Collections.Generic;
using System.Linq;

namespace Proptastic.Report;

/// <summary>
/// Where two values as a failure prints them differ, and a value with the parts that didn't matter
/// left out, as a pattern leaves them out: an element or a tuple's field as <c>_</c>, and a
/// record's property as <c>_</c> after its name, <c>Order { Symbol = _, Quantity = 11 }</c>
/// (decision 192). A way is the places, item by item, from the value to a part: a bracketed item,
/// or a field's value, its only item.
/// </summary>
internal static class Elision
{
    /// <summary>What a part left out is printed as.</summary>
    private const string Hole = "_";

    /// <summary>
    /// Where <paramref name="other"/> differs from <paramref name="value"/>: the way to the
    /// innermost part that holds every difference, empty when it's the whole; null when they're
    /// the same.
    /// </summary>
    internal static IReadOnlyList<int>? Differs(Spelled value, Spelled other) => (value, other) switch
    {
        (Text one, Text two) => one.Value == two.Value ? null : [],
        (Field one, Field two) when one.Prefix == two.Prefix => Within([(one.Value, two.Value)]),
        (Items one, Items two) when one.Open == two.Open && one.Close == two.Close && one.Each.Count == two.Each.Count =>
            Within([.. one.Each.Zip(two.Each)]),
        _ => [],
    };

    /// <summary>Where the items <paramref name="pairs"/> differ: the way into the one that does, empty if more than one does.</summary>
    private static IReadOnlyList<int>? Within(List<(Spelled First, Spelled Second)> pairs)
    {
        var differing = pairs
            .Select((pair, place) => (Place: place, Way: Differs(pair.First, pair.Second)))
            .Where(child => child.Way is not null)
            .Take(2)
            .ToList();
        return differing switch
        {
            [] => null,
            [(var place, { } way)] => [place, .. way],
            _ => [],
        };
    }

    /// <summary>
    /// The part at <paramref name="way"/> as an item that can be left out: an item in brackets, as
    /// it is, or the field a field's value is in; null for the whole, or anything else.
    /// </summary>
    internal static IReadOnlyList<int>? Elidable(Spelled value, IReadOnlyList<int> way)
    {
        if (way.Count == 0 || Part(value, way) is null)
        {
            return null;
        }
        var outer = way.Take(way.Count - 1).ToList();
        return Part(value, outer) switch
        {
            Items => way,
            Field when outer.Count > 0 && Part(value, outer.Take(outer.Count - 1).ToList()) is Items => outer,
            _ => null,
        };
    }

    /// <summary><paramref name="value"/> with the parts at <paramref name="ways"/> left out, each as <c>_</c>.</summary>
    internal static Spelled Elided(Spelled value, IReadOnlyList<IReadOnlyList<int>> ways)
    {
        if (ways.Count == 0)
        {
            return value;
        }
        return value switch
        {
            Items items => items with { Each = [.. items.Each.Select((item, place) => ElidedItem(item, place, ways))] },
            Field field => field with { Value = Elided(field.Value, Inside(ways, 0)) },
            _ => value,
        };
    }

    private static Spelled ElidedItem(Spelled item, int place, IReadOnlyList<IReadOnlyList<int>> ways)
    {
        if (!ways.Any(way => way is [var only] && only == place))
        {
            return Elided(item, Inside(ways, place));
        }
        return item is Field field ? field with { Value = new Text(Hole) } : new Text(Hole);
    }

    /// <summary>The ways that lead inside the item at <paramref name="place"/>, from it.</summary>
    private static List<IReadOnlyList<int>> Inside(IReadOnlyList<IReadOnlyList<int>> ways, int place) =>
        [.. ways.Where(way => way.Count > 1 && way[0] == place).Select(way => (IReadOnlyList<int>)[.. way.Skip(1)])];

    /// <summary>
    /// The part of <paramref name="value"/> at <paramref name="way"/>, on one line as a failure
    /// prints it; null where there's none, as a value of another shape has other items.
    /// </summary>
    internal static string? Item(Spelled value, IReadOnlyList<int> way) => Part(value, way)?.Flat;

    /// <summary>The part <paramref name="way"/> leads to, item by item; null where it leads nowhere.</summary>
    private static Spelled? Part(Spelled value, IReadOnlyList<int> way)
    {
        var part = value;
        foreach (var place in way)
        {
            part = part switch
            {
                Items items when place < items.Each.Count => items.Each[place],
                Field field when place == 0 => field.Value,
                _ => null,
            };
            if (part is null)
            {
                return null;
            }
        }
        return part;
    }
}
