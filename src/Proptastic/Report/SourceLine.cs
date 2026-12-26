using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Proptastic.Running;

namespace Proptastic.Report;

/// <summary>
/// The line a failure leads with (decision 191): <c>↳ Assert.Equal(2, sorted.Count)   SortTests.cs:20</c>,
/// the statement of the test's own source the check failed at, read from the file the test's
/// symbols name, and its file and line. None where the frame or the file can't be found: never an
/// error.
/// </summary>
internal static class SourceLine
{
    /// <summary>The most lines a statement is read across before it ends in <c> …</c>.</summary>
    private const int MostLines = 8;

    /// <summary>
    /// The line for <paramref name="thrown"/>, where its stack has a frame in
    /// <paramref name="test"/>, the test's class, or one nested in it, whose file can be read; else
    /// null. It fits <paramref name="width"/>, a longer statement cut with <c>…</c>.
    /// </summary>
    internal static string? Of(Exception thrown, Type? test, int width)
    {
        if (Where(thrown, test) is not var (file, line, column) || Statement(file, line, column) is not { } statement)
        {
            return null;
        }
        if (thrown is ReturnedFalse returned && returned.Expression() is var (expression, at))
        {
            (statement, line) = (Escaping.Visible(expression), at);
        }
        var place = $"   {Path.GetFileName(file)}:{line}";
        var said = thrown is ReturnedFalse ? " returned false" : "";
        var room = width - 2 - place.Length - said.Length;
        var shown = statement.Length <= room ? statement : statement[..Math.Max(0, room - 1)].TrimEnd() + "…";
        return "↳ " + shown + said + place;
    }

    /// <summary>
    /// Where <paramref name="thrown"/> was thrown in <paramref name="test"/>, the test's class or one
    /// nested in it: the file and line its <c>↳</c> line names, as a failure's event's
    /// <c>location</c> says it; null where the stack has no such frame.
    /// </summary>
    internal static (string Path, int Line)? At(Exception thrown, Type? test) =>
        Where(thrown, test) is var (file, line, _) ? (file, line) : null;

    /// <summary>
    /// The file, line and column <paramref name="thrown"/> says of itself, as a check that returned
    /// false does, having no frame of the test's; else its highest frame in <paramref name="test"/>.
    /// </summary>
    private static (string File, int Line, int Column)? Where(Exception thrown, Type? test) => thrown switch
    {
        ReturnedFalse returned => (returned.File, returned.Line, 0),
        _ when test is not null && Frame(thrown, test) is { } frame && frame.GetFileName() is { } path => (path, frame.GetFileLineNumber(), frame.GetFileColumnNumber()),
        _ => null,
    };

    /// <summary>
    /// The stack's highest frame in <paramref name="test"/> or a class nested in it, with a file and
    /// a line, below proptastic's own: where proptastic caught it, on .NET, but an IL2CPP player's
    /// stack goes on past the catch to the test that called the check.
    /// </summary>
    private static StackFrame? Frame(Exception thrown, Type test) =>
        new StackTrace(thrown, fNeedFileInfo: true).GetFrames()
            .TakeWhile(frame => frame.GetMethod()?.DeclaringType?.Assembly != typeof(SourceLine).Assembly)
            .FirstOrDefault(frame => frame.GetMethod()?.DeclaringType is { } type && Within(type, test)
                && frame.GetFileName() is not null && frame.GetFileLineNumber() > 0);

    private static bool Within(Type type, Type test)
    {
        for (Type? at = type; at is not null; at = at.DeclaringType)
        {
            if (at == test || (at.IsGenericType && test.IsGenericType && at.GetGenericTypeDefinition() == test.GetGenericTypeDefinition()))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>The statement at <paramref name="line"/> of <paramref name="file"/>, read from <paramref name="column"/>, or the line's first code where it's 0, until its brackets close, joined onto one line; null where the file can't be read.</summary>
    private static string? Statement(string file, int line, int column)
    {
        string[] lines;
        try
        {
            lines = File.ReadAllLines(file);
        }
        catch (Exception unread) when (unread is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
        var at = line - 1;
        if (at < 0 || at >= lines.Length)
        {
            return null;
        }
        var from = column > 0 ? Math.Clamp(column - 1, 0, lines[at].Length) : lines[at].Length - lines[at].TrimStart().Length;
        if (file.EndsWith(".fs", StringComparison.OrdinalIgnoreCase))
        {
            (at, from) = FSharpStatement.Start(lines, at, from);
        }
        var statement = Read(lines, at, from);
        return statement.Length == 0 ? null : Escaping.Visible(statement);
    }

    /// <summary>The statement from <paramref name="column"/> of line <paramref name="at"/>: until its brackets close and it ends, without comments or a closing <c>;</c>.</summary>
    private static string Read(string[] lines, int at, int column)
    {
        var read = new Reading();
        for (var count = 0; count < MostLines && at + count < lines.Length; count++)
        {
            var line = lines[at + count];
            var part = read.Line(count == 0 ? line[column..] : line);
            read.Join(part.Trim());
            if (read.Ended || read.Depth == 0)
            {
                return read.Text;
            }
        }
        return read.Text + " …";
    }

    /// <summary>A statement as it's read: its text so far, how deep in brackets it is, and whether it's ended.</summary>
    private sealed class Reading
    {
        private readonly StringBuilder text = new();
        private bool inComment;

        internal int Depth { get; private set; }

        internal bool Ended { get; private set; }

        internal string Text => text.ToString();

        /// <summary>
        /// <paramref name="part"/>, the next line's, after what's read: a space between but where a
        /// bracket opens before it or closes, or a call goes on, at its start, as Java's are joined.
        /// </summary>
        internal void Join(string part)
        {
            if (part.Length > 0)
            {
                var tight = text.Length == 0 || text[^1] is '(' or '[' || part[0] is ')' or ']' or '.';
                text.Append(tight ? "" : " ").Append(part);
            }
        }

        /// <summary>What of <paramref name="line"/> belongs to the statement, the brackets counted.</summary>
        internal string Line(string line)
        {
            var kept = new StringBuilder();
            quote = null;
            for (var index = 0; index < line.Length && !Ended; index++)
            {
                if (!inComment && quote is null && TypeArguments(line, index) is > 0 and var length)
                {
                    kept.Append(line, index, length);
                    index += length - 1;
                    continue;
                }
                var pair = (line[index], index + 1 < line.Length ? line[index + 1] : '\0');
                var taken = inComment ? Commented(pair) : quote is not null ? Quoted(pair, kept) : Code(pair, kept);
                if (taken < 0)
                {
                    break; // a comment to the line's end
                }
                index += taken;
            }
            return kept.ToString();
        }

        private char? quote;

        /// <summary>Whether <paramref name="character"/> can be part of type arguments: a name, a tuple's or an array's, F#'s <c>'T</c>.</summary>
        private static bool InType(char character) =>
            char.IsLetterOrDigit(character) || character is '<' or '>' or '_' or '.' or ',' or ' ' or '[' or ']' or '?' or '\'';

        /// <summary>
        /// How long the type arguments are that open at <paramref name="index"/> of
        /// <paramref name="line"/>, <c>&lt;Map&lt;string, int&gt;&gt;</c> after a name, up to a call's
        /// bracket, so a comma inside them doesn't end the statement; 0 where none open there.
        /// </summary>
        private static int TypeArguments(string line, int index)
        {
            if (line[index] != '<' || index == 0 || !(char.IsLetterOrDigit(line[index - 1]) || line[index - 1] == '_'))
            {
                return 0;
            }
            var depth = 0;
            for (var at = index; at < line.Length; at++)
            {
                depth += line[at] switch { '<' => 1, '>' => -1, _ => 0 };
                if (depth == 0)
                {
                    return at + 1 < line.Length && line[at + 1] is '(' or '.' ? at + 1 - index : 0;
                }
                if (!InType(line[at]))
                {
                    return 0;
                }
            }
            return 0;
        }

        /// <summary>Inside a <c>/* … */</c>: how many characters past this one its close takes.</summary>
        private int Commented((char This, char Next) pair)
        {
            if (pair is ('*', '/'))
            {
                inComment = false;
                return 1;
            }
            return 0;
        }

        /// <summary>Inside a string or a character: kept, an escape with what it escapes.</summary>
        private int Quoted((char This, char Next) pair, StringBuilder kept)
        {
            kept.Append(pair.This);
            if (pair.This == '\\' && pair.Next != '\0')
            {
                kept.Append(pair.Next);
                return 1;
            }
            quote = pair.This == quote ? null : quote;
            return 0;
        }

        /// <summary>Code: a comment's start, a quote's, a bracket counted, or the statement's end.</summary>
        private int Code((char This, char Next) pair, StringBuilder kept)
        {
            switch (pair)
            {
                case ('/', '/'):
                    return -1;
                case ('/', '*'):
                    inComment = true;
                    return 1;
                case ('"' or '\'', _):
                    quote = pair.This;
                    break;
                case ('(' or '[' or '{', _):
                    Depth++;
                    break;
                case (')' or ']' or '}' or ';' or ',', _) when Depth == 0:
                    Ended = true;
                    return 0;
                case (')' or ']' or '}', _):
                    Depth--;
                    break;
            }
            kept.Append(pair.This);
            return 0;
        }
    }
}
