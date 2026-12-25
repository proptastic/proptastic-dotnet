// Races in plain code: the counter's lost update and the transfers' deadlock, found by steps on
// threads that switch inside code written without proptastic in it.
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;

namespace Races;

[FailsOnPurpose("races")]
public class RacesTests
{
    [Fact]
    public void ALostUpdateIsFound()
    {
        // snippet: plain-counter-property
        var increments = Steps(() => new Counter())
            .Step("increment", counter => counter.Increment());
        ForAll(increments)
            .Threads(2)
            .Check();
        // end snippet
    }

    [Fact]
    public void ADeadlockThroughLocksNamesTheFields()
    {
        // snippet: plain-transfers-property
        var moves = Steps(() => new Transfers())
            .Step("move", Booleans(),
                (Transfers transfers, bool fromLondon) => transfers.Move(fromLondon));
        ForAll(moves)
            .Threads(2)
            .Check();
        // end snippet
    }
}

public class RacesPageTests
{
    [Fact]
    public void The_failures_are_the_races_pages() =>
        Failing.Capture(
            "races",
            new Failing("lost-update", "Races.RacesTests.ALostUpdateIsFound"),
            new Failing("deadlock", "Races.RacesTests.ADeadlockThroughLocksNamesTheFields"));
}
