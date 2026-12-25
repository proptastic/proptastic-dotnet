using System;
using System.Linq;
using Xunit;
using static Proptastic.Properties;
using static Proptastic.Tests.Stateful.BankingStep;
using static Proptastic.Tests.Stateful.StepsTests;
using static Proptastic.Tests.Threads.ThreadsTests;

namespace Proptastic.Tests.Stateful;

/// <summary><c>.Via(…)</c> on steps, as on any property: what <c>proptastic example</c> pins a counterexample with.</summary>
public sealed class ViaTests
{
    [Fact]
    public void Steps_by_name_say_where_their_example_came_from()
    {
        var pinned = ForAll(APurse()).Tries(0).Example(Step("spend", 1L)).Via("proptastic: c263c8df3");
        Assert.Contains("Pinned failed on example 1 of 1 (via \"proptastic: c263c8df3\")", Failure(pinned, "Pinned"), StringComparison.Ordinal);
    }

    [Fact]
    public void Typed_steps_say_where_their_example_came_from()
    {
        var bank = BankingSteps.Steps(() => new Banked())
            .Deposit(Elements("alice"), Integers<long>().AtLeast(1).AtMost(3))
            .Withdraw(Integers<long>().AtLeast(1).AtMost(3), Elements("alice"))
            .Invariant("never overdrawn", banked => banked.Balances.Values.All(balance => balance >= 0));
        var pinned = ForAll(bank).Tries(0)
            .Example(Deposit("alice", 1L)).Via("issue 1")
            .Example(Deposit("bob", 3L), Withdraw(4L, "bob")).Via("issue 2");
        Assert.Contains("Pinned failed on example 2 of 2 (via \"issue 2\")", Failure(pinned, "Pinned"), StringComparison.Ordinal);
    }

    [Fact]
    public void Steps_on_threads_say_where_their_example_came_from()
    {
        var tally = Steps(() => new Threads.Tally()).Step("add", counted => Record(counted.Add()));
        var pinned = ForAll(tally).Threads(2).Example(Thread(Step("add")), Thread(Step("add"))).Via("proptastic: c00000001").Tries(0);
        Assert.Contains("Lost failed on example 1 of 1 (via \"proptastic: c00000001\")", Failure(pinned, "Lost"), StringComparison.Ordinal);
    }

    [Fact]
    public void A_via_with_no_example_before_it_is_refused()
    {
        var alone = Assert.Throws<InvalidOperationException>(() => ForAll(APurse()).Via("nowhere"));
        Assert.Equal(".Via(…) says where an example came from: put it after .Example(…)", alone.Message);
        var threaded = Assert.Throws<InvalidOperationException>(() => ForAll(APurse()).Threads(2).Via("nowhere"));
        Assert.Equal(alone.Message, threaded.Message);
    }

    [Fact]
    public void A_via_after_a_refused_example_leaves_the_refusal_to_say()
    {
        var pinned = ForAll(APurse()).Example(Step("nosuch")).Via("issue 3");
        var refused = Assert.Throws<ArgumentException>(() => pinned.Check());
        Assert.Equal("proptastic: there's no step called \"nosuch\"", refused.Message);
    }
}
