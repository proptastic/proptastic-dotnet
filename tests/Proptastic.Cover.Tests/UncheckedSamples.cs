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

        [Fact]
        public Proptastic.FSharp.Property<int> FSharp() => new();

        [Fact]
        public Proptastic.FSharp.StatefulProperty<List<int>> FSharpStateful() => new();

        [Fact]
        public Proptastic.FSharp.ThreadedProperty<List<int>> FSharpThreaded() => new();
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

namespace Proptastic.FSharp
{
    /// <summary>A stand-in for the F# package's property, which <c>forAll</c> returns there.</summary>
    // The stand-in has the F# package's own name, the vocabulary's word, as the scan knows it by.
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1716", Justification = "The vocabulary's word")]
    public sealed class Property<T>
    {
    }

    /// <summary>A stand-in for the F# package's stateful property.</summary>
    public sealed class StatefulProperty<TState>
    {
    }

    /// <summary>A stand-in for the F# package's steps on threads, which <c>threads n</c> returns.</summary>
    public sealed class ThreadedProperty<TState>
    {
    }
}
