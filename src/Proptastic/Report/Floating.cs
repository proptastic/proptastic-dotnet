using System;
using System.Globalization;
using System.Numerics;

namespace Proptastic.Report;

/// <summary>
/// A floating-point number as every edition prints it (decision 195), and as C# writes it to pin
/// it. A finite one prints as the javadoc of JDK 19 and later specifies Java's
/// <c>Double.toString</c> and <c>Float.toString</c>: of the decimals that round to the value, those
/// of the fewest digits, or of one or two where one is the fewest, and of those the closest, the
/// one whose last digit is even on a tie; written out from 10^-3 up to, not including, 10^7, else
/// in E notation. So 1e-5 is <c>1.0E-5</c> where .NET writes <c>1E-05</c>, and the least double
/// <c>4.9E-324</c> where .NET writes <c>5E-324</c>. The infinities print <c>Infinity</c> and
/// <c>-Infinity</c>, and not-a-number <c>NaN</c> (decision 117).
/// </summary>
internal static class Floating
{
    /// <summary><paramref name="number"/> as a failure prints it.</summary>
    internal static string Shown(double number) => Shown(number, Magnitude);

    /// <summary><paramref name="number"/> as a failure prints it.</summary>
    internal static string Shown(float number) => Shown(number, Magnitude);

    /// <summary><paramref name="number"/> as C# writes it: <c>1.0E-5</c>, <c>double.NaN</c>.</summary>
    internal static string Written(double number) => Written(number, "double", "");

    /// <summary><paramref name="number"/> as C# writes it: <c>2.4414062E-4f</c>, <c>float.NaN</c>.</summary>
    internal static string Written(float number) => Written(number, "float", "f");

    /// <summary><paramref name="number"/>, a <c>double</c> or a <c>float</c>, as C# writes it.</summary>
    internal static string Written<T>(T number)
        where T : IBinaryFloatingPointIeee754<T> => number switch
        {
            float single => Written(single),
            _ => Written(double.CreateTruncating(number)),
        };

    private static string Shown<T>(T number, Func<T, string> magnitude)
        where T : IBinaryFloatingPointIeee754<T>
    {
        var sign = T.IsNegative(number) ? "-" : "";
        if (T.IsNaN(number))
        {
            return "NaN";
        }
        if (T.IsInfinity(number))
        {
            return sign + "Infinity";
        }
        return T.IsZero(number) ? sign + "0.0" : sign + magnitude(T.Abs(number));
    }

    private static string Written<T>(T number, string keyword, string suffix)
        where T : IBinaryFloatingPointIeee754<T>
    {
        if (T.IsNaN(number))
        {
            return keyword + ".NaN";
        }
        if (T.IsInfinity(number))
        {
            return keyword + (T.IsNegative(number) ? ".NegativeInfinity" : ".PositiveInfinity");
        }
        var shown = typeof(T) == typeof(float) ? Shown(float.CreateTruncating(number)) : Shown(double.CreateTruncating(number));
        return shown + suffix;
    }

    /// <summary>A finite double above 0, as Java 19 writes it.</summary>
    private static string Magnitude(double magnitude) =>
        DecimalDigits.Written(DecimalDigits.Expansion(magnitude), text => double.Parse(text, CultureInfo.InvariantCulture) == magnitude);

    /// <summary>A finite float above 0, as Java 19 writes it.</summary>
    private static string Magnitude(float magnitude) =>
        DecimalDigits.Written(DecimalDigits.Expansion(magnitude), text => float.Parse(text, CultureInfo.InvariantCulture) == magnitude);
}
