namespace Reservation;

/// <summary>
/// An order's state, as the spec names it: <c>Label()</c> is the spec's string.
/// </summary>
public enum OrderStatus
{
    New,
    Approved,
    Rejected,
    Done,
    Expired,
}

/// <summary>Each status as the spec spells it.</summary>
public static class OrderStatuses
{
    /// <summary>The spec's string for the status: <c>approved</c>.</summary>
    public static string Label(this OrderStatus status) => status.ToString().ToLowerInvariant();
}

/// <summary>
/// A trading desk that reserves capacity before it executes: Reserve.tla's design, with leases.
/// Deciding and reserving is one step, so two orders can't both pass the check on the same
/// position. A reservation is a lease: a worker that dies before executing never comes back, and
/// when its lease runs out, by the desk's clock, the capacity returns. A lease outlasts the slowest
/// fill, and a desk reopened after a release takes no order for its first lease, so neither a slow
/// fill nor a restart gives away room an order still holds. The tests plant bugs in subclasses.
/// </summary>
public class ReservationDesk
{
    /// <summary>
    /// How long a reservation holds its capacity unless it's executed: past the
    /// slowest fill.
    /// </summary>
    public static readonly TimeSpan Lease = TimeSpan.FromSeconds(60);

    /// <summary>
    /// The longest the market has taken to fill an order once it's sent. A lease must outlast it: one
    /// that ran out first would free the room of an order still filling, and the desk would give it
    /// away again.
    /// </summary>
    public static readonly TimeSpan SlowestFill = TimeSpan.FromSeconds(45);

    private readonly Lock gate = new();
    private readonly long quantity;
    private readonly long limit;
    private readonly TimeProvider clock;
    private readonly OrderedDictionary<string, OrderStatus> statuses = [];
    private readonly Dictionary<string, DateTimeOffset> leases = [];
    private long position;
    private DateTimeOffset opens;

    /// <summary>A desk on the system's clock.</summary>
    public ReservationDesk(long start, long quantity, long limit)
        : this(start, quantity, limit, TimeProvider.System)
    {
    }

    /// <summary>
    /// A desk whose leases run out by <paramref name="clock"/>: a test's, which
    /// it moves on.
    /// </summary>
    public ReservationDesk(long start, long quantity, long limit, TimeProvider clock)
    {
        position = start;
        this.quantity = quantity;
        this.limit = limit;
        this.clock = clock;
        opens = clock.GetUtcNow();
    }

    // snippet: desk-reopened
    /// <summary>
    /// A desk opened again after a release, from the position the market
    /// has filled. What the desk before it reserved went with it, and those
    /// orders may still fill, so it takes no order until a lease has passed:
    /// by then each has filled, and been counted, or run out.
    /// </summary>
    public static ReservationDesk Reopened(
        long position, long quantity, long limit, TimeProvider clock) =>
        new(position, quantity, limit, clock)
        {
            opens = clock.GetUtcNow() + Lease,
        };
    // end snippet

    // snippet: desk
    /// <summary>
    /// Whether an order of <paramref name="amount"/> fits beside
    /// <paramref name="held"/>, within the limit.
    /// </summary>
    public virtual bool CanExecute(long held, long amount) =>
        held + amount <= limit;

    /// <summary>
    /// What an order is checked beside: the position and every reservation.
    /// </summary>
    protected virtual long Held() => position + Reserved();

    /// <summary>
    /// Decides a new order and, if it fits, reserves its quantity for one
    /// lease: one step, so no order slips by. A desk just reopened takes
    /// none, and a lease that doesn't outlast the slowest fill is refused.
    /// </summary>
    public void Reserve(string order)
    {
        lock (gate)
        {
            var lease = LeaseLength();
            if (lease <= SlowestFill)
            {
                var refusal = $"a lease of {lease} doesn't outlast";
                throw new InvalidOperationException(
                    $"{refusal} the slowest fill, {SlowestFill}");
            }
            if (Status(order) == OrderStatus.New)
            {
                var now = clock.GetUtcNow();
                var fits = now >= opens && CanExecute(Held(), quantity);
                if (fits)
                {
                    leases[order] = now + lease;
                }
                statuses[order] =
                    fits ? OrderStatus.Approved : OrderStatus.Rejected;
            }
        }
    }

    /// <summary>
    /// An order filled: its quantity becomes position, unless the desk
    /// rejected it or has counted it. That's so whichever desk approved it,
    /// this one or the one before a release, and however late the fill.
    /// </summary>
    public void Execute(string order)
    {
        lock (gate)
        {
            var status = Status(order);
            if (status is not OrderStatus.Rejected and not OrderStatus.Done)
            {
                position += quantity;
                leases.Remove(order);
                statuses[order] = OrderStatus.Done;
            }
        }
    }

    /// <summary>
    /// What's reserved: the quantity of every lease still running.
    /// </summary>
    public long Reserved()
    {
        lock (gate)
        {
            return quantity * leases.Keys.Count(order => !RanOut(order));
        }
    }

    /// <summary>
    /// An approved order whose lease ran out is expired: its room is free.
    /// </summary>
    public OrderStatus Status(string order)
    {
        lock (gate)
        {
            var status = statuses.GetValueOrDefault(order, OrderStatus.New);
            return status == OrderStatus.Approved && RanOut(order)
                ? OrderStatus.Expired
                : status;
        }
    }

    private bool RanOut(string order) =>
        leases.TryGetValue(order, out var ends) && clock.GetUtcNow() >= ends;
    // end snippet

    /// <summary>What the desk has executed.</summary>
    public long Position
    {
        get
        {
            lock (gate)
            {
                return position;
            }
        }
    }

    /// <summary>The limit, for a subclass that plants a bug in the check.</summary>
    protected long Limit => limit;

    /// <summary>
    /// How long a reservation holds, for a subclass that plants a short one.
    /// </summary>
    protected virtual TimeSpan LeaseLength() => Lease;

    /// <summary><c>position 80, reserved 15, {A=Approved}</c>.</summary>
    public override string ToString()
    {
        lock (gate)
        {
            var shown = statuses.Keys.Select(order => $"{order}={Status(order)}");
            return $"position {position}, reserved {Reserved()}, {{{string.Join(", ", shown)}}}";
        }
    }
}
