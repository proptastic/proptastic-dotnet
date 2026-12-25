// The deadlock guide: the desk's own tests, then its moves on two threads, the fix, and the trace
// TLC found pinned; the failure and pass the guide shows, captured.
using Proptastic;
using Proptastic.Docs.Support;
using Xunit;
using static Deadlock.BookingStep;
using static Proptastic.Properties;

namespace Deadlock;

public class TransferDeskTests
{
    // snippet: deadlock-tests
    [Fact]
    public void AMoveTakesFromOneBookAndGivesToTheOther()
    {
        var london = new Book("London", 80, 100);
        var newYork = new Book("NewYork", 80, 100);
        new TransferDesk().Move(london, newYork, 15);
        Assert.Equal(65, london.Position);
        Assert.Equal(95, newYork.Position);
    }

    [Fact]
    public void AMoveThatWouldPassTheLimitDoesNothing()
    {
        var london = new Book("London", 80, 100);
        var newYork = new Book("NewYork", 90, 100);
        new TransferDesk().Move(london, newYork, 15);
        Assert.Equal(80, london.Position);
        Assert.Equal(90, newYork.Position);
    }

    [Fact]
    public void MovesGoBothWays()
    {
        var london = new Book("London", 80, 100);
        var newYork = new Book("NewYork", 80, 100);
        var desk = new TransferDesk();
        desk.Move(london, newYork, 15);
        desk.Move(newYork, london, 15);
        Assert.Equal(80, london.Position);
        Assert.Equal(80, newYork.Position);
    }
    // end snippet
}

public static class Moves
{
    // snippet: deadlock-steps
    /// <summary>
    /// Moves between the two books, on whichever desk is given.
    /// </summary>
    public static BookingSteps<Books> On(ITransfers desk) =>
        BookingSteps.Steps(() => new Books(desk))
            .Move(BookNames(), BookNames(), Quantities())
            .Invariant("no book passes its limit", books => books.WithinLimits());

    static Domain<string> BookNames() => Elements("London", "NewYork");

    static Domain<long> Quantities() => Integers<long>().AtLeast(1).AtMost(20);
    // end snippet
}

[FailsOnPurpose("deadlock")]
public class InheritedDeskTests
{
    // snippet: deadlock-threads
    [Fact]
    public void TheInheritedDeskNeverDeadlocks()
    {
        ForAll(Moves.On(new TransferDesk())).Threads(2).Check();
    }
    // end snippet
}

public class FixedDeskTests
{
    // snippet: deadlock-fixed
    [Fact]
    public void TheFixNeverDeadlocks()
    {
        ForAll(Moves.On(new OrderedTransferDesk())).Threads(2).Check();
    }
    // end snippet

    // snippet: deadlock-pinned
    [Fact]
    public void TheTraceTlcFoundStaysFixed()
    {
        ForAll(Moves.On(new OrderedTransferDesk()))
            .Threads(2)
            .Example(
                Thread(Move("London", "NewYork", 15L)), // the trace TLC found
                Thread(Move("NewYork", "London", 15L)))
            .Check();
    }
    // end snippet
}

public class DeadlockPageTests
{
    [Fact]
    public void The_failure_is_the_deadlock_pages() =>
        Failing.Capture(
            "deadlock",
            new Failing("inherited", "Deadlock.InheritedDeskTests.TheInheritedDeskNeverDeadlocks"));

    [Fact]
    public void The_pass_is_the_deadlock_pages() =>
        Passing.Capture(
            "deadlock-passes",
            new Failing("fixed", "Deadlock.FixedDeskTests.TheFixNeverDeadlocks"));
}
