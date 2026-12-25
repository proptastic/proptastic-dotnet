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

    /// <summary><paramref name="text"/> as it reads on any machine: the repository's folder taken off its paths.</summary>
    internal static string Masked(string text) =>
        text.Replace(DocsFolder.Repository + Path.DirectorySeparatorChar, "", StringComparison.Ordinal)
            .Replace(DocsFolder.Repository + "/", "", StringComparison.Ordinal);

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
