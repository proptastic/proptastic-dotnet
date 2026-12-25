using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;

namespace Proptastic.Report;

/// <summary>
/// A decimal's digits, the first not zero, and the power of ten of the first: a floating-point
/// number's exact expansion, and the shorter decimals either side of it.
/// </summary>
internal sealed record DecimalDigits(IReadOnlyList<byte> Digits, int Exponent)
{
    /// <summary>The exact decimal expansion of <paramref name="magnitude"/>, finite and above 0.</summary>
    internal static DecimalDigits Expansion(double magnitude)
    {
        var bits = BitConverter.DoubleToUInt64Bits(magnitude);
        var (biased, fraction) = ((int)(bits >> 52), bits & ((1UL << 52) - 1));
        return biased == 0 ? Exact(fraction, -1074) : Exact(fraction | (1UL << 52), biased - 1075);
    }

    /// <summary>The exact decimal expansion of <paramref name="magnitude"/>, finite and above 0.</summary>
    internal static DecimalDigits Expansion(float magnitude)
    {
        var bits = BitConverter.SingleToUInt32Bits(magnitude);
        var (biased, fraction) = ((int)(bits >> 23), bits & ((1U << 23) - 1));
        return biased == 0 ? Exact(fraction, -149) : Exact(fraction | (1U << 23), biased - 150);
    }

    /// <summary>
    /// The decimal of the fewest digits, at least two, that <paramref name="readsBack"/> to the
    /// value <paramref name="exact"/> expands, and of those the closest, laid out as Java lays it
    /// out. A decimal of 17 digits, 9 for a float, always reads back, so the search ends there.
    /// </summary>
    internal static string Written(DecimalDigits exact, Func<DecimalDigits, bool> readsBack) => exact.Shortest(2, readsBack).LaidOut();

    /// <summary>
    /// Of the decimals of at least <paramref name="least"/> digits that <paramref name="readsBack"/>
    /// to the value this expands, those of the fewest digits, and of those the closest, the one
    /// whose last digit is even on a tie.
    /// </summary>
    internal DecimalDigits Shortest(int least, Func<DecimalDigits, bool> readsBack)
    {
        var fewest = 1;
        while (EitherSide(fewest) is var (below, above) && !readsBack(below) && !readsBack(above))
        {
            fewest++;
        }
        return Closest(Math.Max(fewest, least), readsBack);
    }

    /// <summary>
    /// Whether a decimal reads back as the finite double <paramref name="magnitude"/>, above 0: lies
    /// nearer it than either neighbour, or halfway, where its mantissa is even, as IEEE 754 rounds.
    /// Worked out exactly, as no runtime's parser is asked: Unity's Mono throws past
    /// <c>double.MaxValue</c> and rounds as .NET Framework did.
    /// </summary>
    internal static Func<DecimalDigits, bool> ReadsBackAs(double magnitude)
    {
        var bits = BitConverter.DoubleToUInt64Bits(magnitude);
        var (biased, fraction) = ((int)(bits >> 52), bits & ((1UL << 52) - 1));
        return biased == 0
            ? Between(fraction, -1074, lowestOfItsPower: false)
            : Between(fraction | (1UL << 52), biased - 1075, lowestOfItsPower: fraction == 0 && biased > 1);
    }

    /// <summary>Whether a decimal reads back as the finite float <paramref name="magnitude"/>, above 0, as a double does.</summary>
    internal static Func<DecimalDigits, bool> ReadsBackAs(float magnitude)
    {
        var bits = BitConverter.SingleToUInt32Bits(magnitude);
        var (biased, fraction) = ((int)(bits >> 23), bits & ((1U << 23) - 1));
        return biased == 0
            ? Between(fraction, -149, lowestOfItsPower: false)
            : Between(fraction | (1U << 23), biased - 150, lowestOfItsPower: fraction == 0 && biased > 1);
    }

    /// <summary>
    /// Whether a decimal lies between the midpoints either side of <paramref name="mantissa"/> ×
    /// 2^<paramref name="power"/>, both counted where the mantissa is even. The midpoint below is
    /// half as far where the value is the lowest of its power of two, as the one below has a finer step.
    /// </summary>
    private static Func<DecimalDigits, bool> Between(ulong mantissa, int power, bool lowestOfItsPower)
    {
        // the midpoints as whole numbers × 2^(power - 2)
        var above = (new BigInteger(mantissa) * 4) + 2;
        var below = (new BigInteger(mantissa) * 4) - (lowestOfItsPower ? 1 : 2);
        var even = mantissa % 2 == 0;
        return candidate =>
        {
            var (whole, tens) = candidate.Scaled();
            var (left, right) = Compared(whole, tens, power - 2);
            var againstAbove = (left * 1).CompareTo(right * above);
            var againstBelow = left.CompareTo(right * below);
            return (againstAbove < 0 || (even && againstAbove == 0)) && (againstBelow > 0 || (even && againstBelow == 0));
        };
    }

    /// <summary>
    /// <paramref name="whole"/> × 10^<paramref name="tens"/> and 2^<paramref name="twos"/> as two
    /// whole numbers in the same ratio, so a bound × 2^<paramref name="twos"/> compares by the second.
    /// </summary>
    private static (BigInteger Left, BigInteger Right) Compared(BigInteger whole, int tens, int twos)
    {
        var left = tens >= 0 ? whole * BigInteger.Pow(10, tens) : whole;
        var right = tens >= 0 ? BigInteger.One : BigInteger.Pow(10, -tens);
        return twos >= 0 ? (left, right << twos) : (left << -twos, right);
    }

    /// <summary>The decimal as a whole number of its digits × 10^the second.</summary>
    private (BigInteger Whole, int Tens) Scaled() =>
        (BigInteger.Parse(string.Concat(Digits), CultureInfo.InvariantCulture), Exponent - (Digits.Count - 1));

    /// <summary>The digits, the first not zero, and the power of ten of the first.</summary>
    internal (string Digits, int Exponent) Plain() =>
        (string.Concat(Digits).TrimEnd('0') is { Length: > 0 } kept ? kept : "0", Exponent);

    /// <summary>
    /// The first <paramref name="count"/> digits, the last rounded half up from the rest, as a
    /// whole number, and the power of ten of the first: what .NET 10 writes in E notation.
    /// </summary>
    internal (BigInteger Digits, int Exponent) Significant(int count)
    {
        var kept = BigInteger.Parse(string.Concat(Enumerable.Range(0, count).Select(At)), CultureInfo.InvariantCulture);
        var up = At(count) >= 5;
        if (!up)
        {
            return (kept, Exponent);
        }
        var rounded = kept + 1;
        return rounded == BigInteger.Pow(10, count) ? (rounded / 10, Exponent + 1) : (rounded, Exponent);
    }

    /// <summary><paramref name="mantissa"/> × 2^<paramref name="power"/>, in decimal, exactly.</summary>
    private static DecimalDigits Exact(ulong mantissa, int power)
    {
        var whole = power >= 0
            ? new BigInteger(mantissa) << power
            : new BigInteger(mantissa) * BigInteger.Pow(5, -power);
        var text = whole.ToString(CultureInfo.InvariantCulture);
        var exponent = text.Length - 1 + Math.Min(power, 0);
        return new DecimalDigits([.. text.Select(digit => (byte)(digit - '0'))], exponent);
    }

    /// <summary>The digit at <paramref name="place"/>, 0 past the last.</summary>
    private byte At(int place) => place < Digits.Count ? Digits[place] : (byte)0;

    /// <summary>
    /// The decimals of <paramref name="length"/> digits at or below this one, and one unit above
    /// that. Where this has no more digits, the one below is this itself, the nearer.
    /// </summary>
    private (DecimalDigits Below, DecimalDigits Above) EitherSide(int length)
    {
        var below = new DecimalDigits([.. Enumerable.Range(0, length).Select(At)], Exponent);
        return (below, below.Next());
    }

    /// <summary>
    /// Of the decimals of <paramref name="length"/> digits either side of this one, the nearer,
    /// the one whose last digit is even on a tie, if it reads back, else the other. One of them
    /// does: a shorter decimal that reads back lies beyond the one on its side.
    /// </summary>
    private DecimalDigits Closest(int length, Func<DecimalDigits, bool> readsBack)
    {
        var (below, above) = EitherSide(length);
        var belowIsNearer = RestAgainstHalf(length) switch
        {
            < 0 => true,
            > 0 => false,
            _ => below.Digits[below.Digits.Count - 1] % 2 == 0,
        };
        return belowIsNearer && readsBack(below) ? below : above;
    }

    /// <summary>How the digits past <paramref name="length"/>, as a fraction of the last kept, compare with a half.</summary>
    private int RestAgainstHalf(int length)
    {
        var first = At(length);
        if (first != 5)
        {
            return first.CompareTo((byte)5);
        }
        return Digits.Skip(length + 1).Any(digit => digit != 0) ? 1 : 0;
    }

    /// <summary>The decimal one unit in its last digit above, <c>1.00</c> above <c>0.999</c>.</summary>
    private DecimalDigits Next()
    {
        var digits = Digits.ToArray();
        for (var place = digits.Length - 1; place >= 0; place--)
        {
            if (digits[place] < 9)
            {
                digits[place]++;
                return this with { Digits = digits };
            }
            digits[place] = 0;
        }
        return new DecimalDigits([1, .. digits[..^1]], Exponent + 1);
    }

    /// <summary><c>0.001</c> and <c>9999999.0</c> written out; <c>1.0E-4</c> and <c>1.0E7</c> in E notation.</summary>
    private string LaidOut()
    {
        var digits = string.Concat(Digits).TrimEnd('0');
        if (Exponent is >= -3 and < 7)
        {
            return WrittenOut(digits, Exponent);
        }
        var rest = digits.Length == 1 ? "0" : digits[1..];
        return $"{digits[0]}.{rest}E{Exponent}";
    }

    /// <summary><paramref name="digits"/>, the first at 10^<paramref name="exponent"/>, with at least one after the point.</summary>
    private static string WrittenOut(string digits, int exponent)
    {
        if (exponent < 0)
        {
            return "0." + new string('0', -exponent - 1) + digits;
        }
        var whole = exponent + 1;
        return digits.Length <= whole
            ? digits + new string('0', whole - digits.Length) + ".0"
            : digits[..whole] + "." + digits[whole..];
    }
}
