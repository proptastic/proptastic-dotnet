using Proptastic.Choices;

namespace Proptastic;

/// <summary>
/// Deletions that take something else with them: an element's value with the flag that starts the
/// next element, and an item with one off the size picked for its list.
/// </summary>
internal sealed partial class Shrinker
{
    /// <summary>
    /// Deletes each element's value with the flag that starts the element after it, so the next
    /// element's value takes its place, where neither element's deletion alone fails.
    /// </summary>
    private bool MergeElements()
    {
        var progress = false;
        var span = 0;
        while (span < Current.Spans.Count)
        {
            var spans = Current.Spans;
            var (from, to) = (spans.From(span), spans.To(span));
            // An element another starts right after: its flag is there, so before the end.
            var merges = spans.LabelOf(span) == Label.Element && StartsElement(to);
            // The spans are the candidate's once one merges: the one at this place is the next to try.
            if (merges && Merge(from, to))
            {
                progress = true;
            }
            else
            {
                span++;
            }
        }
        return progress;
    }

    /// <summary>
    /// Lowers a size picked just before its list by one, with one of the list's items deleted:
    /// under a <c>FlatMap</c> that sizes a list, a lower size alone drops the last item, which may
    /// be the one that fails, and deleting an item alone leaves the list short.
    /// </summary>
    private bool LowerSizes()
    {
        var progress = false;
        var (parent, item) = (0, 0);
        while (parent < Current.Spans.Count)
        {
            if (LowerSize(parent, item) is not { } lowered)
            {
                (parent, item) = (parent + 1, 0);
                continue;
            }
            if (Attempt(lowered))
            {
                progress = true;
            }
            else
            {
                item++;
            }
        }
        return progress;
    }

    /// <summary>
    /// The best with <paramref name="parent"/>'s size, the choice just before it, one lower and its
    /// <paramref name="item"/> deleted; null once every item has been tried, where no size can go
    /// lower, or where there's none.
    /// </summary>
    private Choice[]? LowerSize(int parent, int item)
    {
        var size = Current.Spans.From(parent) - 1;
        var places = ItemsIn(parent);
        if (size < 0 || item >= places.Count)
        {
            return null;
        }
        var place = places[item];
        var lowered = ChoiceLists.Without(Current.Choices, place.From, place.Length);
        if (lowered[size].Value == 0)
        {
            return null;
        }
        lowered[size] = lowered[size] with { Value = lowered[size].Value - 1 };
        return lowered;
    }

    /// <summary>
    /// Deletes the element at <paramref name="from"/>, up to <paramref name="to"/>, where the next
    /// element's flag is, its value with that flag: after the element's own flag, or from its start,
    /// as an element drawn with none does.
    /// </summary>
    private bool Merge(int from, int to) =>
        Attempt(ChoiceLists.Without(Current.Choices, from + 1, to - from))
        || Attempt(ChoiceLists.Without(Current.Choices, from, to + 1 - from));

    /// <summary>Whether an element's span starts at <paramref name="at"/>, after the one that ends there.</summary>
    private bool StartsElement(int at) =>
        Current.Spans.Innermost(at, Label.Element) is { } next && Current.Spans.From(next) == at;
}
