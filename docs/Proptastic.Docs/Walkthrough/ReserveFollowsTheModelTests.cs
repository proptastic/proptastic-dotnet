// "From design to code": the desk's decision follows the Lean model of the calculation proved in
// models/lean, and an off-by-one desk doesn't.
using Proptastic;
using Proptastic.Docs.Support;
using Reservation;
using Xunit;
using static Proptastic.Properties;

namespace Walkthrough;

/// <summary>How a test opens a desk: its constructor.</summary>
public delegate ReservationDesk Desks(long start, long quantity, long limit);

public static class Reservations
{
    // snippet: walkthrough-follows-lean
    /// <summary>
    /// The Lean model of the desk's decision, the program
    /// <c>lake build</c> built in models/lean.
    /// </summary>
    public static Model Trading() => Lean("Trading");

    /// <summary>
    /// Reservations whose limit is drawn beside what they'd hold, so an
    /// order that exactly fills it comes up often: drawn apart, four numbers
    /// seldom meet there.
    /// </summary>
    public static Domain<Reservation> All() =>
        Domain(
            Integers<long>().AtLeast(0).AtMost(200),
            Integers<long>().AtLeast(0).AtMost(100),
            Integers<long>().AtLeast(1).AtMost(100),
            Integers<long>().AtLeast(-3).AtMost(3),
            (long position, long reserved, long quantity, long slack) =>
            {
                var limit = Math.Max(0, position + reserved + quantity + slack);
                return new Reservation(position, reserved, quantity, limit);
            });

    /// <summary>
    /// The code's answer for an order: whether a desk, the design's or one
    /// with a bug, approves it.
    /// </summary>
    public static Func<Reservation, bool> ApprovedBy(Desks desks) =>
        order =>
        {
            var desk = desks(order.Position, order.Quantity, order.Limit);
            return desk.CanExecute(order.Held(), order.Quantity);
        };
    // end snippet
}

[NeedsLean]
public class ReserveFollowsTheModelTests
{
    // snippet: walkthrough-follows-test
    [Fact]
    public void TheDeskFollowsTheModel()
    {
        var desk = Reservations.ApprovedBy(
            (start, quantity, limit) =>
                new ReservationDesk(start, quantity, limit));
        ForAll(Reservations.All()).Follows(Reservations.Trading(), desk);
    }
    // end snippet
}

[FailsOnPurpose("walkthrough")]
public class OffByOneTests
{
    // snippet: walkthrough-off-by-one-test
    [Fact]
    public void AnOffByOneDeskDoesnt()
    {
        var desk = Reservations.ApprovedBy(
            (start, quantity, limit) => new OffByOneDesk(start, quantity, limit));
        ForAll(Reservations.All()).Follows(Reservations.Trading(), desk);
    }
    // end snippet
}

[NeedsLean]
public class WalkthroughPageTests
{
    [Fact]
    public void Each_failure_the_page_shows() =>
        Failing.Capture(
            "walkthrough",
            new Failing("off-by-one", "Walkthrough.OffByOneTests.AnOffByOneDeskDoesnt"));

    [Fact]
    public void Each_pass_the_page_shows() =>
        Passing.Capture(
            "walkthrough-passes",
            new Failing("follows", "Walkthrough.ReserveFollowsTheModelTests.TheDeskFollowsTheModel"));
}
