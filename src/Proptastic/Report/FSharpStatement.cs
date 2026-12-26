using System;
using System.Linq;

namespace Proptastic.Report;

/// <summary>
/// Where the F# statement a frame is in starts. F#'s debug points can name a part of a statement,
/// the right of a <c>||</c> or an argument on a line of its own, where C#'s name its start; so the
/// statement is found back from there, unless a lambda's arrow is just before it: after the lambda's arrow whose bracket holds it, or at the
/// first code of the line that opens a bracket it's in, going back over the lines it continues.
/// </summary>
internal static class FSharpStatement
{
    /// <summary>The line and column the statement at <paramref name="at"/>, <paramref name="column"/> of <paramref name="lines"/> starts at.</summary>
    internal static (int Line, int Column) Start(string[] lines, int at, int column)
    {
        if (lines[at][..Math.Min(column, lines[at].Length)].TrimEnd().EndsWith("->", StringComparison.Ordinal))
        {
            return (at, column);
        }
        var line = at;
        var to = column;
        var depth = 0;
        while (true)
        {
            var text = lines[line];
            if (Arrow(text, to, ref depth) is { } after)
            {
                return Code(lines, line, after);
            }
            if (depth < 0 || line == 0 || (line == at && Blank(text, column)) || !Continues(lines[line - 1], text))
            {
                return (line, text.Length - text.TrimStart().Length);
            }
            line--;
            to = lines[line].Length;
        }
    }

    /// <summary>
    /// Back from <paramref name="to"/> of <paramref name="text"/>, the brackets counted into
    /// <paramref name="depth"/>: just past the arrow of a lambda whose bracket holds the statement,
    /// where one does.
    /// </summary>
    private static int? Arrow(string text, int to, ref int depth)
    {
        for (var index = Math.Min(to, text.Length) - 1; index >= 0; index--)
        {
            depth += text[index] switch { ')' or ']' or '}' => 1, '(' or '[' or '{' => -1, _ => 0 };
            if (depth < 0 && index + 2 <= to && text[index] == '-' && text[index + 1] == '>')
            {
                return index + 2;
            }
        }
        return null;
    }

    /// <summary>Where code goes on from <paramref name="column"/> of line <paramref name="at"/>: there, or the next line's first code where none is left on it.</summary>
    private static (int Line, int Column) Code(string[] lines, int at, int column)
    {
        if (!string.IsNullOrWhiteSpace(lines[at][column..]) || at + 1 >= lines.Length)
        {
            return (at, column);
        }
        return (at + 1, lines[at + 1].Length - lines[at + 1].TrimStart().Length);
    }

    /// <summary>Whether nothing but white space comes before <paramref name="column"/> of <paramref name="text"/>.</summary>
    private static bool Blank(string text, int column) => text[..Math.Min(column, text.Length)].All(char.IsWhiteSpace);

    /// <summary>Whether <paramref name="line"/> goes on from <paramref name="before"/>: after an opening bracket, a comma or an <c>=</c>, or starting with an operator.</summary>
    private static bool Continues(string before, string line)
    {
        var ending = before.TrimEnd();
        var starting = line.TrimStart();
        return ending.EndsWith('(') || ending.EndsWith('[') || ending.EndsWith('{') || ending.EndsWith(',')
            || ending.EndsWith('=') || starting.StartsWith("||", StringComparison.Ordinal) || starting.StartsWith("&&", StringComparison.Ordinal)
            || starting.StartsWith("|>", StringComparison.Ordinal);
    }
}
