using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Choices;

namespace Proptastic;

/// <summary>
/// Every number made its rank among those of its bound, all in one step (decision 203): numbers
/// that only have to stay in order, such as the keys of a tree, go down a notch at a time when
/// each is lowered alone, as the next one is in the way.
/// </summary>
internal sealed partial class Shrinker
{
    /// <summary>
    /// The best with its odd and its even numbers ranked apart, which keeps each whole number's
    /// sign and their order, as choices step between the signs; else ranked together. Neither
    /// where it changes nothing.
    /// </summary>
    private void Renumber()
    {
        foreach (var parities in (ulong[])[2, 1])
        {
            var ranked = Renumbering.Ranked(Current.Choices, parities);
            if (!ranked.AsSpan().SequenceEqual(Current.Choices) && Attempt(ranked))
            {
                return;
            }
        }
    }
}

/// <summary>Numbers ranked among those of their kind.</summary>
internal static class Renumbering
{
    /// <summary>Numbers ranked together: those of one bound, and of one parity where the two are apart.</summary>
    private readonly record struct Kind(ulong Bound, ulong Parity);

    /// <summary>
    /// <paramref name="choices"/> with each made its rank among those of its kind, its bound and,
    /// where <paramref name="parities"/> is 2, its parity: 0 stays 0, and a flag as it is.
    /// </summary>
    internal static Choice[] Ranked(IReadOnlyList<Choice> choices, ulong parities)
    {
        var kinds = choices.Select(choice => KindOf(choice, parities)).Distinct()
            .ToDictionary(kind => kind, kind => Alike(choices, kind, parities));
        return [.. choices.Select(choice => Rank(choice, parities, kinds))];
    }

    private static Kind KindOf(Choice choice, ulong parities) => new(choice.Bound, choice.Value % parities);

    /// <summary>Each different number of <paramref name="kind"/>, the lowest first: 0 among the even, whether or not it's there.</summary>
    private static List<ulong> Alike(IReadOnlyList<Choice> choices, Kind kind, ulong parities)
    {
        var those = choices.Where(choice => KindOf(choice, parities) == kind).Select(choice => choice.Value);
        IEnumerable<ulong> least = kind.Parity == 0 ? [0] : [];
        return [.. least.Concat(those).Distinct().Order()];
    }

    private static Choice Rank(Choice choice, ulong parities, Dictionary<Kind, List<ulong>> kinds)
    {
        var kind = KindOf(choice, parities);
        var below = (ulong)kinds[kind].BinarySearch(choice.Value);
        return choice with { Value = (below * parities) + kind.Parity };
    }
}
