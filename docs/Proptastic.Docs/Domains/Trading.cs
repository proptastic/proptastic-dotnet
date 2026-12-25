// The trades and orders the domains guide draws.
namespace Desk;

// snippet: trade-record
public enum Side { Buy, Sell }

public record Trade(string Symbol, Side Side, int Quantity, int PriceInCents)
{
    /// <summary>The quantity times the price, wrapping past its ends.</summary>
    public int ValueInCents => unchecked(Quantity * PriceInCents);
}
// end snippet

// snippet: order
/// <summary>
/// An order to buy: at whatever the market asks, or at a limit or less.
/// </summary>
public abstract record Order(string Symbol)
{
    public abstract string Describe();
}

public record MarketOrder(string Symbol, int Quantity) : Order(Symbol)
{
    public override string Describe() => $"buy {Quantity} {Symbol} at market";
}

public record LimitOrder(
    string Symbol, // what to buy
    int Quantity, // how many shares
    int LimitInCents) // the most it pays a share
    : Order(Symbol)
{
    public override string Describe() =>
        $"buy {Quantity} {Symbol} at {LimitInCents} cents or less";
}
// end snippet
