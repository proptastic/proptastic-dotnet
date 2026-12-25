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

    /// <summary><paramref name="number"/> as a failure prints it: <c>int.MaxValue - 2</c>, <c>-0x2_0000</c>, <c>50</c>.</summary>
    internal static string Shown<T>(T number)
        where T : IBinaryInteger<T>, IMinMaxValue<T> =>
        Named(number) ?? number.ToString(null, CultureInfo.InvariantCulture);

    /// <summary><paramref name="number"/> as C# writes it to be the type it is: <c>50L</c>, <c>(byte)255</c>.</summary>
    internal static string Source<T>(T number)
        where T : IBinaryInteger<T>, IMinMaxValue<T> =>
        (Settings.NumbersInDecimal() ? null : Bound(number))
        ?? Typed((Settings.NumbersInDecimal() ? null : Hex(number)) ?? Decimal(number), Keyword<T>(), Narrow(number), Decimal(number));

    /// <summary>
    /// <paramref name="number"/> by its bound's name or in hex, where it's near one; null where
    /// it isn't, or <c>PROPTASTIC_NUMBERS=decimal</c> asks for every number in decimal (decision 206).
    /// </summary>
    private static string? Named<T>(T number)
        where T : IBinaryInteger<T>, IMinMaxValue<T> =>
        Settings.NumbersInDecimal() ? null : Bound(number) ?? Hex(number);

    /// <summary>Whether <paramref name="value"/> is a whole number of a type this prints, and if so, how.</summary>
    internal static (string Shown, string Source)? Of(object value) => value switch
    {
        int number => Both(number),
        long number => Both(number),
        uint number => Both(number),
        ulong number => Both(number),
        nint number => Both(number),
        nuint number => Both(number),
        short number => Both(number),
        ushort number => Both(number),
        sbyte number => Both(number),
        byte number => Both(number),
        Int128 number => Both(number),
        UInt128 number => Both(number),
        _ => null,
    };

    private static (string, string) Both<T>(T number)
        where T : IBinaryInteger<T>, IMinMaxValue<T> => (Shown(number), Source(number));

    /// <summary><paramref name="number"/> in decimal.</summary>
    private static string Decimal<T>(T number)
        where T : IBinaryInteger<T> => number.ToString(null, CultureInfo.InvariantCulture);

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
    private static bool Narrow<T>(T number)
        where T : IBinaryInteger<T>, IMinMaxValue<T> =>
        T.IsNegative(T.MinValue)
            ? Int128.CreateTruncating(number) >= int.MinValue && Int128.CreateTruncating(number) <= int.MaxValue
            : UInt128.CreateTruncating(number) <= uint.MaxValue;

    private static string? Bound<T>(T number)
        where T : IBinaryInteger<T>, IMinMaxValue<T>
    {
        if (BitWidth<T>() <= WidestInDecimal)
        {
            return null;
        }
        var near = T.CreateTruncating(Near);
        var keyword = Keyword<T>();
        var belowMost = T.MaxValue - number;
        if (belowMost >= T.Zero && belowMost <= near)
        {
            return $"{keyword}.MaxValue" + (belowMost == T.Zero ? "" : $" - {belowMost}");
        }
        // an unsigned type's least is 0, which is written as it is
        if (T.IsNegative(T.MinValue) && number - T.MinValue >= T.Zero && number - T.MinValue <= near)
        {
            var aboveLeast = number - T.MinValue;
            return $"{keyword}.MinValue" + (aboveLeast == T.Zero ? "" : $" + {aboveLeast}");
        }
        return null;
    }

    private static string? Hex<T>(T number)
        where T : IBinaryInteger<T>, IMinMaxValue<T>
    {
        var magnitude = UInt128.CreateTruncating(T.IsNegative(number) ? T.Zero - number : number);
        if (T.IsNegative(number) && number == T.MinValue)
        {
            magnitude = UInt128.One << (BitWidth<T>() - 1);
        }
        bool[] nearPower = [UInt128.IsPow2(magnitude), UInt128.IsPow2(magnitude + 1), UInt128.IsPow2(magnitude - 1)];
        if (magnitude < LeastInHex || !nearPower.Contains(true))
        {
            return null;
        }
        return (T.IsNegative(number) ? "-" : "") + "0x" + Grouped(magnitude.ToString("X", CultureInfo.InvariantCulture));
    }

    private static string Grouped(string digits)
    {
        var groups = new List<string>();
        for (var end = digits.Length; end > 0; end -= 4)
        {
            groups.Insert(0, digits[Math.Max(0, end - 4)..end]);
        }
        return string.Join('_', groups);
    }

    private static int BitWidth<T>()
        where T : IBinaryInteger<T>, IMinMaxValue<T> => T.MaxValue.GetByteCount() * 8;

    /// <summary>C#'s name for <typeparamref name="T"/>: its keyword where it has one.</summary>
    private static string Keyword<T>() => typeof(T).Name switch
    {
        "Int32" => "int",
        "Int64" => "long",
        "UInt32" => "uint",
        "UInt64" => "ulong",
        "IntPtr" => "nint",
        "UIntPtr" => "nuint",
        "Int16" => "short",
        "UInt16" => "ushort",
        "SByte" => "sbyte",
        "Byte" => "byte",
        var name => name,
    };
}
