// What a page shows of a run: one test's failure as `dotnet test` prints it, and the parts that
// differ from machine to machine masked.
using System.Text.RegularExpressions;

namespace Proptastic.Docs.Support;

/// <summary>The failure in what <c>dotnet test</c> printed, as a page shows it.</summary>
internal static partial class Printed
{
    /// <summary>
    /// The lines <c>dotnet test</c> printed of <paramref name="test"/>'s failure: from its
    /// <c>failed</c> line to the stack trace, without the line naming the assembly. None where it
    /// printed none.
    /// </summary>
    internal static string? Failure(string printed, string test)
    {
        var lines = printed.ReplaceLineEndings("\n").Split('\n');
        var start = Array.FindIndex(lines, line => line.StartsWith($"failed {test} ", StringComparison.Ordinal));
        if (start < 0)
        {
            return null;
        }
        var kept = new List<string> { Timed().Replace(lines[start], "") };
        foreach (var line in lines.Skip(start + 1))
        {
            if (Stack().IsMatch(line) || !line.StartsWith(' '))
            {
                break;
            }
            if (!line.StartsWith("  from ", StringComparison.Ordinal))
            {
                kept.Add(line.TrimEnd());
            }
        }
        return string.Join('\n', kept) + "\n";
    }

    /// <summary>
    /// The lines <paramref name="test"/>'s pass printed, as <c>dotnet test --output detailed</c>
    /// shows them under its <c>Standard output</c>, without their indent. None where it printed
    /// none, or didn't pass.
    /// </summary>
    internal static string? Pass(string printed, string test)
    {
        var lines = printed.ReplaceLineEndings("\n").Split('\n');
        var passed = Array.FindIndex(lines, line => line.StartsWith($"passed {test} ", StringComparison.Ordinal));
        var start = passed < 0 ? -1 : Array.FindIndex(lines, passed, line => line == "  Standard output");
        if (start < 0)
        {
            return null;
        }
        var kept = lines.Skip(start + 1)
            .TakeWhile(line => line.StartsWith("    ", StringComparison.Ordinal) || line.Length == 0)
            .Select(line => line.Length == 0 ? line : line[4..].TrimEnd())
            .ToList();
        while (kept.Count > 0 && kept[^1].Trim().Length == 0)
        {
            kept.RemoveAt(kept.Count - 1);
        }
        return kept.Count == 0 ? null : string.Join('\n', kept) + "\n";
    }

    /// <summary>
    /// <paramref name="text"/>, a pass's output as <c>dotnet test</c> shows it, with each escape
    /// the property printed given back: the test platform shows a control character of a test's
    /// output as its picture, so a colour's <c>ESC</c> reads <c>␛</c> there.
    /// </summary>
    internal static string Escaped(string text) => text.Replace('\u241B', '\u001B');

    /// <summary>
    /// <paramref name="text"/> as it reads on any machine: the repository's folder taken off its
    /// paths, and an agent's fence, whose token is random each run, shown as <c>0badc0de</c>.
    /// </summary>
    internal static string Masked(string text) =>
        Fence().Replace(
            text.Replace(DocsFolder.Repository + Path.DirectorySeparatorChar, "", StringComparison.Ordinal)
                .Replace(DocsFolder.Repository + "/", "", StringComparison.Ordinal),
            "${mark} 0badc0de>>");

    /// <summary>An agent's fence, opening or closing, and its token.</summary>
    [GeneratedRegex(@"(?<mark><<(?:end )?proptastic-data) (?<token>[0-9a-f]{8})>>")]
    private static partial Regex Fence();

    /// <summary>
    /// The time a test took, at the end of its <c>failed</c> line, as the test platform writes it:
    /// <c>(374ms)</c>, or past a second <c>(1s 027ms)</c>, and past a minute or an hour with those
    /// first.
    /// </summary>
    [GeneratedRegex(@" \((?<taken>[0-9.]+(?:h|ms|m|s)(?: [0-9.]+(?:h|ms|m|s))*)\)$")]
    private static partial Regex Timed();

    /// <summary>A line of a stack trace.</summary>
    [GeneratedRegex(@"^\s+at (?<frame>\S)")]
    private static partial Regex Stack();
}
