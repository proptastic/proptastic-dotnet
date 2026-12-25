// The batching counter, following its Lean model, models/lean/Counter.lean.
using System.Text.Json.Serialization;
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;

namespace Following;

// snippet: counter-lean-ops
/// <summary>
/// What a test does to the counter, as the Lean model's Op reads it.
/// </summary>
public enum Op
{
    [JsonStringEnumMemberName("INCREMENT")]
    Increment,

    [JsonStringEnumMemberName("RESET")]
    Reset,
}

public static class Ops
{
    /// <summary>
    /// The count after each operation, as the counter says it.
    /// </summary>
    public static List<long> Counts(IReadOnlyList<Op> ops)
    {
        var counter = new BatchedCounter();
        var counts = new List<long>();
        foreach (var op in ops)
        {
            if (op == Op.Increment)
            {
                counter.Increment();
            }
            else
            {
                counter.Reset();
            }
            counts.Add(counter.Get());
        }
        return counts;
    }
}
// end snippet

[FailsOnPurpose("counter-lean")]
public class CounterLeanTests
{
    // snippet: counter-lean-follows
    [Fact]
    public void TheCounterFollowsItsLeanModel()
    {
        var ops = Lists(Any<Op>());
        ForAll(ops).Follows(Lean("Counter"), Ops.Counts);
    }
    // end snippet
}

[NeedsLean]
public class CounterLeanPageTests
{
    [Fact]
    public void Each_failure_the_page_shows() =>
        Failing.Capture(
            "counter-lean",
            new Failing("follows", "Following.CounterLeanTests.TheCounterFollowsItsLeanModel"));

    [Fact]
    public void Each_pass_the_page_shows() =>
        Passing.Capture(
            "counter-lean-passes",
            new Failing("fixed", "Following.Fixed.CounterLeanTests.TheCounterFollowsItsLeanModel"));
}
