using System.Collections.Generic;
using System.Linq;

namespace Proptastic.Explain;

/// <summary>
/// Which of a shrunk counterexample's draws mattered (decisions 60 and 197). Each draw in turn is
/// drawn as its simplest value, every choice 0, then afresh <c>PROPTASTIC_REDRAWS</c> times, from a
/// stream of its own keyed on the run's seed, the others held as shrinking left them. A draw for
/// which every counted try still fails as the shrunk input did didn't matter, and the failure says
/// so: <c>fails for any: xs</c>. A try a filter rejects isn't counted, and fewer than half counted
/// say nothing.
/// </summary>
internal static class Draws
{
    /// <summary>Mixed into the run's seed for the draws' fresh streams: every edition's constant.</summary>
    private const ulong Key = 0x9E37_79B9_7F4A_7C15;

    /// <summary>The places of the draws that fail whatever their value, by <paramref name="spans"/>, the shrunk input's.</summary>
    internal static IReadOnlyList<int> Free(Redrawing redrawing, Spans spans)
    {
        if (redrawing.Redraws == 0)
        {
            return [];
        }
        var draws = spans.Inside(null, Label.Draw);
        return [.. Enumerable.Range(0, draws.Count).Where(place =>
            AlwaysFails(redrawing, new Hole(spans.From(draws[place]), spans.To(draws[place]), Label.Draw, 0, null), place))];
    }

    /// <summary>The draws at <paramref name="places"/> as a failure names them: by <paramref name="names"/>, else <c>value 2 of 3</c>, or <c>the value</c> for one draw.</summary>
    internal static string Named(IEnumerable<int> places, IReadOnlyList<string?> names) =>
        string.Join(", ", places.Select(place => names[place] ?? (names.Count == 1 ? "the value" : $"value {place + 1} of {names.Count}")));

    /// <summary>
    /// The draw with no name the <c>!</c> line names, as the failure names it: the first such
    /// among those <c>fails for any</c> names, where it points the reader, else the first of all
    /// (decisions 187 and 189). None for one draw, nothing to tell it from, nor when every draw
    /// has a name.
    /// </summary>
    internal static string? Unnamed(IReadOnlyList<int> free, IReadOnlyList<string?> names)
    {
        if (names.Count < 2)
        {
            return null;
        }
        var bare = free.Where(place => names[place] is null).Order()
            .Concat(Enumerable.Range(0, names.Count).Where(place => names[place] is null));
        return bare.Any() ? Named([bare.First()], names) : null;
    }

    /// <summary>Whether every counted try fails as the shrunk input did with the draw at <paramref name="hole"/> drawn afresh, at least half counted.</summary>
    private static bool AlwaysFails(Redrawing redrawing, Hole hole, int place)
    {
        var stream = redrawing.Stream(Key, place);
        var counted = 0;
        for (var at = 0; at <= redrawing.Redraws; at++)
        {
            var outcome = redrawing.Tried([hole with { Seed = Redrawing.SeedAt(at, ref stream) }]);
            if (outcome.Came == Came.Passed)
            {
                return false;
            }
            counted += outcome.Came == Came.Failed ? 1 : 0;
        }
        return redrawing.Enough(counted);
    }
}
