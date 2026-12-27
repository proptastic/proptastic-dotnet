using System;
using Xunit;
using static Proptastic.Properties;
using static Proptastic.Tests.Stateful.StepsTests;

namespace Proptastic.Tests.Stateful;

/// <summary>A step's argument from the state (decision 106).</summary>
public class FromStateTests
{
    /// <summary>A purse that spends up to <paramref name="over"/> cents more than it holds, drawn from what it holds.</summary>
    private static Steps<Purse> SpendingUpTo(long over) =>
        Steps(() => new Purse())
            .Step("pay", Cents(), (purse, cents) => purse.Cents += cents)
            .Step(
                "spend",
                FromState((Purse purse) => Integers<long>().AtLeast(1).AtMost(purse.Cents + over)),
                (purse, cents) => purse.Cents -= cents)
            .When(purse => purse.Cents + over > 0)
            .Invariant("never in debt", purse => purse.Cents >= 0);

    [Fact]
    public void A_step_draws_from_the_domain_the_state_gives_once_its_precondition_holds()
    {
        ForAll(SpendingUpTo(0)).Tries(30).Seed(1).Check();
        Assert.Equal(
            """
            invariant "never in debt" broke after step 1: spend(1)

            Over failed after 2 tries (seed 0x5eed)
              shrunk steps: 1. spend(1)
                    pin it: .Example(Step("spend", 1L))  // typed pins come from [StepBuilder]
            """,
            Failure(ForAll(SpendingUpTo(1)), "Over"));
    }

    [Fact]
    public void A_pin_gives_the_value_taken_as_written()
    {
        var pinned = ForAll(SpendingUpTo(0)).Tries(0).Example(Step("pay", 5L), Step("spend", 7L));
        Assert.StartsWith("invariant \"never in debt\" broke after step 2: spend(7)\n", Failure(pinned, "Pinned"), StringComparison.Ordinal);
        Assert.Equal(
            "proptastic: step \"spend\" takes (long), and the example gives (int): write each argument as its type, such as 1L",
            Assert.Throws<ArgumentException>(() => ForAll(SpendingUpTo(0)).Example(Step("spend", 1)).Check()).Message);
    }

    [Fact]
    public void A_domain_with_no_values_fails_the_step_that_drew_it()
    {
        var empty = Steps(() => new Purse())
            .Step("spend", FromState((Purse purse) => Integers<long>().AtLeast(1).AtMost(purse.Cents)), (purse, cents) => purse.Cents -= cents);
        var failure = Failure(ForAll(empty), "Empty");
        Assert.StartsWith("proptastic: ", failure, StringComparison.Ordinal);
        Assert.Contains("\nstep 1 failed: spend(…)\n", failure, StringComparison.Ordinal);
        Assert.Contains("pin it: .Seed(", failure, StringComparison.Ordinal);
    }

    [Fact]
    public void The_lambda_takes_the_steps_own_state()
    {
        var other = Steps(() => new Purse()).Step("spend", FromState((int count) => Integers().AtLeast(0).AtMost(count)), (_, _) => { });
        Assert.Equal(
            "proptastic: FromState takes the steps' state, Purse, and this one takes int",
            Assert.Throws<ArgumentException>(() => ForAll(other).Check()).Message);
    }
}
