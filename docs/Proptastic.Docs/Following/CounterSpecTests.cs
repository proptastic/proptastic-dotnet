// The batching counter, following its TLA+ spec, models/tla/Counter.tla, after every step; and
// BigCounter, the same spec counting to a million, which has no graph, so TLC judges the steps.
using Proptastic;
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;

namespace Following;

public static class CounterSpecs
{
    // snippet: counter-spec-steps
    public static Steps<BatchedCounter> Counting() =>
        Steps(() => new BatchedCounter())
            .Step("increment", counter => counter.Increment())
            .Step("reset", counter => counter.Reset());

    /// <summary>
    /// The spec: its variable i is the counter's Get(), checked up to Max.
    /// </summary>
    public static Spec<BatchedCounter> Counter() =>
        Spec("Counter",
            (BatchedCounter counter) => new { i = counter.Get() },
            counter => counter.Get() <= 8);
    // end snippet

    // snippet: big-counter-follows
    /// <summary>
    /// The same spec, counting to a million: no graph, so TLC judges the
    /// steps.
    /// </summary>
    public static Spec<BatchedCounter> BigCounter() =>
        Spec("BigCounter",
            (BatchedCounter counter) => new { i = counter.Get() },
            counter => counter.Get() <= 1_000_000);
    // end snippet
}

[FailsOnPurpose("counter-spec")]
public class CounterSpecTests
{
    // snippet: counter-spec-follows
    [Fact]
    public void TheCounterFollowsItsSpec()
    {
        ForAll(CounterSpecs.Counting()).Follows(CounterSpecs.Counter());
    }
    // end snippet

    // snippet: big-counter-check
    [Fact]
    public void TheCounterFollowsItsSpecPastTheGraph()
    {
        ForAll(CounterSpecs.Counting()).Follows(CounterSpecs.BigCounter());
    }
    // end snippet
}

public class CounterSpecPageTests
{
    [Fact]
    public void Each_failure_the_page_shows()
    {
        Assert.SkipWhen(Tlc.Jar is null, Tlc.Skipped);
        Failing.Capture(
            "counter-spec",
            new Failing("follows", "Following.CounterSpecTests.TheCounterFollowsItsSpec") { Under = Tlc.Setting() },
            new Failing("past-the-graph", "Following.CounterSpecTests.TheCounterFollowsItsSpecPastTheGraph") { Under = Tlc.Setting() });
    }

    [Fact]
    public void Each_pass_the_page_shows()
    {
        Assert.SkipWhen(Tlc.Jar is null, Tlc.Skipped);
        Passing.Capture(
            "counter-spec-passes",
            new Failing("fixed", "Following.Fixed.CounterSpecTests.TheCounterFollowsItsSpec") { Under = Tlc.Setting() },
            new Failing("past-the-graph", "Following.Fixed.CounterSpecTests.TheCounterFollowsItsSpecPastTheGraph") { Under = Tlc.Setting() });
    }
}
