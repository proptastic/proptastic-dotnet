using System.Collections.Generic;
using System.Linq;
using Proptastic.Report;

namespace Proptastic.Explain;

/// <summary>
/// Which parts of a shrunk counterexample's values mattered (decision 192): decision 60's check
/// taken inside a value. Each field of a record and each element of a list, outermost first and at
/// most 16, is drawn as its simplest value, then afresh <c>PROPTASTIC_REDRAWS</c> times, everything
/// else held as shrinking left it. A part for which every counted try still fails as the shrunk
/// input did, and which only ever changed that part of the value as the failure shows it, didn't
/// matter, and the counterexample leaves it out: <c>[_, _, 0]</c>. Parts that each didn't matter
/// alone are drawn afresh together once more, and are left out only if the failure holds for any
/// of them at once.
/// <para>
/// What's left out has to be the part's alone (decision 217). A list of versions, each made from a
/// major and a minor number, shows one item for both: where only the minor didn't matter,
/// <c>[_]</c> would say any version fails. So everything beside the part is drawn afresh as well,
/// and an item that changes then is kept.
/// </para>
/// </summary>
internal static class Parts
{
    /// <summary>The most parts checked in one failure, the outermost first.</summary>
    internal const int Most = 16;

    /// <summary>Mixed into the run's seed for the streams a part is drawn afresh from: every edition's constant.</summary>
    private const ulong Key = 0x7061_7274_735F_6F66;

    /// <summary>Mixed into the run's seed for the streams what's beside a part is drawn afresh from: every edition's constant.</summary>
    private const ulong BesideKey = 0x6265_7369_6465_7331;

    /// <summary>Mixed into the run's seed for the stream the parts are drawn afresh from together.</summary>
    private const ulong TogetherKey = 0x746F_6765_7468_6572;

    /// <summary>
    /// Each draw with its parts that didn't matter left out, null for a draw whose parts all
    /// mattered; <paramref name="shrunk"/> is each draw as the shrunk input prints it, and its
    /// spans. The draws at <paramref name="free"/> didn't matter as a
    /// whole, and <c>fails for any</c> says so, so their parts aren't checked: <c>[_]</c> beside it
    /// would say it twice.
    /// </summary>
    internal static IReadOnlyList<Spelled?> Elided(Redrawing redrawing, (IReadOnlyList<Spelled> Drawn, Spans Spans) shrunk, IReadOnlyList<int> free)
    {
        if (redrawing.Redraws == 0)
        {
            return [];
        }
        var leftOut = Alone(redrawing, shrunk, free);
        if (leftOut.Count > 1 && !Together(redrawing, leftOut))
        {
            leftOut.Clear();
        }
        return [.. shrunk.Drawn.Select((form, draw) => WaysInto(leftOut, draw) is { Count: > 0 } ways ? Elision.Elided(form, ways) : null)];
    }

    /// <summary>The parts that each didn't matter alone, outside the draws at <paramref name="free"/> and the parts found before them.</summary>
    private static List<Found> Alone(Redrawing redrawing, (IReadOnlyList<Spelled> Drawn, Spans Spans) shrunk, IReadOnlyList<int> free)
    {
        var (drawn, spans) = shrunk;
        var draws = spans.Inside(null, Label.Draw);
        var freeSpans = free.Select(place => draws[place]).ToList();
        var leftOut = new List<Found>();
        foreach (var span in Candidates(spans))
        {
            if (freeSpans.Any(draw => Holds(spans, draw, span)) || leftOut.Any(found => found.Holds(spans, span)))
            {
                continue;
            }
            if (FreePart(redrawing, drawn, HoleAt(spans, span), span) is { } found
                && OwnsItsItem(redrawing, (drawn, found), Beside(spans, span), span))
            {
                leftOut.Add(found);
            }
        }
        return leftOut;
    }

    /// <summary>
    /// Whether the item the part <c>Found</c> changed is its alone: with everything
    /// <paramref name="beside"/> it drawn afresh, as often as the redraws say, the item reads as it
    /// does in <c>Drawn</c> each time, at least half of them drawn. The check isn't run: only what
    /// the draws make is asked.
    /// </summary>
    private static bool OwnsItsItem(Redrawing redrawing, (IReadOnlyList<Spelled> Drawn, Found Found) held, List<Hole> beside, int span)
    {
        var (drawn, found) = held;
        var stream = redrawing.Stream(BesideKey, span);
        var item = Elision.Item(drawn[found.Draw], found.Way);
        var read = 0;
        for (var at = 0; at < redrawing.Redraws; at++)
        {
            var holes = beside.Select(hole => hole with { Seed = stream.Next() }).ToList();
            if (redrawing.Drawn(Source.Holed(redrawing.Shrunk, holes)) is not { } forms)
            {
                continue;
            }
            if (found.Draw >= forms.Count || Elision.Item(forms[found.Draw], found.Way) is not { } again || again != item)
            {
                return false;
            }
            read++;
        }
        return redrawing.Enough(read);
    }

    /// <summary>
    /// What's beside <paramref name="span"/> in its draw, in the order drawn: at each span it's
    /// inside, the other spans that one holds.
    /// </summary>
    private static List<Hole> Beside(Spans spans, int span)
    {
        var around = new HashSet<int>();
        for (var outer = spans.Parent(span); outer is { } inside; outer = spans.Parent(inside))
        {
            around.Add(inside);
        }
        return [.. Enumerable.Range(0, spans.Count)
            .Where(other => spans.Parent(other) is { } parent && around.Contains(parent))
            .Where(other => other != span && !around.Contains(other))
            .Select(other => HoleAt(spans, other))];
    }

    /// <summary>The part at the span <paramref name="span"/>, as a hole drawn as its simplest value.</summary>
    private static Hole HoleAt(Spans spans, int span) =>
        new(spans.From(span), spans.To(span), spans.LabelOf(span), spans.Depth(span), null);

    /// <summary>The ways into draw <paramref name="draw"/>'s form of the parts left out of it.</summary>
    private static List<IReadOnlyList<int>> WaysInto(List<Found> leftOut, int draw) =>
        [.. leftOut.Where(found => found.Draw == draw).Select(found => found.Way)];

    /// <summary>
    /// The spans that are parts of a value, outermost first: each field of a record, and each
    /// element of a list. A set's elements, a map's entries and a string's characters aren't, as
    /// their order or their text isn't theirs alone to change.
    /// </summary>
    private static IEnumerable<int> Candidates(Spans spans) =>
        Enumerable.Range(0, spans.Count)
            .Where(span => IsPart(spans, span) && spans.Length(span) > 0)
            .OrderBy(spans.Depth)
            .Take(Most);

    private static bool IsPart(Spans spans, int span) => (spans.LabelOf(span), spans.Parent(span)) switch
    {
        (Label.Field, { } record) => spans.LabelOf(record) == Label.Record,
        (Label.Element, { } list) => spans.LabelOf(list) == Label.List,
        _ => false,
    };

    /// <summary>Whether the span <paramref name="inner"/> lies within <paramref name="outer"/>.</summary>
    private static bool Holds(Spans spans, int outer, int inner) =>
        spans.From(outer) <= spans.From(inner) && spans.To(inner) <= spans.To(outer);

    /// <summary>
    /// The part at <paramref name="hole"/>, if it didn't matter: drawn as its simplest value, then
    /// afresh, every counted try failed as the shrunk input did, at least half counted, and each
    /// that changed the value changed only the one item, the same in each.
    /// </summary>
    private static Found? FreePart(Redrawing redrawing, IReadOnlyList<Spelled> drawn, Hole hole, int span)
    {
        var stream = redrawing.Stream(Key, span);
        var tally = new Tally(drawn);
        for (var at = 0; at <= redrawing.Redraws; at++)
        {
            var outcome = redrawing.Tried([hole with { Seed = Redrawing.SeedAt(at, ref stream) }]);
            if (outcome.Came == Came.Passed || (outcome.Came == Came.Failed && !tally.Count(outcome.Forms)))
            {
                return null;
            }
        }
        return tally.Place is var (draw, way) && redrawing.Enough(tally.Counted) ? new Found(hole, draw, way) : null;
    }

    /// <summary>Whether the parts <paramref name="leftOut"/>, drawn afresh all at once, still fail as the shrunk input did every counted time.</summary>
    private static bool Together(Redrawing redrawing, List<Found> leftOut)
    {
        var stream = redrawing.Stream(TogetherKey, 0);
        var counted = 0;
        for (var at = 0; at < redrawing.Redraws; at++)
        {
            var outcome = redrawing.Tried([.. leftOut.Select(found => found.Hole with { Seed = stream.Next() })]);
            if (outcome.Came == Came.Passed)
            {
                return false;
            }
            counted += outcome.Came == Came.Failed ? 1 : 0;
        }
        return redrawing.Enough(counted);
    }

    /// <summary>A part that didn't matter: where it is, and the draw and the way to it in that draw's form.</summary>
    private sealed record Found(Hole Hole, int Draw, IReadOnlyList<int> Way)
    {
        /// <summary>Whether <paramref name="span"/> is inside this part, so is left out with it.</summary>
        internal bool Holds(Spans spans, int span) => Hole.From <= spans.From(span) && spans.To(span) <= Hole.To;
    }

    /// <summary>What the tries of a part showed: how many counted, and the one item they changed.</summary>
    private sealed class Tally(IReadOnlyList<Spelled> drawn)
    {
        internal int Counted { get; private set; }

        internal (int Draw, IReadOnlyList<int> Way)? Place { get; private set; }

        /// <summary>Counts a try that failed with <paramref name="redrawn"/>; false where it changed more than one item, or another than an earlier try.</summary>
        internal bool Count(IReadOnlyList<Spelled> redrawn)
        {
            Counted++;
            if (Changed(redrawn) is not var (unchanged, changed))
            {
                return false;
            }
            if (unchanged)
            {
                return true;
            }
            if (Place is { } kept && (kept.Draw != changed.Draw || !kept.Way.SequenceEqual(changed.Way)))
            {
                return false;
            }
            Place = changed;
            return true;
        }

        /// <summary>
        /// Where <paramref name="redrawn"/> changed the shrunk input's forms: nothing, or the draw
        /// and the item in it as it can be left out; null where it changed more, or the whole of a
        /// draw, which no item stands for.
        /// </summary>
        private (bool Unchanged, (int Draw, IReadOnlyList<int> Way) Item)? Changed(IReadOnlyList<Spelled> redrawn)
        {
            if (drawn.Count != redrawn.Count)
            {
                return null;
            }
            var differing = drawn.Select((form, draw) => (Draw: draw, Way: Elision.Differs(form, redrawn[draw])))
                .Where(each => each.Way is not null)
                .Take(2)
                .ToList();
            return differing switch
            {
                [] => (true, (0, [])),
                [(var draw, { } way)] when Elision.Elidable(drawn[draw], way) is { } item => (false, (draw, item)),
                _ => null,
            };
        }
    }
}
