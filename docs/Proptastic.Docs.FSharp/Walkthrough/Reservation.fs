// "From design to code" in F#: an order at a desk, as the Lean model of the desk's calculation
// takes it, and a desk with an off-by-one in its check.
namespace Walkthrough

open Reservation

// snippet: fsharp-walkthrough-reservation
/// An order of Quantity at a desk holding Position and Reserved.
type Reservation =
    {
        Position: int64
        Reserved: int64
        Quantity: int64
        Limit: int64
    }

    /// What the order is checked beside: the position and every reservation.
    member order.Held = order.Position + order.Reserved
// end snippet

// snippet: fsharp-walkthrough-off-by-one
/// The limit itself is refused: < where the calculation says <=.
type OffByOneDesk(start, quantity, limit) =
    inherit ReservationDesk(start, quantity, limit)
    override desk.CanExecute(held, amount) = held + amount < desk.Limit
// end snippet
