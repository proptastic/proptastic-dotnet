// "From design to code" in F#: the desk's decision follows the Lean model of the calculation
// proved in models/lean, and an off-by-one desk doesn't.
module Walkthrough.ReserveFollowsTheModelTests

open Proptastic.Docs.Support
open Proptastic.FSharp
open Reservation
open Xunit

// snippet: fsharp-walkthrough-follows-lean
/// The Lean model of the desk's decision, the program lake build built in
/// models/lean.
let trading = lean "Trading"

/// Reservations whose limit is drawn beside what they'd hold, so an order
/// that exactly fills it comes up often: drawn apart, four numbers seldom
/// meet there.
let reservations =
    domain {
        let! position =
            integersOf<int64>() |> Domain.atLeast 0L |> Domain.atMost 200L

        and! reserved =
            integersOf<int64>() |> Domain.atLeast 0L |> Domain.atMost 100L

        and! quantity =
            integersOf<int64>() |> Domain.atLeast 1L |> Domain.atMost 100L

        and! slack =
            integersOf<int64>() |> Domain.atLeast -3L |> Domain.atMost 3L

        let limit = max 0L (position + reserved + quantity + slack)

        return
            {
                Position = position
                Reserved = reserved
                Quantity = quantity
                Limit = limit
            }
    }

/// The code's answer for an order: whether a desk, the design's or one with
/// a bug, approves it.
let approvedBy (desks: int64 * int64 * int64 -> #ReservationDesk) =
    fun (order: Reservation) ->
        let desk = desks (order.Position, order.Quantity, order.Limit)
        desk.CanExecute(order.Held, order.Quantity)
// end snippet

[<NeedsLean>]
// snippet: fsharp-walkthrough-follows-test
[<Fact>]
let ``the desk follows the model`` () =
    let desk = approvedBy ReservationDesk
    forAll reservations |> follows (trading, desk)
// end snippet

[<FailsOnPurpose("walkthrough")>]
// snippet: fsharp-walkthrough-off-by-one-test
[<Fact>]
let ``an off-by-one desk doesn't`` () =
    let desk = approvedBy OffByOneDesk
    forAll reservations |> follows (trading, desk)
// end snippet
