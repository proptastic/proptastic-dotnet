using System;
using System.Collections.Generic;
using System.Text;
using Proptastic.Report;
using Proptastic.Tests.Builds;
using Proptastic.Tests.Isolation;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Report;

/// <summary>A type's own spelling, found by its type: how a new domain's values print without a change to <c>Shown</c>.</summary>
public class SpellingTests
{
    [Fact]
    public void Each_spelling_is_found_by_the_type_it_prints()
    {
        Assert.NotEmpty(Spelling.All);
        Assert.All(Spelling.All, entry => Assert.Equal(entry.Key, entry.Value.Type));
        Assert.Same(Spelling.All[typeof(char)], Spelling.For('a'));
    }

    [Fact]
    public void A_type_with_no_spelling_has_none()
    {
        Assert.Null(Spelling.For(new object()));
        Assert.Null(Spelling.For(Array.Empty<int>()));
    }

    [Theory]
    [InlineData('a', "'a'")]
    [InlineData('\'', "'\\''")]
    [InlineData('"', "'\"'")]
    [InlineData('\n', "'\\n'")]
    public void A_char_prints_and_is_written_as_csharp_writes_it(char value, string written)
    {
        Assert.Equal(written, Shown.Of(value).Flat);
        Assert.Equal(written, Shown.Written(value)?.Flat);
        Assert.Equal(written, Shown.Decimal(value));
    }

    [Fact]
    public void A_spelling_is_asked_inside_a_collection_too()
    {
        List<char> letters = ['a', 'b'];
        Assert.Equal("['a', 'b']", Shown.Of(letters).Flat);
        Assert.Equal(ThisBuild.Pin("['a', 'b']", "new List<char> { 'a', 'b' }"), Shown.Written(letters)?.Flat);
    }

    public enum Color
    {
        Red = 1,
        Green = 2,
    }

    [Flags]
    public enum Mix
    {
        None = 0,
        Red = 1,
        Blue = 2,
    }

    public record Paint(Color Color, Rune Mark);

    [Theory]
    [InlineData(Color.Red, "Red", "Color.Red")]
    [InlineData((Color)5, "5", "(Color)5")]
    [InlineData(Mix.Red | Mix.Blue, "Red, Blue", "Mix.Red | Mix.Blue")]
    [InlineData(Mix.None, "None", "Mix.None")]
    [InlineData((Mix)4, "4", "(Mix)4")]
    public void An_enum_shows_its_name_and_pins_as_its_type_and_name(Enum value, string shown, string written)
    {
        Assert.Equal(shown, Shown.Of(value).Flat);
        Assert.Equal(written, Shown.Written(value)?.Flat);
    }

    [Trait(Needs.Trait, Needs.NetTypes)]
    [Theory]
    [InlineData(0x61, "'a'", "new Rune('a')")]
    [InlineData(0x27, "'\\''", "new Rune('\\'')")]
    [InlineData(0x22, "'\"'", "new Rune('\"')")]
    [InlineData(0x5C, "'\\\\'", "new Rune('\\\\')")]
    [InlineData(0xE9, "'\u00e9'", "new Rune('\u00e9')")]
    [InlineData(0x0A, "'\\n'", "new Rune(0x000A)")]
    [InlineData(0x1F600, "'\U0001F600'", "new Rune(0x1F600)")]
    public void A_rune_shows_as_a_character_and_pins_as_one_or_its_code_point(int point, string shown, string written)
    {
        var value = new Rune(point);
        Assert.Equal(shown, Shown.Of(value).Flat);
        Assert.Equal(written, Shown.Written(value)?.Flat);
    }

    [Trait(Needs.Trait, Needs.NetTypes)]
    [Fact]
    public void A_record_holding_an_enum_and_a_rune_pins()
    {
        using var own = OwnFoldersAttribute.Fresh();
        var paints = Domain(Elements(Color.Red, Color.Green), Elements(new Rune(0x1F600)), (color, mark) => new Paint(color, mark));
        var failure = Assert.Throws<PropertyFailedException>(() => ForAll(paints).Check(_ => Assert.Fail("no"))).Message;
        Assert.Contains("pin it: .Example(new Paint(Color.Red, new Rune(0x1F600)))", failure, StringComparison.Ordinal);
    }
}
