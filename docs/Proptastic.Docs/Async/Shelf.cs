// The async guide's shelf: stock that orders take from, telling its supplier of each take, and
// the fix that checks and takes under a lock before it awaits.
namespace Async;

/// <summary>A shelf an order takes from, as <see cref="Shelf"/> and <see cref="FixedShelf"/> are.</summary>
public interface IStocking
{
    /// <summary>What the shelf holds.</summary>
    int Held { get; }

    /// <summary>
    /// Takes <paramref name="quantity"/> if the shelf holds enough, and
    /// says whether it did.
    /// </summary>
    Task<bool> TakeAsync(int quantity);
}

/// <summary>Who a shelf tells of each take, so it can send more.</summary>
public sealed class Supplier
{
    /// <summary>How much the shelf's takes have taken.</summary>
    public int Ordered { get; private set; }

    /// <summary>Hears of a take, as a call to another service would: it awaits before it counts.</summary>
    public async Task TookAsync(int quantity)
    {
        await Task.Yield();
        Ordered += quantity;
    }
}

/// <summary>A shelf of stock.</summary>
public sealed class Shelf(int holding) : IStocking
{
    private readonly Supplier supplier = new();

    /// <inheritdoc/>
    public int Held { get; private set; } = holding;

    /// <summary>Puts <paramref name="quantity"/> on the shelf.</summary>
    public Task PutAsync(int quantity)
    {
        Held += quantity;
        return Task.CompletedTask;
    }

    // snippet: async-take
    /// <summary>
    /// Takes <paramref name="quantity"/> if the shelf holds enough, and
    /// says whether it did.
    /// </summary>
    public async Task<bool> TakeAsync(int quantity)
    {
        if (Held < quantity)
        {
            return false;
        }
        await supplier.TookAsync(quantity);
        Held -= quantity;
        return true;
    }
    // end snippet
}

/// <summary>The shelf, fixed: it checks and takes under a lock, before it awaits the supplier.</summary>
public sealed class FixedShelf(int holding) : IStocking
{
    private readonly object gate = new();
    private readonly Supplier supplier = new();

    /// <inheritdoc/>
    public int Held { get; private set; } = holding;

    // snippet: async-take-fixed
    /// <summary>
    /// Takes <paramref name="quantity"/> if the shelf holds enough, and
    /// says whether it did.
    /// </summary>
    public async Task<bool> TakeAsync(int quantity)
    {
        lock (gate)
        {
            if (Held < quantity)
            {
                return false;
            }
            Held -= quantity;
        }
        await supplier.TookAsync(quantity);
        return true;
    }
    // end snippet
}
