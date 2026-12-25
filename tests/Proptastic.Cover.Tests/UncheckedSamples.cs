// Tests as a framework marks them, by stand-ins of its attributes so xUnit doesn't run them here.
#pragma warning disable CA1822, xUnit1013 // tests are instance methods, and these aren't xUnit's
using System.Collections.Generic;
using System.Threading.Tasks;
using static Proptastic.Properties;
namespace Proptastic.Cover.Tests.Samples
{

    public class Returned
    {
        [Fact]
        public Property<int> Fact() => ForAll(Integers());

        [SlowFact]
        public Property<int> Derived() => ForAll(Integers());

        [Test]
        public StatefulProperty<List<int>> Stateful() => ForAll(Steps(() => new List<int>()).Step("clear", list => list.Clear()));

        [Fact]
        public Task<Property<int>> Awaited() => Task.FromResult(ForAll(Integers()));

        [Fact]
        public ValueTask<Property<int>> Valued() => new(ForAll(Integers()));

        [Fact]
        public Microsoft.FSharp.Control.FSharpAsync<Property<int>> Async() => new();
    }

    public class Kept
    {
        private static readonly Property<int> Shared = ForAll(Integers());

        private static Property<int> Helper() => ForAll(Integers()).Tries(10);

        private static void CheckedIn(Property<int> property) => property.Check(number => { });

        [Fact]
        public void UsesShared() => Shared.Check(number => { });

        [Fact]
        public void UsesHelper() => Helper().Check(number => { });

        [Theory]
        public void Rows(int least) => ForAll(Integers().AtLeast(least)).Check(number => { });

        [Fact]
        public void CheckedByACall() => CheckedIn(ForAll(Integers()));

        [Fact]
        public async Task Awaits()
        {
            await Task.Yield();
            ForAll(Integers()).Check(number => { });
        }
    }

    [System.AttributeUsage(System.AttributeTargets.Method)]
    public class FactAttribute : System.Attribute
    {
    }

    public sealed class SlowFactAttribute : FactAttribute
    {
    }

    [System.AttributeUsage(System.AttributeTargets.Method)]
    public sealed class TheoryAttribute : System.Attribute
    {
    }

    [System.AttributeUsage(System.AttributeTargets.Method)]
    public sealed class TestAttribute : System.Attribute
    {
    }
}

namespace Microsoft.FSharp.Control
{
    /// <summary>A stand-in for F#'s Async, which the scan knows by its full name.</summary>
    public sealed class FSharpAsync<T>
    {
    }
}
