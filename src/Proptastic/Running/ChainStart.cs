using System;
using System.Collections.Generic;
using System.IO;

namespace Proptastic.Running;

/// <summary>
/// The line a property's chain starts on, its <c>ForAll(</c>, which the manifest's <c>at</c> says
/// in every edition, so <c>proptastic run --at</c> takes it and <c>example</c> pins after it. The
/// line C# gives <c>Check</c> is its own, lines below <c>ForAll(…)</c> in a chain over several:
/// <c>ForAll(…)</c>, then <c>.Example(…)</c>, then <c>.Check(…)</c>. Read up from the check's line
/// over the chain's lines, each starting with a <c>.</c>; the check's own line where no
/// <c>ForAll(</c> starts the chain, or the file can't be read.
/// </summary>
internal static class ChainStart
{
    /// <summary>The call a chain starts with.</summary>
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
        if (line < 1 || line > lines.Count || lines[line - 1].Contains(Call, StringComparison.Ordinal) || !Continues(lines[line - 1]))
        {
            return line;
        }
        for (var at = line - 2; at >= 0; at--)
        {
            if (lines[at].Contains(Call, StringComparison.Ordinal))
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

    /// <summary>Whether <paramref name="line"/> goes on with a chain begun above it: it starts with a <c>.</c>.</summary>
    private static bool Continues(string line) => line.TrimStart().StartsWith('.');
}
