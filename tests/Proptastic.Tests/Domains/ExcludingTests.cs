using System;
using System.Collections.Generic;
using Proptastic.Tests.Isolation;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Domains;

/// <summary>Decision 92: <c>Excluding(…)</c> on any domain, by <c>Equals</c>, stepped over by index where a domain draws by index.</summary>
public class ExcludingTests
{
    private static HashSet<T> Drawn<T>(Domain<T> domain, int tries)
    {
        var seen = new HashSet<T>();
        ForAll(domain).Seed(0x5eed).Tries(tries).Check(value => seen.Add(value));
        return seen;
    }

    /// <summary>What a property over <paramref name="domain"/> that fails on any value reports, run with folders of its own, so it replays nothing another left.</summary>
    private static string Failure<T>(Domain<T> domain)
    {
        using var own = OwnFoldersAttribute.Fresh();
        return Assert.Throws<PropertyFailedException>(() => ForAll(domain).Seed(1).Check(value => Assert.Fail("fails for any"))).Message;
    }

    [Fact]
    public void Whole_numbers_step_over_what_is_left_out_and_never_shrink_to_it()
    {
        Assert.DoesNotContain(0, Drawn(Integers().Excluding(0), 2_000));
        Assert.Contains("value = 1", Failure(Integers().Excluding(0)), StringComparison.Ordinal);
        Assert.Contains("value = -1", Failure(Integers().Excluding(0, 1)), StringComparison.Ordinal);
    }

    [Fact]
    public void Excluding_again_leaves_out_both()
    {
        Assert.Equal([0, 2, 4], Drawn(Integers().AtLeast(0).AtMost(4).Excluding(1).Excluding(3), 500));
    }

    [Fact]
    public void Elements_lose_every_copy_of_what_is_left_out()
    {
        var sides = Elements("buy", "sell", "hold", "buy").Excluding("buy");
        Assert.Equal(["sell", "hold"], Drawn(sides, 500));
        Assert.Contains("value = \"sell\"", Failure(sides), StringComparison.Ordinal);
    }

    [Fact]
    public void Any_other_domain_rejects_as_a_filter_does()
    {
        Assert.DoesNotContain("", Drawn(Strings().Excluding(""), 2_000));
        Assert.DoesNotContain(0.0, Drawn(Doubles().Excluding(0.0), 2_000));
        Assert.DoesNotContain(false, Drawn(Booleans().Excluding(false), 200));
        Assert.Contains("value = \"a\"", Failure(Strings().OfLength(1)), StringComparison.Ordinal);
        Assert.DoesNotContain("value = \"a\"", Failure(Strings().OfLength(1).Excluding("a")), StringComparison.Ordinal);
    }

    [Fact]
    public void A_domain_that_rejects_everything_gives_up_as_a_filter_does()
    {
        var thrown = Assert.ThrowsAny<Exception>(() =>
            ForAll(Integers().AtLeast(0).AtMost(7).Map(number => number).Excluding(1, 2, 3, 4, 5, 6, 7, 0))
                .Seed(0x5eed)
                .Allow("filter", "the test is of giving up, which the health check would come before")
                .Check(number => { }));
        Assert.Contains("a filter rejected 100% of them (1,001), so only 0 were checked.", thrown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Excluding_every_value_is_refused()
    {
        var integers = Assert.ThrowsAny<Exception>(() => ForAll(Integers().AtLeast(1).AtMost(2).Excluding(1, 2)).Check(number => { }));
        Assert.Contains("leaves no value", integers.Message, StringComparison.Ordinal);
        var elements = Assert.ThrowsAny<Exception>(() => ForAll(Elements("a").Excluding("a")).Check(letter => { }));
        Assert.Contains("Elements(…).Excluding(…) leaves no value to draw", elements.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_value_the_domain_cant_draw_is_no_matter()
    {
        Assert.Equal(["a", "b"], Drawn(Elements("a", "b").Excluding("z"), 200));
    }
}
