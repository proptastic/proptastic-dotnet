using static Proptastic.Properties;

namespace Reservation;

/// <summary>
/// How a release opens the desk again, from the position the market has filled:
/// <c>ReservationDesk.Reopened</c>, or a new <c>ReservationDesk</c> for a desk that starts as new.
/// </summary>
public delegate ReservationDesk Reopens(long position, long quantity, long limit, TimeProvider clock);

/// <summary>
/// A day on the floor, as the spec doesn't see it: releases restart the desk, and the market takes
/// its time. The spec gives a desk one life and fills an order the moment it's executed; a real day
/// has both, and each is a way past the limit.
/// </summary>
public sealed class TradingDay
{
    public const long Start = 80;
    public const long Quantity = 15;
    public const long Limit = 100;

    private readonly ManualClock clock = new();
    private readonly Reopens reopens;
    private readonly HashSet<string> placed = [];
    private readonly OrderedDictionary<string, DateTimeOffset> sent = [];
    private ReservationDesk desk;
    private long filled;

    /// <summary>
    /// A day whose desk opens at the start, and after each release as <paramref
    /// name="reopens"/> opens it.
    /// </summary>
    public TradingDay(Reopens reopens)
    {
        this.reopens = reopens;
        desk = new ReservationDesk(Start, Quantity, Limit, clock);
    }

    // snippet: trading-day
    /// <summary>
    /// A worker places an order, once a day, and sends it to the market
    /// once the desk approves it.
    /// </summary>
    public void Reserve(string order)
    {
        if (placed.Add(order))
        {
            desk.Reserve(order);
            if (desk.Status(order) == OrderStatus.Approved)
            {
                sent[order] = clock.GetUtcNow();
            }
        }
    }

    /// <summary>
    /// The market fills an order it was sent, and the worker executes it.
    /// </summary>
    public void Fill(string order)
    {
        if (sent.Remove(order))
        {
            filled += Quantity;
            desk.Execute(order);
        }
    }

    /// <summary>
    /// The market takes as long as it ever has: the slowest fill, for the
    /// order sent first, as every other order still fills in time.
    /// </summary>
    public void FillSlowly(string order)
    {
        Assume(sent.Count > 0 && sent.GetAt(0).Key == order);
        var due = sent.GetAt(0).Value + ReservationDesk.SlowestFill;
        if (due > clock.GetUtcNow())
        {
            clock.Advance(due - clock.GetUtcNow());
        }
        Fill(order);
    }

    /// <summary>A lease passes, while no order is out at the market.</summary>
    public void ALeasePasses()
    {
        if (sent.Count == 0)
        {
            clock.Advance(ReservationDesk.Lease);
        }
    }

    /// <summary>
    /// A release: the desk starts again from the position the market has
    /// filled, and what it held in memory is gone.
    /// </summary>
    public void Restart() =>
        desk = reopens(Start + filled, Quantity, Limit, clock);

    /// <summary>The market never takes the position past the limit.</summary>
    public bool WithinTheLimit() => Start + filled <= Limit;

    /// <summary>The desk counts every fill.</summary>
    public bool CountsEveryFill() => desk.Position == Start + filled;
    // end snippet

    public override string ToString() =>
        $"filled {Start + filled}, sent [{string.Join(", ", sent.Keys)}], desk {desk}";
}
