using System;
using System.Linq;
using Proptastic.Choices;
using Proptastic.Tests.Isolation;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Domains;

public class IntegersTests
{
    private static T Drawn<T>(Domain<T> domain, params ulong[] choices) =>
        Source.Replay([.. choices.Select(choice => new Choice(choice, ulong.MaxValue))]).Draw(domain);

    [Fact]
    public void Index_0_is_the_number_nearest_0_then_they_go_outwards_the_positive_first()
    {
        int[] drawn = [.. Enumerable.Range(0, 7).Select(index => Drawn(Integers(), (ulong)index))];
        Assert.Equal([0, 1, -1, 2, -2, 3, -3], drawn);
    }

    [Fact]
    public void Past_the_nearer_end_they_go_on_to_the_farther()
    {
        var digits = Integers().AtLeast(-2).AtMost(9);
        int[] drawn = [.. Enumerable.Range(0, 12).Select(index => Drawn(digits, (ulong)index))];
        Assert.Equal([0, 1, -1, 2, -2, 3, 4, 5, 6, 7, 8, 9], drawn);
    }

    [Fact]
    public void A_range_above_0_starts_at_its_least()
    {
        Assert.Equal(10, Drawn(Integers().AtLeast(10).AtMost(20), 0));
        Assert.Equal(20, Drawn(Integers().AtLeast(10).AtMost(20), 10));
    }

    [Fact]
    public void A_choice_past_the_bound_is_clamped_to_it()
    {
        var source = Source.Replay([new Choice(50, ulong.MaxValue)]);
        Assert.Equal(9u, source.Draw(Integers<uint>().AtMost(9)));
        Assert.Equal("9/9", source.Choices.ToString());
    }

    [Fact]
    public void Each_type_draws_its_extremes()
    {
        Assert.Equal(long.MinValue, Drawn(Integers<long>(), ulong.MaxValue));
        Assert.Equal(byte.MaxValue, Drawn(Integers<byte>(), 255));
        Assert.Equal(sbyte.MinValue, Drawn(Integers<sbyte>(), 255));
    }

    [Trait(Needs.Trait, Needs.NetTypes)]
    [Fact]
    public void A_128_bit_integer_takes_two_choices_the_most_significant_first()
    {
        var source = Source.Replay([new Choice(1, ulong.MaxValue), new Choice(0, ulong.MaxValue)]);
        Assert.Equal(UInt128.One << 64, source.Draw(Integers<UInt128>()));
        Assert.Equal("1/18446744073709551615 0/18446744073709551615", source.Choices.ToString());
    }

    [Fact]
    public void A_value_left_out_is_stepped_over()
    {
        int[] drawn = [.. Enumerable.Range(0, 4).Select(index => Drawn(Integers().Excluding(0, -1), (ulong)index))];
        Assert.Equal([1, 2, -2, 3], drawn);
    }

    [Fact]
    public void Bounds_the_wrong_way_round_are_refused_saying_how_to_fix_them()
    {
        var source = Source.Replay([]);
        source.Draw(Integers().AtLeast(10).AtMost(1));
        Assert.Equal(
            "proptastic: Integers().AtLeast(10).AtMost(1) has no values, because 10 is above 1.\n"
            + "Swap the bounds, or drop one:\n  Integers().AtLeast(1).AtMost(10)",
            source.Refusal);
    }

    [Fact]
    public void The_same_seed_draws_the_same_values()
    {
        var first = Source.Random(0x5eed);
        var second = Source.Random(0x5eed);
        var lists = Lists(Integers());
        Assert.Equal(first.Draw(lists), second.Draw(lists));
        Assert.Equal(first.Choices, second.Choices);
    }

    [Fact]
    public void A_tries_choices_replay_it()
    {
        for (ulong seed = 0; seed < 50; seed++)
        {
            var random = Source.Random(seed);
            var drawn = random.Draw(Lists(Strings()));
            var replay = Source.Replay(ChoiceSequence.Parse(random.Choices.ToString()).Choices);
            Assert.Equal(drawn, replay.Draw(Lists(Strings())));
            Assert.Equal(random.Choices.ToString(), replay.Choices.ToString());
        }
    }
}
