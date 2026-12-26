// The trades and orders the domains guide draws.
namespace Desk

// snippet: fsharp-trade-record
type Side =
    | Buy
    | Sell

type Trade =
    {
        Symbol: string
        Side: Side
        Quantity: int
        PriceInCents: int
    }

    /// The quantity times the price, wrapping past its ends.
    member trade.ValueInCents = trade.Quantity * trade.PriceInCents
// end snippet

// snippet: fsharp-order
/// An order to buy: at whatever the market asks, or at a limit or less.
type Order =
    | MarketOrder of symbol: string * quantity: int
    | LimitOrder of
        symbol: string *  // what to buy
        quantity: int *  // how many shares
        limitInCents: int // the most it pays a share

module Order =
    let symbol order =
        match order with
        | MarketOrder(symbol, _) -> symbol
        | LimitOrder(symbol, _, _) -> symbol

    let describe order =
        match order with
        | MarketOrder(symbol, quantity) -> $"buy {quantity} {symbol} at market"
        | LimitOrder(symbol, quantity, limit) ->
            $"buy {quantity} {symbol} at {limit} cents or less"
// end snippet
