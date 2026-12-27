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

    /// <summary>A purse's operation: a sum type of three records, one of them a sum type of two.</summary>
    public abstract record Operation
    {
        public abstract void Apply(Purse purse);
    }

    public sealed record Pay(long Cents) : Operation
    {
        public override void Apply(Purse purse) => purse.Cents += Cents;
    }

    public sealed record Spend(long Cents) : Operation
    {
        public override void Apply(Purse purse) => purse.Cents -= Cents;
    }

    /// <summary>A nested sum type: its own two records are cases of <see cref="Operation"/>.</summary>
    public abstract record Audit : Operation
    {
        public override void Apply(Purse purse)
        {
        }
    }

    public sealed record Count : Audit;

    public sealed record Seal(Operation Last) : Audit;

    public enum Coin
    {
        Penny,
        Nickel,
        Dime,
        Quarter,
        Half,
    }

    /// <summary>Steps as values from <paramref name="steps"/>, each applied to the purse.</summary>
    private static Steps<Purse> Operating(System.Func<Purse> start, Domain<Operation> steps) =>
        Steps(start, steps, (purse, operation) => operation.Apply(purse));

    private static Domain<Operation> Paid() => Cents().Map(cents => (Operation)new Pay(cents));

    private static Domain<Operation> Spent() => Cents().Map(cents => (Operation)new Spend(cents));

    [Fact]
    public void Steps_as_any_of_a_sum_type_count_its_concrete_cases_a_nested_one_s_included()
    {
        Assert.Equal(4, Any<Operation>().Cases);
        Assert.Equal(2_000 + Again(2_000), Runs(start => ForAll(Operating(start, Any<Operation>()))));
    }

    [Fact]
    public void Steps_as_one_of_count_what_their_parts_count()
    {
        Assert.Equal(2, OneOf(Paid(), Spent()).Cases);
        Assert.Equal(5, OneOf(Weighted(3, Any<Operation>()), Paid()).Cases);
        Assert.Equal(1_500 + Again(1_500), Runs(start => ForAll(Operating(start, OneOf(Paid(), Spent(), Paid())))));
    }

    [Fact]
    public void A_name_filter_edges_or_form_counts_what_the_domain_does()
    {
        var operations = Any<Operation>();
        Assert.Equal(4, operations.Named("operation").Cases);
        Assert.Equal(4, operations.Filter(operation => operation is not Count).Cases);
        Assert.Equal(4, operations.Excluding(new Count()).Cases);
        Assert.Equal(4, operations.Edges(new Count()).Cases);
        Assert.Equal(4, operations.WrittenAs(operation => operation.ToString()).Cases);
        Assert.Equal(4, operations.With(pay => ((Pay)pay).Cents, Cents()).Cases);
    }

    [Fact]
    public void Elements_count_the_distinct_cases_among_their_values()
    {
        Assert.Equal(2, Elements<Operation>(new Pay(1), new Pay(2), new Spend(1)).Cases);
        Assert.Equal(1, Elements(1, 2, 3).Cases);
        Assert.Equal(1, Elements("buy", "sell").Cases);
        Assert.Equal(3, Elements(Coin.Penny, Coin.Dime, Coin.Dime, Coin.Half).Cases);
        Assert.Equal(5, Any<Coin>().Cases);
    }

    [Fact]
    public void Any_other_domain_of_steps_as_values_is_one_case()
    {
        Assert.Equal(1, Paid().Cases);
        Assert.Equal(1, Any<Operation>().Map(operation => operation).Cases);
        Assert.Equal(1, Cents().FlatMap(_ => Any<Operation>()).Cases);
        Assert.Equal(1, Any<Pay>().Cases);
        Assert.Equal(1_000 + Again(1_000), Runs(start => ForAll(Operating(start, Paid()))));
    }

    [Fact]
    public void Steps_by_name_beside_steps_as_values_count_one_each()
    {
        Assert.Equal(
            2_500 + Again(2_500),
            Runs(start => ForAll(Operating(start, Any<Operation>()).Step("tip", purse => purse.Cents++))));
    }

    [Fact]
    public void The_chain_s_tries_win_over_steps_as_values_cases()
    {
        Assert.Equal(7 + Again(7), Runs(start => ForAll(Operating(start, Any<Operation>())).Tries(7)));
    }

    /// <summary>A property on threads makes its 100 tries however many cases its steps have: each plays many schedules.</summary>
    [Fact]
    public void Steps_as_values_on_threads_keep_100_tries()
    {
        static int Starts(int? tries)
        {
            var starts = 0;
            var operations = Steps(
                () =>
                {
                    System.Threading.Interlocked.Increment(ref starts);
                    return new Purse();
                },
                Any<Operation>(),
                (purse, operation) => operation.Apply(purse));
            var threaded = ForAll(operations).Threads(2).Seed(1);
            (tries is { } said ? threaded.Tries(said) : threaded).Check();
            return starts;
        }
        Assert.Equal(Starts(100), Starts(null));
    }
}
