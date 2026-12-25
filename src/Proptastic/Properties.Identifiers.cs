namespace Proptastic;

// Identifiers with a check.
public static partial class Properties
{
    /// <summary>Luhn numbers, as a payment card's: 12 to 19 digits, the last the Luhn check digit of the rest. A failure shrinks to <c>"000000000000"</c>.</summary>
    /// <returns>The numbers.</returns>
    /// <example>
    /// <code>
    /// static bool Luhn(string number) => number.Reverse()
    ///     .Select((digit, at) => (digit - '0') * (at % 2 == 1 ? 2 : 1))
    ///     .Sum(value => value > 9 ? value - 9 : value) % 10 == 0;
    /// ForAll(LuhnNumbers()).Check(number => Assert.True(Luhn(number)));
    /// </code>
    /// </example>
    public static Identifiers LuhnNumbers() => new(Identifier.Luhn);

    /// <summary>
    /// IBANs, with no spaces: a country, the two check digits of ISO 13616's mod 97, then the
    /// country's account number in its own format. The countries are those whose account number
    /// has no national check digit of its own: DE, GB, NL, AT, IE, CH, DK and LU.
    /// </summary>
    /// <returns>The IBANs.</returns>
    /// <example>
    /// <code>
    /// static int Mod97(string iban) => (iban[4..] + iban[..4])
    ///     .Select(each => char.IsAsciiLetter(each) ? each - 'A' + 10 : each - '0')
    ///     .Aggregate(0, (rest, value) => (rest * (value > 9 ? 100 : 10) + value) % 97);
    /// ForAll(Ibans()).Check(iban => Assert.Equal(1, Mod97(iban)));
    /// </code>
    /// </example>
    public static Identifiers Ibans() => new(Identifier.Iban);

    /// <summary>ISINs: a country (US, GB, DE, FR, JP, CH, or XS), nine letters or digits, then the Luhn check digit of the whole with each letter as its number, A as 10.</summary>
    /// <returns>The ISINs.</returns>
    /// <example>
    /// <code>
    /// ForAll(Isins()).Check(isin =>
    /// {
    ///     Assert.Equal(12, isin.Length);
    ///     Assert.True(char.IsAsciiDigit(isin[^1]));
    /// });
    /// </code>
    /// </example>
    public static Identifiers Isins() => new(Identifier.Isin);

    /// <summary>ISBN-13s, with no hyphens: 978 or 979, nine digits, then the check digit. A failure shrinks to <c>"9780000000002"</c>.</summary>
    /// <returns>The ISBNs.</returns>
    /// <example>
    /// <code>
    /// static int Weighed(string isbn) =>
    ///     isbn.Select((digit, at) => (digit - '0') * (at % 2 == 0 ? 1 : 3)).Sum();
    /// ForAll(Isbns()).Check(isbn => Assert.Equal(0, Weighed(isbn) % 10));
    /// </code>
    /// </example>
    public static Identifiers Isbns() => new(Identifier.Isbn);
}
