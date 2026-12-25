using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Proptastic.Choices;
using Proptastic.Tests.Isolation;
using Xunit;
using static Proptastic.Properties;
using static Proptastic.Tests.Contract.Contract;

namespace Proptastic.Tests.Domains;

/// <summary>Decision 98's identifiers with a check, ported from Rust's tests and held to the contract's goldens.</summary>
public class IdentifiersTests
{
    private static readonly Identifier[] All = [Identifier.Luhn, Identifier.Iban, Identifier.Isin, Identifier.Isbn];

    private static List<string> Drawn(Domain<string> domain) =>
        [.. Enumerable.Range(0, 2_000).Select(draw => Source.Random(0x5eed + (ulong)draw).Draw(domain))];

    private static (string Text, string Choices) Replayed(Domain<string> domain, string choices)
    {
        var source = Source.Replay([.. choices.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(choice => new Choice(ulong.Parse(choice, CultureInfo.InvariantCulture), ulong.MaxValue))]);
        var text = source.Draw(domain);
        return (text, source.Choices.Text);
    }

    /// <summary>Each choice repeated as many times as said: <c>Runs((1, 1), (25, 4))</c> is <c>"1 25 25 25 25"</c>.</summary>
    private static string Runs(params (ulong Choice, int Count)[] runs) =>
        string.Join(' ', runs.SelectMany(run => Enumerable.Repeat(run.Choice, run.Count)));

    private static string Smallest(Domain<string> domain, ulong seed)
    {
        using var own = OwnFoldersAttribute.Fresh();
        return Assert.Throws<PropertyFailedException>(() => ForAll(domain).Seed(seed).Check(value => Assert.Empty(value))).Message;
    }

    /// <summary>The Luhn check, written apart from the domain's: from the right, every other digit doubled, the sum a multiple of 10.</summary>
    private static bool LuhnPasses(string digits) =>
        digits.Reverse().Select((digit, place) => place % 2 == 1 ? (2 * (digit - '0')) % 9 + ((digit - '0') == 9 ? 9 : 0) : digit - '0').Sum() % 10 == 0;

    private static string InDigits(string text) =>
        string.Concat(text.Select(each => char.IsAsciiDigit(each) ? each.ToString() : (each - 'A' + 10).ToString(CultureInfo.InvariantCulture)));

    private static bool IbanPasses(string iban) =>
        InDigits(iban[4..] + iban[..4]).Aggregate(0, (remainder, digit) => (remainder * 10 + (digit - '0')) % 97) == 1;

    private static bool IsinPasses(string isin) => LuhnPasses(InDigits(isin));

    private static bool IsbnPasses(string isbn) => isbn.Select((digit, place) => (digit - '0') * (place % 2 == 0 ? 1 : 3)).Sum() % 10 == 0;

    private static bool OneOff(Identifier identifier, string typed) =>
        Enumerable.Range(0, typed.Length).Any(at =>
            (char.IsAsciiDigit(typed[at]) ? Checks.Digits : Checks.Letters).Any(other =>
                identifier.Valid(string.Concat(typed.AsSpan(0, at), [other], typed.AsSpan(at + 1)))));

    [Fact]
    public void Each_golden_identifier_is_its_body_and_its_check()
    {
        var identifiers = Section("identifiers");
        Assert.Equal(Checks.IbanCountries, identifiers["ibanCountries"]!.AsArray().Select(each => (string)each!));
        Assert.Equal(Checks.IsinCountries, identifiers["isinCountries"]!.AsArray().Select(each => (string)each!));
        var golden = identifiers["golden"]!.AsArray();
        string[] kinds = ["luhn", "iban", "isin", "isbn"];
        Assert.All(kinds.Select(kind => golden.Any(each => (string)each!["kind"]! == kind)), Assert.True);
        foreach (var each in golden)
        {
            var identifier = (string)each!["kind"]! switch
            {
                "luhn" => Identifier.Luhn,
                "iban" => Identifier.Iban,
                "isin" => Identifier.Isin,
                _ => Identifier.Isbn,
            };
            var value = (string)each["value"]!;
            Assert.Equal(value, identifier.WithCheck((string)each["body"]!));
            Assert.True(identifier.Valid(value), value);
        }
    }

    [Fact]
    public void Luhn_numbers_pass_their_check_and_are_a_payment_cards_length()
    {
        var drawn = Drawn(LuhnNumbers());
        Assert.All(drawn, number => Assert.True(LuhnPasses(number), number));
        Assert.Equal(Enumerable.Range(12, 8), drawn.Select(number => number.Length).Distinct().Order());
        Assert.Contains("value = \"000000000000\"\n", Smallest(LuhnNumbers(), 0x5eed), StringComparison.Ordinal);
    }

    [Fact]
    public void Ibans_pass_their_check_each_country_at_its_own_length()
    {
        var drawn = Drawn(Ibans());
        Assert.All(drawn, iban => Assert.True(IbanPasses(iban), iban));
        Assert.Equal(
            ["AT 20", "CH 21", "DE 22", "DK 18", "GB 22", "IE 22", "LU 20", "NL 18"],
            drawn.Select(iban => string.Create(CultureInfo.InvariantCulture, $"{iban[..2]} {iban.Length}")).Distinct().Order(StringComparer.Ordinal));
        Assert.Contains("value = \"NL54AAAA0000000000\"\n", Smallest(Ibans(), 0x5eed), StringComparison.Ordinal);
    }

    [Fact]
    public void A_bban_draws_each_part_in_its_own_alphabet()
    {
        var (iban, choices) = Replayed(Ibans(), Runs((1, 1), (25, 4), (9, 14)));
        Assert.Equal("GB10ZZZZ99999999999999", iban);
        Assert.StartsWith("1/7 25/25 ", choices, StringComparison.Ordinal);
        Assert.Equal("CH4511111ZZZZZZZZZZZZ", Replayed(Ibans(), Runs((5, 1), (1, 5), (35, 12))).Text);
        Assert.True(IbanPasses("CH4511111ZZZZZZZZZZZZ"));
    }

    [Fact]
    public void Isins_and_isbns_pass_their_checks()
    {
        var isins = Drawn(Isins());
        Assert.All(isins, isin => Assert.True(IsinPasses(isin) && isin.Length == 12, isin));
        Assert.Equal(Checks.IsinCountries.Order(StringComparer.Ordinal), isins.Select(isin => isin[..2]).Distinct().Order(StringComparer.Ordinal));
        Assert.Equal("XSZ000000008", Replayed(Isins(), "6 35").Text);
        var isbns = Drawn(Isbns());
        Assert.All(isbns, isbn => Assert.True(IsbnPasses(isbn) && isbn.Length == 13, isbn));
        Assert.Equal(["978", "979"], isbns.Select(isbn => isbn[..3]).Distinct().Order(StringComparer.Ordinal));
        Assert.Contains("value = \"9780000000002\"\n", Smallest(Isbns(), 0x5eed), StringComparison.Ordinal);
    }

    [Fact]
    public void An_identifier_draws_its_body_as_javas_edition_does()
    {
        var (number, choices) = Replayed(LuhnNumbers(), "");
        Assert.Equal("000000000000", number);
        Assert.Equal("0/7" + string.Concat(Enumerable.Repeat(" 0/9", 11)), choices);
        Assert.Equal(19, Replayed(LuhnNumbers(), "7").Text.Length);
        Assert.Equal("799273987104", Replayed(LuhnNumbers(), "0 7 9 9 2 7 3 9 8 7 1 0").Text);
        Assert.Equal("9790000000001", Replayed(Isbns(), "1").Text);
    }

    [Fact]
    public void A_mistyped_identifier_is_one_character_off_and_fails_its_check()
    {
        foreach (var identifier in All)
        {
            Assert.All(Drawn(new Identifiers(identifier).Mistyped()), typed =>
            {
                Assert.False(identifier.Valid(typed), typed);
                Assert.True(OneOff(identifier, typed), typed);
            });
        }
        Assert.DoesNotContain(Drawn(LuhnNumbers().Mistyped()), LuhnPasses);
        Assert.DoesNotContain(Drawn(Ibans().Mistyped()), IbanPasses);
        Assert.DoesNotContain(Drawn(Isins().Mistyped()), IsinPasses);
        Assert.DoesNotContain(Drawn(Isbns().Mistyped()), IsbnPasses);
    }

    [Fact]
    public void A_mistyped_character_is_another_of_its_kind_as_far_along_as_drawn()
    {
        var (typed, choices) = Replayed(LuhnNumbers().Mistyped(), "");
        Assert.Equal("100000000000", typed);
        Assert.EndsWith(" 0/11 0/8", choices, StringComparison.Ordinal);
        Assert.Equal("000000000009", Replayed(LuhnNumbers().Mistyped(), Runs((0, 12), (11, 1), (8, 1))).Text);
        var (iban, ibanChoices) = Replayed(Ibans().Mistyped(), Runs((2, 1), (0, 14), (4, 1), (2, 1)));
        Assert.Equal("NL54DAAA0000000000", iban);
        Assert.EndsWith(" 4/17 2/24", ibanChoices, StringComparison.Ordinal);
    }

    [Fact]
    public void A_change_its_check_misses_is_passed_over_for_the_next_and_none_left_discards_the_try()
    {
        Source Fresh() => Source.Replay([new(1, 1), new(0, 8)]);
        Assert.Equal("A3", Identifiers.Mistype(Fresh(), "A0", typed => typed is "A1" or "A2"));
        var refused = Fresh();
        Identifiers.Mistype(refused, "A0", _ => true);
        Assert.Equal(".Mistyped()", refused.Rejected);
        var allButItself = Fresh();
        Identifiers.Mistype(allButItself, "A0", typed => typed != "A0");
        Assert.Equal(".Mistyped()", allButItself.Rejected);
    }
}
