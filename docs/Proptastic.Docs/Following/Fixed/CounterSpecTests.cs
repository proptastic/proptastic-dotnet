// The fixed counter, following its TLA+ spec, models/tla/Counter.tla, after every step, and past
// the graph, by TLC.
using Proptastic;
using Xunit;
using static Proptastic.Properties;

namespace Following.Fixed;

public class CounterSpecTests
{
    static Steps<BatchedCounter> Counting() =>
        Steps(() => new BatchedCounter())
            .Step("increment", counter => counter.Increment())
            .Step("reset", counter => counter.Reset());

    /// <summary>The spec: its variable i is the counter's Get(), checked up to Max.</summary>
    static Spec<BatchedCounter> Counter() =>
        Spec("Counter",
            (BatchedCounter counter) => new { i = counter.Get() },
            counter => counter.Get() <= 8);

    /// <summary>The same spec, counting to a million: no graph, so TLC judges the steps.</summary>
    static Spec<BatchedCounter> BigCounter() =>
        Spec("BigCounter",
            (BatchedCounter counter) => new { i = counter.Get() },
            counter => counter.Get() <= 1_000_000);

    [Fact]
    public void TheCounterFollowsItsSpec()
    {
        ForAll(Counting()).Follows(Counter());
    }

    [Fact]
    public void TheCounterFollowsItsSpecPastTheGraph()
    {
        // TLC judges each step: the page's test runs this with TLC as the setting, and CI always does.
        Assert.SkipWhen(Environment.GetEnvironmentVariable("PROPTASTIC_TLC") is null or "", "PROPTASTIC_TLC names no TLC");
        ForAll(Counting()).Follows(BigCounter());
    }
}
