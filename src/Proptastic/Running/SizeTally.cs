using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Explain;

namespace Proptastic.Running;

/// <summary>
/// The sizes a run's counted tries drew, for its statistics (decision 100): a list's, set's or
/// map's elements, a byte string's bytes, a string's code points. A draw that is itself sized is
/// a row named by the draw, <c>xs</c>; the sized values inside one a row for each kind,
/// <c>strings in xs</c>, however deep. Each row is the 50th, 90th and 99th percentiles by nearest
/// rank, in the order of the draws, each draw's own row first, so two runs compare line for line.
/// </summary>
internal sealed class SizeTally
{
    /// <summary>Each row's sizes, by the draw and, for values inside it, their kind: how many values came out at each size.</summary>
    private readonly Dictionary<(int Draw, Label? Inside), SortedDictionary<int, long>> counts = [];

    /// <summary>The order each row first came in, which breaks ties between kinds inside one draw.</summary>
    private readonly List<(int Draw, Label? Inside)> order = [];

    /// <summary>Whether no sized value was drawn.</summary>
    internal bool IsEmpty => counts.Count == 0;

    /// <summary>Adds one counted try's sizes.</summary>
    internal void Add(IEnumerable<SizeDrawn> sizes)
    {
        foreach (var drawn in sizes)
        {
            var key = (drawn.Draw, drawn.Itself ? (Label?)null : drawn.Kind);
            if (!counts.TryGetValue(key, out var row))
            {
                counts[key] = row = [];
                order.Add(key);
            }
            row[drawn.Size] = row.GetValueOrDefault(drawn.Size) + 1;
        }
    }

    /// <summary>Each row by its label, each draw named as a failure names it, by <paramref name="names"/>.</summary>
    internal List<(string Label, int P50, int P90, int P99)> Rows(IReadOnlyList<string?> names) =>
        [.. order
            .OrderBy(key => key.Draw)
            .ThenBy(key => key.Inside is not null)
            .Select(key =>
            {
                var draw = Draws.Named([key.Draw], names);
                var label = key.Inside is { } kind ? $"{Plural(kind)} in {draw}" : draw;
                var row = counts[key];
                return (label, At(row, 50), At(row, 90), At(row, 99));
            })];

    /// <summary>The <paramref name="percent"/>th percentile of <paramref name="row"/>, by nearest rank: the least size with that share at or below it.</summary>
    internal static int At(SortedDictionary<int, long> row, int percent)
    {
        var all = row.Values.Sum();
        var rank = Math.Max(1, ((all * percent) + 99) / 100);
        var seen = 0L;
        foreach (var (size, count) in row)
        {
            seen += count;
            if (seen >= rank)
            {
                return size;
            }
        }
        return row.Keys.Last();
    }

    /// <summary>How a row names the values of <paramref name="kind"/> inside a draw.</summary>
    private static string Plural(Label kind) => kind switch
    {
        Label.List => "lists",
        Label.Set => "sets",
        Label.Map => "maps",
        Label.Bytes => "byte strings",
        _ => "strings",
    };
}
