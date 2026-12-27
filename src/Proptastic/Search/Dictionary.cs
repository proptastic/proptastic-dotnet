using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Choices;
using Proptastic.Random;

namespace Proptastic.Search;

/// <summary>
/// The values a search's inputs were compared with (decision 71): the numbers and strings the
/// rewritten code's comparisons kept, each counted, at most 4,096 of each. A change from it puts
/// one of the 16 most counted into an input where it fits: a number into a draw of a domain that
/// says the choices that draw it, as an int's 1000 is choice 1999, else into a choice whose bound
/// holds it, a negative one in two's complement into a choice 8, 16, 32 or 64 bits wide; a string
/// over a draw of a string's domain.
/// </summary>
internal sealed class Dictionary
{
    /// <summary>The values kept at most; past it, the least compared go.</summary>
    internal const int Most = 4_096;

    /// <summary>How many of the most compared values a change picks among.</summary>
    internal const int Top = 16;

    /// <summary>The widths a negative compared number is put into a choice at, in two's complement.</summary>
    private static readonly int[] Widths = [8, 16, 32, 64];

    private readonly Dictionary<long, int> numbers = [];
    private readonly Dictionary<string, int> texts = new(System.StringComparer.Ordinal);

    internal bool IsEmpty => numbers.Count == 0 && texts.Count == 0;

    /// <summary>
    /// Counts what an input's comparisons kept. A constant the code compares with comes up input
    /// after input, while the input's own side changes with it, so the most compared are worth most.
    /// A string not yet written, null, is passed over.
    /// </summary>
    internal void Add(System.ReadOnlySpan<long> compared, System.ReadOnlySpan<string?> said)
    {
        foreach (var number in compared)
        {
            Count(numbers, number);
        }
        foreach (var text in said)
        {
            if (text is not null)
            {
                Count(texts, text);
            }
        }
    }

    private static void Count<T>(Dictionary<T, int> counts, T value)
        where T : notnull
    {
        counts[value] = counts.GetValueOrDefault(value) + 1;
        if (counts.Count > Most)
        {
            counts.Remove(counts.MinBy(count => count.Value).Key);
        }
    }

    /// <summary><paramref name="from"/> with a compared number or string put in, by the draws <paramref name="fits"/> made it, or as it was where none fits.</summary>
    internal Choice[] Into(Splittable random, Choice[] from, IReadOnlyList<Fit> fits)
    {
        if (IsEmpty)
        {
            return from;
        }
        var text = texts.Count > 0 && (numbers.Count == 0 || random.NextBoolean());
        return text ? Text(random, from, fits) : Number(random, from, fits);
    }

    private Choice[] Number(Splittable random, Choice[] from, IReadOnlyList<Fit> fits)
    {
        var number = Pick(random, numbers);
        var places = new List<(int From, int To, IReadOnlyList<ulong> Choices)>();
        var drawn = new HashSet<int>();
        foreach (var fit in fits.Where(fit => fit.To <= from.Length))
        {
            drawn.UnionWith(Enumerable.Range(fit.From, fit.To - fit.From));
            if (fit.Domain.Fitted(number) is { } choices)
            {
                places.Add((fit.From, fit.To, choices));
            }
        }
        for (var at = 0; at < from.Length; at++)
        {
            if (!drawn.Contains(at) && Fitted(number, from[at].Bound) is { } choice)
            {
                places.Add((at, at + 1, [choice]));
            }
        }
        return places.Count == 0 ? from : Spliced(from, places[random.Below(places.Count)]);
    }

    private Choice[] Text(Splittable random, Choice[] from, IReadOnlyList<Fit> fits)
    {
        var text = Pick(random, texts);
        List<(int From, int To, IReadOnlyList<ulong> Choices)> places =
        [
            .. fits.Where(fit => fit.To <= from.Length)
                .SelectMany(fit => fit.Domain.Fitted(text) is { } choices
                    ? [(fit.From, fit.To, choices)]
                    : Array.Empty<(int From, int To, IReadOnlyList<ulong> Choices)>()),
        ];
        return places.Count == 0 ? from : Spliced(from, places[random.Below(places.Count)]);
    }

    /// <summary><paramref name="from"/> with the choices of <paramref name="place"/> written over its span, any value replaying within its choice's own bound.</summary>
    private static Choice[] Spliced(Choice[] from, (int From, int To, IReadOnlyList<ulong> Choices) place) =>
        [.. from[..place.From], .. place.Choices.Select(value => new Choice(value, ulong.MaxValue)), .. from[place.To..]];

    /// <summary>
    /// <paramref name="number"/> as a choice of <paramref name="bound"/>: as it is where the bound
    /// holds it, or, negative, in two's complement where the choice is 8, 16, 32 or 64 bits wide
    /// and holds it so, as a byte compared signed is; null where it can't be, and for a flag's.
    /// </summary>
    internal static ulong? Fitted(long number, ulong bound)
    {
        if (bound == 1)
        {
            return null;
        }
        if (number >= 0)
        {
            return (ulong)number <= bound ? (ulong)number : null;
        }
        foreach (var width in Widths)
        {
            var all = width == 64 ? ulong.MaxValue : (1UL << width) - 1;
            if (bound == all && (width == 64 || number >= -(1L << (width - 1))))
            {
                return unchecked((ulong)number) & all;
            }
        }
        return null;
    }

    /// <summary>One of the most compared values, each as likely.</summary>
    private static T Pick<T>(Splittable random, Dictionary<T, int> counts)
        where T : notnull
    {
        var top = counts.OrderByDescending(count => count.Value).Take(Top).Select(count => count.Key).ToList();
        return top[random.Below(top.Count)];
    }
}
