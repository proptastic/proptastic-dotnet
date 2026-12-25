using System;
using System.Linq;
using Proptastic.Choices;
using Proptastic.Tests.Isolation;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Shrink;

/// <summary>
/// A wide value shrinks as one number, by halving among the numbers of its own parity, and an
/// edge's plain form gets a turn every 500 runs (decision 215).
/// </summary>
public class WideTests
{
    /// <summary>The shrunk counterexample line of the failure <paramref name="property"/> throws, in folders of its own.</summary>
    private static string Shrunk(Action property)
    {
        using var own = OwnFoldersAttribute.Fresh();
        return Assert.Throws<PropertyFailedException>(property).Message.Split('\n')
            .Select(line => line.Trim())
            .Single(line => line.Contains("counterexample:", StringComparison.Ordinal));
    }

    public static TheoryData<ulong> Seeds => [.. Enumerable.Range(1, 8).Select(seed => (ulong)seed)];

    /// <summary>
    /// A 128-bit number's index alternates the sign, so only odd indices fail here: a binary search
    /// over every index lands on a passing even one each time it halves, and crawls.
    /// </summary>
    [Trait(Needs.Trait, Needs.NetTypes)]
    [Theory]
    [MemberData(nameof(Seeds))]
    public void A_wide_number_at_least_a_bound_ends_at_the_bound(ulong seed)
    {
        Assert.Equal(
            "shrunk counterexample: number = 1000",
            Shrunk(() => ForAll(Integers<Int128>()).Seed(seed).Check(number => Assert.True(number < 1000))));
    }

    [Trait(Needs.Trait, Needs.NetTypes)]
    [Fact]
    public void A_wide_value_shrinks_as_one_number()
    {
        var past = (UInt128.One << 64) + 5;
        Assert.Equal(
            $"shrunk counterexample: number = {past + 1}",
            Shrunk(() => ForAll(Integers<UInt128>()).Seed(1).Check(number => Assert.True(number <= past))));
        var below = -(Int128.One << 70);
        Assert.Equal(
            "shrunk counterexample: number = -0x40_0000_0000_0000_0001",
            Shrunk(() => ForAll(Integers<Int128>()).Seed(1).Check(number => Assert.True(number >= below))));
    }

    /// <summary>
    /// A tie edge holds only below 2^63 / 10, and below that its plain form isn't simpler, so the
    /// passes crawl to the boundary: the plain form's turn every 500 runs takes it straight away.
    /// </summary>
    [Fact]
    public void An_edge_drawn_decimal_shrinks_by_its_plain_form()
    {
        static Ran Run(Choice[] candidate)
        {
            var source = Source.Spanned(candidate);
            return source.Draw(Decimals(), Label.Draw) > 2.5m ? Ran.Failing(source.Typed) : Ran.Passing(source.Drew);
        }
        var start = Source.Spanned(ChoiceSequence.Parse("1/1 5/7 0/10 3650111344368818069/18446744073709551615").Choices);
        start.Draw(Decimals(), Label.Draw);
        var shrunk = Shrinker.ShrinkRelated(start.Typed, Run);
        Assert.Equal("3", Source.Replay(shrunk.Choices.Choices).Draw(Decimals()).ToString(System.Globalization.CultureInfo.InvariantCulture));
    }
}
