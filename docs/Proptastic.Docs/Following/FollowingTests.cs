// The follow-a-model page: the batched counter's example test, which passes, then the counter
// and its model side by side as steps, which find the run where they disagree.
using Proptastic;
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;

namespace Following;

public class BatchedCounterTests
{
    // snippet: following-examples
    [Fact]
    public void CountsUpToThree()
    {
        var counter = new BatchedCounter();
        counter.Increment();
        counter.Increment();
        counter.Increment();
        Assert.Equal(3, counter.Get());
    }
    // end snippet
}

// snippet: following-counting
/// <summary>The counter and its model, side by side.</summary>
public sealed class Counting
{
    public BatchedCounter Counter { get; } = new();

    // the model: how many increments since the last reset
    public long I { get; set; }

    public bool Agree() => Counter.Get() == I;

    public override string ToString() =>
        $"Get() = {Counter.Get()}, model I = {I}";
}
// end snippet

[FailsOnPurpose("following")]
public class CountingTests
{
    // snippet: following-steps
    static Steps<Counting> TheCounter() =>
        Steps(() => new Counting())
            .Step("increment", counting =>
            {
                counting.Counter.Increment();
                counting.I = counting.I + 1;
            })
            .Step("reset", counting =>
            {
                counting.Counter.Reset();
                counting.I = 0;
            })
            .Invariant("Get() is the model's I", counting => counting.Agree());
    // end snippet

    // snippet: following-check
    [Fact]
    public void TheCounterFollowsItsModel()
    {
        ForAll(TheCounter()).Check();
    }
    // end snippet

    // snippet: following-pinned
    [Fact]
    public void TheCounterFollowsItsModelPinned()
    {
        var increment = Step("increment");
        ForAll(TheCounter())
            .Example(increment, increment, increment, increment) // the run it found
            .Check();
    }
    // end snippet
}

public class FollowingPageTests
{
    [Fact]
    public void Each_failure_the_page_shows() =>
        Failing.Capture(
            "following",
            new Failing("first", "Following.CountingTests.TheCounterFollowsItsModel"),
            new Failing("pinned", "Following.CountingTests.TheCounterFollowsItsModelPinned"));
}
