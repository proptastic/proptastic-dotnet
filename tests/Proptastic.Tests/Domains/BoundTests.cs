using System;
using System.Linq;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Domains;

/// <summary>Decision 7: a size or a length takes the bound words as arguments, each a <see cref="Bound"/>.</summary>
public class BoundTests
{
    [Fact]
    public void Bounds_size_a_collection_as_the_named_numbers_do()
    {
        Assert.Equal(Lists(Integers()).OfSize(atLeast: 1, atMost: 50).Shape, Lists(Integers()).OfSize(AtLeast(1), AtMost(50)).Shape);
        Assert.Equal(Lists(Integers()).OfSize(atMost: 50).Shape, Lists(Integers()).OfSize(AtMost(50), AtLeast(0)).Shape);
        Assert.Equal(Sets(Integers()).OfSize(atLeast: 500).Shape, Sets(Integers()).OfSize(AtLeast(500)).Shape);
        Assert.Equal(Bytes().OfSize(atLeast: 2, atMost: 3).Shape, Bytes().OfSize(GreaterThan(1), LessThan(4)).Shape);
    }

    [Fact]
    public void A_bound_s_least_without_a_most_is_at_most_100_or_twice_the_least()
    {
        Assert.EndsWith("[1,100]", Lists(Booleans()).OfSize(AtLeast(1)).Shape, StringComparison.Ordinal);
        Assert.EndsWith("[500,1000]", Lists(Booleans()).OfSize(AtLeast(500)).Shape, StringComparison.Ordinal);
    }

    [Fact]
    public void Where_both_bounds_say_one_end_the_second_holds()
    {
        Assert.Equal(Lists(Booleans()).OfSize(atLeast: 3).Shape, Lists(Booleans()).OfSize(AtLeast(1), AtLeast(3)).Shape);
    }

    [Fact]
    public void Sizes_drawn_keep_within_the_bounds()
    {
        ForAll(Lists(Booleans()).OfSize(GreaterThan(1), LessThan(4))).Tries(50).Check(flags => Assert.InRange(flags.Count, 2, 3));
        ForAll(Strings().OfLength(AtLeast(1), AtMost(8))).Tries(50).Check(text => Assert.InRange(text.EnumerateRunes().Count(), 1, 8));
        ForAll(Strings().OfLength(AtMost(2))).Tries(50).Check(text => Assert.InRange(text.EnumerateRunes().Count(), 0, 2));
    }

    [Fact]
    public void A_bound_writes_itself_as_code()
    {
        Assert.Equal("AtLeast(1)", AtLeast(1).ToString());
        Assert.Equal("AtMost(50)", AtMost(50).ToString());
        Assert.Equal("AtLeast(2)", GreaterThan(1).ToString());
        Assert.Equal("AtMost(3)", LessThan(4).ToString());
        Assert.Equal(AtLeast(2), GreaterThan(1));
    }

    [Fact]
    public void Bounds_with_nothing_between_them_are_refused_and_swapped_as_bounds()
    {
        var refused = Assert.Throws<ArgumentException>(() => ForAll(Lists(Integers()).OfSize(AtLeast(50), AtMost(1))).Check(xs => { }));
        Assert.Equal(
            "proptastic: OfSize(AtLeast(50), AtMost(1)) has no sizes, because 50 is above 1.\nSwap the bounds, or drop one:\n  OfSize(AtLeast(1), AtMost(50))",
            refused.Message);
        var lengths = Assert.Throws<ArgumentException>(() => ForAll(Strings().OfLength(AtMost(-1))).Check(text => { }));
        Assert.Equal("proptastic: OfLength(AtMost(-1)) has no lengths, because a length is 0 or more.", lengths.Message);
    }

    [Fact]
    public void No_size_is_more_than_the_most_an_int_holds()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => GreaterThan(int.MaxValue));
        Assert.Equal("AtMost(-2147483648)", LessThan(int.MinValue).ToString());
    }
}
