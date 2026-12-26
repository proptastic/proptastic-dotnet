using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace Proptastic.Running;

/// <summary>
/// The line a property's chain starts on, its <c>ForAll(</c>, which the manifest's <c>at</c> says
/// in every edition, so <c>proptastic run --at</c> takes it and <c>example</c> pins after it. The
/// line C# gives <c>Check</c> is its own, lines below <c>ForAll(…)</c> in a chain over several:
/// <c>ForAll(…)</c>, then <c>.Example(…)</c>, then <c>.Check(…)</c>. Read up from the check's line
/// over the chain's lines, each starting with a <c>.</c>; the check's own line where no
/// <c>ForAll(</c> starts the chain, or the file can't be read. F#'s chain is a pipeline,
/// <c>forAll (…)</c>, then <c>|> example …</c>, then <c>|> check …</c>, read up the same way over
/// its lines that start with <c>|></c>.
/// </summary>
internal static partial class ChainStart
{
    /// <summary>The call a C# chain starts with.</summary>
    private const string Call = "ForAll(";

    /// <summary>The line, from 1, the chain checked on <paramref name="line"/> of <paramref name="file"/> starts on.</summary>
    internal static int Line(string file, int line)
    {
        try
        {
            return Line(File.ReadAllLines(file), line);
        }
        catch (Exception unread) when (unread is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return line;
        }
    }

    /// <summary>The line, from 1, the chain checked on <paramref name="line"/> of <paramref name="lines"/> starts on.</summary>
    internal static int Line(IReadOnlyList<string> lines, int line)
    {
        if (line < 1 || line > lines.Count || Starts(lines[line - 1]) || !Continues(lines[line - 1]))
        {
            return line;
        }
        for (var at = line - 2; at >= 0; at--)
        {
            if (Starts(lines[at]))
            {
                return at + 1;
            }
            if (!Continues(lines[at]))
            {
                break;
            }
        }
        return line;
    }

    /// <summary>Whether <paramref name="line"/> goes on with a chain begun above it: it starts with a <c>.</c>, or F#'s <c>|></c>.</summary>
    private static bool Continues(string line) =>
        line.TrimStart() is var code && (code.StartsWith('.') || code.StartsWith("|>", StringComparison.Ordinal));

    /// <summary>Whether a chain starts on <paramref name="line"/>: C#'s <c>ForAll(</c>, or F#'s <c>forAll</c> before its domains.</summary>
    private static bool Starts(string line) => line.Contains(Call, StringComparison.Ordinal) || FSharpCall().IsMatch(line);

    /// <summary>F#'s <c>forAll</c>, a word of its own, followed by its domains: <c>forAll (…)</c>, <c>forAll(…)</c> or <c>forAll xs</c>.</summary>
    [GeneratedRegex(@"(?<![\w.])forAll(?=[ (])")]
    private static partial Regex FSharpCall();
}
