using System;
using Proptastic.Choices;

namespace Proptastic;

/// <summary>The choices an item is: from its flag, if it has one, to its last.</summary>
internal readonly record struct Item(int From, int Length)
{
    internal bool Holds(int at) => at >= From && at < From + Length;
}

/// <summary>
/// Gathering and filling: a choice's value spread over the others of its bound, the item that held
/// it deleted, and what's left of a sum moved into the last item it fits.
/// </summary>
internal sealed partial class Shrinker
{
    /// <summary>Java's sums are signed, so no choice of a bound past the largest signed one is filled or gathered into.</summary>
    private const ulong LargestSummed = long.MaxValue;

    /// <summary>
    /// Empties each choice into the room the others of its bound have, up to their bound, and
    /// deletes the item that holds it: a sum of 5,000 of items up to 1,000 shrinks to five 1,000s.
    /// An item drawn from 1, whose choice is one less than its value, is spread as one more than
    /// its choice too.
    /// </summary>
    private bool GatherEach()
    {
        var progress = false;
        var from = Count;
        // From the last choice down to the second: the first has no flag before it.
        while (from > 1)
        {
            from--;
            if (from < Count && BoundAt(from) > 1 && ItemOf(from) is { } item)
            {
                progress = Gather(from, item) || progress;
            }
        }
        return progress;
    }

    /// <summary>The choice at <paramref name="from"/>, in <paramref name="item"/>, spread and the item deleted: its value alone where it has one, else one more than it.</summary>
    private bool Gather(int from, Item item) =>
        (Value(from) > 0 && Spread(from, item, 0)) || Spread(from, item, 1);

    /// <summary>
    /// The item the choice at <paramref name="from"/> is part of: the innermost element, entry or
    /// step that holds it, as the draws' spans say. Where no span says, the choice and its flag,
    /// the choice of bound 1 before it past any of bound 0; null if no flag is there.
    /// </summary>
    private Item? ItemOf(int from)
    {
        var spans = Current.Spans;
        if (spans.Innermost(from, ItemLabels) is { } span)
        {
            return new Item(spans.From(span), spans.Length(span));
        }
        var flag = from - 1;
        while (flag > 0 && BoundAt(flag) == 0)
        {
            flag--;
        }
        return BoundAt(flag) == 1 ? new Item(flag, from - flag + 1) : null;
    }

    /// <summary>
    /// The choice at <paramref name="from"/>'s value and <paramref name="extra"/> spread over the
    /// room the choices of its bound outside its item have, first come first filled, then the item
    /// deleted; nothing if they haven't room for it.
    /// </summary>
    private bool Spread(int from, Item item, ulong extra)
    {
        var bound = BoundAt(from);
        if (bound > LargestSummed)
        {
            return false;
        }
        Choice[] choices = [.. Current.Choices];
        var left = choices[from].Value + extra;
        for (var at = 0; at < choices.Length; at++)
        {
            if (!item.Holds(at) && choices[at].Bound == bound)
            {
                var moved = Math.Min(left, bound - choices[at].Value);
                choices[at] = choices[at] with { Value = choices[at].Value + moved };
                left -= moved;
            }
        }
        return left == 0 && Attempt(ChoiceLists.Without(choices, item.From, item.Length));
    }

    /// <summary>
    /// Moves as much of each choice as fits into the next of its bound, the last two first: items
    /// that must reach 1,500 shrink to 500 and 1,000 rather than 700 and 800.
    /// </summary>
    private bool FillLater()
    {
        var progress = false;
        for (var from = Count - 1; from >= 0; from--)
        {
            progress = FillNext(from) || progress;
        }
        return progress;
    }

    /// <summary>As much of the choice at <paramref name="from"/> as fits moved into the next of its bound.</summary>
    private bool FillNext(int from)
    {
        if (NextOfItsBound(from) is not { } to)
        {
            return false;
        }
        var moved = Math.Min(Value(from), BoundAt(to) - Value(to));
        return moved > 0 && AttemptValues((from, Value(from) - moved), (to, Value(to) + moved));
    }

    /// <summary>The next choice of the bound the one at <paramref name="at"/> has, a number's and not a flag's; null past the end.</summary>
    private int? NextOfItsBound(int at)
    {
        if (at >= Count)
        {
            return null;
        }
        var bound = BoundAt(at);
        if (bound < 2 || bound > LargestSummed)
        {
            return null;
        }
        for (var next = at + 1; next < Count; next++)
        {
            if (BoundAt(next) == bound)
            {
                return next;
            }
        }
        return null;
    }
}
