using System;
using System.Globalization;

namespace Proptastic;

/// <summary>
/// What <see cref="Integers{T}"/> asks of its type, for .NET Standard 2.1, which has no generic
/// math: each integer type's width, sign and conversions, picked once for
/// <typeparamref name="T"/> by its type, with no reflection, so IL2CPP compiles each ahead of
/// time. IntegerNumbers.Net.cs is .NET 10's, by its generic math; the keys are the same.
/// </summary>
/// <typeparam name="T">The integer type.</typeparam>
internal static class IntegerNumbers<T>
    where T : struct
{
    /// <summary>The types <c>Integers&lt;T&gt;()</c> takes, as a refusal names them.</summary>
    internal const string Accepted = "sbyte, byte, short, ushort, int, uint, long, ulong, nint and nuint";

    private static readonly Width? Type = Of();

    /// <summary>
    /// Why <typeparamref name="T"/> can't be drawn, where it isn't an integer type, naming it as
    /// C# writes it, <c>double</c>, as the person did; null where it is.
    /// </summary>
    internal static string? Refused => Type is null
        ? $"proptastic: Integers<{Stateful.Types.Named(typeof(T))}>() can't draw a {Stateful.Types.Named(typeof(T))}: it takes {Accepted}."
        : null;

    /// <summary>The least.</summary>
    internal static T MinValue => Known.Signed ? Known.FromLow(1UL << (Known.Bits - 1)) : default;

    /// <summary>The most.</summary>
    internal static T MaxValue => Known.FromLow(Known.Signed ? (1UL << (Known.Bits - 1)) - 1 : ulong.MaxValue >> (64 - Known.Bits));

    /// <summary>0.</summary>
    internal static T Zero => default;

    private static Width Known => Type ?? throw new NotSupportedException(Refused);

    /// <summary>An unsigned 128-bit image of the integer that keeps its order: a signed one's top bit flipped, so the least is key 0.</summary>
    internal static UInt128 Key(T value) =>
        Known.Signed ? (UInt128)Known.Image(value) ^ Whole.SignBit : (UInt128)Known.Image(value);

    /// <summary>The integer keyed <paramref name="key"/>.</summary>
    internal static T FromKey(UInt128 key) => Known.FromLow((ulong)(Known.Signed ? key ^ Whole.SignBit : key));

    /// <summary>
    /// <paramref name="number"/> as a <typeparamref name="T"/>: as it is where the type holds it,
    /// else its two's complement where the type's width, at most 64 bits, holds it signed or
    /// unsigned: whether it's either.
    /// </summary>
    internal static bool AtWidth(long number, out T value)
    {
        value = Known.FromLow(unchecked((ulong)number));
        if (number >= Known.Image(MinValue) && number <= Known.Image(MaxValue))
        {
            return true;
        }
        var bits = Known.Bits;
        return bits == 64 || (bits < 64 && number >= -(1L << (bits - 1)) && number < 1L << bits);
    }

    /// <summary><paramref name="value"/> in decimal.</summary>
    internal static string Shown(T value) => ((IFormattable)value).ToString(null, CultureInfo.InvariantCulture);

    private static Width? Of() => typeof(T) switch
    {
        _ when typeof(T) == typeof(sbyte) => Width.Of<sbyte>(8, true, value => value, low => unchecked((sbyte)low)),
        _ when typeof(T) == typeof(byte) => Width.Of<byte>(8, false, value => value, low => unchecked((byte)low)),
        _ when typeof(T) == typeof(short) => Width.Of<short>(16, true, value => value, low => unchecked((short)low)),
        _ when typeof(T) == typeof(ushort) => Width.Of<ushort>(16, false, value => value, low => unchecked((ushort)low)),
        _ when typeof(T) == typeof(int) => Width.Of<int>(32, true, value => value, low => unchecked((int)low)),
        _ when typeof(T) == typeof(uint) => Width.Of<uint>(32, false, value => value, low => unchecked((uint)low)),
        _ when typeof(T) == typeof(long) => Width.Of<long>(64, true, value => value, low => unchecked((long)low)),
        _ when typeof(T) == typeof(ulong) => Width.Of<ulong>(64, false, value => value, low => low),
        _ when typeof(T) == typeof(nint) => Width.Of<nint>(IntPtr.Size * 8, true, value => (long)value, low => unchecked((nint)(long)low)),
        _ when typeof(T) == typeof(nuint) => Width.Of<nuint>(IntPtr.Size * 8, false, value => (ulong)value, low => unchecked((nuint)low)),
        _ => null,
    };

    /// <summary>An integer type's width in bits, its sign, its value as an <c>Int128</c>, and the value of its low bits.</summary>
    private sealed class Width(int bits, bool signed, Func<T, Int128> image, Func<ulong, T> fromLow)
    {
        internal int Bits { get; } = bits;

        internal bool Signed { get; } = signed;

        internal Int128 Image(T value) => image(value);

        internal T FromLow(ulong low) => fromLow(low);

        internal static Width Of<TNumber>(int bits, bool signed, Func<TNumber, Int128> image, Func<ulong, TNumber> fromLow) =>
            new(bits, signed, (Func<T, Int128>)(object)image, (Func<ulong, T>)(object)fromLow);
    }
}
