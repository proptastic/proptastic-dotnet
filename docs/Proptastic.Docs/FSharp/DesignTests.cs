// The F# side of the design guides, "From code to design" and "From design to code": the
// inherited desk, the reservation desk following spec Reserve, the trading day, and the desk's
// decision following its Lean model, each failure and pass captured as the C#'s are.
using Proptastic.Docs.Support;
using Xunit;

namespace Proptastic.Docs.FSharp;

public class DesignTests
{
    private const string Project = "Proptastic.Docs.FSharp";

    [Fact]
    public void The_inherited_failures_are_the_pages()
    {
        Assert.SkipWhen(Tlc.Jar is null, Tlc.Skipped);
        Failing.Capture(
            "fsharp/inherited",
            new Failing("design", "Inherited.InheritedDeskTests.the inherited desk doesn't follow the design") { Project = Project, Under = Tlc.Setting() });
    }

    [Fact]
    public void The_inherited_passes_are_the_pages() =>
        Passing.Capture(
            "fsharp/inherited-passes",
            new Failing("follows", "Inherited.InheritedDeskTests.the desk follows the spec backed out of it") { Project = Project });

    [Fact]
    public void The_reserve_failures_are_the_pages()
    {
        Assert.SkipWhen(Tlc.Jar is null, Tlc.Skipped);
        Failing.Capture(
            "fsharp/reserve",
            new Failing("race", "Reservation.DeskFollowsTheSpecTests.a check-then-execute desk doesn't") { Project = Project, Under = Tlc.Setting() });
    }

    [Fact]
    public void The_reserve_passes_are_the_pages() =>
        Passing.Capture(
            "fsharp/reserve-passes",
            new Failing("follows", "Reservation.DeskFollowsTheSpecTests.the desk follows the spec") { Project = Project },
            new Failing("keep-the-fix", "Reservation.DeskFollowsTheSpecTests.the fix keeps the race out") { Project = Project });

    [Fact]
    public void The_trading_day_failures_are_the_pages() =>
        Failing.Capture(
            "fsharp/trading-day",
            new Failing("restarted", "Reservation.DeskThroughTheDayTests.a desk restarted as new doesn't") { Project = Project });

    [Fact]
    [NeedsLean]
    public void The_walkthrough_failures_are_the_pages() =>
        Failing.Capture(
            "fsharp/walkthrough",
            new Failing("off-by-one", "Walkthrough.ReserveFollowsTheModelTests.an off-by-one desk doesn't") { Project = Project });

    [Fact]
    [NeedsLean]
    public void The_walkthrough_passes_are_the_pages() =>
        Passing.Capture(
            "fsharp/walkthrough-passes",
            new Failing("follows", "Walkthrough.ReserveFollowsTheModelTests.the desk follows the model") { Project = Project });
}
