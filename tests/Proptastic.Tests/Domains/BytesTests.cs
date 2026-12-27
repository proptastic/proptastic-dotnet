using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Choices;
using Proptastic.Report;
using Proptastic.Tests.Builds;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Domains;

/// <summary>Decisions 88, 93 and 148: byte strings, their edges, the invalid UTF-8 among them, and hex on both lines.</summary>
public class BytesTests
{
    private static byte[] Drawn(Domain<byte[]> domain, params ulong[] choices) =>
        Source.Replay([.. choices.Select(choice => new Choice(choice, ulong.MaxValue))]).Draw(domain);

    private static string Text(byte[] bytes) => Convert.ToHexString(bytes);

    [Fact]
    public void The_plain_path_draws_as_a_list_of_bytes_after_a_choice_that_says_no_edge()
    {
        Assert.Equal("", Text(Drawn(Bytes(), 0, 0)));
        Assert.Equal("00FF", Text(Drawn(Bytes(), 0, 1, 0, 1, 255, 0)));
        Assert.Equal("CAFE", Text(Drawn(Bytes().OfSize(2), 0, 0xCA, 0xFE)));
    }

    [Fact]
    public void An_edge_is_the_least_size_zeros_all_zero_all_ff_then_the_invalid_utf8_in_order()
    {
        string[] edges = [.. Enumerable.Range(0, 9).Select(kind => Text(Drawn(Bytes(), 1, (ulong)kind, 1, 1, 0)))];
        Assert.Equal(["", "0000", "FFFF", "C0AF", "EDA080", "E282", "80", "EFBBBF", "F4908080"], edges);
    }

    [Fact]
    public void An_edge_the_size_leaves_out_is_never_drawn()
    {
        var sized = Bytes().OfSize(atLeast: 2, atMost: 2);
        string[] edges = [.. Enumerable.Range(0, 5).Select(kind => Text(Drawn(sized, 1, (ulong)kind)))];
        Assert.Equal(["0000", "0000", "FFFF", "C0AF", "E282"], edges);
    }

    [Fact]
    public void An_edges_plain_choices_draw_it_as_the_plain_path_does()
    {
        var bytes = Bytes();
        var plain = bytes.PlainChoices([0xED, 0xA0, 0x80])!;
        Assert.Equal([0UL, 1, 0xED, 1, 0xA0, 1, 0x80, 0], plain);
        Assert.Equal("EDA080", Text(Drawn(bytes, [.. plain])));
        Assert.Null(Bytes().OfSize(1).PlainChoices([1, 2]));
    }

    [Fact]
    public void A_byte_string_prints_and_pins_in_hex()
    {
        Assert.Equal("[0xCA, 0xFE, 0x00]", Shown.Of(new byte[] { 0xCA, 0xFE, 0x00 }).Flat);
        Assert.Equal(ThisBuild.Pin("[]", "new byte[0]"), Shown.Written(Array.Empty<byte>())?.Flat);
        List<byte> notAString = [1, 255];
        Assert.Equal("[1, 255]", Shown.Of(notAString).Flat);
    }

    [Fact]
    public void A_counterexample_shrinks_toward_the_empty_array_each_byte_toward_0()
    {
        var failure = Assert.Throws<PropertyFailedException>(() =>
            ForAll(Bytes()).Seed(1).Check(bytes => Assert.True(bytes.Sum(octet => octet) < 300))).Report().Split('\n');
        Assert.Equal(["  shrunk counterexample: bytes = [0x2D, 0xFF]", "                 pin it: .Example(" + ThisBuild.Pin("[0x2D, 0xFF]", "new byte[] { 0x2D, 0xFF }") + ")"], failure[1..]);
    }

    [Fact]
    public void One_try_in_8_or_so_is_an_edge_and_invalid_utf8_comes_up()
    {
        var seen = new HashSet<string>();
        ForAll(Bytes()).Seed(0x5eed).Tries(2_000).Check(bytes => seen.Add(Text(bytes)));
        Assert.Contains("EDA080", seen);
        Assert.Contains("F4908080", seen);
        Assert.Contains("", seen);
    }

    [Fact]
    public void Sizes_are_refused_as_a_collections_are()
    {
        var refused = Assert.Throws<ArgumentException>(() => ForAll(Bytes().OfSize(atLeast: 3, atMost: 1)).Check(bytes => { }));
        Assert.Contains("because 3 is above 1", refused.Message, StringComparison.Ordinal);
    }
}
