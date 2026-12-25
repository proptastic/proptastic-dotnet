using System;
using System.Globalization;
using System.Numerics;

namespace Proptastic.Portable;

/// <summary>
/// .NET's <c>Int128</c>, which .NET Standard 2.1 lacks: the operations the library does on it,
/// wrapping and converting as .NET's do.
/// </summary>
internal readonly struct Int128 : IComparable<Int128>, IComparable, IEquatable<Int128>, IFormattable
{
    private readonly ulong upper;
    private readonly ulong lower;

    /// <summary>The number of these two 64-bit halves, two's complement.</summary>
    public Int128(ulong upper, ulong lower) => (this.upper, this.lower) = (upper, lower);

    /// <summary>0.</summary>
    public static Int128 Zero => default;

    /// <summary>1.</summary>
    public static Int128 One => new(0, 1);

    /// <summary>-2^127.</summary>
    public static Int128 MinValue => new(1UL << 63, 0);

    /// <summary>2^127 - 1.</summary>
    public static Int128 MaxValue => new(long.MaxValue, ulong.MaxValue);

    private bool Negative => (long)upper < 0;

    private BigInteger Big => Negative ? -(BigInteger)(UInt128)(Zero - this) : ((BigInteger)upper << 64) | lower;

    /// <summary>Shifted right, the sign kept.</summary>
    public static Int128 operator >>(Int128 value, int shift)
    {
        shift &= 127;
        return shift switch
        {
            0 => value,
            < 64 => new(unchecked((ulong)((long)value.upper >> shift)), (value.lower >> shift) | (value.upper << (64 - shift))),
            _ => new(value.Negative ? ulong.MaxValue : 0, unchecked((ulong)((long)value.upper >> (shift - 64)))),
        };
    }

    /// <summary>The negation, wrapping.</summary>
    public static Int128 operator -(Int128 value) => Zero - value;

    /// <summary>An sbyte.</summary>
    public static implicit operator Int128(sbyte value) => (long)value;

    /// <summary>A byte.</summary>
    public static implicit operator Int128(byte value) => (long)value;

    /// <summary>A short.</summary>
    public static implicit operator Int128(short value) => (long)value;

    /// <summary>A ushort.</summary>
    public static implicit operator Int128(ushort value) => (long)value;

    /// <summary>A char.</summary>
    public static implicit operator Int128(char value) => (long)value;

    /// <summary>An int.</summary>
    public static implicit operator Int128(int value) => (long)value;

    /// <summary>A long.</summary>
    public static implicit operator Int128(long value) => new(value < 0 ? ulong.MaxValue : 0, unchecked((ulong)value));

    /// <summary>A uint.</summary>
    public static implicit operator Int128(uint value) => new(0, value);

    /// <summary>A ulong.</summary>
    public static implicit operator Int128(ulong value) => new(0, value);

    /// <summary>An unsigned one's bits.</summary>
    public static explicit operator Int128(UInt128 value) => new(value.Upper, value.Lower);

    /// <summary>The upper 64 bits.</summary>
    internal ulong Upper => upper;

    /// <summary>The lower 64 bits.</summary>
    internal ulong Lower => lower;

    /// <summary>Its magnitude; <see cref="MinValue"/> overflows, as .NET's does.</summary>
    public static Int128 Abs(Int128 value) =>
        value == MinValue ? throw new OverflowException("Negating the minimum value of a twos complement number is invalid.")
        : value.Negative ? -value : value;

    /// <inheritdoc/>
    public int CompareTo(Int128 other) =>
        upper != other.upper ? ((long)upper).CompareTo((long)other.upper) : lower.CompareTo(other.lower);

    /// <summary>Whether they're the same number.</summary>
    public static bool operator ==(Int128 left, Int128 right) => left.upper == right.upper && left.lower == right.lower;

    /// <summary>Whether they're different numbers.</summary>
    public static bool operator !=(Int128 left, Int128 right) => !(left == right);

    /// <summary>Whether <paramref name="left"/> is less.</summary>
    public static bool operator <(Int128 left, Int128 right) => left.CompareTo(right) < 0;

    /// <summary>Whether <paramref name="left"/> is more.</summary>
    public static bool operator >(Int128 left, Int128 right) => left.CompareTo(right) > 0;

    /// <summary>Whether <paramref name="left"/> is no more.</summary>
    public static bool operator <=(Int128 left, Int128 right) => left.CompareTo(right) <= 0;

    /// <summary>Whether <paramref name="left"/> is no less.</summary>
    public static bool operator >=(Int128 left, Int128 right) => left.CompareTo(right) >= 0;

    /// <summary>The sum, wrapping.</summary>
    public static Int128 operator +(Int128 left, Int128 right)
    {
        var lower = unchecked(left.lower + right.lower);
        var carry = lower < left.lower ? 1UL : 0UL;
        return new(unchecked(left.upper + right.upper + carry), lower);
    }

    /// <summary>The difference, wrapping.</summary>
    public static Int128 operator -(Int128 left, Int128 right)
    {
        var lower = unchecked(left.lower - right.lower);
        var borrow = lower > left.lower ? 1UL : 0UL;
        return new(unchecked(left.upper - right.upper - borrow), lower);
    }

    /// <summary>The product, wrapping.</summary>
    public static Int128 operator *(Int128 left, Int128 right) => FromBig(left.Big * right.Big);

    /// <summary>The quotient, toward zero.</summary>
    public static Int128 operator /(Int128 left, Int128 right) => FromBig(BigInteger.Divide(left.Big, right.Big));

    /// <summary>The remainder.</summary>
    public static Int128 operator %(Int128 left, Int128 right) => FromBig(BigInteger.Remainder(left.Big, right.Big));

    /// <summary>One more, wrapping.</summary>
    public static Int128 operator ++(Int128 value) => value + One;

    /// <summary>One less, wrapping.</summary>
    public static Int128 operator --(Int128 value) => value - One;

    /// <summary>The bits both have.</summary>
    public static Int128 operator &(Int128 left, Int128 right) => new(left.upper & right.upper, left.lower & right.lower);

    /// <summary>The bits either has.</summary>
    public static Int128 operator |(Int128 left, Int128 right) => new(left.upper | right.upper, left.lower | right.lower);

    /// <summary>The bits one has.</summary>
    public static Int128 operator ^(Int128 left, Int128 right) => new(left.upper ^ right.upper, left.lower ^ right.lower);

    /// <summary>Every bit flipped.</summary>
    public static Int128 operator ~(Int128 value) => new(~value.upper, ~value.lower);

    /// <summary>Shifted left, by the shift's low 7 bits as .NET's is.</summary>
    public static Int128 operator <<(Int128 value, int shift)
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
    public static implicit operator BigInteger(Int128 value) => value.Big;

    /// <summary>A <see cref="BigInteger"/>'s low 128 bits.</summary>
    public static explicit operator Int128(BigInteger value) => FromBig(value);

    /// <summary>Its low 64 bits.</summary>
    public static explicit operator ulong(Int128 value) => value.lower;

    /// <summary>Its low 64 bits, signed.</summary>
    public static explicit operator long(Int128 value) => unchecked((long)value.lower);

    /// <summary>Its low 32 bits.</summary>
    public static explicit operator uint(Int128 value) => unchecked((uint)value.lower);

    /// <summary>Its low 32 bits, signed.</summary>
    public static explicit operator int(Int128 value) => unchecked((int)value.lower);

    /// <summary>Its low 16 bits.</summary>
    public static explicit operator ushort(Int128 value) => unchecked((ushort)value.lower);

    /// <summary>Its low 16 bits, signed.</summary>
    public static explicit operator short(Int128 value) => unchecked((short)value.lower);

    /// <summary>Its low 8 bits.</summary>
    public static explicit operator byte(Int128 value) => unchecked((byte)value.lower);

    /// <summary>Its low 8 bits, signed.</summary>
    public static explicit operator sbyte(Int128 value) => unchecked((sbyte)value.lower);

    /// <summary>The nearest double.</summary>
    public static explicit operator double(Int128 value) => (double)value.Big;

    /// <summary>The lesser.</summary>
    public static Int128 Min(Int128 left, Int128 right) => left <= right ? left : right;

    /// <summary>The greater.</summary>
    public static Int128 Max(Int128 left, Int128 right) => left >= right ? left : right;

    /// <inheritdoc/>
    public bool Equals(Int128 other) => this == other;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is Int128 other && this == other;

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(upper, lower);

    /// <inheritdoc/>
    public int CompareTo(object? obj) => obj is Int128 other ? CompareTo(other) : 1;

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

    private static Int128 FromBig(BigInteger value)
    {
        var bits = value & Mask;
        return new((ulong)(bits >> 64), (ulong)(bits & ulong.MaxValue));
    }

    private static readonly BigInteger Mask = (BigInteger.One << 128) - 1;
}
