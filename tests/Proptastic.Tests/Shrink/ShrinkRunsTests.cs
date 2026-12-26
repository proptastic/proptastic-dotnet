using System.Collections.Generic;
using Proptastic.Running;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Shrink;

/// <summary>A shrink tells a listening test how many runs it took, and nobody else.</summary>
public class ShrinkRunsTests
{
    [Fact]
    public void A_shrink_tells_a_listener_its_runs()
    {
        var told = new List<int>();
        using (ShrinkRuns.Told(told.Add))
        {
            Assert.Throws<PropertyFailedException>(() => ForAll(Integers()).Seed(1).Check(number => Assert.True(number < 1000)));
        }
        var runs = Assert.Single(told);
        Assert.InRange(runs, 1, 2_000);
    }

    [Fact]
    public void A_shrink_with_no_listener_tells_nobody()
    {
        var told = new List<int>();
        using (ShrinkRuns.Told(told.Add))
        {
        }
        Assert.Throws<PropertyFailedException>(() => ForAll(Integers()).Seed(1).Check(number => Assert.True(number < 1000)));
        Assert.Empty(told);
    }
}
