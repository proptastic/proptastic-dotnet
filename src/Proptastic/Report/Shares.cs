using System;
using System.Globalization;
using System.Numerics;

namespace Proptastic.Report;

/// <summary>
/// Shares and chances as every edition writes them, from the digits Java's <c>BigDecimal</c> and
/// <c>Formatter</c> round, not from .NET's own rounding, so a report reads the same in each.
/// </summary>
internal static class Shares
{
    /// <summary>
    /// A share as a percentage to three figures, half up, with no trailing zeros:
    /// <c>0.07125</c> is <c>7.12</c>, as its exact binary value is just below the half.
    /// </summary>
    internal static string Exact(double share)
    {
        var (digits, power) = Scientific((share * 100).ToString("E30", CultureInfo.InvariantCulture));
        return Plain(HalfUp(digits, 28), power - 2);
    }

    /// <summary>
    /// A share as a percentage rounded up to two figures, with no trailing zeros, so "under" stays
    /// true: <c>0.0295</c> is <c>3</c>, <c>0.00299</c> is <c>0.3</c>.
    /// </summary>
    internal static string RoundedUp(double share)
    {
        var (digits, power) = Scientific((share * 100).ToString("E30", CultureInfo.InvariantCulture));
        var unit = BigInteger.Pow(10, 29);
        var kept = BigInteger.DivRem(digits, unit, out var rest);
        return Plain(kept + (rest.IsZero ? 0 : 1), power - 1);
    }

    /// <summary>A percentage to one place, <c>71.0</c>, rounded half up from its shortest form, as Java's <c>%.1f</c> rounds it: 0.25 is <c>0.3</c>, 0.15 <c>0.2</c>.</summary>
    internal static string OnePlace(double value)
    {
        var (digits, power) = Shortest(value.ToString("R", CultureInfo.InvariantCulture));
        var length = digits.ToString(CultureInfo.InvariantCulture).Length;
        var tenths = Shifted(digits, power - (length - 1) + 1);
        return $"{tenths / 10}.{tenths % 10}";
    }

    /// <summary>
    /// How many times <c>1 / chance</c> is, to two figures, thousands grouped, rounded down so it
    /// never overstates how rare: 1/2,150 is <c>2,100</c>, and 1e-9 is <c>1,000,000,000</c>.
    /// </summary>
    internal static string Times(double chance)
    {
        var (digits, power) = Shortest(chance.ToString("R", CultureInfo.InvariantCulture));
        var length = digits.ToString(CultureInfo.InvariantCulture).Length;
        var two = BigInteger.Pow(10, length + 1) / digits;
        var shift = -power - 2;
        if (two >= 100)
        {
            two /= 10;
            shift++;
        }
        var whole = shift < 0 ? two / 10 : two * BigInteger.Pow(10, shift);
        return whole.ToString("N0", CultureInfo.InvariantCulture);
    }

    /// <summary>A number's digits as a whole number, and the power of ten of its first, from its <c>E</c> form.</summary>
    private static (BigInteger Digits, int Power) Scientific(string text)
    {
        var (mantissa, exponent) = Split(text);
        return (BigInteger.Parse(mantissa, CultureInfo.InvariantCulture), exponent);
    }

    /// <summary>The digits and the power of ten of the first of a positive number's shortest form, <c>0.0295</c> or <c>1E-09</c>.</summary>
    private static (BigInteger Digits, int Power) Shortest(string text)
    {
        var at = text.IndexOf('E', StringComparison.Ordinal);
        var exponent = at < 0 ? 0 : int.Parse(text[(at + 1)..], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
        var mantissa = at < 0 ? text : text[..at];
        var point = mantissa.IndexOf('.', StringComparison.Ordinal);
        var whole = point < 0 ? mantissa.Length : point;
        var all = mantissa.Replace(".", "", StringComparison.Ordinal);
        var leading = all.Length - all.TrimStart('0').Length;
        var digits = all.Trim('0');
        return (BigInteger.Parse(digits.Length == 0 ? "0" : digits, CultureInfo.InvariantCulture), exponent + whole - 1 - leading);
    }

    /// <summary>The digits and the power of ten of a number in .NET's <c>E</c> form, <c>2.95E-002</c>.</summary>
    private static (string Digits, int Power) Split(string text)
    {
        var at = text.IndexOf('E', StringComparison.Ordinal);
        var digits = text[..at].Replace(".", "", StringComparison.Ordinal).TrimStart('-');
        return (digits, int.Parse(text[(at + 1)..], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture));
    }

    /// <summary><paramref name="digits"/> with its last <paramref name="dropped"/> digits rounded away, half up.</summary>
    private static BigInteger HalfUp(BigInteger digits, int dropped)
    {
        var unit = BigInteger.Pow(10, dropped);
        var kept = BigInteger.DivRem(digits, unit, out var rest);
        return kept + (2 * rest >= unit ? 1 : 0);
    }

    /// <summary><paramref name="digits"/> times ten to <paramref name="shift"/>, rounded half up where it's negative.</summary>
    private static BigInteger Shifted(BigInteger digits, int shift) =>
        shift >= 0 ? digits * BigInteger.Pow(10, shift) : HalfUp(digits, -shift);

    /// <summary>The figures <paramref name="kept"/>, the last at ten to <paramref name="power"/>, written plainly with no trailing zeros.</summary>
    private static string Plain(BigInteger kept, int power) =>
        ((decimal)kept * Pow10(power)).ToString("0.############################", CultureInfo.InvariantCulture);

    private static decimal Pow10(int power)
    {
        var result = 1m;
        for (var step = 0; step < Math.Abs(power); step++)
        {
            result = power > 0 ? result * 10 : result / 10;
        }
        return result;
    }
}
