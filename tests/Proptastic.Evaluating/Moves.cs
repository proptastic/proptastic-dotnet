using System;
using System.Collections.Generic;
using System.Linq;

namespace Proptastic.Evaluating;

/// <summary>A kind of change, and the choices after it.</summary>
internal sealed record Closer(string Kind, ulong[] Choices);

/// <summary>
/// What would have taken a stuck shrink further: the least change to the choices it stopped at,
/// of a few kinds, that still fails and is simpler. It names the gap; the shrinker isn't told.
/// </summary>
internal static class Moves
{
    /// <summary>The most candidates tried before giving up on a shrink, as a long input has very many.</summary>
    private const int Most = 60_000;

    /// <summary>How many of the lowest values a choice is changed to, and how far to each side of its own.</summary>
    private static readonly (ulong Lowest, ulong Near) Near = (4, 2);

    private static readonly (ulong Lowest, ulong Near) Few = (2, 0);

    /// <summary>
    /// The first change to <paramref name="values"/> that <paramref name="fails"/>, which also asks
    /// that it be simpler: from the kinds that touch the fewest places to those that touch the most.
    /// </summary>
    internal static Closer? Closer(ulong[] values, Func<ulong[], bool> fails)
    {
        var tried = 0;
        foreach (var (kind, candidates) in Kinds(values))
        {
            foreach (var candidate in candidates)
            {
                if (tried >= Most)
                {
                    return null;
                }
                tried++;
                if (fails(candidate))
                {
                    return new Closer(kind, candidate);
                }
            }
        }
        return null;
    }

    /// <summary>Each kind of change to <paramref name="values"/>, in the order they're tried, with its candidates.</summary>
    private static IEnumerable<(string Kind, IEnumerable<ulong[]> Candidates)> Kinds(ulong[] values)
    {
        yield return ("one changed", Changed(values, 1, Near));
        yield return ("a run deleted", Deleted(values));
        yield return ("equals changed together", EqualsChanged(values));
        yield return ("two changed", Changed(values, 2, Near));
        yield return ("a run deleted, one changed", Deleted(values).SelectMany(left => Changed(left, 1, Near)));
        yield return ("three changed", Changed(values, 3, Few));
        yield return ("a run deleted, two changed", Deleted(values).SelectMany(left => Changed(left, 2, Few)));
    }

    /// <summary><paramref name="values"/> with each <paramref name="count"/> of its places changed, to each value in <paramref name="reach"/>.</summary>
    private static IEnumerable<ulong[]> Changed(ulong[] values, int count, (ulong Lowest, ulong Near) reach) =>
        ChangedFrom(values, 0, count, reach);

    private static IEnumerable<ulong[]> ChangedFrom(ulong[] values, int from, int count, (ulong Lowest, ulong Near) reach)
    {
        if (count == 0)
        {
            yield return values;
            yield break;
        }
        for (var at = from; at < values.Length; at++)
        {
            foreach (var other in Others(values[at], reach))
            {
                var next = (ulong[])values.Clone();
                next[at] = other;
                foreach (var changed in ChangedFrom(next, at + 1, count - 1, reach))
                {
                    yield return changed;
                }
            }
        }
    }

    private static List<ulong> Others(ulong value, (ulong Lowest, ulong Near) reach)
    {
        var low = value < reach.Near ? 0 : value - reach.Near;
        var high = value > ulong.MaxValue - reach.Near ? ulong.MaxValue : value + reach.Near;
        var all = new SortedSet<ulong>();
        for (ulong each = 0; each <= reach.Lowest; each++)
        {
            all.Add(each);
        }
        for (var each = low; ; each++)
        {
            all.Add(each);
            if (each == high)
            {
                break;
            }
        }
        all.Remove(value);
        return [.. all];
    }

    /// <summary><paramref name="values"/> with each value that is in several places lowered in all of them.</summary>
    private static IEnumerable<ulong[]> EqualsChanged(ulong[] values) =>
        values.Distinct().Order()
            .SelectMany(value => Others(value, Near).Where(other => other < value).Select(other => (value, other)))
            .Select(pair => values.Select(one => one == pair.value ? pair.other : one).ToArray());

    /// <summary><paramref name="values"/> with each run of them deleted, the longest first.</summary>
    private static IEnumerable<ulong[]> Deleted(ulong[] values)
    {
        for (var length = values.Length; length >= 1; length--)
        {
            for (var at = 0; at <= values.Length - length; at++)
            {
                yield return [.. values.Take(at), .. values.Skip(at + length)];
            }
        }
    }
}
