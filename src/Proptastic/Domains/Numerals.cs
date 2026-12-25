using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Proptastic;

/// <summary>
/// Text that looks like a number, for code that parses one: made by <c>Numerals()</c>. Plainly, a
/// whole number drawn as <c>Integers&lt;long&gt;()</c> draws it, written in decimal, then one try
/// in 4 a point and one to three digits, so a failure shrinks toward <c>"0"</c>. One try in 8 it's
/// an edge instead, where parsers disagree: <c>-</c>, <c>+</c>, <c>.</c>, <c>1.</c>, <c>.5</c>,
/// <c>-0</c>, <c>00</c>, <c>1e5</c>, <c>0x1F</c>, <c>0X80000000</c>, <c>1L</c>, <c>NaN</c>,
/// <c>Infinity</c>, <c>" 1 "</c>, <c>1_000</c>, Arabic-Indic digits, a fullwidth digit and a superscript two.
/// </summary>
internal sealed class Numerals : Domain<string>
{
    /// <summary>How often a numeral is one of its edges: one try in 8, as every format's.</summary>
    private const double EdgeChance = 1.0 / 8;

    /// <summary>How often a plain numeral has a point and digits after it.</summary>
    private const double Fraction = 1.0 / 4;

    /// <summary>The most digits after a point.</summary>
    private const int MostDigits = 3;

    /// <summary>
    /// Where parsers disagree, in the contract's order: a sign or a point alone; a point with no
    /// digit on one side; a negative zero; a leading zero, octal to some; an exponent; hex in
    /// either case and past <c>int.MaxValue</c>; Java's long suffix; the words float parsers take;
    /// padding a <c>Trim</c> would take; the digit separators source code allows and parsing
    /// doesn't; and digits a Unicode-aware parse reads and an ASCII check refuses.
    /// </summary>
    internal static readonly string[] EdgeTexts =
    [
        "-", "+", ".", "1.", ".5", "-0", "00", "1e5", "0x1F", "0X80000000", "1L", "NaN", "Infinity", " 1 ", "1_000",
        "\u0661\u0662\u0663", "\uff11", "\u00b2",
    ];

    private static readonly Integers<long> Whole = new Integers<long>("Integers<Int64>()").AsPart();

    internal override string Shape => "Numerals()";

    /// <summary>Whether it's an edge, and which; or the whole number, whether a point follows, how many digits after it, less one, and each digit.</summary>
    public override string Draw(Source source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // No edge is text the plain path draws, so an edge shrinks among the edges alone.
        if (source.Edge(EdgeChance))
        {
            return EdgeTexts[(int)source.Even((ulong)(EdgeTexts.Length - 1))];
        }
        var text = new StringBuilder(source.Draw(Whole).ToString(CultureInfo.InvariantCulture));
        if (source.Flag(Fraction))
        {
            text.Append('.');
            var digits = 1 + source.Choice(MostDigits - 1);
            for (ulong place = 0; place < digits; place++)
            {
                text.Append((char)('0' + (int)source.Choice(9)));
            }
        }
        return text.ToString();
    }

    /// <summary>
    /// No edge, then the whole number's choice and the fraction's, for text the plain path draws:
    /// a whole number as <c>long</c> writes it, then a point and one to three ASCII digits, or none.
    /// </summary>
    internal override IReadOnlyList<ulong>? PlainChoices(string value)
    {
        var point = value.IndexOf('.', StringComparison.Ordinal);
        var whole = point < 0 ? value : value[..point];
        if (!long.TryParse(whole, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number)
            || number.ToString(CultureInfo.InvariantCulture) != whole)
        {
            return null;
        }
        List<ulong> choices = [0, .. Whole.PlainChoices(number) ?? []];
        if (point < 0)
        {
            return [.. choices, 0];
        }
        var fraction = value[(point + 1)..];
        if (fraction.Length is < 1 or > MostDigits || !fraction.All(char.IsAsciiDigit))
        {
            return null;
        }
        return [.. choices, 1, (ulong)fraction.Length - 1, .. fraction.Select(digit => (ulong)(digit - '0'))];
    }
}
