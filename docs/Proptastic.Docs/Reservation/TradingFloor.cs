namespace Reservation;

/// <summary>
/// The desk and the world around it: the workers placing orders, the ones that die, and the clock.
/// A stateful test's steps are what this world does, so the desk needs no method for a crash.
/// </summary>
public sealed class TradingFloor : IReserve
{
    private readonly ManualClock clock = new();
    private readonly HashSet<string> abandoned = [];
    private readonly HashSet<string> placed = [];

    /// <summary>
    /// A floor around the desk <paramref name="desks"/> opens on this floor's
    /// clock.
    /// </summary>
    public TradingFloor(Func<TimeProvider, ReservationDesk> desks) => Desk = desks(clock);

    public ReservationDesk Desk { get; }

    // snippet: trading-floor
    /// <summary>
    /// A worker places an order: the desk reserves it, or rejects it.
    /// </summary>
    public void Reserve(string order)
    {
        placed.Add(order);
        Desk.Reserve(order);
    }

    /// <summary>The worker executes the order it placed.</summary>
    public void Execute(string order)
    {
        if (placed.Contains(order) && !abandoned.Contains(order))
        {
            Desk.Execute(order);
        }
    }

    /// <summary>
    /// The worker holding an approved order dies: nothing calls the desk
    /// for that order again.
    /// </summary>
    public void Crash(string order)
    {
        if (Desk.Status(order) == OrderStatus.Approved)
        {
            abandoned.Add(order);
        }
    }

    /// <summary>Time passes until a dead worker's lease has run out.</summary>
    public void Expire(string order)
    {
        if (abandoned.Contains(order) && Desk.Status(order) == OrderStatus.Approved)
        {
            clock.Advance(ReservationDesk.Lease);
        }
    }

    /// <summary>
    /// Whether time can pass: only while no live worker holds a lease.
    /// A live worker executes in time, as the spec assumes, and one clock
    /// moving on would expire its lease too.
    /// </summary>
    public bool NoLiveLease() => !placed.Any(order => Status(order) == "approved");
    // end snippet

    /// <summary>
    /// An order's status as the spec sees it: an approved order whose worker died is crashed, which
    /// the desk can't know.
    /// </summary>
    public string Status(string order)
    {
        var status = Desk.Status(order);
        return abandoned.Contains(order) && status == OrderStatus.Approved ? "crashed" : status.Label();
    }

    public override string ToString() =>
        Desk + (abandoned.Count == 0 ? "" : $", abandoned [{string.Join(", ", abandoned.Order(StringComparer.Ordinal))}]");
}
