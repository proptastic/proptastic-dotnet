using System.Collections.Generic;
using System.Linq;
using Proptastic.Choices;

namespace Proptastic;

/// <summary>A run of choices: from <c>From</c> up to, not including, <c>To</c>.</summary>
internal readonly record struct Places(int From, int To)
{
    internal int Length => To - From;
}

/// <summary>Sorting: the items of a list, a map or a stateful test put in order, the simplest first.</summary>
internal sealed partial class Shrinker
{
    /// <summary>
    /// Puts the items of each list, map or stateful test in order, the one whose choices are
    /// lowest first, in one run. Where the order is part of what fails, each two side by side are
    /// tried alone instead. So are a record's fields and a property's draws.
    /// </summary>
    private bool SortItems()
    {
        var progress = false;
        for (var parent = 0; parent < Current.Spans.Count; parent++)
        {
            if (Sort(parent, ItemLabels))
            {
                progress = true;
            }
            else
            {
                progress = Sort(parent, [Label.Field]) || progress;
            }
        }
        // A property's draws, which no other span holds.
        return Sort(null, [Label.Draw]) || progress;
    }

    /// <summary>Puts the spans of <paramref name="kinds"/> straight inside <paramref name="parent"/> in order.</summary>
    private bool Sort(int? parent, Label[] kinds)
    {
        var items = PlacesIn(Current, parent, kinds);
        var sorted = InOrder(Current.Choices, items);
        if (sorted.SequenceEqual(items))
        {
            return false;
        }
        return Attempt(Rearranged(Current.Choices, items, sorted)) || SortPairs(parent, kinds);
    }

    /// <summary>Swaps each two spans of <paramref name="kinds"/> inside <paramref name="parent"/> side by side when the later is lower.</summary>
    private bool SortPairs(int? parent, Label[] kinds)
    {
        var progress = false;
        var items = PlacesIn(Current, parent, kinds);
        for (var at = 0; at + 1 < items.Count; at++)
        {
            if (Compare(Current.Choices, items[at], items[at + 1]) != Order.After)
            {
                continue;
            }
            List<Places> swapped = [.. items];
            (swapped[at], swapped[at + 1]) = (swapped[at + 1], swapped[at]);
            progress = Attempt(Rearranged(Current.Choices, items, swapped)) || progress;
            // A candidate that drew fewer spans may have left no such parent.
            if (parent is { } outer && outer >= Current.Spans.Count)
            {
                break;
            }
            items = PlacesIn(Current, parent, kinds);
        }
        return progress;
    }

    /// <summary>The items drawn straight inside the <paramref name="parent"/> span, without their flags.</summary>
    private List<Places> ItemsIn(int parent) => PlacesIn(Current, parent, ItemLabels);

    /// <summary>The items, the one whose choices are lowest first.</summary>
    private static List<Places> InOrder(Choice[] choices, List<Places> items) =>
        [.. items.Order(Comparer<Places>.Create((first, second) => Compare(choices, first, second) switch
        {
            Order.Before => -1,
            Order.After => 1,
            _ => 0,
        }))];

    /// <summary>By the items' choices' values in turn, a shorter one first where one starts the other.</summary>
    private static Order Compare(Choice[] choices, Places first, Places second) =>
        Simplicity.InTurn(ValuesOf(choices, first), ValuesOf(choices, second));

    private static ulong[] ValuesOf(Choice[] choices, Places places) =>
        [.. choices[places.From..places.To].Select(choice => choice.Value)];

    /// <summary>
    /// The spans of <paramref name="kinds"/> drawn straight inside the <paramref name="parent"/>
    /// span, an item without the flag that starts it.
    /// </summary>
    internal static List<Places> PlacesIn(Typed best, int? parent, Label[] kinds)
    {
        var spans = best.Spans;
        var flag = new Choice(1, 1);
        return [.. spans.Inside(parent, kinds).Select(span =>
        {
            var (from, to) = (spans.From(span), spans.To(span));
            var flagged = ItemLabels.Contains(spans.LabelOf(span)) && to - from > 1 && best.Choices[from] == flag;
            return new Places(flagged ? from + 1 : from, to);
        })];
    }

    /// <summary>The choices with <paramref name="items"/> in the order <paramref name="arranged"/>, what's between them left in place.</summary>
    private static Choice[] Rearranged(Choice[] choices, List<Places> items, List<Places> arranged)
    {
        var candidate = new List<Choice>();
        var past = 0;
        foreach (var (place, item) in items.Zip(arranged))
        {
            candidate.AddRange(choices[past..place.From]);
            candidate.AddRange(choices[item.From..item.To]);
            past = place.To;
        }
        candidate.AddRange(choices[past..]);
        return [.. candidate];
    }
}
