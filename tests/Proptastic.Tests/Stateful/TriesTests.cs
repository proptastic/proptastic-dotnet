using System.Collections.Generic;
using Proptastic.Running;
using Xunit;
using static Proptastic.Properties;
using static Proptastic.Tests.Stateful.StepsTests;

namespace Proptastic.Tests.Stateful;

/// <summary>How many tries a stateful property makes (decision 185).</summary>
public class TriesTests
{
    /// <summary>The runs the nondeterministic check starts again after the tries: 10, or every try where there are fewer.</summary>
    private static int Again(int tries) => System.Math.Min(10, tries);

    /// <summary>How many runs <paramref name="property"/> starts, each from a new state.</summary>
    private static int Runs(System.Func<System.Func<Purse>, StatefulProperty<Purse>> property)
    {
        var starts = 0;
        property(() =>
        {
            starts++;
            return new Purse();
        }).Seed(1).Check();
        return starts;
    }

    private static Steps<Purse> Paying(System.Func<Purse> start, int steps)
    {
        var paying = Steps(start);
        for (var step = 0; step < steps; step++)
        {
            paying = paying.Step("pay" + step, Cents(), (purse, cents) => purse.Cents += cents);
        }
        return paying;
    }

    [Fact]
    public void A_stateful_property_makes_500_tries_for_each_step_and_at_least_1_000()
    {
        Assert.Equal(1_000 + Again(1_000), Runs(start => ForAll(Paying(start, 1))));
        Assert.Equal(1_000 + Again(1_000), Runs(start => ForAll(Paying(start, 2))));
        Assert.Equal(1_500 + Again(1_500), Runs(start => ForAll(Paying(start, 3))));
    }

    [Fact]
    public void The_chain_s_tries_and_the_setting_win()
    {
        Assert.Equal(7 + Again(7), Runs(start => ForAll(Paying(start, 3)).Tries(7)));
        using (Settings.Within(new Dictionary<string, string> { ["PROPTASTIC_TRIES"] = "9" }))
        {
            Assert.Equal(9 + Again(9), Runs(start => ForAll(Paying(start, 3))));
        }
    }
}
