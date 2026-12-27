// The async guide: steps that await, one at a time, then takes on two threads at once, a pin and
// the fix; each failure and pass the guide shows, captured.
using Proptastic;
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;

namespace Async;

// snippet: async-steps-state
/// <summary>
/// A shelf, and what it should hold: each step checks one against the
/// other.
/// </summary>
public sealed class Stocked
{
    public Shelf Shelf { get; } = new(100);

    public int Expected { get; private set; } = 100;

    /// <summary>
    /// Puts <paramref name="quantity"/> on the shelf, and counts it.
    /// </summary>
    public async Task PutAsync(int quantity)
    {
        await Shelf.PutAsync(quantity);
        Expected += quantity;
        Assert.Equal(Expected, Shelf.Held);
    }

    /// <summary>
    /// Takes <paramref name="quantity"/> if the shelf says it can, and
    /// counts it.
    /// </summary>
    public async Task TakeAsync(int quantity)
    {
        if (await Shelf.TakeAsync(quantity))
        {
            Expected -= quantity;
        }
        Assert.Equal(Expected, Shelf.Held);
    }
}
// end snippet

// snippet: async-steps
public static partial class Shelves
{
    public static Domain<int> Amounts() => Integers().AtLeast(1).AtMost(100);

    public static Steps<Stocked> AStockedShelf() =>
        Steps(() => new Stocked())
            .StepAsync("put", Amounts(),
                (Stocked stocked, int quantity) => stocked.PutAsync(quantity))
            .StepAsync("take", Amounts(),
                (Stocked stocked, int quantity) => stocked.TakeAsync(quantity));
}
// end snippet

// snippet: async-tasks
public static partial class Shelves
{
    /// <summary>
    /// Takes from a shelf that <paramref name="open"/> opens, each
    /// recording whether it was filled.
    /// </summary>
    public static Steps<IStocking> Takes(Func<IStocking> open) =>
        Steps(open)
            .StepAsync("take", Amounts(), Take);

    static async Task Take(IStocking shelf, int quantity) =>
        Record(await shelf.TakeAsync(quantity));
}
// end snippet

public class ShelfTests
{
    // snippet: async-steps-check
    [Fact]
    public void TheShelfKeepsCount()
    {
        ForAll(Shelves.AStockedShelf()).Check();
    }
    // end snippet
}

[FailsOnPurpose("async-code")]
public class AsyncTests
{
    // snippet: async-tasks-check
    [Fact]
    public void TakesAtOnceKeepTheShelf()
    {
        ForAll(Shelves.Takes(() => new Shelf(100))).Threads(2).Check();
    }
    // end snippet

    // snippet: async-tasks-pinned
    [Fact]
    public void TakesAtOnceKeepTheShelfPinned()
    {
        ForAll(Shelves.Takes(() => new Shelf(100)))
            .Threads(2)
            .Example(Thread(Step("take", 60)), Thread(Step("take", 60)))
            .Tries(0)
            .Check();
    }
    // end snippet
}

public class FixedShelfTests
{
    // snippet: async-tasks-fixed
    [Fact]
    public void TheFixKeepsTheShelf()
    {
        ForAll(Shelves.Takes(() => new FixedShelf(100)))
            .Threads(2)
            .Example(Thread(Step("take", 60)), Thread(Step("take", 60)))
            .Check();
    }
    // end snippet
}

public class AsyncPageTests
{
    [Fact]
    public void The_failures_are_the_async_pages() =>
        Failing.Capture(
            "async-code",
            new Failing("at-once", "Async.AsyncTests.TakesAtOnceKeepTheShelf"),
            new Failing("pinned", "Async.AsyncTests.TakesAtOnceKeepTheShelfPinned"));

    [Fact]
    public void The_pass_is_the_async_pages() =>
        Passing.Capture("async-code-passes", new Failing("fixed", "Async.FixedShelfTests.TheFixKeepsTheShelf"));
}
