using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Proptastic.Report;

/// <summary>One fact of a failure: its key, its value, and a note after it.</summary>
internal sealed record Fact(string Key, string Value, string Note = "");

/// <summary>A failure as it's printed: its header, then its facts, keys aligned, or stacked where one won't fit.</summary>
internal static class Block
{
    /// <summary>The width a failure is printed to unless <c>COLUMNS</c> says.</summary>
    internal const int WidthByDefault = 100;

    /// <summary>The narrowest <c>COLUMNS</c> is taken as.</summary>
    internal const int NarrowestWidth = 40;

    /// <summary>The facts that stay on one line however long: a command is copied whole.</summary>
    private static readonly HashSet<string> Copied = ["replay", "rerun"];

    /// <summary>The width to print to: <paramref name="columns"/>, as <c>COLUMNS</c> says it, else 100.</summary>
    internal static int LineWidth(string? columns) =>
        int.TryParse(columns?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var said)
            ? Math.Max(said, NarrowestWidth)
            : WidthByDefault;

    /// <summary>The draws of a counterexample: a comma apart on one line, else a line each.</summary>
    internal static string Counterexample(IReadOnlyList<Spelled> draws, int width)
    {
        var parts = draws.Select(draw => draw.Rendered(0, 0, width)).ToList();
        var flat = string.Join(", ", parts);
        return Spelled.Width(flat) <= width && !flat.Contains('\n', StringComparison.Ordinal) ? flat : string.Join(",\n", parts);
    }

    /// <summary>
    /// <paramref name="header"/>, then each fact, aligned or stacked, then each of
    /// <paramref name="warnings"/> on a <c>!</c> line, its later lines four spaces in.
    /// </summary>
    internal static string Of(string header, IReadOnlyList<Fact> facts, IReadOnlyList<string> warnings, int width)
    {
        var key = facts.Count == 0 ? 0 : facts.Max(fact => fact.Key.Length);
        var stacked = facts.Any(fact => fact.Value.Contains('\n', StringComparison.Ordinal)
            || (!Copied.Contains(fact.Key) && 2 + key + 2 + Spelled.Width(fact.Value) > width));
        return header
            + string.Concat(facts.Select(fact => "\n" + (stacked ? Stacked(fact) : Aligned(fact, key))))
            + string.Concat(warnings.Select(Dialect.Hinted).Select(warning => "\n  ! " + warning.Replace("\n", "\n    ", StringComparison.Ordinal)));
    }

    private static string Aligned(Fact fact, int key) =>
        "  " + fact.Key.PadLeft(key) + ": " + fact.Value + (fact.Note.Length == 0 ? "" : "  // " + fact.Note);

    private static string Stacked(Fact fact)
    {
        var lines = fact.Value.Split('\n').Concat(fact.Note.Length == 0 ? [] : ["// " + fact.Note]);
        return "  " + fact.Key + ":" + string.Concat(lines.Select(line => "\n    " + line));
    }
}
