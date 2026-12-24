namespace Proptastic;

// Identifiers with a check.
public static partial class Properties
{
    /// <summary>Luhn numbers, as a payment card's: 12 to 19 digits, the last the Luhn check digit of the rest. A failure shrinks to <c>"000000000000"</c>.</summary>
    /// <returns>The numbers.</returns>
    public static Identifiers LuhnNumbers() => new(Identifier.Luhn);

    /// <summary>
    /// IBANs, with no spaces: a country, the two check digits of ISO 13616's mod 97, then the
    /// country's account number in its own format. The countries are those whose account number
    /// has no national check digit of its own: DE, GB, NL, AT, IE, CH, DK and LU.
    /// </summary>
    /// <returns>The IBANs.</returns>
    public static Identifiers Ibans() => new(Identifier.Iban);

    /// <summary>ISINs: a country (US, GB, DE, FR, JP, CH, or XS), nine letters or digits, then the Luhn check digit of the whole with each letter as its number, A as 10.</summary>
    /// <returns>The ISINs.</returns>
    public static Identifiers Isins() => new(Identifier.Isin);

    /// <summary>ISBN-13s, with no hyphens: 978 or 979, nine digits, then the check digit. A failure shrinks to <c>"9780000000002"</c>.</summary>
    /// <returns>The ISBNs.</returns>
    public static Identifiers Isbns() => new(Identifier.Isbn);
}
