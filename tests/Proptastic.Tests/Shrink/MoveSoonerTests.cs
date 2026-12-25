using System;
using System.Linq;
using System.Numerics;
using Proptastic.Tests.Isolation;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Shrink;

/// <summary>
/// An amount is moved from a number to the next before shrinking is stuck (decision 212): numbers
/// whose sum must stay above a limit went down a little each round until the budget was spent.
/// </summary>
public class MoveSoonerTests
{
    /// <summary>The shrunk counterexample line of the failure <paramref name="property"/> throws, in folders of its own.</summary>
    private static string Shrunk(Action property)
    {
        using var own = OwnFoldersAttribute.Fresh();
        return Assert.Throws<PropertyFailedException>(property).Message.Split('\n')
            .Select(line => line.Trim())
            .Single(line => line.Contains("counterexample:", StringComparison.Ordinal));
    }

    public static TheoryData<ulong> Seeds => [.. Enumerable.Range(0, 20).Select(seed => (ulong)seed)];

    [Theory]
    [MemberData(nameof(Seeds))]
    public void Two_ulongs_that_overflow_end_at_one_and_the_most(ulong seed)
    {
        Assert.Equal(
            "shrunk counterexample: a = 1, b = ulong.MaxValue",
            Shrunk(() => ForAll(Integers<ulong>(), Integers<ulong>()).Seed(seed).Check((a, b) => Assert.True(a <= ulong.MaxValue - b))));
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void A_sum_past_the_most_ends_at_one_and_the_most(ulong seed)
    {
        Assert.Equal(
            "shrunk counterexample: longs = [1, long.MaxValue]",
            Shrunk(() => ForAll(Lists(Integers<long>())).Seed(seed).Check(longs =>
                Assert.True(longs.Aggregate(BigInteger.Zero, (sum, each) => sum + each) <= long.MaxValue))));
    }
}
