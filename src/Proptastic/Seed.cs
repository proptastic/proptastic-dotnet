using System;
using System.Globalization;
using System.Linq;

namespace Proptastic;

/// <summary>
/// The number every random try of a property is drawn from, printed and read as <c>0x</c> and hex
/// digits, as a failure prints it: <c>0x5eed</c>.
/// </summary>
/// <param name="Value">The seed's 64 bits.</param>
public readonly record struct Seed(ulong Value)
{
    /// <summary>
    /// A seed as text: <c>0x</c> (or <c>0X</c>) and 1 to 16 hex digits, with space around it
    /// allowed; null for anything else, a bare number included.
    /// </summary>
    /// <param name="text">The text to read.</param>
    /// <returns>The seed, or null.</returns>
    public static Seed? Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var said = text.Trim();
        var hasPrefix = said.StartsWith("0x", StringComparison.Ordinal)
            || said.StartsWith("0X", StringComparison.Ordinal);
        var digits = hasPrefix ? said[2..] : "";
        if (!hasPrefix || !HexDigitsOnly(digits))
        {
            return null;
        }
        return new Seed(ulong.Parse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture));
    }

    /// <summary>The seed as a failure prints it: <c>0x5eed</c>.</summary>
    /// <returns>The text.</returns>
    public override string ToString() => "0x" + Value.ToString("x", CultureInfo.InvariantCulture);

    /// <summary>
    /// What a bad seed's error says: what was given, why it isn't a seed, and the variable that
    /// sets the one meant, or <paramref name="rerun"/>'s line with it where it gives one, the
    /// test's rerun line, as a failure's is. <paramref name="place"/> names what gave it, as
    /// <c>PROPTASTIC_SEED</c>.
    /// </summary>
    internal static string Refusal(string said, string place, Func<Seed, string?>? rerun = null)
    {
        var fix = (HexDigitsOnly(said) ? Parse("0x" + said) : null) ?? new Seed(0x5eed);
        var shown = said.Length == 0 ? "empty" : said;
        var line = rerun?.Invoke(fix) ?? $"PROPTASTIC_SEED={fix}";
        var refusal = $"proptastic: {place} is {shown}, which isn't a seed."
            + $" Seeds are 0x and hex digits, as failures print them.\n  {line}";
        if (DecimalDigitsOnly(said))
        {
            var decimalSeed = new Seed(ulong.Parse(said, CultureInfo.InvariantCulture));
            refusal += $"\n  (or {decimalSeed}, if {said} was decimal)";
        }
        return refusal;
    }

    /// <summary>1 to 16 of 0 to 9, a to f and A to F: no sign, no other script's digits.</summary>
    internal static bool HexDigitsOnly(string said) =>
        said.Length is >= 1 and <= 16 && said.All(char.IsAsciiHexDigit);

    /// <summary>1 to 19 of 0 to 9, which always fit 64 bits.</summary>
    internal static bool DecimalDigitsOnly(string said) =>
        said.Length is >= 1 and <= 19 && said.All(char.IsAsciiDigit);
}
