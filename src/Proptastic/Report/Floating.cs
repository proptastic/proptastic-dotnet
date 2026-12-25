using System;
using System.Globalization;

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
    internal static string Shown(double number) => Shown(number, () => Magnitude(Math.Abs(number)));

    /// <summary><paramref name="number"/> as a failure prints it.</summary>
    internal static string Shown(float number) => Shown(number, () => Magnitude(Math.Abs(number)));

    /// <summary><paramref name="number"/> as C# writes it: <c>1.0E-5</c>, <c>double.NaN</c>.</summary>
    internal static string Written(double number) => Written(number, "double", "", () => Shown(number));

    /// <summary><paramref name="number"/> as C# writes it: <c>2.4414062E-4f</c>, <c>float.NaN</c>.</summary>
    internal static string Written(float number) => Written(number, "float", "f", () => Shown(number));

    /// <summary>
    /// <paramref name="number"/>, held as a double, exactly as a float is, as a failure prints it:
    /// <paramref name="magnitude"/> its digits where it's finite and not 0.
    /// </summary>
    private static string Shown(double number, Func<string> magnitude)
    {
        var sign = IsNegative(number) ? "-" : "";
        if (double.IsNaN(number))
        {
            return "NaN";
        }
        if (double.IsInfinity(number))
        {
            return sign + "Infinity";
        }
        return number == 0 ? sign + "0.0" : sign + magnitude();
    }

    private static string Written(double number, string keyword, string suffix, Func<string> shown)
    {
        if (double.IsNaN(number))
        {
            return keyword + ".NaN";
        }
        if (double.IsInfinity(number))
        {
            return keyword + (IsNegative(number) ? ".NegativeInfinity" : ".PositiveInfinity");
        }
        return shown() + suffix;
    }

    /// <summary>Whether <paramref name="number"/>'s sign bit is set: -0.0 and -NaN too.</summary>
    private static bool IsNegative(double number) => BitConverter.DoubleToInt64Bits(number) < 0;

    /// <summary>A finite double above 0, as Java 19 writes it.</summary>
    private static string Magnitude(double magnitude) =>
        DecimalDigits.Written(DecimalDigits.Expansion(magnitude), text => double.Parse(text, CultureInfo.InvariantCulture) == magnitude);

    /// <summary>A finite float above 0, as Java 19 writes it.</summary>
    private static string Magnitude(float magnitude) =>
        DecimalDigits.Written(DecimalDigits.Expansion(magnitude), text => float.Parse(text, CultureInfo.InvariantCulture) == magnitude);
}
