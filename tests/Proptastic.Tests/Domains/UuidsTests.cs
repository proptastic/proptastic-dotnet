using System;
using System.Globalization;
using System.Linq;
using Proptastic.Choices;
using Proptastic.Report;
using Proptastic.Tests.Isolation;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Domains;

/// <summary>Decision 82: <c>Uuids()</c>, version 4 and 7 <c>Guid</c>s, as Java's and Rust's editions draw them.</summary>
public class UuidsTests
{
    private static (Guid Value, string Choices) Replayed(string choices)
    {
        var source = Source.Replay([.. choices.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(choice => new Choice(ulong.Parse(choice, CultureInfo.InvariantCulture), ulong.MaxValue))]);
        var value = source.Draw(Uuids());
        return (value, source.Choices.Text);
    }

    private static int Version(Guid id) => id.ToByteArray(bigEndian: true)[6] >> 4;

    private static bool Rfc9562(Guid id) => id.ToByteArray(bigEndian: true)[8] >> 6 == 0b10;

    [Theory]
    [InlineData("", "00000000-0000-4000-8000-000000000000")]
    [InlineData("1", "00000000-0000-7000-8000-000000000000")]
    [InlineData("0 5 9", "00000000-0000-4005-8000-000000000009")]
    [InlineData("0 0 0 1 1", "ffffffff-ffff-ffff-ffff-ffffffffffff")]
    [InlineData("1 18446744073709551615 18446744073709551615", "ffffffff-ffff-7fff-bfff-ffffffffffff")]
    public void A_uuid_draws_from_its_choices_as_javas_edition_does(string choices, string wanted)
    {
        Assert.Equal(wanted, Replayed(choices).Value.ToString());
    }

    [Fact]
    public void Its_choices_are_the_version_the_bits_and_the_edge()
    {
        Assert.Equal("0/1 0/1152921504606846975 0/4611686018427387903 0/0", Replayed("").Choices);
        Assert.Equal("0/1 0/1152921504606846975 0/4611686018427387903 1/1 0/1", Replayed("0 0 0 1").Choices);
    }

    [Fact]
    public void Every_uuid_but_the_nil_and_the_max_is_version_4_or_7_with_its_variant()
    {
        var drawn = Enumerable.Range(0, 3_000).Select(draw => Source.Random(0x5eed + (ulong)draw).Draw(Uuids())).ToList();
        var plain = drawn.Where(id => id != Guid.Empty && id != Guid.AllBitsSet).ToList();
        Assert.All(plain, id => Assert.True(Version(id) is 4 or 7 && Rfc9562(id), id.ToString()));
        Assert.Contains(plain, id => Version(id) == 7);
        Assert.Contains(Guid.Empty, drawn);
        Assert.Contains(Guid.AllBitsSet, drawn);
    }

    [Fact]
    public void The_shares_are_the_catalogues()
    {
        var drawn = Enumerable.Range(0, 40_000).Select(draw => Source.Random(0x5eed + (ulong)draw).Draw(Uuids())).ToList();
        double Share(Func<Guid, bool> holds) => 100.0 * drawn.Count(holds) / drawn.Count;
        double[] measured =
        [
            Share(id => id != Guid.Empty && id != Guid.AllBitsSet && Version(id) == 4),
            Share(id => id != Guid.AllBitsSet && Version(id) == 7),
            Share(id => id == Guid.Empty),
            Share(id => id == Guid.AllBitsSet),
        ];
        double[] java = [40.1, 39.7, 10.0, 10.2];
        Assert.All(measured.Zip(java), pair => Assert.InRange(pair.First, pair.Second - 1, pair.Second + 1));
    }

    [Fact]
    public void A_failure_shrinks_to_the_anchor_not_the_nil_uuid_and_pins_it_parsed()
    {
        for (ulong seed = 1; seed <= 20; seed++)
        {
            using var own = OwnFoldersAttribute.Fresh();
            var said = Assert.Throws<PropertyFailedException>(() =>
                ForAll(Uuids()).Seed(seed).Check(id => Assert.Fail("fails for any UUID"))).Message;
            Assert.Contains("counterexample: id = 00000000-0000-4000-8000-000000000000\n", said, StringComparison.Ordinal);
            Assert.Contains(".Example(Guid.Parse(\"00000000-0000-4000-8000-000000000000\"))", said, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void A_uuid_is_shown_as_its_text_and_written_as_it_parses()
    {
        var id = Guid.Parse("67e55044-10b1-426f-9247-bb680e5fe0c8");
        Assert.Equal("67e55044-10b1-426f-9247-bb680e5fe0c8", Shown.Of(id).Flat);
        Assert.Equal("Guid.Parse(\"67e55044-10b1-426f-9247-bb680e5fe0c8\")", Shown.Written(id)?.Flat);
    }
}
