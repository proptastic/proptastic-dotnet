using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Choices;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Shrink;

/// <summary>Numbers made their ranks (decision 203).</summary>
public class RenumberTests
{
    /// <summary><paramref name="choices"/> with odd and even ranked apart, then together.</summary>
    private static string[] Both(string choices)
    {
        var read = ChoiceSequence.Parse(choices).Choices;
        return [.. ((ulong[])[2, 1]).Select(parities => new ChoiceSequence(Renumbering.Ranked(read, parities)).Text)];
    }

    [Fact]
    public void Odd_and_even_are_ranked_apart_then_together()
    {
        // 3 and -2, then 50 and -50: each keeps its sign, and its place among those of its sign.
        Assert.Equal(["1/255 2/255 3/255 4/255", "2/255 1/255 3/255 4/255"], Both("5/255 4/255 99/255 100/255"));
        Assert.Equal(["3/255 1/255 2/255", "2/255 1/255 3/255"], Both("9/255 7/255 200/255"));
    }

    [Fact]
    public void Equal_numbers_stay_equal_and_0_stays_0()
    {
        Assert.Equal(
            ["4/255 0/255 4/255 0/255 2/255", "2/255 0/255 2/255 0/255 1/255"],
            Both("8/255 0/255 8/255 0/255 6/255"));
    }

    [Fact]
    public void Each_bound_is_ranked_alone_and_flags_are_left()
    {
        Assert.Equal(["1/1 1/255 1/1 3/99 1/99", "1/1 1/255 1/1 2/99 1/99"], Both("1/1 9/255 1/1 9/99 7/99"));
    }

    [Fact]
    public void Numbers_are_ranked_as_unsigned()
    {
        const string most = "18446744073709551615/18446744073709551615";
        Assert.Equal("3/18446744073709551615 1/18446744073709551615", Both(most + " 5/18446744073709551615")[0]);
    }

    [Fact]
    public void Ranks_can_change_nothing()
    {
        const string least = "1/255 3/255 2/255";
        Assert.Equal([least, least], Both(least));
        Assert.Equal(["0/255 1/1", "0/255 1/1"], Both("0/255 1/1"));
    }

    /// <summary>Only the first round's deletion lets the ranks in.</summary>
    [Fact]
    public void Numbers_are_ranked_after_a_round_too()
    {
        var (begin, test) = Failing([[60, 100, 150, 200], [60, 100, 150], [2, 4, 6]]);
        var shrinker = new Shrinker(begin, Shrinker.Budget, test);
        shrinker.RunRelating();
        Assert.Equal("[2, 4, 6]", Shown(shrinker.Current));
    }

    /// <summary>A property's shrink ranks its numbers too, where the shared passes alone stop.</summary>
    [Fact]
    public void A_propertys_shrink_ranks_its_numbers()
    {
        var (begin, test) = Failing([[60, 100, 150, 200], [60, 100, 150], [2, 4, 6]]);
        Assert.Equal("[60, 100, 150]", Shown(Shrinker.Shrink(begin, test).Choices));
        Assert.Equal("[2, 4, 6]", Shown(Shrinker.ShrinkRelated(begin, test).Choices));
    }

    /// <summary>The first of <paramref name="fails"/> drawn, and a test that fails on each of them.</summary>
    private static (Typed Begin, Func<Choice[], Ran> Test) Failing(byte[][] fails)
    {
        var begin = Source.Spanned([.. fails[0].SelectMany(value => (ulong[])[1, value]).Append(0UL).Select(Any)]);
        Draw(begin);
        return (begin.Typed, candidate =>
        {
            var source = Source.Spanned(candidate);
            return fails.Any(Draw(source).SequenceEqual) ? Ran.Failing(source.Typed) : Ran.Passing(source.Drew);
        }
        );
    }

    private static Choice Any(ulong value) => new(value, ulong.MaxValue);

    private static string Shown(Typed drawn) => "[" + string.Join(", ", Draw(Source.Replay(drawn.Choices))) + "]";

    private static List<byte> Draw(Source source) => source.Draw(Lists(Integers<byte>()), Label.Draw);
}
