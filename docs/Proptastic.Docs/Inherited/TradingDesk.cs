namespace Inherited;

/// <summary>An order's state: <c>Label()</c> is how the spec spells it.</summary>
public enum DeskStatus
{
    New,
    Approved,
    Rejected,
    Done,
}

/// <summary>Each status as the spec spells it.</summary>
public static class DeskStatuses
{
    /// <summary>The spec's string for the status: <c>approved</c>.</summary>
    public static string Label(this DeskStatus status) => status.ToString().ToLowerInvariant();
}

/// <summary>
/// The trading desk as the guide inherits it: an order is checked against the position, and
/// executed later. Each method takes the desk's lock, so no two run at once, but other orders'
/// steps can run between one order's check and its execution.
/// </summary>
public class TradingDesk(long start, long quantity, long limit)
{
    private readonly Lock gate = new();
    private readonly OrderedDictionary<string, DeskStatus> statuses = [];
    private readonly List<string> fills = [];
    private long position = start;

    // snippet: inherited-desk
    /// <summary>
    /// Approves a new order if it fits beside the position, else rejects it.
    /// </summary>
    public void Check(string order)
    {
        lock (gate)
        {
            if (Status(order) == DeskStatus.New)
            {
                var fits = position + quantity <= limit;
                statuses[order] = fits ? DeskStatus.Approved : DeskStatus.Rejected;
            }
        }
    }

    /// <summary>
    /// Executes an approved order: the position takes its quantity.
    /// </summary>
    public void Execute(string order)
    {
        lock (gate)
        {
            if (Status(order) == DeskStatus.Approved)
            {
                position += quantity;
                statuses[order] = DeskStatus.Done;
                fills.Add(order);
            }
        }
    }
    // end snippet

    public DeskStatus Status(string order)
    {
        lock (gate)
        {
            return statuses.GetValueOrDefault(order, DeskStatus.New);
        }
    }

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

    /// <summary>
    /// The orders executed, in the order they were: the record reports read.
    /// </summary>
    public IReadOnlyList<string> Fills()
    {
        lock (gate)
        {
            return [.. fills];
        }
    }

    public override string ToString()
    {
        lock (gate)
        {
            var shown = statuses.Select(status => $"{status.Key}={status.Value}");
            return $"position {position}, {{{string.Join(", ", shown)}}}";
        }
    }
}
