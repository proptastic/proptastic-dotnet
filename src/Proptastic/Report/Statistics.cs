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
            var said = $"{count.Value.ToString("N0", CultureInfo.InvariantCulture),5} {share.ToString("0.0", CultureInfo.InvariantCulture),6}%  {Bar(share)}";
            return "\n  " + Padded(count.Key, width) + said.TrimEnd();
        });
        return "  " + Padded("classify", width) + "tries" + string.Concat(lines);
    }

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
