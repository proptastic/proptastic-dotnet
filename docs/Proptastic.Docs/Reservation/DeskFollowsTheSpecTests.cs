// The desk's steps following spec Reserve, as TLC checked it: the desk the design chose follows
// it, and a check-then-execute desk doesn't.
using Proptastic;
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;
using static Reservation.ReserveStep;

namespace Reservation;

public static class TradingSteps
{
    // snippet: spec-trading
    static readonly string[] Orders = ["A", "B", "C"];

    /// <summary>
    /// Spec Reserve, as TLC checked it with three orders: the floor's state
    /// named as the spec names it.
    /// </summary>
    public static Spec<TradingFloor> ReserveSpec() =>
        Spec("Reserve",
            (TradingFloor floor) => new
            {
                position = floor.Desk.Position,
                reserved = floor.Desk.Reserved(),
                status = Statuses(floor),
            },
            floor => true);

    /// <summary>
    /// Each order's status, as the spec spells it: <c>A :> "crashed"</c>.
    /// </summary>
    public static Dictionary<string, string> Statuses(TradingFloor floor) =>
        Orders.ToDictionary(order => order, floor.Status);

    /// <summary>
    /// What the world does to a desk: the spec's actions, on any order.
    /// </summary>
    public static ReserveSteps<TradingFloor> TheDesk(
        Func<TimeProvider, ReservationDesk> desks)
    {
        var orders = Elements(Orders);
        return ReserveSteps.Steps(() => new TradingFloor(desks))
            .Reserve(orders)
            .Execute(orders)
            .Crash(orders)
            .Expire(orders)
            .When(floor => floor.NoLiveLease());
    }
    // end snippet
}

public class DeskFollowsTheSpecTests
{
    // snippet: spec-follows
    [Fact]
    public void TheDeskFollowsTheSpec()
    {
        var steps = TradingSteps.TheDesk(
            clock => new ReservationDesk(80, 15, 100, clock));
        ForAll(steps).Seed(0x5eed).Follows(TradingSteps.ReserveSpec());
    }
    // end snippet

    /// <summary>
    /// With room for two approved orders, which the docs' constants never give, time passing for a
    /// dead worker's lease would expire a live one's too, a step the spec's Expire(o) doesn't allow.
    /// So time passes only once no live worker holds a lease.
    /// </summary>
    [Fact]
    public void Time_passes_only_once_no_live_worker_holds_a_lease()
    {
        var floor = new TradingFloor(clock => new ReservationDesk(0, 15, 1_000, clock));
        floor.Reserve("A");
        floor.Reserve("B");
        floor.Crash("A");
        Assert.False(floor.NoLiveLease());
        floor.Execute("B");
        Assert.True(floor.NoLiveLease());
        floor.Expire("A");
        var statuses = TradingSteps.Statuses(floor);
        Assert.Equal("expired", statuses["A"]);
        Assert.Equal("done", statuses["B"]);
    }
}

[FailsOnPurpose("reserve")]
public class RaceDeskTests
{
    // snippet: spec-race
    [Fact]
    public void ACheckThenExecuteDeskDoesnt()
    {
        var steps = TradingSteps.TheDesk(
            clock => new RaceDesk(80, 15, 100, clock));
        ForAll(steps).Follows(TradingSteps.ReserveSpec());
    }
    // end snippet
}

/// <summary>
/// "From code to design": the race the inherited desk shrank to, kept as an
/// example.
/// </summary>
public class KeepTheFixTests
{
    // snippet: keep-the-fix
    [Fact]
    public void TheFixKeepsTheRaceOut()
    {
        var steps = TradingSteps.TheDesk(
            clock => new ReservationDesk(80, 15, 100, clock));
        ForAll(steps)
            .Example(Reserve("A"), Reserve("B")) // the race, pinned
            .Seed(0x5eed)
            .Follows(TradingSteps.ReserveSpec());
    }
    // end snippet
}

public class ReservePageTests
{
    [Fact]
    public void Each_failure_the_page_shows()
    {
        Assert.SkipWhen(Tlc.Jar is null, Tlc.Skipped);
        Failing.Capture(
            "reserve",
            new Failing("race", "Reservation.RaceDeskTests.ACheckThenExecuteDeskDoesnt") { Under = Tlc.Setting() });
    }

    [Fact]
    public void Each_pass_the_page_shows() =>
        Passing.Capture(
            "reserve-passes",
            new Failing("follows", "Reservation.DeskFollowsTheSpecTests.TheDeskFollowsTheSpec"),
            new Failing("keep-the-fix", "Reservation.KeepTheFixTests.TheFixKeepsTheRaceOut"));
}
