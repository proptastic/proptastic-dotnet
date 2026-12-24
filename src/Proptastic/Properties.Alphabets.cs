namespace Proptastic;

// The named alphabets a string domain draws from: Strings().From(Letters, Digits).
public static partial class Properties
{
    /// <summary>The ten digits, <c>0</c> to <c>9</c>: <c>Strings().From(Digits)</c>.</summary>
    public const string Digits = "0123456789";

    /// <summary>The hex digits, lower case first, then upper: <c>Strings().From(HexDigits)</c>.</summary>
    public const string HexDigits = "0123456789abcdefABCDEF";

    /// <summary>The letters <c>a</c> to <c>z</c>.</summary>
    public const string Lowercase = "abcdefghijklmnopqrstuvwxyz";

    /// <summary>The letters <c>A</c> to <c>Z</c>.</summary>
    public const string Uppercase = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";

    /// <summary>The ASCII letters, lower case first, then upper.</summary>
    public const string Letters = Lowercase + Uppercase;

    /// <summary>The ASCII letters, then the digits.</summary>
    public const string Alphanumeric = Letters + Digits;

    /// <summary>Every printable ASCII character, in the order <c>Strings()</c> ranks them: letters, digits, the space, then punctuation.</summary>
    public const string PrintableAscii = Alphanumeric + " !\"#$%&'()*+,-./:;<=>?@[\\]^_`{|}~";

    /// <summary>ASCII whitespace, the space first: space, tab, line feed, carriage return, vertical tab, form feed.</summary>
    public const string Whitespace = " \t\n\r\v\f";
}
