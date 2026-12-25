using System;
using System.Globalization;
using System.Numerics;

namespace Proptastic;

/// <summary>
/// What <see cref="Integers{T}"/> asks of its type, by .NET 10's generic math:
/// Portable/IntegerNumbers.cs is the same for .NET Standard 2.1, which has none, so both draw a
/// number by the same key.
/// </summary>
/// <typeparam name="T">The integer type.</typeparam>
internal static class IntegerNumbers<T>
    where T : IBinaryInteger<T>, IMinMaxValue<T>
{
    /// <summary>The accepted integer types' names, where <typeparamref name="T"/> isn't one: never, as the constraint holds it to them.</summary>
    internal static string? Refused => null;

    /// <summary>The least.</summary>
    internal static T MinValue => T.MinValue;

    /// <summary>The most.</summary>
    internal static T MaxValue => T.MaxValue;

    /// <summary>0.</summary>
    internal static T Zero => T.Zero;

    private static bool IsSigned => T.IsNegative(T.MinValue);

    /// <summary>An unsigned 128-bit image of the integer that keeps its order: a signed one's top bit flipped, so the least is key 0.</summary>
    internal static UInt128 Key(T value) =>
        IsSigned ? (UInt128)Int128.CreateTruncating(value) ^ Whole.SignBit : UInt128.CreateTruncating(value);

    /// <summary>The integer keyed <paramref name="key"/>.</summary>
    internal static T FromKey(UInt128 key) =>
        IsSigned ? T.CreateTruncating((Int128)(key ^ Whole.SignBit)) : T.CreateTruncating(key);

    /// <summary>
    /// <paramref name="number"/> as a <typeparamref name="T"/>: as it is where the type holds it,
    /// else its two's complement where the type's width, at most 64 bits, holds it signed or
    /// unsigned: whether it's either.
    /// </summary>
    internal static bool AtWidth(long number, out T value)
    {
        try
        {
            value = T.CreateChecked(number);
            return true;
        }
        catch (OverflowException)
        {
            value = T.CreateTruncating(number);
        }
        var bits = T.Zero.GetByteCount() * 8;
        return bits == 64 || (bits < 64 && number >= -(1L << (bits - 1)) && number < 1L << bits);
    }

    /// <summary><paramref name="value"/> in decimal.</summary>
    internal static string Shown(T value) => value.ToString(null, CultureInfo.InvariantCulture);
}
