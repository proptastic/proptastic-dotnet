using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Proptastic.Running;
using Proptastic.Tests.Modelling;
using Proptastic.Tests.Stateful;
using Proptastic.Tests.Threads;
using Xunit;
using static Proptastic.Properties;
using Count = Proptastic.Tests.Specs.Count;

namespace Proptastic.Tests.Report;

/// <summary>
/// Every failure that has a lead, a stateful test's, threads', a model's or the line of the test's
/// source, puts it in the exception's message, then a blank line, then the report the contract's
/// scenarios compare, which starts at the header: as Java's message and <c>report()</c> are
/// (decisions 32, 39 and 191).
/// </summary>
public class LeadTests
{
    /// <summary>
    /// That <paramref name="property"/>'s failure starts with <paramref name="lead"/> and ends with a
    /// blank line and its report, which is the header of test <paramref name="test"/> and the rest.
    /// </summary>
    private static void LeadsThenReports(string lead, string test, Action property)
    {
        var failure = Assert.Throws<PropertyFailedException>(property);
        var report = failure.Report();
        Assert.StartsWith(lead, failure.Message, StringComparison.Ordinal);
        Assert.StartsWith(test + " failed ", report, StringComparison.Ordinal);
        Assert.EndsWith("\n\n" + report, failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_broken_invariant_leads()
    {
        var steps = Steps(() => new Purse())
            .Step("spend", StepsTests.Cents(), (purse, cents) => purse.Cents -= cents)
            .Invariant("never in debt", purse => purse.Cents >= 0);
        LeadsThenReports(
            "invariant \"never in debt\" broke after step 1: spend(1)\n\n",
            "Broken",
            () => ForAll(steps).Seed(0x5eed).Check("Broken"));
    }

    [Fact]
    public void An_invariant_broken_at_the_start_leads()
    {
        var steps = Steps(() => new Purse { Cents = -1 })
            .Step("pay", StepsTests.Cents(), (purse, cents) => purse.Cents += cents)
            .Invariant("never in debt", purse => purse.Cents >= 0);
        LeadsThenReports(
            "invariant \"never in debt\" broke at the start\n\n",
            "Start",
            () => ForAll(steps).Seed(0x5eed).Check("Start"));
    }

    [Fact]
    public void A_step_s_failed_assertion_leads()
    {
        var steps = Steps(() => new Purse())
            .Step("spend", StepsTests.Cents(), (purse, cents) => Assert.True(cents <= purse.Cents, $"{cents} is too much"));
        LeadsThenReports(
            "1 is too much\nstep 1 failed: spend(1)\n\n",
            "Asserting",
            () => ForAll(steps).Seed(0x5eed).Check("Asserting"));
    }

    [Fact]
    public void A_step_that_threw_leads()
    {
        var steps = Steps(() => new Purse())
            .Step("spend", StepsTests.Cents(), (purse, cents) => throw new InvalidOperationException($"{cents} is too much"));
        LeadsThenReports(
            "InvalidOperationException: 1 is too much\nstep 1 threw: spend(1)\n\n",
            "Throwing",
            () => ForAll(steps).Seed(0x5eed).Check("Throwing"));
    }

    [Fact]
    public void An_async_step_s_failure_leads()
    {
        var steps = Steps(() => new Store())
            .StepAsync("add", Integers().AtLeast(1).AtMost(9), async (store, amount) =>
            {
                await Task.Yield();
                Assert.True(amount < 5, $"{amount} is too much");
            });
        LeadsThenReports(
            "5 is too much\nstep 1 failed: add(5)\n\n",
            "Awaited",
            () => ForAll(steps).Seed(0x5eed).Check("Awaited"));
    }

    [Fact]
    public void A_step_a_spec_doesn_t_take_leads()
    {
        var counter = Steps(() => new Count()).Step("increment", count => count.Value += 2);
        var spec = Spec("Counter", (Count count) => new Dictionary<string, int> { ["i"] = count.Value }, count => count.Value <= 8, "Fixtures/models/tla/Counter.dot");
        LeadsThenReports(
            "does not follow spec Counter sha256:989bea44 (TLA+)\nstep 1 is not one spec Counter allows: increment()\n",
            "Unspecified",
            () =>
            {
                using (Printed.To(TextWriter.Null, TextWriter.Null))
                {
                    ForAll(counter).Seed(0x5eed).Follows(spec, "Unspecified");
                }
            });
    }

    [Fact]
    public void A_deadlock_on_threads_leads()
    {
        var cities = Steps(() => new Cities())
            .Step("east", cities => Cities.Both(cities.London, cities.NewYork))
            .Step("west", cities => Cities.Both(cities.NewYork, cities.London));
        LeadsThenReports(
            "deadlock: thread 1 holds \"London\", waits for \"NewYork\"; thread 2 holds \"NewYork\", waits for \"London\"\n\n",
            "Deadlock",
            () => ForAll(cities).Threads(2).Example(Thread(Step("east")), Thread(Step("west"))).Tries(0).Check("Deadlock"));
    }

    [Fact]
    public void An_invariant_the_threads_break_leads()
    {
        var account = Steps(() => new Account())
            .Step("withdraw", Integers<long>().AtLeast(1).AtMost(100), (account, amount) => account.Withdraw(amount))
            .Invariant("never overdrawn", account => account.Balance >= 0);
        LeadsThenReports(
            "invariant \"never overdrawn\" broke after the threads' steps\n\n",
            "Overdrawn",
            () => ForAll(account).Threads(2).Seed(0x5eed).Check("Overdrawn"));
    }

    [Fact]
    public void Threads_no_order_fits_leads()
    {
        var tally = Steps(() => new Tally()).Step("add", tally => Record(tally.Add()));
        LeadsThenReports(
            "no order of the threads' steps, one at a time, gives what they saw\n",
            "Lost",
            () => ForAll(tally).Threads(2).Seed(0x5eed).Check("Lost"));
    }

    [Fact]
    public void An_answer_a_model_doesn_t_give_leads()
    {
        LeadsThenReports(
            "does not follow model LeapYear 1.2.0 (command)\nmodel LeapYear said false, code said true (outcome common)\n\n",
            "Evens",
            () =>
            {
                using (Printed.To(TextWriter.Null, TextWriter.Null))
                {
                    ForAll(Integers().AtLeast(0).AtMost(9)).Seed(0x5eed).Follows(_ => ScriptedModel.LeapYear(), year => year % 2 == 0, ("Evens", "", 0));
                }
            });
    }

    [Fact]
    public void A_property_s_source_line_leads()
    {
        LeadsThenReports(
            "↳ Assert.True(number < 100)   LeadTests.cs:",
            "Sourced",
            () => ForAll(Integers()).Seed(1).Check(number => Assert.True(number < 100), "Sourced"));
    }
}
