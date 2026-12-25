using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Proptastic.Report;

/// <summary>
/// Text as a value is printed: control, format and bidi characters escaped, so a drawn string
/// can't hide or reorder what a person or an agent reads (decision 101).
/// </summary>
internal static partial class Escaping
{
    /// <summary>Whether <paramref name="point"/> is escaped wherever it's printed.</summary>
    internal static bool Escaped(int point)
    {
        var (low, high) = (0, Ranges.Length);
        while (low < high)
        {
            var middle = (low + high) / 2;
            var range = Ranges[middle];
            if (range.Last < point)
            {
                low = middle + 1;
            }
            else if (range.First > point)
            {
                high = middle;
            }
            else
            {
                return true;
            }
        }
        return false;
    }

    /// <summary><paramref name="text"/> as a C# string literal: <c>"a\u202eb"</c>.</summary>
    internal static string Quoted(string text)
    {
        var quoted = new StringBuilder("\"");
        foreach (var point in Points(text))
        {
            quoted.Append(Literal(point));
        }
        return quoted.Append('"').ToString();
    }

    /// <summary>
    /// <paramref name="text"/> as C# that makes it, for a pin: its literal, <see cref="Quoted"/>,
    /// but on .NET Standard 2.1, whose code may be compiled by IL2CPP, which keeps a string
    /// literal as UTF-8 and so turns a lone surrogate into U+FFFD, a string with one is joined from
    /// literals and its lone surrogates made as the program runs:
    /// <c>"a" + new string(new[] { (char)0xD800 }) + "b"</c>.
    /// </summary>
    internal static string Pinned(string text)
    {
#if NET
        return Quoted(text);
#else
        var built = new List<string>();
        var literal = new StringBuilder();
        var lone = new List<string>();
        foreach (var point in Points(text))
        {
            if (point is >= 0xD800 and <= 0xDFFF)
            {
                Joined(built, literal);
                lone.Add("(char)0x" + point.ToString("X4", CultureInfo.InvariantCulture));
            }
            else
            {
                Joined(built, lone);
                literal.Append(Literal(point));
            }
        }
        Joined(built, literal);
        Joined(built, lone);
        return built.Count == 0 ? "\"\"" : string.Join(" + ", built);
#endif
    }

#if !NET
    /// <summary>
    /// Adds the literal so far to <paramref name="built"/>. A <c>char</c> isn't joined to a string
    /// literal as one, which the compiler would fold into the literal: a run of lone surrogates is
    /// a string of its own, <c>new string(new[] { (char)0xD800 })</c>.
    /// </summary>
    private static void Joined(List<string> built, StringBuilder literal)
    {
        if (literal.Length > 0)
        {
            built.Add("\"" + literal + "\"");
            literal.Clear();
        }
    }

    /// <summary>Adds the run of lone surrogates so far to <paramref name="built"/>, as a string made of them.</summary>
    private static void Joined(List<string> built, List<string> lone)
    {
        if (lone.Count > 0)
        {
            built.Add("new string(new[] { " + string.Join(", ", lone) + " })");
            lone.Clear();
        }
    }
#endif

    /// <summary>
    /// <paramref name="text"/> with each escaped code point as its escape, a line feed, tab or
    /// carriage return as its short one as in <see cref="Quoted"/>, and the rest as it is: its
    /// quotes and backslashes too, as its own words wrote them.
    /// </summary>
    internal static string Visible(string text)
    {
        var visible = new StringBuilder();
        foreach (var point in Points(text))
        {
            visible.Append(Short(point) ?? (Escaped(point) ? Escape(point) : char.ConvertFromUtf32(point)));
        }
        return visible.ToString();
    }

    /// <summary>
    /// The code points of <paramref name="text"/>, a lone surrogate as its own code point, so it's
    /// escaped where <see cref="Rune"/> would print a replacement character in its place.
    /// </summary>
    private static IEnumerable<int> Points(string text)
    {
        for (var at = 0; at < text.Length; at++)
        {
            if (char.IsHighSurrogate(text[at]) && at + 1 < text.Length && char.IsLowSurrogate(text[at + 1]))
            {
                yield return char.ConvertToUtf32(text[at], text[at + 1]);
                at++;
            }
            else
            {
                yield return text[at];
            }
        }
    }

    private static string Literal(int point) => point switch
    {
        '"' => "\\\"",
        '\\' => "\\\\",
        _ when Short(point) is { } escape => escape,
        _ when Escaped(point) => Escape(point),
        _ when point is >= 0xD800 and <= 0xDFFF => Escape(point),
        _ => char.ConvertFromUtf32(point),
    };

    /// <summary>The contract's short escape for <paramref name="point"/>, <c>\n</c> for a line feed; null where it has none.</summary>
    private static string? Short(int point) => point switch
    {
        '\n' => "\\n",
        '\t' => "\\t",
        '\r' => "\\r",
        _ => null,
    };

    /// <summary>C#'s escape for <paramref name="point"/>: <c>\u202e</c>, or <c>\U000e0001</c> past the first plane.</summary>
    private static string Escape(int point) =>
        point <= 0xFFFF
            ? "\\u" + point.ToString("x4", CultureInfo.InvariantCulture)
            : "\\U" + point.ToString("x8", CultureInfo.InvariantCulture);
}
