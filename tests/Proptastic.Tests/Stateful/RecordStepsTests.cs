using System;
using Xunit;
using static Proptastic.Properties;
using static Proptastic.Tests.Stateful.StepsTests;

namespace Proptastic.Tests.Stateful;

/// <summary>One thing done to a purse, as a value: what steps as records draw.</summary>
public abstract record Errand
{
    /// <summary>Does it to <paramref name="purse"/>, its spending unchecked, so it can go into debt.</summary>
    public abstract void Apply(Purse purse);
}

public sealed record Pay(long Cents) : Errand
{
    public override void Apply(Purse purse) => purse.Cents += Cents;
}

public sealed record Spend(long Cents) : Errand
{
    public override void Apply(Purse purse) => purse.Cents -= Cents;
}

/// <summary>Steps as records: each step one value of one domain.</summary>
public class RecordStepsTests
{
    private static Domain<Errand> Errands() =>
        OneOf(Cents().Map(cents => (Errand)new Pay(cents)), Cents().Map(cents => (Errand)new Spend(cents)));

    private static Steps<Purse> ErrandPurse() =>
        Steps(() => new Purse(), Errands(), (purse, errand) => errand.Apply(purse))
            .Invariant("never in debt", purse => purse.Cents >= 0);

    [Fact]
    public void A_record_step_is_shown_as_its_value_and_pinned_as_it_with_no_note()
    {
        Assert.Equal(
            """
            invariant "never in debt" broke after step 1: Spend { Cents = 1 }

            Records failed after 3 tries (seed 0x5eed)
              shrunk steps: 1. Spend { Cents = 1 }
                    pin it: .Example(new Spend(1L))
            """,
            Failure(ForAll(ErrandPurse()), "Records"));
    }

    [Fact]
    public void Pinned_records_replay_in_order_and_passing_ones_pass()
    {
        var failure = Failure(ForAll(ErrandPurse()).Example(new Pay(2), new Spend(3)).Tries(0), "Pinned");
        Assert.StartsWith("invariant \"never in debt\" broke after step 2: Spend { Cents = 3 }\n", failure, StringComparison.Ordinal);
        Assert.Contains("failed on example 1 of 1", failure, StringComparison.Ordinal);
        ForAll(ErrandPurse()).Example(new Pay(2)).Tries(0).Check();
    }

    [Fact]
    public void A_record_of_another_type_and_records_for_steps_by_name_are_refused()
    {
        Assert.StartsWith(
            "proptastic: step \"step\" takes (Errand)",
            Assert.Throws<ArgumentException>(() => ForAll(ErrandPurse()).Example("pay").Tries(0).Check()).Message,
            StringComparison.Ordinal);
        Assert.Equal(
            "proptastic: a record step's precondition is the record's own: skip it in the step",
            Assert.Throws<ArgumentException>(() => ForAll(ErrandPurse().When(purse => purse.Cents > 0)).Check()).Message);
    }
}
