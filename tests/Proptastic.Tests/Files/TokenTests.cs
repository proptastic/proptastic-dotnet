using System.Linq;
using Proptastic.Choices;
using Proptastic.Files;
using Xunit;
using static Proptastic.Properties;
using static Proptastic.Tests.Contract.Contract;

namespace Proptastic.Tests.Files;

/// <summary>A replay token, as the contract's <c>counterexamples.tokens</c> writes and reads it (decision 226).</summary>
public class TokenTests
{
    private const string Property = "com.example.SortTest#sortKeepsSize()";

    private static Token Of(string choices, string? tzdb = null) =>
        Token.Of(Property, ChoiceSequence.Parse(choices).Choices, tzdb)!;

    [Fact]
    public void Each_golden_token_is_written_read_and_fits_its_property()
    {
        var golden = Section("counterexamples", "tokens", "golden").AsArray();
        Assert.NotEmpty(golden);
        foreach (var entry in golden)
        {
            var (property, text) = ((string)entry!["property"]!, (string)entry["token"]!);
            var choices = ChoiceSequence.Parse((string)entry["choices"]!).Choices;
            Assert.Equal(text, Token.Of(property, choices, (string?)entry["tzdb"])!.ToString());
            var read = Token.Parse(text)!;
            Assert.Equal(text, read.ToString());
            Assert.Equal(choices.Select(choice => choice.Value), read.Choices.Select(choice => choice.Value));
            Assert.Equal((string?)entry["tzdb"], read.Tzdb);
            Assert.True(read.Is(property, choices));
            Assert.False(read.Fits(property + "x", choices));
        }
    }

    [Fact]
    public void Each_refused_token_is_none()
    {
        var refused = Section("counterexamples", "tokens", "refused").AsArray();
        Assert.NotEmpty(refused);
        Assert.All(refused, text => Assert.Null(Token.Parse((string)text!)));
    }

    [Fact]
    public void Any_choices_come_back_from_their_token()
    {
        ForAll(Lists(OneOf(Elements(0UL), Integers<ulong>()))).Check(values =>
        {
            var choices = values.Select(value => new Choice(value, ulong.MaxValue)).ToArray();
            var token = Token.Of(Property, choices, null)!;
            Assert.Equal(choices, Token.Parse(token.ToString())!.Choices);
            Assert.Matches("^[0-9a-z_]+$", token.ToString());
        });
    }

    [Fact]
    public void What_means_to_be_a_token_is_pt_digits_and_an_underscore()
    {
        Assert.All((string[])["pt1_", "pt2_50f2b393_1", "pt12_x"], said => Assert.True(Token.LooksLike(said), said));
        Assert.All((string[])["", "true", "pt_", "pt1", "p1_", "ptx_1", "xpt1_", "PT1_"], said => Assert.False(Token.LooksLike(said), said));
    }

    [Fact]
    public void A_tz_version_a_token_cant_hold_is_left_out()
    {
        Assert.Equal("2026e", Of("1/1", "2026e").Tzdb);
        Assert.EndsWith("_1_tz12345678901234567890", Of("1/1", "12345678901234567890").ToString(), System.StringComparison.Ordinal);
        Assert.All((string[])["", "2026E", "20-26", "2026_e", "123456789012345678901"], version => Assert.Null(Of("1/1", version).Tzdb));
    }

    [Fact]
    public void A_token_holds_a_million_choices_and_no_more()
    {
        var most = Enumerable.Repeat(new Choice(0, 1), Token.ChoicesAtMost).ToArray();
        var token = Token.Of(Property, most, null)!;
        Assert.EndsWith("_z1000000", token.ToString(), System.StringComparison.Ordinal);
        Assert.Equal(Token.ChoicesAtMost, Token.Parse(token.ToString())!.Choices.Count);
        Assert.Null(Token.Of(Property, [.. most, new Choice(0, 1)], null));
    }

    [Fact]
    public void A_run_fits_past_the_token_s_choices_but_not_short_of_them_nor_under_other_bounds()
    {
        var token = Of("1/1 5/9");
        Assert.True(token.Fits(Property, ChoiceSequence.Parse("1/1 5/9 3/3").Choices));
        Assert.False(token.Is(Property, ChoiceSequence.Parse("1/1 5/9 3/3").Choices));
        Assert.False(token.Fits(Property, ChoiceSequence.Parse("1/1").Choices));
        Assert.False(token.Fits(Property, ChoiceSequence.Parse("1/1 5/8").Choices));
        Assert.False(token.Fits(Property, ChoiceSequence.Parse("1/1 4/9").Choices));
    }

    [Fact]
    public void An_error_names_a_token_by_its_form_and_check()
    {
        var token = Of("1/1 5/9");
        Assert.Equal(token.ToString()[..12] + "_…", token.Shown);
        Assert.Equal(Of("").ToString(), Of("").Shown);
    }
}
