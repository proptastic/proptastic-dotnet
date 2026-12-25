using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Proptastic.Choices;
using Proptastic.Tests.Isolation;
using Xunit;
using static Proptastic.Properties;
using static Proptastic.Tests.Contract.Contract;
#if PROPTASTIC_PORTABLE
using Rune = Proptastic.Portable.Rune;
#endif

namespace Proptastic.Tests.Laws;

/// <summary>The neighbours a law's near draw asks a leaf for (decision 171, E34): a string's case swapped, the next double along.</summary>
public class NeighboursTests
{
    [Fact]
    public void The_case_table_is_the_contracts()
    {
        var table = Section("strings", "casePairs");
        var lines = string.Concat(CasePairs.Pairs().Select(pair => $"{pair.Letter:X4} {pair.Other:X4}\n"));
        Assert.Equal(
            ((string)table["unicode"]!, (int)table["count"]!, (string)table["sha256"]!),
            (CasePairs.Unicode, CasePairs.Pairs().Count(), Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(lines)))));
    }

    /// <summary>A double's neighbour, in the double's own type: the next one either way, or 2^k added either way, held to the bounds.</summary>
    [Fact]
    public void A_doubles_neighbour_is_the_next_or_a_power_of_two_away()
    {
        var all = Doubles();
        Assert.Equal(Math.BitIncrement(1.0), all.Near(1.0, 0));
        Assert.Equal(Math.BitDecrement(1.0), all.Near(1.0, 1));
        Assert.Equal(2.0, all.Near(1.0, 482));
        Assert.Equal(0.0, all.Near(1.0, 483));
        Assert.Equal(double.MaxValue, all.Near(double.MaxValue, 0));
        var unit = Doubles().AtLeast(0).AtMost(1);
        Assert.Equal(1.0, unit.Near(1.0, 482));
        Assert.Equal(BitConverter.DoubleToInt64Bits(0.0), BitConverter.DoubleToInt64Bits(unit.Near(0.0, 1)));
        // 0.0 is above a bound of -0.0, by the total order: held to it, never kept.
        var negative = Doubles().AtLeast(-1).AtMost(-0.0);
        var tiny = Math.ScaleB(1.0, -60);
        Assert.Equal(BitConverter.DoubleToInt64Bits(-0.0), BitConverter.DoubleToInt64Bits(negative.Near(-tiny, 2)));
        Assert.Equal(BitConverter.DoubleToInt64Bits(-0.0), BitConverter.DoubleToInt64Bits(negative.Near(-0.0, 0)));
        Assert.Equal(-1.0, negative.Near(-1.0, 1));
    }

    [Fact]
    public void A_floats_neighbour_is_in_its_own_type()
    {
        var all = Floats();
        Assert.Equal(MathF.BitIncrement(1.0f), all.Near(1.0f, 0));
        Assert.Equal(2.0f, all.Near(1.0f, 482));
        // 2^-60, k's least, added in float arithmetic: a normal float.
        Assert.Equal(MathF.ScaleB(1.0f, -60), all.Near(0.0f, 2));
    }

    [Fact]
    public void Only_a_finite_number_takes_a_hint()
    {
        var all = Doubles();
        for (ulong seed = 0; seed < 200; seed++)
        {
            var source = Source.Random(seed);
            var plain = source.Draw(all);
            var near = Source.Hinted(new Drawn(source.Since(0), [0]));
            var drawn = near.Draw(all);
            Assert.Equal((plain, double.IsFinite(plain)), (plain, near.TookEveryHint));
            if (!double.IsFinite(plain))
            {
                Assert.Equal(BitConverter.DoubleToInt64Bits(plain), BitConverter.DoubleToInt64Bits(drawn));
            }
        }
    }

    /// <summary><paramref name="text"/> as <paramref name="domain"/> swaps it for <paramref name="hint"/>, or null.</summary>
    private static string? Swapped(Strings domain, string text, ulong hint) =>
        domain.CaseSwapped([.. text.EnumerateRunes().Select(scalar => scalar.Value)], hint) is { } swapped
            ? string.Concat(swapped.Select(code => new Rune(code).ToString()))
            : null;

    [Fact]
    public void A_string_swaps_the_case_of_the_letter_the_hint_picks()
    {
        var letters = Strings().From("aAbB");
        Assert.Equal("xABy", Swapped(letters, "xaBy", 0));
        Assert.Equal("xaby", Swapped(letters, "xaBy", 3));
        // Only letters whose other case the domain draws: no x or y from this alphabet.
        Assert.Null(Swapped(Strings().From("ab"), "ab", 0));
        // ß has no simple upper case, and ǅ is title case: neither swaps.
        Assert.Null(Swapped(Strings(), "ßǅ1", 0));
        Assert.Equal("ßǅÉ", Swapped(Strings(), "ßǅé", 7));
        Assert.Equal(((int?)'k', (int?)'K', (int?)null), (CasePairs.OtherCase('K'), CasePairs.OtherCase('k'), CasePairs.OtherCase('1')));
    }

    [Fact]
    public void What_a_string_leaves_out_it_doesnt_swap_to()
    {
        var fewer = Repertoire.FromAll(CodePoints.All).Without([new Rune('A')]);
        Assert.Equal((false, true), (fewer.Holds('A'), fewer.Holds('a')));
        var alphabet = Repertoire.FromAlphabet([new Rune('a')]);
        Assert.Equal((true, false), (alphabet.Holds('a'), alphabet.Holds('A')));
    }

    [Fact]
    public void A_string_takes_a_hint_where_it_has_a_letter_to_swap()
    {
        var source = Source.Hinted(new Drawn(ChoiceSequence.Parse("1/1 0/1").Choices.ToArray(), [0]));
        Assert.Equal(("A", true), (source.Draw(Strings().From("aA")), source.TookEveryHint));
        var none = Source.Hinted(new Drawn([], [0]));
        Assert.Equal(("", false), (none.Draw(Strings()), none.TookEveryHint));
    }

    /// <summary>An address equal to another ignoring case, but hashed as written: equality's hash broken.</summary>
    private sealed class Email(string text)
    {
        public string Text => text;

        public override bool Equals(object? obj) => obj is Email other && string.Equals(text, other.Text, StringComparison.OrdinalIgnoreCase);

        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(text);

        public override string ToString() => $"Email({text})";
    }

    /// <summary>Three draws of <paramref name="domain"/> as a law draws them: <c>b</c> again or near <c>a</c>, and <c>c</c> <c>b</c>.</summary>
    private static Domain<(T A, T B, T C)> Three<T>(Domain<T> domain)
    {
        var first = new Again<T>(domain, null);
        var second = new Again<T>(domain, first);
        return Domain(first, second, new Again<T>(domain, second), (a, b, c) => (a, b, c));
    }

    /// <summary>
    /// Measured for decision 171: an address equal ignoring case, hashed as written, over letters,
    /// digits, @ and ., is found within 100 tries: the near draw swaps a letter's case.
    /// </summary>
    [Fact]
    public void A_near_draw_finds_an_email_equal_ignoring_case()
    {
        using var own = OwnFoldersAttribute.Fresh();
        var emails = Strings().From("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789@.").Map(text => new Email(text));
        var failure = Assert.Throws<PropertyFailedException>(() => ForAll(Three(emails)).Seed(0x5eed).Tries(100).Check(
            three => Assert.False(three.A.Equals(three.B) && three.A.GetHashCode() != three.B.GetHashCode())));
        Assert.Contains("Email(", failure.Message, StringComparison.Ordinal);
    }
}
