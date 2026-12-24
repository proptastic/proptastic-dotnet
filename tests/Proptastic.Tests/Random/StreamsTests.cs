using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Proptastic.Random;
using Xunit;

namespace Proptastic.Tests.Random;

public class StreamsTests
{
    /// <summary>What Java 25's <c>new SplittableRandom(0x5eed).nextLong()</c> gave, as
    /// proptastic-rs's <c>splittable.rs</c> records them: SplitMix64 is the same walk.</summary>
    [Fact]
    public void The_walk_is_javas_splittable_random()
    {
        var random = new SplitMix64(0x5eed);
        ulong[] longs = [random.Next(), random.Next(), random.Next()];
        Assert.Equal([0x09f1_fd9d_03f0_a9b4, 0x5532_7416_1bbf_8475, 0x5d5b_ca46_96b3_43b3], longs);
    }

    [Fact]
    public void A_unit_is_the_top_53_bits_of_the_next_value()
    {
        var random = new SplitMix64(0x5eed);
        Assert.Equal(0.038_848_734_697_185_194, random.Unit());
    }

    [Fact]
    public void A_bounded_draw_stays_in_its_bound_and_reaches_each_end()
    {
        var random = new SplitMix64(7);
        var drawn = Enumerable.Range(0, 2_000).Select(_ => random.UpTo(9)).ToHashSet();
        Assert.Equal(Enumerable.Range(0, 10).Select(digit => (ulong)digit).ToHashSet(), drawn);
    }

    [Fact]
    public void The_widest_bound_takes_the_value_whole()
    {
        var random = new SplitMix64(0x5eed);
        Assert.Equal(0x09f1_fd9d_03f0_a9b4UL, random.UpTo(ulong.MaxValue));
    }

    [Theory]
    [InlineData("", 0xcbf2_9ce4_8422_2325UL)]
    [InlineData("a", 0xaf63_dc4c_8601_ec8cUL)]
    [InlineData("foobar", 0x8594_4171_f739_67e8UL)]
    public void Fnv1a_is_the_standard_one(string text, ulong hash) =>
        Assert.Equal(hash, Streams.Fnv1a(text));

    [Fact]
    public void The_stream_mixes_the_seed_and_the_name()
    {
        Assert.Equal(
            Streams.Mixed(unchecked(Streams.Mixed(0x5eed ^ 0x012E_7177) + Streams.Fnv1a("Sorts()"))),
            Streams.StreamSeed(new Seed(0x5eed), "Sorts()"));
    }

    [Fact]
    public void Seeds_a_few_apart_draw_unrelated_streams()
    {
        List<ulong> streams = [.. Enumerable.Range(0, 4).Select(seed => Streams.StreamSeed(new Seed((ulong)seed), "Sorts()"))];
        Assert.Equal(4, streams.Distinct().Count());
        foreach (var (first, second) in streams.Zip(streams.Skip(1)))
        {
            Assert.True(BitOperations.PopCount(first ^ second) > 16);
        }
    }
}
