using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Proptastic.Tests.Isolation;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Running;

/// <summary>A property of up to six draws, and the examples it checks first: <c>Examples</c> and <c>Via</c>.</summary>
public class AritiesTests
{
    /// <summary>What <paramref name="property"/> reports, line by line, run with folders of its own, so it replays nothing another left.</summary>
    private static string[] Failure(Action property)
    {
        using var own = OwnFoldersAttribute.Fresh();
        return Assert.Throws<PropertyFailedException>(property).Report().Split('\n');
    }

    [Fact]
    public void Six_draws_are_each_named_and_pinned_in_order()
    {
        var failure = Failure(() => ForAll(Integers(), Integers(), Integers(), Integers(), Integers(), Integers())
            .Seed(1)
            .Check((a, b, c, d, e, f) => Assert.False(a >= 1 && b >= 2 && c >= 3 && d >= 4 && e >= 5 && f >= 6)));
        Assert.Equal("  shrunk counterexample: a = 1, b = 2, c = 3, d = 4, e = 5, f = 6", failure[1]);
        Assert.Contains(".Example(/* a */ 1, /* b */ 2, /* c */ 3, /* d */ 4, /* e */ 5, /* f */ 6)", string.Join("\n", failure), StringComparison.Ordinal);
    }

    [Fact]
    public void Three_four_and_five_draws_each_draw_one_value_a_domain()
    {
        var seen = new List<int>();
        ForAll(Integers().AtLeast(3).AtMost(3), Integers().AtLeast(4).AtMost(4), Integers().AtLeast(5).AtMost(5))
            .Tries(1)
            .Allow("nondeterministic", "counts its checks")
            .Check((three, four, five) => seen.AddRange([three, four, five]));
        ForAll(Booleans(), Integers().AtLeast(4).AtMost(4), Strings().OfLength(0), Integers().AtLeast(7).AtMost(7))
            .Tries(1)
            .Allow("nondeterministic", "counts its checks")
            .Check((_, four, empty, seven) => seen.AddRange([four, empty.Length, seven]));
        ForAll(Integers().AtLeast(1).AtMost(1), Integers().AtLeast(2).AtMost(2), Integers().AtLeast(3).AtMost(3), Integers().AtLeast(4).AtMost(4), Integers().AtLeast(5).AtMost(5))
            .Tries(1)
            .Allow("nondeterministic", "counts its checks")
            .Check((one, two, three, four, five) => seen.AddRange([one, two, three, four, five]));
        Assert.Equal([3, 4, 5, 4, 0, 7, 1, 2, 3, 4, 5], seen);
    }

    [Fact]
    public async Task A_check_that_awaits_takes_every_draw()
    {
        var failure = await Assert.ThrowsAsync<PropertyFailedException>(() =>
            ForAll(Integers(), Integers(), Integers()).Example(1, 2, 3).CheckAsync(async (a, b, c) =>
            {
                await Task.Yield();
                Assert.NotEqual(6, a + b + c);
            }));
        Assert.Equal("  counterexample: a = 1, b = 2, c = 3", failure.Report().Split('\n')[1]);
    }

    [Fact]
    public void Examples_run_first_in_order_and_dont_count_as_tries()
    {
        var seen = new List<int>();
        ForAll(Integers()).Examples([9, 8, 7]).Example(6).Tries(2).Seed(3).Allow("nondeterministic", "counts its checks").Check(seen.Add);
        Assert.Equal(6, seen.Count);
        Assert.Equal([9, 8, 7, 6], seen[..4]);
    }

    [Fact]
    public void Examples_of_more_than_one_draw_are_rows()
    {
        var seen = new List<(int, string)>();
        ForAll(Integers(), Strings()).Examples([(1, "a"), (2, "b")]).Tries(0).Check((number, text) => seen.Add((number, text)));
        Assert.Equal([(1, "a"), (2, "b")], seen);
    }

    [Fact]
    public void A_failing_example_says_where_it_came_from()
    {
        var failure = Failure(() => ForAll(Lists(Integers()))
            .Example([1, 2])
            .Example([5, 3])
            .Via("issue 7")
            .Check(xs => Assert.Equal([.. new SortedSet<int>(xs)], xs)));
        Assert.Equal(
            [
                "A_failing_example_says_where_it_came_from failed on example 2 of 2 (via \"issue 7\")",
                "  counterexample: xs = [5, 3]",
            ],
            failure);
    }

    [Fact]
    public void Via_says_only_of_the_example_before_and_escapes_what_cant_be_seen()
    {
        var failure = Failure(() => ForAll(Integers(), Integers())
            .Example(1, 1)
            .Via("tab\there")
            .Example(2, 2)
            .Check((a, b) => Assert.True(a < 2)));
        Assert.Equal("Via_says_only_of_the_example_before_and_escapes_what_cant_be_seen failed on example 2 of 2", failure[0]);
        var first = Failure(() => ForAll(Integers()).Example(1).Via("tab\there").Check(number => Assert.True(number < 1)));
        Assert.EndsWith("failed on example 1 of 1 (via \"tab\\there\")", first[0], StringComparison.Ordinal);
    }

    [Fact]
    public void Via_needs_an_example()
    {
        var thrown = Assert.Throws<InvalidOperationException>(() => ForAll(Integers()).Via("nowhere"));
        Assert.Equal(".Via(…) says where an example came from: put it after .Example(…)", thrown.Message);
        Assert.Throws<InvalidOperationException>(() => ForAll(Integers(), Integers(), Integers(), Integers(), Integers(), Integers()).Via("nowhere"));
    }
}
