// What the spec leaves out: the desk through a day of releases and slow fills, which the spec,
// with one desk that fills at once, never takes.
using Proptastic;
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;

namespace Reservation;

public class DeskThroughTheDayTests
{
    // snippet: trading-day-steps
    static readonly string[] Orders = ["A", "B", "C"];

    /// <summary>
    /// The day's steps, on a desk a release opens as <paramref name="reopens"/>
    /// does.
    /// </summary>
    internal static Steps<TradingDay> TheDay(Reopens reopens)
    {
        var orders = Elements(Orders);
        return Steps(() => new TradingDay(reopens))
            .Step("reserve", orders,
                (TradingDay day, string order) => day.Reserve(order))
            .Step("fill", orders,
                (TradingDay day, string order) => day.Fill(order))
            .Step("fill slowly", orders,
                (TradingDay day, string order) => day.FillSlowly(order))
            .Step("a lease passes", day => day.ALeasePasses())
            .Step("restart", day => day.Restart())
            .Invariant("counts every fill", day => day.CountsEveryFill())
            .Invariant("within the limit", day => day.WithinTheLimit());
    }

    [Fact]
    public void TheDeskKeepsTheLimitThroughTheDay()
    {
        ForAll(TheDay(ReservationDesk.Reopened)).Seed(0x5eed).Check();
    }
    // end snippet

    [Fact]
    public void A_desk_restarted_as_new_passes_the_limit()
    {
        var failure = Assert.Throws<PropertyFailedException>(
            () => ForAll(TheDay((position, quantity, limit, clock) => new ReservationDesk(position, quantity, limit, clock))).Seed(0x5eed).Check());
        Assert.StartsWith("invariant \"within the limit\" broke", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// The desk's old lease, 30 seconds, which a fill of 45 outlasts.
    /// </summary>
    private sealed class ShortLeaseDesk(long start, TimeProvider clock) : ReservationDesk(start, 15, 100, clock)
    {
        protected override TimeSpan LeaseLength() => TimeSpan.FromSeconds(30);
    }

    [Fact]
    public void A_lease_the_slowest_fill_outlasts_is_refused()
    {
        var desk = new ShortLeaseDesk(80, new ManualClock());
        var refused = Assert.Throws<InvalidOperationException>(() => desk.Reserve("A"));
        Assert.Equal("a lease of 00:00:30 doesn't outlast the slowest fill, 00:00:45", refused.Message);
    }

    [Fact]
    public void The_lease_outlasts_the_slowest_fill() =>
        Assert.True(ReservationDesk.Lease > ReservationDesk.SlowestFill);

    /// <summary>
    /// A desk reopened takes no order for a lease, and counts the fills it
    /// didn't approve.
    /// </summary>
    [Fact]
    public void A_reopened_desk_waits_a_lease_and_counts_fills_it_didnt_approve()
    {
        var clock = new ManualClock();
        var desk = ReservationDesk.Reopened(70, 15, 100, clock);
        desk.Reserve("A");
        Assert.Equal(OrderStatus.Rejected, desk.Status("A"));
        desk.Execute("B");
        Assert.Equal(85, desk.Position);
        clock.Advance(ReservationDesk.Lease);
        desk.Reserve("C");
        Assert.Equal(OrderStatus.Approved, desk.Status("C"));
    }

    /// <summary>
    /// A fill of an order the desk rejected, or already counted, isn't counted
    /// again.
    /// </summary>
    [Fact]
    public void A_fill_is_counted_once()
    {
        var desk = new ReservationDesk(85, 15, 100, new ManualClock());
        desk.Reserve("A");
        desk.Reserve("B");
        desk.Execute("A");
        desk.Execute("A");
        desk.Execute("B");
        Assert.Equal(100, desk.Position);
    }
}

[FailsOnPurpose("trading-day")]
public class RestartedDeskTests
{
    // snippet: trading-day-restarted
    [Fact]
    public void ADeskRestartedAsNewDoesnt()
    {
        var steps = DeskThroughTheDayTests.TheDay(
            (position, quantity, limit, clock) =>
                new ReservationDesk(position, quantity, limit, clock));
        ForAll(steps).Seed(0x5eed).Check();
    }
    // end snippet
}

public class TradingDayPageTests
{
    [Fact]
    public void Each_failure_the_page_shows() =>
        Failing.Capture(
            "trading-day",
            new Failing("restarted", "Reservation.RestartedDeskTests.ADeskRestartedAsNewDoesnt"));
}
