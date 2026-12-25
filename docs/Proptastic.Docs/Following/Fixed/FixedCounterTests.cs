// The same property on the fixed counter, which passes.
using Proptastic;
using Xunit;
using static Proptastic.Properties;

namespace Following.Fixed;

public class FixedCounterTests
{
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

    [Fact]
    public void TheCounterFollowsItsModel()
    {
        ForAll(TheCounter()).Check();
    }
}
