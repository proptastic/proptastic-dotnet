using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Proptastic.Report;

/// <summary>
/// What <c>Classify</c> counted, as aligned bars, each line two spaces in: printed under a
/// failure, or on a pass when <c>PROPTASTIC_STATISTICS</c> asks, as every edition prints it. Labels
/// keep the order the property first gave them, so two runs compare line for line.
/// </summary>
internal static class Statistics
{
    /// <summary>The most cells a bar takes, at 100%.</summary>
    private const int Cells = 20;

    /// <summary>A cell's eighths, none to seven.</summary>
    private const string Eighths = " ▏▎▍▌▋▊▉";

    /// <summary>The table of <paramref name="counts"/>, each a share of <paramref name="tries"/>.</summary>
    internal static string Table(IReadOnlyDictionary<string, int> counts, int tries)
    {
        var width = Math.Max("classify".Length, counts.Keys.Select(label => label.Length).DefaultIfEmpty(0).Max()) + 4;
        var lines = counts.Select(count =>
        {
            var share = tries == 0 ? 0 : 100.0 * count.Value / tries;
            var said = $"{count.Value.ToString("N0", CultureInfo.InvariantCulture),5} {Shares.OnePlace(share),6}%  {Bar(share)}";
            return "\n  " + Padded(count.Key, width) + said.TrimEnd();
        });
        return "  " + Padded("classify", width) + "tries" + string.Concat(lines);
    }

    /// <summary>
    /// The <c>sizes</c> table, each line two spaces in: each sized draw, or the values of a kind
    /// inside one, and the 50th, 90th and 99th percentiles of the sizes drawn (decision 100).
    /// </summary>
    internal static string Sizes(IReadOnlyList<(string Label, int P50, int P90, int P99)> rows)
    {
        var width = Math.Max("sizes".Length, rows.Select(row => row.Label.Length).DefaultIfEmpty(0).Max()) + 4;
        var lines = rows.Select(row => "\n  " + Padded(row.Label, width) + $"{Whole(row.P50),5} {Whole(row.P90),5} {Whole(row.P99),5}");
        return "  " + Padded("sizes", width) + "  p50   p90   p99" + string.Concat(lines);
    }

    private static string Whole(int number) => number.ToString("N0", CultureInfo.InvariantCulture);

    /// <summary>The line a passing table goes under: <c>Money_is_conserved passed 100 tries · 4 discarded</c>.</summary>
    internal static string Passed(string test, int tries, int discarded) =>
        $"{test} passed {Running.Run.Counted(tries, "try", "tries")}"
        + (discarded == 0 ? "" : $" · {discarded.ToString("N0", CultureInfo.InvariantCulture)} discarded");

    /// <summary>A bar for <paramref name="share"/>, in eighths of a cell.</summary>
    internal static string Bar(double share)
    {
        var eighths = (int)Math.Floor((share / 100 * Cells * 8) + 0.5);
        return new string('█', eighths / 8) + (eighths % 8 == 0 ? "" : Eighths[eighths % 8].ToString());
    }

    private static string Padded(string text, int width) => text + new string(' ', Math.Max(1, width - text.Length));
}
