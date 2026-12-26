// The follow-a-model guide's desk in F#: an order, and the desk's decision, with its bug at the
// limit.
namespace DeskOrders

// snippet: fsharp-follows-order
/// An order of Quantity at a desk holding Held, with its Limit.
type Order =
    {
        Held: int64
        Quantity: int64
        Limit: int64
    }
// end snippet

// snippet: fsharp-follows-desk
/// A trading desk's decision: whether an order fits beside what's held,
/// within the limit.
module Desk =
    let canExecute (held: int64) quantity limit = held + quantity < limit
// end snippet
