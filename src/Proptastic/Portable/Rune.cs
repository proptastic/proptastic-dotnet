using System;
using System.Collections.Generic;

namespace Proptastic.Portable;

/// <summary>
/// .NET's <c>System.Text.Rune</c>, a Unicode scalar value, which .NET Standard 2.1 lacks: the
/// members the library uses, as .NET's behave.
/// </summary>
internal readonly struct Rune : IEquatable<Rune>, IComparable<Rune>
{
    /// <summary>The scalar <paramref name="value"/>; it throws where it isn't one.</summary>
    public Rune(int value)
    {
        if (!IsScalar(value))
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, "not a Unicode scalar value");
        }
        Value = value;
    }

    /// <summary>The scalar <paramref name="unit"/> is; it throws for a surrogate.</summary>
    public Rune(char unit)
        : this((int)unit)
    {
    }

    /// <summary>The code point.</summary>
    public int Value { get; }

    /// <summary>Whether it's in the Basic Multilingual Plane, one UTF-16 unit.</summary>
    public bool IsBmp => Value <= 0xFFFF;

    /// <summary>Whether it's ASCII.</summary>
    public bool IsAscii => Value < 0x80;

    /// <summary>Whether they're the same scalar.</summary>
    public static bool operator ==(Rune left, Rune right) => left.Value == right.Value;

    /// <summary>Whether they're different scalars.</summary>
    public static bool operator !=(Rune left, Rune right) => left.Value != right.Value;

    /// <summary>The scalar <paramref name="value"/>, where it's one: whether it is.</summary>
    public static bool TryCreate(int value, out Rune result)
    {
        result = IsScalar(value) ? new Rune(value) : default;
        return IsScalar(value);
    }

    /// <summary>The scalar <paramref name="value"/>, where it's one: whether it is.</summary>
    public static bool TryCreate(uint value, out Rune result)
    {
        var scalar = value <= 0x10FFFF && IsScalar((int)value);
        result = scalar ? new Rune((int)value) : default;
        return scalar;
    }

    /// <inheritdoc/>
    public override string ToString() => char.ConvertFromUtf32(Value);

    /// <inheritdoc/>
    public bool Equals(Rune other) => Value == other.Value;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is Rune other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => Value;

    /// <inheritdoc/>
    public int CompareTo(Rune other) => Value.CompareTo(other.Value);

    private static bool IsScalar(int value) => value is >= 0 and <= 0x10FFFF and (< 0xD800 or > 0xDFFF);
}

/// <summary>A string's scalars, as .NET's <c>EnumerateRunes</c> gives them, for .NET Standard 2.1.</summary>
internal static class Runes
{
    /// <summary>
    /// <paramref name="text"/>'s scalars, in order: a surrogate pair one scalar, and a lone
    /// surrogate the replacement character, as .NET's do.
    /// </summary>
    public static IEnumerable<Rune> EnumerateRunes(this string text)
    {
        for (var at = 0; at < text.Length; at++)
        {
            if (char.IsHighSurrogate(text[at]) && at + 1 < text.Length && char.IsLowSurrogate(text[at + 1]))
            {
                yield return new Rune(char.ConvertToUtf32(text[at], text[++at]));
            }
            else
            {
                yield return new Rune(char.IsSurrogate(text[at]) ? '\uFFFD' : text[at]);
            }
        }
    }
}
