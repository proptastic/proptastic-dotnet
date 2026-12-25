using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using Proptastic.Running;

namespace Proptastic.Report;

/// <summary>
/// How a whole number is printed and pinned (decision 188): near a 32- or 64-bit type's bound, by
/// its name; near a power of two from 0x2_0000 up, in grouped hex; else in decimal.
/// </summary>
internal static class WholeNumbers
{
    /// <summary>How far from a bound a number is still named from it.</summary>
    private const int Near = 99;

    /// <summary>The least magnitude printed in hex.</summary>
    private const int LeastInHex = 131_071;

    /// <summary>The widest a type is whose numbers are always decimal.</summary>
    private const int WidestInDecimal = 16;

    /// <summary>Whether <paramref name="value"/> is a whole number of a type this prints, and if so, how.</summary>
    internal static (string Shown, string Source)? Of(object value) => value switch
    {
        int number => Both(new(number, "int", 32, true)),
        long number => Both(new(number, "long", 64, true)),
        uint number => Both(new(number, "uint", 32, false)),
        ulong number => Both(new(number, "ulong", 64, false)),
        nint number => Both(new((long)number, "nint", IntPtr.Size * 8, true)),
        nuint number => Both(new((ulong)number, "nuint", IntPtr.Size * 8, false)),
        short number => Both(new(number, "short", 16, true)),
        ushort number => Both(new(number, "ushort", 16, false)),
        sbyte number => Both(new(number, "sbyte", 8, true)),
        byte number => Both(new(number, "byte", 8, false)),
#if NET
        Int128 number => Both(new(number, "Int128", 128, true)),
        UInt128 number => Both(new(number, "UInt128", 128, false)),
#endif
        _ => null,
    };

    /// <summary><paramref name="number"/> as a failure prints it, <c>int.MaxValue - 2</c>, <c>-0x2_0000</c>, <c>50</c>, and as C# writes it to be the type it is, <c>50L</c>, <c>(byte)255</c>.</summary>
    private static (string, string) Both(Number number) => (Shown(number), Source(number));

    /// <summary><paramref name="number"/> as a failure prints it.</summary>
    private static string Shown(Number number) => Named(number) ?? Decimal(number);

    /// <summary><paramref name="number"/> as C# writes it to be the type it is.</summary>
    private static string Source(Number number) =>
        (Settings.NumbersInDecimal() ? null : Bound(number))
        ?? Typed((Settings.NumbersInDecimal() ? null : Hex(number)) ?? Decimal(number), number.Keyword, Narrow(number), Decimal(number));

    /// <summary>
    /// <paramref name="number"/> by its bound's name or in hex, where it's near one; null where
    /// it isn't, or <c>PROPTASTIC_NUMBERS=decimal</c> asks for every number in decimal (decision 206).
    /// </summary>
    private static string? Named(Number number) =>
        Settings.NumbersInDecimal() ? null : Bound(number) ?? Hex(number);

    /// <summary><paramref name="number"/> in decimal.</summary>
    private static string Decimal(Number number) => number.Value.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// The literal written so C# reads it as the type <paramref name="keyword"/> names. A 128-bit
    /// number has no literal, and <c>Parse</c> takes neither <c>0x</c> nor <c>_</c>, so it parses
    /// <paramref name="digits"/>, the number in decimal, whatever form it's shown in.
    /// </summary>
    private static string Typed(string literal, string keyword, bool narrow, string digits) => keyword switch
    {
        "int" => literal,
        "long" => literal + "L",
        "uint" => literal + "U",
        "ulong" => literal + "UL",
        // a constant cast past 32 bits warns it may overflow on a 32-bit runtime (CS8778)
        "nint" or "nuint" when !narrow => $"unchecked({Cast(literal, keyword)})",
        "nint" or "nuint" => Cast(literal, keyword),
        "Int128" or "UInt128" => $"{keyword}.Parse(\"{digits}\")",
        _ => $"({keyword}){literal}",
    };

    /// <summary>
    /// A cast to <paramref name="keyword"/>, a negative literal in brackets: nint isn't a keyword,
    /// so <c>(nint)-5</c> would read as a subtraction (CS0075).
    /// </summary>
    private static string Cast(string literal, string keyword) =>
        literal.StartsWith('-') ? $"({keyword})({literal})" : $"({keyword}){literal}";

    /// <summary>Whether <paramref name="number"/> is in <c>int</c>'s range, or for an unsigned type, <c>uint</c>'s.</summary>
    private static bool Narrow(Number number) =>
        number.Signed
            ? number.Value >= int.MinValue && number.Value <= int.MaxValue
            : number.Value <= uint.MaxValue;

    private static string? Bound(Number number)
    {
        if (number.Bits <= WidestInDecimal)
        {
            return null;
        }
        var belowMost = number.Most - number.Value;
        if (belowMost >= 0 && belowMost <= Near)
        {
            return $"{number.Keyword}.MaxValue" + (belowMost.IsZero ? "" : $" - {belowMost}");
        }
        // an unsigned type's least is 0, which is written as it is
        var aboveLeast = number.Value - number.Least;
        if (number.Signed && aboveLeast <= Near)
        {
            return $"{number.Keyword}.MinValue" + (aboveLeast.IsZero ? "" : $" + {aboveLeast}");
        }
        return null;
    }

    private static string? Hex(Number number)
    {
        var magnitude = BigInteger.Abs(number.Value);
        bool[] nearPower = [magnitude.IsPowerOfTwo, (magnitude + 1).IsPowerOfTwo, !magnitude.IsZero && (magnitude - 1).IsPowerOfTwo];
        if (magnitude < LeastInHex || !nearPower.Contains(true))
        {
            return null;
        }
        return (number.Value.Sign < 0 ? "-" : "") + "0x" + Grouped(HexDigits(magnitude));
    }

    /// <summary><paramref name="magnitude"/>, above 0, in upper-case hex, with no leading 0 as <see cref="BigInteger"/> writes one.</summary>
    private static string HexDigits(BigInteger magnitude) =>
        magnitude.ToString("X", CultureInfo.InvariantCulture).TrimStart('0');

    private static string Grouped(string digits)
    {
        var groups = new List<string>();
        for (var end = digits.Length; end > 0; end -= 4)
        {
            groups.Insert(0, digits[Math.Max(0, end - 4)..end]);
        }
        return string.Join('_', groups);
    }

    /// <summary>A whole number, the C# keyword of its type, and that type's width in bits and sign.</summary>
    private readonly record struct Number(BigInteger Value, string Keyword, int Bits, bool Signed)
    {
        /// <summary>The type's least.</summary>
        internal BigInteger Least => Signed ? -(BigInteger.One << (Bits - 1)) : BigInteger.Zero;

        /// <summary>The type's most.</summary>
        internal BigInteger Most => (BigInteger.One << (Signed ? Bits - 1 : Bits)) - 1;
    }
}
