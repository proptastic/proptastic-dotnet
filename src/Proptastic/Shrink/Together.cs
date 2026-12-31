using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Choices;

namespace Proptastic;

/// <summary>
/// Two places changed in one step, tried once no pass and no relation between draws makes
/// progress (decision 202): an element deleted and the numbers past it lowered, as an index into a
/// list is one less once an element before it goes; an amount moved from a number to the next, as
/// where only their sum matters; a date-time moved to the last time of the next day nearer the
/// anchor (decision 227); and two neighbouring runs of choices swapped, as a tree's branches are.
/// Changing either place alone passes, so every other pass stops short of these.
/// Last, a number lowered while a later choice, under any bound, is raised (decision 203), as where
/// a tree's key can go to its simplest only if another takes its place; and a run of choices
/// deleted while one after it moves by one (decision 204), as a term's variable counts one binder
/// fewer once the binder goes. Each stops at the first step kept.
/// </summary>
internal sealed partial class Shrinker
{
    /// <summary>
    /// The most runs these moves take before they give up, and the most candidates one of them
    /// looks at, as a long input has very many pairs.
    /// </summary>
    internal const int MostTogether = 400;

    /// <summary>How far a number is lowered, to 0 or by one, and a later choice raised, in one step.</summary>
    private static readonly (bool ToZero, ulong Up)[] Trades = [(true, 1), (false, 1), (false, 2)];

    /// <summary>
    /// The first simpler failure from <paramref name="start"/>, which fails, that changing two
    /// places at once gives, or <paramref name="start"/>, within <paramref name="budget"/> runs of
    /// <paramref name="test"/>.
    /// </summary>
    internal static Shrunk Together(Typed start, Func<Choice[], Ran> test, int budget)
    {
        var together = new Shrinker(start, Math.Min(budget, MostTogether), test, nested: true);
        var progress = together.DeleteAndLower()
            || together.MoveToNext()
            || together.EndDaysNearer()
            || together.SwapNeighbours()
            || together.LowerAndRaise();
        if (!progress)
        {
            together.DeleteAndMove();
        }
        return new Shrunk(together.Current, together.Steps, together.Runs);
    }

    /// <summary>
    /// The most runs moving amounts takes in a turn before shrinking is stuck (decision 212):
    /// enough for a pair of 64-bit numbers, and little of the budget where a long list has many
    /// pairs and none helps.
    /// </summary>
    internal const int MostMoving = 100;

    /// <summary>
    /// An amount moved from a number to the next, again and again while it makes progress, for at
    /// most <see cref="MostMoving"/> runs: a turn before shrinking is stuck (decision 212).
    /// </summary>
    internal void MoveAmounts()
    {
        var whole = budget;
        budget = Math.Min(whole, Runs + MostMoving);
        while (MoveToNext())
        {
        }
        budget = whole;
    }

    /// <summary>The first of <paramref name="candidates"/> that fails and is simpler: whether one was.</summary>
    private bool FirstOf(IEnumerable<Choice[]> candidates) => candidates.Take(MostTogether).Any(Attempt);

    /// <summary>Each element deleted, with the numbers left lowered.</summary>
    private bool DeleteAndLower()
    {
        var (best, spans) = (Current.Choices, Current.Spans);
        return FirstOf(Enumerable.Range(0, spans.Count)
            .Where(span => spans.LabelOf(span) == Label.Element)
            .SelectMany(span => LoweredByOne(ChoiceLists.Without(best, spans.From(span), spans.Length(span)))));
    }

    /// <summary>Every number in <paramref name="left"/> lowered by one, then each one alone; nothing where there's none.</summary>
    private static IEnumerable<Choice[]> LoweredByOne(Choice[] left)
    {
        int[] numbers = [.. NumbersIn(left).Where(at => left[at].Value != 0)];
        if (numbers.Length == 0)
        {
            return [];
        }
        return new[] { numbers }.Concat(numbers.Select(at => new[] { at })).Select(places => Lowered(left, places));
    }

    private static Choice[] Lowered(Choice[] choices, int[] places)
    {
        Choice[] lowered = [.. choices];
        foreach (var at in places)
        {
            lowered[at] = lowered[at] with { Value = lowered[at].Value - 1 };
        }
        return lowered;
    }

    /// <summary>Where <paramref name="choices"/> has a number, a choice with more than two values, not a flag.</summary>
    private static IEnumerable<int> NumbersIn(Choice[] choices) =>
        Enumerable.Range(0, choices.Length).Where(at => choices[at].Bound > 1);

    /// <summary>
    /// An amount taken off each number and added to the next, where they mean alike: by twos,
    /// which keep a number's sign, then by ones.
    /// </summary>
    private bool MoveToNext()
    {
        int[] numbers = [.. NumbersIn(Current.Choices)];
        for (var next = 1; next < numbers.Length; next++)
        {
            var (first, second) = (numbers[next - 1], numbers[next]);
            if (Alike(first, second) && (MoveBetween(first, second, 2) || MoveBetween(first, second, 1)))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Whether the numbers at <paramref name="first"/> and <paramref name="second"/> mean alike, so
    /// an amount moves between them: drawn under one bound, or each a whole-number domain's own
    /// value of one type, with one most value and no value below 0 (decision 202). A date's day and
    /// its zone don't mean alike, nor an <c>int</c> that goes below 0 and one that doesn't.
    /// </summary>
    private bool Alike(int first, int second) =>
        BoundAt(first) == BoundAt(second)
        || (Current.KindAt(first) is { } one && Current.KindAt(second) is { } two && one.MovesWith(two));

    /// <summary>
    /// As many times <paramref name="step"/> taken off the choice at <paramref name="first"/> and
    /// added to the one at <paramref name="next"/> as still fails; <paramref name="next"/> stops at
    /// its bound, which an amount past it reaches.
    /// </summary>
    private bool MoveBetween(int first, int next, ulong step)
    {
        var (one, two, bound) = (Value(first), Value(next), BoundAt(next));
        var most = one / step;
        // Kept of the most steps kept back: 0 moves every step, most none.
        bool Moved(ulong kept)
        {
            var by = (most - kept) * step;
            return AttemptValues((first, one - by), (next, two + Math.Min(by, bound - two)));
        }
        return most != 0 && (Moved(0) || Halve(most, Moved));
    }

    /// <summary>
    /// How far below a day's place the next day nearer the anchor is: two while places step
    /// between the days either side of it, one past the end of the shorter side.
    /// </summary>
    private static readonly ulong[] Nearer = [2, 1];

    /// <summary>
    /// The last time on any day, past any time's bound, as the best's day may be a bound's own: a
    /// draw holds it to the day's.
    /// </summary>
    private static readonly Choice LastTime = new(ulong.MaxValue, ulong.MaxValue);

    /// <summary>
    /// Each date-time in turn moved to the next day nearer the anchor, at that day's last time:
    /// where that day fails only from some time on, its midnight passes, so neither the day nor
    /// the time goes lower alone (decision 227).
    /// </summary>
    private bool EndDaysNearer()
    {
        var progress = false;
        for (var nth = 0; nth < Current.Days.Count; nth++)
        {
            progress |= EndADayNearer(Current.Days[nth]);
        }
        return progress;
    }

    /// <summary>The day whose place is at <paramref name="day"/> moved nearer the anchor, and the time on it to the last.</summary>
    private bool EndADayNearer(int day)
    {
        var best = Current.Choices;
        var place = best[day];
        return FirstOf(Nearer
            .Where(by => by <= place.Value)
            .Select(by => (Choice[])[.. best[..day], place with { Value = place.Value - by }, LastTime, .. best[(day + 2)..]]));
    }

    /// <summary>
    /// Each two neighbouring runs of choices swapped, where they start under one bound, as two
    /// draws of one kind do, and that puts the smaller first. A date's day and its zone don't mean
    /// alike.
    /// </summary>
    private bool SwapNeighbours()
    {
        var best = Current.Choices;
        var count = best.Length;
        var swaps =
            from start in Enumerable.Range(0, count)
            from middle in Ends(start, count)
            where middle < count && best[start].Bound == best[middle].Bound
            from end in Ends(middle, count)
            let swapped = (Choice[])[.. best[middle..end], .. best[start..middle]]
            where Simplicity.InTurn(Values(swapped), Values(best[start..end])) == Order.Before
            select (Choice[])[.. best[..start], .. swapped, .. best[end..]];
        return FirstOf(swaps);
    }

    private static ulong[] Values(Choice[] choices) => [.. choices.Select(choice => choice.Value)];

    /// <summary>Each place a run from <paramref name="from"/> can end at, of <paramref name="count"/> choices.</summary>
    private static IEnumerable<int> Ends(int from, int count) =>
        Enumerable.Range(from + 1, Math.Min(count, from + LongestRun) - from);

    /// <summary>Each number that isn't 0 lowered, with each choice after it raised, within its bound.</summary>
    private bool LowerAndRaise()
    {
        var best = Current.Choices;
        int[] numbers = [.. NumbersIn(best).Where(at => best[at].Value != 0)];
        return FirstOf(Trades.SelectMany(trade => numbers
            .Where(at => LoweredBy(trade.ToZero, best[at].Value) != best[at].Value)
            .SelectMany(at => RaisedLater(best, at, trade))));
    }

    /// <summary>What <paramref name="value"/> is lowered to, itself where the trade leaves it: one lower than 1 is 0.</summary>
    private static ulong LoweredBy(bool toZero, ulong value) => toZero ? 0 : value == 1 ? 1 : value - 1;

    /// <summary><paramref name="best"/> with the number at <paramref name="at"/> lowered, and one choice after it raised.</summary>
    private static IEnumerable<Choice[]> RaisedLater(Choice[] best, int at, (bool ToZero, ulong Up) trade)
    {
        var lowered = ChoiceLists.With(best, at, LoweredBy(trade.ToZero, best[at].Value));
        return Enumerable.Range(at + 1, best.Length - at - 1)
            .Where(later => trade.Up <= best[later].Bound - best[later].Value)
            .Select(later => ChoiceLists.With(lowered, later, best[later].Value + trade.Up));
    }

    /// <summary>
    /// Each run of choices deleted, the longest first, with one choice after it one lower; then
    /// each with one after it one higher.
    /// </summary>
    private void DeleteAndMove()
    {
        var best = Current.Choices;
        if (!FirstOf(DeletedAnd(best, lower: true)))
        {
            FirstOf(DeletedAnd(best, lower: false));
        }
    }

    /// <summary>
    /// <paramref name="best"/> less each run of choices, the longest first, with each choice after
    /// it in turn one lower, or one higher; none that would wrap.
    /// </summary>
    private static IEnumerable<Choice[]> DeletedAnd(Choice[] best, bool lower)
    {
        var count = best.Length;
        var wraps = lower ? 0 : ulong.MaxValue;
        return
            from length in Enumerable.Range(1, LongestRun).Reverse()
            from end in Enumerable.Range(length, Math.Max(count - length + 1, 0))
            from at in Enumerable.Range(end, count - end)
            where best[at].Value != wraps
            let left = ChoiceLists.Without(Moved(best, at, lower), end - length, length)
            where !FindsAnEdge(left, best)
            select left;
    }

    /// <summary>
    /// <paramref name="best"/> with the choice at <paramref name="at"/> one lower or higher, past
    /// its bound too, which what's deleted may have held down: a draw holds it to its own.
    /// </summary>
    private static Choice[] Moved(Choice[] best, int at, bool lower)
    {
        Choice[] moved = [.. best];
        var value = lower ? best[at].Value - 1 : best[at].Value + 1;
        moved[at] = new Choice(value, Math.Max(best[at].Bound, value));
        return moved;
    }

    /// <summary>
    /// Whether the first choice <paramref name="left"/> changes of <paramref name="best"/> was
    /// <c>0/0</c>, which nothing but an edge changes: a draw that found none. An edge takes fewer
    /// choices, but reads no simpler.
    /// </summary>
    private static bool FindsAnEdge(Choice[] left, Choice[] best)
    {
        // Left is the shorter, so they differ within best.
        var same = 0;
        while (same < left.Length && left[same].Value == best[same].Value)
        {
            same++;
        }
        return best[same].Bound == 0;
    }
}
