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
    internal static string Written(DecimalDigits exact, Func<string, bool> readsBack)
    {
        ArgumentNullException.ThrowIfNull(exact);
        var fewest = 1;
        while (exact.EitherSide(fewest) is var (below, above) && !readsBack(below.Text) && !readsBack(above.Text))
        {
            fewest++;
        }
        return exact.Closest(Math.Max(fewest, 2), readsBack).LaidOut();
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
    private DecimalDigits Closest(int length, Func<string, bool> readsBack)
    {
        var (below, above) = EitherSide(length);
        var belowIsNearer = RestAgainstHalf(length) switch
        {
            < 0 => true,
            > 0 => false,
            _ => below.Digits[below.Digits.Count - 1] % 2 == 0,
        };
        return belowIsNearer && readsBack(below.Text) ? below : above;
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

    /// <summary>The digits as text .NET's parser reads: <c>4.9E-324</c>.</summary>
    private string Text => $"{Digits[0]}.{string.Concat(Digits.Skip(1))}E{Exponent}";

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
