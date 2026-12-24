using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Choices;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Domains;

/// <summary>Decisions 88 and 174: byte strings as base64 and hex, always canonical, and <c>NonCanonical()</c> text a strict decoder refuses.</summary>
public class EncodedTests
{
    /// <summary>What <paramref name="domain"/> draws from <paramref name="choices"/>, each a number up to any bound, and the choices it read with their bounds.</summary>
    private static (string Text, string Choices) Replayed(Domain<string> domain, string choices)
    {
        var source = Source.Replay([.. choices.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(choice => new Choice(ulong.Parse(choice, System.Globalization.CultureInfo.InvariantCulture), ulong.MaxValue))]);
        var text = source.Draw(domain);
        return (text, source.Choices.Text);
    }

    private static readonly Base64 StandardPadded = new();

    [Fact]
    public void Base64_is_rfc_4648s_in_either_alphabet_padded_or_not()
    {
        (string Bytes, string Text)[] cases = [("", ""), ("f", "Zg=="), ("fo", "Zm8="), ("foo", "Zm9v"), ("foob", "Zm9vYg=="), ("fooba", "Zm9vYmE="), ("foobar", "Zm9vYmFy")];
        foreach (var (bytes, text) in cases)
        {
            Assert.Equal(text, StandardPadded.Encoded(System.Text.Encoding.ASCII.GetBytes(bytes)));
            Assert.Equal(Convert.ToBase64String(System.Text.Encoding.ASCII.GetBytes(bytes)), text);
        }
        byte[] edges = [0xfb, 0xff];
        Assert.Equal("+/8=", StandardPadded.Encoded(edges));
        var urlSafe = new Base64(UrlSafe: true, Padded: false);
        Assert.Equal("-_8", urlSafe.Encoded(edges));
        Assert.Equal("-_-_", urlSafe.Encoded([0xfb, 0xff, 0xbf]));
    }

    [Fact]
    public void InBase64_encodes_the_bytes_drawn_and_draws_nothing_more()
    {
        const string text = "0/0 1/1 102/255 1/1 111/255 0/1";
        Assert.Equal(("Zm8=", text), Replayed(Bytes().InBase64(), "0 1 102 1 111 0"));
        Assert.Equal("-_8", Replayed(Bytes().InBase64().UrlSafe().Unpadded(), "0 1 251 1 255 0").Text);
        Assert.Equal("-w==", Replayed(Bytes().InBase64().UrlSafe(), "0 1 251 0").Text);
        Assert.Equal("+w", Replayed(Bytes().InBase64().Unpadded(), "0 1 251 0").Text);
    }

    [Fact]
    public void InHex_is_two_digits_a_byte_lower_case_the_simplest()
    {
        Assert.Equal(("cafe", "0/0 1/1 202/255 1/1 254/255 0/1 0/1"), Replayed(Bytes().InHex(), "0 1 202 1 254 0 0"));
        Assert.Equal("CAFE", Replayed(Bytes().InHex(), "0 1 202 1 254 0 1").Text);
        Assert.Equal("0a", Replayed(Bytes().InHex(), "0 1 10 0").Text);
    }

    [Fact]
    public void Drawn_text_is_always_the_canonical_encoding()
    {
        var seen = new List<string>();
        ForAll(Bytes().InBase64()).Seed(0x5eed).Tries(500).Check(text => seen.Add(text));
        Assert.All(seen, text => Assert.Equal(text, Convert.ToBase64String(Convert.FromBase64String(text))));
        var hex = new List<string>();
        ForAll(Bytes().InHex()).Seed(0x5eed).Tries(500).Check(text => hex.Add(text));
        Assert.Contains(hex, text => text.Any(char.IsUpper));
        Assert.All(hex, text => Assert.False(text.Any(char.IsUpper) && text.Any(char.IsLower), text));
        Assert.All(hex, text => Assert.Equal(text.ToUpperInvariant(), Convert.ToHexString(Convert.FromHexString(text))));
    }

    [Fact]
    public void A_pad_bit_is_the_first_unused_bit_of_the_last_digit()
    {
        var padded = Bytes().InBase64().NonCanonical();
        Assert.Equal(("AI==", "0/0 1/1 0/255 0/1 0/2"), Replayed(padded, "0 1 0 0 0"));
        Assert.Equal("/4==", Replayed(padded, "0 1 255 0 0").Text);
        Assert.Equal("AAC=", Replayed(padded, "0 1 0 1 0 0 0").Text);
        Assert.Equal("AP+=", Replayed(padded, "0 1 0 1 255 0 0").Text);
        Assert.Equal("-4", Replayed(Bytes().InBase64().UrlSafe().Unpadded().NonCanonical(), "0 1 251 0 0").Text);
    }

    [Fact]
    public void Wrong_padding_is_one_short_or_one_where_none_belongs()
    {
        var padded = Bytes().InBase64().NonCanonical();
        Assert.Equal("AA=", Replayed(padded, "0 1 0 0 1").Text);
        Assert.Equal("AAA", Replayed(padded, "0 1 0 1 0 0 1").Text);
        Assert.Equal(("=", "0/0 0/1 0/1"), Replayed(padded, ""));
        Assert.Equal("AAAA=", Replayed(padded, "0 1 0 1 0 1 0 0").Text);
        var unpadded = Bytes().InBase64().Unpadded().NonCanonical();
        Assert.Equal("AA=", Replayed(unpadded, "0 1 0 0 1").Text);
        Assert.Equal("AAA==", Replayed(unpadded, "0 1 0 1 0 0 1").Text);
        Assert.Equal("=", Replayed(unpadded, "").Text);
    }

    [Fact]
    public void A_group_is_cut_off_after_its_first_digit()
    {
        foreach (var base64 in new[] { Bytes().InBase64(), Bytes().InBase64().Unpadded() })
        {
            var cut = base64.NonCanonical();
            Assert.Equal(("A", "0/0 1/1 0/255 0/1 2/2 0/2"), Replayed(cut, "0 1 0 0 2 0"));
            Assert.Equal("A=", Replayed(cut, "0 1 0 0 2 1").Text);
            Assert.Equal("A===", Replayed(cut, "0 1 0 0 2 2").Text);
            Assert.Equal("/", Replayed(cut, "0 1 255 1 0 0 2 0").Text);
            Assert.Equal("A", Replayed(cut, "0 0 1 0").Text);
            Assert.Equal("AAAAA=", Replayed(cut, "0 1 0 1 0 1 0 0 1 1").Text);
        }
    }

    [Fact]
    public void Non_canonical_hex_is_a_digit_too_many()
    {
        Assert.Equal("cafe0", Replayed(Bytes().InHex().NonCanonical(), "0 1 202 1 254 0 0").Text);
        Assert.Equal("0", Replayed(Bytes().InHex().NonCanonical(), "").Text);
    }

    [Fact]
    public void A_strict_decoder_refuses_every_non_canonical_text()
    {
        var seen = new List<string>();
        ForAll(Bytes().InBase64().NonCanonical()).Seed(0x5eed).Tries(500).Check(text => seen.Add(text));
        Assert.All(seen, text => Assert.False(Canonical(text), text));
    }

    [Fact]
    public void A_decoder_that_drops_a_digit_left_over_fails_on_one_digit()
    {
        var failure = Assert.Throws<PropertyFailedException>(() =>
            ForAll(Bytes().InBase64().NonCanonical()).Seed(1).Check(text => Assert.True(Leniently(text) is null, text))).Message;
        Assert.Contains("text = \"A\"", failure, StringComparison.Ordinal);
    }

    /// <summary>Whether <paramref name="text"/> decodes and encodes back to itself, as a strict decoder needs.</summary>
    private static bool Canonical(string text)
    {
        var buffer = new byte[text.Length];
        return Convert.TryFromBase64String(text, buffer, out var written) && Convert.ToBase64String(buffer, 0, written) == text;
    }

    /// <summary>A strict decoder but for one thing: a digit left over after whole groups, which it drops. Null where it refuses.</summary>
    private static byte[]? Leniently(string text)
    {
        var digits = text.TrimEnd('=');
        var kept = digits.Length % 4 == 1 ? digits[..^1] : text;
        var buffer = new byte[kept.Length];
        return Canonical(kept) && Convert.TryFromBase64String(kept, buffer, out var written) ? buffer[..written] : null;
    }
}
