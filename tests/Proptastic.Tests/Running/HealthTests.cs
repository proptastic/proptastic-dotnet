using System;
using System.Collections.Generic;
using Proptastic.Report;
using Proptastic.Running;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Running;

/// <summary>The health checks over a run's first 100 random draws (decision 46).</summary>
public class HealthTests
{
    [Fact]
    public void Most_tries_discarded_fail_the_filter_check()
    {
        var failure = Assert.Throws<InvalidOperationException>(
            () => ForAll(Integers()).Seed(0x5eed).Check(number => Assume(number % 100 == 0), "Hundreds")).Message.ReplaceLineEndings("\n");
        Assert.StartsWith("Hundreds failed a health check (seed 0x5eed)\n  filter: ", failure, StringComparison.Ordinal);
        Assert.Contains(" of the first 100 tries were discarded, over 3 in 4\n", failure, StringComparison.Ordinal);
        Assert.EndsWith(
            "\n  ! build values that meet the filter, in place of discarding the rest\n  ! or say why it's fine: .Allow(\"filter\", \"…\")",
            failure,
            StringComparison.Ordinal);
    }

    [Fact]
    public void A_filter_rejecting_most_values_fails_the_filter_check()
    {
        var failure = Assert.Throws<InvalidOperationException>(
            () => ForAll(Integers().AtLeast(1).AtMost(1_000).Filter(number => number % 10 == 0)).Seed(0x5eed).Check(number => { })).Message;
        Assert.Contains("filter: filters rejected ", failure, StringComparison.Ordinal);
        Assert.Contains(" values they drew in the first 100 tries, over 3 in 4", failure, StringComparison.Ordinal);
    }

    [Fact]
    public void Draws_of_too_many_choices_fail_the_large_check()
    {
        var failure = Assert.Throws<InvalidOperationException>(
            () => ForAll(Lists(Strings().OfLength(atLeast: 60, atMost: 70)).OfSize(atLeast: 200)).Seed(0x5eed).Check(texts => { })).Message;
        Assert.Contains("large: 100 of the first 100 draws took over 10,000 choices each, over 1 in 4", failure, StringComparison.Ordinal);
        Assert.Contains("! bound the sizes: .OfSize(atMost: …), .OfLength(atMost: …) or .AverageSize(…)", failure, StringComparison.Ordinal);
        Assert.Contains("! or say why it's fine: .Allow(\"large\", \"…\")", failure, StringComparison.Ordinal);
    }

    [Fact]
    public void A_run_of_fewer_draws_than_the_window_is_judged_over_all_of_them()
    {
        var failure = Assert.Throws<InvalidOperationException>(
            () => ForAll(Lists(Strings().OfLength(atLeast: 60, atMost: 70)).OfSize(atLeast: 200)).Seed(0x5eed).Tries(30).Check(texts => { })).Message;
        Assert.Contains("large: 30 of the first 30 draws took over 10,000 choices each", failure, StringComparison.Ordinal);
    }

    [Fact]
    public void A_run_of_under_twenty_draws_isnt_judged()
    {
        var failure = Assert.Throws<PropertyFailedException>(
            () => ForAll(Integers()).Seed(0x5eed).Tries(1).Check(number => Assume(number % 1_000_000 == 7))).Message;
        Assert.Contains("gave up after", failure, StringComparison.Ordinal);
    }

    [Fact]
    public void An_allowed_check_isnt_made()
    {
        ForAll(Integers().AtLeast(1).AtMost(1_000).Filter(number => number % 10 == 0))
            .Seed(0x5eed)
            .Allow("filter", "the test says so")
            .Check(number => Assert.Equal(0, number % 10));
    }

    [Fact]
    public void A_healthy_run_passes() =>
        ForAll(Integers().Filter(number => number % 2 == 0)).Seed(0x5eed).Check(number => { });

    [Fact]
    public void Slow_drawing_only_warns()
    {
        var health = new Health(new Dictionary<string, string>());
        for (var draw = 0; draw < Health.Window; draw++)
        {
            health.Count(10, false, DrawClock.Took(TimeSpan.FromMilliseconds(20)));
        }
        Assert.Empty(health.Judge());
        Assert.Equal(
            """
            proptastic: Draws_slowly drew slowly (seed 0x5eed)
              rerun: PROPTASTIC_SEED=0x5eed dotnet test
              ! slow: drawing the first 100 tries' values took 2.0 s, not counting the checks
              ! look for costly work in Map, Filter or FlatMap: do it once, outside the domain, or in the check
              ! or bound the sizes: .OfSize(atMost: …), .OfLength(atMost: …) or .AverageSize(…)
              ! or say why it's fine: .Allow("slow", "…")
            """.ReplaceLineEndings("\n"),
            health.Slowly("Draws_slowly", new Seed(0x5eed), [new Fact("rerun", "PROPTASTIC_SEED=0x5eed dotnet test")])!.ReplaceLineEndings("\n"));
        var allowed = new Health(new Dictionary<string, string> { ["slow"] = "it's a big model" });
        allowed.Count(10, false, DrawClock.Took(TimeSpan.FromSeconds(2)));
        Assert.Null(allowed.Slowly("Draws_slowly", new Seed(0x5eed), []));
    }

    [Fact]
    public void A_second_of_drawing_isnt_slow()
    {
        var health = new Health(new Dictionary<string, string>());
        for (var draw = 0; draw < Health.Window; draw++)
        {
            health.Count(10, false, DrawClock.Took(TimeSpan.FromMilliseconds(10)));
        }
        Assert.Null(health.Slowly("Draws_in_a_second", new Seed(0x5eed), []));
    }

    [Fact]
    public void A_slow_warning_with_no_rerun_line_has_none()
    {
        var health = new Health(new Dictionary<string, string>());
        health.Count(10, false, DrawClock.Took(TimeSpan.FromSeconds(1.5)));
        Assert.StartsWith(
            "proptastic: Draws_once drew slowly (seed 0x2a)\n  ! slow: drawing the first 1 ",
            health.Slowly("Draws_once", new Seed(0x2a), [])!.ReplaceLineEndings("\n"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Only_the_checks_can_be_allowed()
    {
        var refused = Assert.Throws<ArgumentException>(() => ForAll(Integers()).Allow("fast", "why"));
        Assert.StartsWith("Allow names a health check, one of filter, large, slow, nondeterministic, not fast", refused.Message, StringComparison.Ordinal);
    }
}
