using System;
using System.Collections.Generic;
using Proptastic.Report;
using Xunit;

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
        Assert.Equal("['a', 'b']", Shown.Written(letters)?.Flat);
    }
}
