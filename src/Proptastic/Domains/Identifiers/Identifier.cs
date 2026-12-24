using System;
using System.Linq;
using System.Text;

namespace Proptastic;

/// <summary>An identifier with a check (decision 98): a body drawn by construction, then its check.</summary>
internal enum Identifier
{
    /// <summary>12 to 19 digits, as a payment card's: digits, then the Luhn check digit.</summary>
    Luhn,

    /// <summary>A country, two check digits by ISO 13616's mod 97, then the country's BBAN.</summary>
    Iban,

    /// <summary>A country, nine letters or digits, then the Luhn digit of the whole, A as 10.</summary>
    Isin,

    /// <summary>An ISBN-13: 978 or 979, nine digits, then the check digit, digits weighted 1 and 3.</summary>
    Isbn,
}

/// <summary>How each identifier's body is drawn and its check made, as Java's edition does.</summary>
internal static class Checks
{
    /// <summary>
    /// The IBAN countries, as their code then each part of the account number, its BBAN: how many
    /// characters, then their kind, <c>n</c> digits, <c>a</c> capital letters, <c>c</c> either.
    /// Only countries whose BBAN has no national check digit (the contract's <c>ibanCountries</c>).
    /// </summary>
    internal static readonly string[] IbanCountries = ["DE 8n10n", "GB 4a6n8n", "NL 4a10n", "AT 5n11n", "IE 4a6n8n", "CH 5n12c", "DK 4n9n1n", "LU 3n13c"];

    /// <summary>The ISIN countries: those with the most securities, and XS, an international one (<c>isinCountries</c>).</summary>
    internal static readonly string[] IsinCountries = ["US", "GB", "DE", "FR", "JP", "CH", "XS"];

    internal const string Digits = "0123456789";

    internal const string Letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";

    private const string Alphanumerics = Digits + Letters;

    /// <summary>A Luhn number's lengths, a payment card's, its check digit included.</summary>
    private const ulong ShortestLuhn = 12;

    private const ulong LongestLuhn = 19;

    /// <summary>A digit's worth in a Luhn sum where it's doubled: twice it, its two digits added.</summary>
    private static readonly int[] Doubled = [0, 2, 4, 6, 8, 1, 3, 5, 7, 9];

    /// <summary>A body drawn from <paramref name="source"/>: everything but the check.</summary>
    internal static string Body(this Identifier identifier, Source source) => identifier switch
    {
        Identifier.Luhn => Drawn(source, ShortestLuhn + source.Choice(LongestLuhn - ShortestLuhn) - 1, Digits),
        Identifier.Iban => IbanBody(source),
        Identifier.Isin => IsinCountries[Picked(source, IsinCountries.Length)] + Drawn(source, 9, Alphanumerics),
        _ => (source.Choice(1) == 0 ? "978" : "979") + Drawn(source, 9, Digits),
    };

    /// <summary><paramref name="body"/> with its check where the format puts it.</summary>
    internal static string WithCheck(this Identifier identifier, string body) => identifier switch
    {
        Identifier.Luhn => body + Luhn(body),
        Identifier.Iban => string.Create(
            System.Globalization.CultureInfo.InvariantCulture, $"{body[..2]}{98 - Mod97(body[2..] + body[..2] + "00"):00}{body[2..]}"),
        Identifier.Isin => body + Luhn(AsDigits(body)),
        _ => body + IsbnCheck(body),
    };

    /// <summary>Whether <paramref name="value"/> passes its check: it is its own body with the check that body makes.</summary>
    internal static bool Valid(this Identifier identifier, string value) =>
        identifier.WithCheck(identifier == Identifier.Iban ? value[..2] + value[4..] : value[..^1]) == value;

    /// <summary>A country, then each part of its BBAN in that part's alphabet.</summary>
    private static string IbanBody(Source source)
    {
        var country = IbanCountries[Picked(source, IbanCountries.Length)];
        var body = new StringBuilder(country[..2]);
        ulong count = 0;
        foreach (var kind in country[3..])
        {
            var alphabet = kind switch
            {
                'n' => Digits,
                'a' => Letters,
                'c' => Alphanumerics,
                _ => null,
            };
            if (alphabet is null)
            {
                count = count * 10 + (ulong)(kind - '0');
                continue;
            }
            body.Append(Drawn(source, count, alphabet));
            count = 0;
        }
        return body.ToString();
    }

    /// <summary>One of <paramref name="count"/> things, by its place: the first the simplest.</summary>
    private static int Picked(Source source, int count) => (int)source.Choice((ulong)count - 1);

    /// <summary><paramref name="count"/> characters of <paramref name="alphabet"/>, each its first as a counterexample shrinks.</summary>
    private static string Drawn(Source source, ulong count, string alphabet)
    {
        var text = new StringBuilder();
        for (ulong place = 0; place < count; place++)
        {
            text.Append(alphabet[Picked(source, alphabet.Length)]);
        }
        return text.ToString();
    }

    /// <summary>The Luhn check digit of <paramref name="payload"/>'s digits: from the right, every other one doubled, the first of them the last digit's.</summary>
    private static int Luhn(string payload)
    {
        var sum = payload.Reverse().Select((digit, place) => place % 2 == 0 ? Doubled[digit - '0'] : digit - '0').Sum();
        return (10 - sum % 10) % 10;
    }

    /// <summary>The ISBN-13 check digit of <paramref name="body"/>'s twelve digits, weighted 1 and 3 from the left.</summary>
    private static int IsbnCheck(string body)
    {
        var sum = body.Select((digit, place) => (digit - '0') * (place % 2 == 0 ? 1 : 3)).Sum();
        return (10 - sum % 10) % 10;
    }

    /// <summary><paramref name="text"/> with each letter as its number, A as 10 to Z as 35.</summary>
    private static string AsDigits(string text) =>
        string.Concat(text.Select(each => char.IsAsciiDigit(each) ? each.ToString() : (each - 'A' + 10).ToString(System.Globalization.CultureInfo.InvariantCulture)));

    /// <summary><paramref name="text"/>, its letters as their numbers, mod 97.</summary>
    private static int Mod97(string text) => AsDigits(text).Aggregate(0, (remainder, digit) => (remainder * 10 + (digit - '0')) % 97);
}

/// <summary>
/// Identifiers with a check, as strings: made by <c>LuhnNumbers()</c>, <c>Ibans()</c>,
/// <c>Isins()</c> and <c>Isbns()</c>, each valid, or each a character off with
/// <see cref="Mistyped"/>, so both sides of a validator are drawn.
/// </summary>
public sealed class Identifiers : Domain<string>
{
    private readonly Identifier identifier;
    private readonly bool mistyped;

    internal Identifiers(Identifier identifier, bool mistyped = false)
    {
        this.identifier = identifier;
        this.mistyped = mistyped;
    }

    internal override string Shape => identifier switch
    {
        Identifier.Luhn => "LuhnNumbers()",
        Identifier.Iban => "Ibans()",
        Identifier.Isin => "Isins()",
        _ => "Isbns()",
    } + (mistyped ? ".Mistyped()" : "");

    /// <summary>
    /// Each identifier with one character typed wrong, a digit for another digit or a letter for
    /// another letter, which its check catches: what a validator must refuse. It's drawn valid,
    /// then a place and how far along its alphabet to change it, so it shrinks toward a change at
    /// the first character to the next one.
    /// </summary>
    /// <returns>The mistyped identifiers.</returns>
    /// <example>
    /// <code>
    /// static bool Luhn(string number) => number.Reverse()
    ///     .Select((digit, at) => (digit - '0') * (at % 2 == 1 ? 2 : 1))
    ///     .Sum(value => value > 9 ? value - 9 : value) % 10 == 0;
    /// ForAll(LuhnNumbers().Mistyped()).Check(number => Assert.False(Luhn(number)));
    /// </code>
    /// </example>
    public Identifiers Mistyped() => new(identifier, true);

    /// <summary>A body, then its check; then, mistyped, one character changed.</summary>
    public override string Draw(Source source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var valid = identifier.WithCheck(identifier.Body(source));
        return mistyped ? Mistype(source, valid, typed => identifier.Valid(typed)) : valid;
    }

    /// <summary>
    /// <paramref name="valid"/> with the character at one place changed to another of its kind
    /// that <paramref name="passes"/> refuses: each other one in turn from the one drawn. The try
    /// is discarded, as a filter discards one, if no change there fails.
    /// </summary>
    internal static string Mistype(Source source, string valid, Func<string, bool> passes)
    {
        var at = (int)source.Choice((ulong)valid.Length - 1);
        var alphabet = char.IsAsciiDigit(valid[at]) ? Checks.Digits : Checks.Letters;
        var from = valid[at] - alphabet[0];
        var step = 1 + (int)source.Choice((ulong)alphabet.Length - 2);
        for (var tried = 0; tried < alphabet.Length - 1; tried++)
        {
            var typed = string.Concat(valid.AsSpan(0, at), alphabet.AsSpan((from + step + tried) % alphabet.Length, 1), valid.AsSpan(at + 1));
            if (!passes(typed))
            {
                return typed;
            }
        }
        source.Reject(".Mistyped()");
        return valid;
    }
}
