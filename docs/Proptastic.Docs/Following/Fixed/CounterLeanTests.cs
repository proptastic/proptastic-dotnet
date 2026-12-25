// The fixed counter, following its Lean model, models/lean/Counter.lean.
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;

namespace Following.Fixed;

[NeedsLean]
public class CounterLeanTests
{
    /// <summary>The count after each operation, as the fixed counter says it.</summary>
    static List<long> Counts(IReadOnlyList<Op> ops)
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

    [Fact]
    public void TheCounterFollowsItsLeanModel()
    {
        ForAll(Lists(Any<Op>())).Follows(Lean("Counter"), Counts);
    }
}
