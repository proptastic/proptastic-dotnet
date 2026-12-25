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
