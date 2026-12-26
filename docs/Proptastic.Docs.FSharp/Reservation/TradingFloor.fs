// The desk and the world around it in F#: the workers placing orders, the ones that die, and the
// clock. A stateful test's steps are what this world does: spec Reserve's actions.
namespace Reservation

open System.Collections.Generic

/// The desk and the world around it: a stateful test's steps are what this
/// world does, so the desk needs no member for a crash.
type TradingFloor(desks: ManualClock -> ReservationDesk) =
    let clock = ManualClock()
    let desk = desks clock
    let abandoned = SortedSet<string>()
    let placed = HashSet<string>()

    member _.Desk = desk

    /// An order's status as the spec sees it: an approved order whose worker
    /// died is crashed, which the desk can't know.
    member _.Status(order: string) =
        match desk.Status order with
        | Approved when abandoned.Contains order -> "crashed"
        | status -> OrderStatus.label status

    // snippet: fsharp-trading-floor
    /// A worker places an order: the desk reserves it, or rejects it.
    member _.Reserve(order: string) =
        placed.Add order |> ignore
        desk.Reserve order

    /// The worker executes the order it placed.
    member _.Execute(order: string) =
        if placed.Contains order && not (abandoned.Contains order) then
            desk.Execute order

    /// The worker holding an approved order dies: nothing calls the desk
    /// for that order again.
    member _.Crash(order: string) =
        if desk.Status order = Approved then
            abandoned.Add order |> ignore

    /// Time passes until a dead worker's lease has run out.
    member _.Expire(order: string) =
        if abandoned.Contains order && desk.Status order = Approved then
            clock.Advance ReservationDesk.Lease

    /// Whether time can pass: only while no live worker holds a lease.
    /// A live worker executes in time, as the spec assumes, and one clock
    /// moving on would expire its lease too.
    member floor.NoLiveLease() =
        placed |> Seq.forall (fun order -> floor.Status order <> "approved")

    // end snippet

    override _.ToString() =
        if abandoned.Count = 0 then
            string desk
        else
            $"""{desk}, abandoned [{String.concat ", " abandoned}]"""

// snippet: fsharp-spec-actions
/// Spec Reserve's actions, as the test takes them: each case is one,
/// named for it, on an order.
type Reserving =
    | Reserve of order: string
    | Execute of order: string
    | Crash of order: string
    | Expire of order: string
// end snippet
