using System.Collections.Generic;
using System.Linq;
using Xunit;
using static Proptastic.Tests.Contract.Contract;

namespace Proptastic.Tests.Shrink;

/// <summary>
/// Shrinks held to the contract's <c>shrinks.traces</c> (decision 176): each from the same start
/// as the Java, Rust and Swift editions', through the same candidates in the same order, to the
/// same choices.
/// </summary>
public class SharedShrinkTests
{
    [Fact]
    public void Each_shrink_follows_the_contracts_trace()
    {
        var traces = Section("shrinks", "traces").AsArray();
        var shrinks = SharedShrinks.All();
        var ran = new List<string>();
        var expected = new List<string>();
        foreach (var trace in traces)
        {
            var scenario = (string)trace!["scenario"]!;
            ran.Add($"{scenario}: {shrinks[scenario]((string)trace["start"]!)}");
            expected.Add($"{scenario}: {(int)trace["runs"]!} {(int)trace["steps"]!} \"{(string)trace["found"]!}\" \"{(string)trace["candidates"]!}\"");
        }
        Assert.Equal(80, ran.Count);
        Assert.Equal(expected, ran);
    }

    [Fact]
    public void Every_scenario_has_a_shrink_and_every_shrink_a_scenario()
    {
        var scenarios = Section("shrinks", "traces").AsArray().Select(trace => (string)trace!["scenario"]!).ToHashSet();
        Assert.Equal(scenarios.Order(), SharedShrinks.All().Keys.Order());
    }
}
