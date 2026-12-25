using System;
using System.Globalization;
using System.Numerics;

namespace Proptastic.Portable;

/// <summary>
/// .NET's <c>UInt128</c>, which .NET Standard 2.1 lacks: the operations the library does on it,
/// wrapping and converting as .NET's do, so a key or an index is the same number on either.
/// </summary>
internal readonly struct UInt128 : IComparable<UInt128>, IComparable, IEquatable<UInt128>, IFormattable
{
    private readonly ulong upper;
    private readonly ulong lower;

    /// <summary>The number of these two 64-bit halves.</summary>
    public UInt128(ulong upper, ulong lower) => (this.upper, this.lower) = (upper, lower);

    /// <summary>0.</summary>
    public static UInt128 Zero => default;

    /// <summary>1.</summary>
    public static UInt128 One => new(0, 1);

    /// <summary>0.</summary>
    public static UInt128 MinValue => default;

    /// <summary>2^128 - 1.</summary>
    public static UInt128 MaxValue => new(ulong.MaxValue, ulong.MaxValue);

    private BigInteger Big => ((BigInteger)upper << 64) | lower;

    /// <summary>Shifted right, the top bits 0.</summary>
    public static UInt128 operator >>(UInt128 value, int shift)
    {
        shift &= 127;
        return shift switch
        {
            0 => value,
            < 64 => new(value.upper >> shift, (value.lower >> shift) | (value.upper << (64 - shift))),
            _ => new(0, value.upper >> (shift - 64)),
        };
    }

    /// <summary>The negation, wrapping.</summary>
    public static UInt128 operator -(UInt128 value) => Zero - value;

    /// <summary>A byte.</summary>
    public static implicit operator UInt128(byte value) => new(0, value);

    /// <summary>A char.</summary>
    public static implicit operator UInt128(char value) => new(0, value);

    /// <summary>A ushort.</summary>
    public static implicit operator UInt128(ushort value) => new(0, value);

    /// <summary>A uint.</summary>
    public static implicit operator UInt128(uint value) => new(0, value);

    /// <summary>A ulong.</summary>
    public static implicit operator UInt128(ulong value) => new(0, value);

    /// <summary>An int, sign-extended, as an unchecked conversion is.</summary>
    public static explicit operator UInt128(int value) => (UInt128)(long)value;

    /// <summary>A long, sign-extended, as an unchecked conversion is.</summary>
    public static explicit operator UInt128(long value) => new(value < 0 ? ulong.MaxValue : 0, unchecked((ulong)value));

    /// <summary>A signed one's bits.</summary>
    public static explicit operator UInt128(Int128 value) => new(value.Upper, value.Lower);

    /// <summary>The upper 64 bits.</summary>
    internal ulong Upper => upper;

    /// <summary>The lower 64 bits.</summary>
    internal ulong Lower => lower;

    /// <summary>Whether it's a power of two.</summary>
    public static bool IsPow2(UInt128 value) => value != Zero && (value & (value - One)) == Zero;

    /// <inheritdoc/>
    public int CompareTo(UInt128 other) => upper != other.upper ? upper.CompareTo(other.upper) : lower.CompareTo(other.lower);

    /// <summary>Whether they're the same number.</summary>
    public static bool operator ==(UInt128 left, UInt128 right) => left.upper == right.upper && left.lower == right.lower;

    /// <summary>Whether they're different numbers.</summary>
    public static bool operator !=(UInt128 left, UInt128 right) => !(left == right);

    /// <summary>Whether <paramref name="left"/> is less.</summary>
    public static bool operator <(UInt128 left, UInt128 right) => left.CompareTo(right) < 0;

    /// <summary>Whether <paramref name="left"/> is more.</summary>
    public static bool operator >(UInt128 left, UInt128 right) => left.CompareTo(right) > 0;

    /// <summary>Whether <paramref name="left"/> is no more.</summary>
    public static bool operator <=(UInt128 left, UInt128 right) => left.CompareTo(right) <= 0;

    /// <summary>Whether <paramref name="left"/> is no less.</summary>
    public static bool operator >=(UInt128 left, UInt128 right) => left.CompareTo(right) >= 0;

    /// <summary>The sum, wrapping.</summary>
    public static UInt128 operator +(UInt128 left, UInt128 right)
    {
        var lower = unchecked(left.lower + right.lower);
        var carry = lower < left.lower ? 1UL : 0UL;
        return new(unchecked(left.upper + right.upper + carry), lower);
    }

    /// <summary>The difference, wrapping.</summary>
    public static UInt128 operator -(UInt128 left, UInt128 right)
    {
        var lower = unchecked(left.lower - right.lower);
        var borrow = lower > left.lower ? 1UL : 0UL;
        return new(unchecked(left.upper - right.upper - borrow), lower);
    }

    /// <summary>The product, wrapping.</summary>
    public static UInt128 operator *(UInt128 left, UInt128 right) => FromBig(left.Big * right.Big);

    /// <summary>The quotient, toward zero.</summary>
    public static UInt128 operator /(UInt128 left, UInt128 right) => FromBig(BigInteger.Divide(left.Big, right.Big));

    /// <summary>The remainder.</summary>
    public static UInt128 operator %(UInt128 left, UInt128 right) => FromBig(BigInteger.Remainder(left.Big, right.Big));

    /// <summary>One more, wrapping.</summary>
    public static UInt128 operator ++(UInt128 value) => value + One;

    /// <summary>One less, wrapping.</summary>
    public static UInt128 operator --(UInt128 value) => value - One;

    /// <summary>The bits both have.</summary>
    public static UInt128 operator &(UInt128 left, UInt128 right) => new(left.upper & right.upper, left.lower & right.lower);

    /// <summary>The bits either has.</summary>
    public static UInt128 operator |(UInt128 left, UInt128 right) => new(left.upper | right.upper, left.lower | right.lower);

    /// <summary>The bits one has.</summary>
    public static UInt128 operator ^(UInt128 left, UInt128 right) => new(left.upper ^ right.upper, left.lower ^ right.lower);

    /// <summary>Every bit flipped.</summary>
    public static UInt128 operator ~(UInt128 value) => new(~value.upper, ~value.lower);

    /// <summary>Shifted left, by the shift's low 7 bits as .NET's is.</summary>
    public static UInt128 operator <<(UInt128 value, int shift)
    {
        shift &= 127;
        return shift switch
        {
            0 => value,
            < 64 => new((value.upper << shift) | (value.lower >> (64 - shift)), value.lower << shift),
            _ => new(value.lower << (shift - 64), 0),
        };
    }

    /// <summary>The value as a <see cref="BigInteger"/>.</summary>
    public static implicit operator BigInteger(UInt128 value) => value.Big;

    /// <summary>A <see cref="BigInteger"/>'s low 128 bits.</summary>
    public static explicit operator UInt128(BigInteger value) => FromBig(value);

    /// <summary>Its low 64 bits.</summary>
    public static explicit operator ulong(UInt128 value) => value.lower;

    /// <summary>Its low 64 bits, signed.</summary>
    public static explicit operator long(UInt128 value) => unchecked((long)value.lower);

    /// <summary>Its low 32 bits.</summary>
    public static explicit operator uint(UInt128 value) => unchecked((uint)value.lower);

    /// <summary>Its low 32 bits, signed.</summary>
    public static explicit operator int(UInt128 value) => unchecked((int)value.lower);

    /// <summary>Its low 16 bits.</summary>
    public static explicit operator ushort(UInt128 value) => unchecked((ushort)value.lower);

    /// <summary>Its low 16 bits, signed.</summary>
    public static explicit operator short(UInt128 value) => unchecked((short)value.lower);

    /// <summary>Its low 8 bits.</summary>
    public static explicit operator byte(UInt128 value) => unchecked((byte)value.lower);

    /// <summary>Its low 8 bits, signed.</summary>
    public static explicit operator sbyte(UInt128 value) => unchecked((sbyte)value.lower);

    /// <summary>The nearest double.</summary>
    public static explicit operator double(UInt128 value) => (double)value.Big;

    /// <summary>The lesser.</summary>
    public static UInt128 Min(UInt128 left, UInt128 right) => left <= right ? left : right;

    /// <summary>The greater.</summary>
    public static UInt128 Max(UInt128 left, UInt128 right) => left >= right ? left : right;

    /// <inheritdoc/>
    public bool Equals(UInt128 other) => this == other;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is UInt128 other && this == other;

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(upper, lower);

    /// <inheritdoc/>
    public int CompareTo(object? obj) => obj is UInt128 other ? CompareTo(other) : 1;

    /// <inheritdoc/>
    public override string ToString() => Big.ToString(CultureInfo.InvariantCulture);

    /// <summary>In decimal, or in hex for <c>X</c>, as .NET's own writes it.</summary>
    public string ToString(string? format, IFormatProvider? formatProvider) =>
        format is "X" or "x"
            ? Hex(format)
            : Big.ToString(format, formatProvider);

    private string Hex(string format)
    {
        var digits = upper == 0
            ? lower.ToString(format, CultureInfo.InvariantCulture)
            : upper.ToString(format, CultureInfo.InvariantCulture) + lower.ToString(format + "16", CultureInfo.InvariantCulture);
        return digits;
    }

    private static UInt128 FromBig(BigInteger value)
    {
        var bits = value & Mask;
        return new((ulong)(bits >> 64), (ulong)(bits & ulong.MaxValue));
    }

    private static readonly BigInteger Mask = (BigInteger.One << 128) - 1;
}
