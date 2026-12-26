// Spec Reserve's design in F#: a desk that reserves capacity before it executes, with leases; a
// clock the tests move on; and a check-then-execute desk, with the race the design keeps out.
namespace Reservation

open System
open System.Collections.Generic

/// An order's state, as the spec names it: label is the spec's string.
type OrderStatus =
    | New
    | Approved
    | Rejected
    | Done
    | Expired

module OrderStatus =
    /// The spec's string for the status: "approved".
    let label (status: OrderStatus) = (string status).ToLowerInvariant()

/// A clock that stands still until a test moves it on: time passing is a step
/// the test takes.
type ManualClock() =
    inherit TimeProvider()
    let mutable now = DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero)
    override _.GetUtcNow() = now
    member _.Advance(time: TimeSpan) = now <- now + time

/// A trading desk that reserves capacity before it executes: Reserve.tla's design, with leases.
/// Deciding and reserving is one step, so two orders can't both pass the check on the same
/// position. A reservation is a lease: a worker that dies before executing never comes back, and
/// when its lease runs out, by the desk's clock, the capacity returns. A lease outlasts the
/// slowest fill, and a desk reopened after a release takes no order for its first lease. The
/// tests plant bugs in subclasses.
type ReservationDesk
    (
        start: int64,
        quantity: int64,
        limit: int64,
        clock: TimeProvider,
        opens: DateTimeOffset
    ) =
    let gate = obj ()
    let statuses = Dictionary<string, OrderStatus>()
    let seen = ResizeArray<string>()
    let leases = Dictionary<string, DateTimeOffset>()
    let mutable position = start

    let ranOut order =
        match leases.TryGetValue order with
        | true, ends -> clock.GetUtcNow() >= ends
        | false, _ -> false

    let status order =
        match statuses.TryGetValue order with
        | true, Approved when ranOut order -> Expired
        | true, status -> status
        | false, _ -> New

    let set order status =
        if not (statuses.ContainsKey order) then
            seen.Add order

        statuses[order] <- status

    let reserved () =
        quantity
        * int64 (leases.Keys |> Seq.filter (ranOut >> not) |> Seq.length)

    /// How long a reservation holds its capacity unless it's executed: past
    /// the slowest fill.
    static member Lease = TimeSpan.FromSeconds 60.0

    /// The longest the market has taken to fill an order once it's sent.
    static member SlowestFill = TimeSpan.FromSeconds 45.0

    /// A desk whose leases run out by clock: a test's, which it moves on.
    new(start, quantity, limit, clock: TimeProvider) =
        ReservationDesk(start, quantity, limit, clock, clock.GetUtcNow())

    /// A desk on the system's clock.
    new(start, quantity, limit) =
        ReservationDesk(start, quantity, limit, TimeProvider.System)

    // snippet: fsharp-desk-reopened
    /// A desk opened again after a release, from the position the market
    /// has filled. What the desk before it reserved went with it, and those
    /// orders may still fill, so it takes no order until a lease has passed:
    /// by then each has filled, and been counted, or run out.
    static member Reopened(position, quantity, limit, clock: TimeProvider) =
        let opens = clock.GetUtcNow() + ReservationDesk.Lease
        ReservationDesk(position, quantity, limit, clock, opens)
    // end snippet

    // snippet: fsharp-desk
    /// Whether an order of amount fits beside held, within the limit.
    abstract CanExecute: held: int64 * amount: int64 -> bool
    default _.CanExecute(held, amount) = held + amount <= limit

    /// What an order is checked beside: the position and every reservation.
    abstract Held: unit -> int64
    default _.Held() = position + reserved ()

    /// Decides a new order and, if it fits, reserves its quantity for one
    /// lease: one step, so no order slips by. A desk just reopened takes
    /// none, and a lease that doesn't outlast the slowest fill is refused.
    member desk.Reserve(order: string) =
        lock gate (fun () ->
            let lease = desk.LeaseLength()

            if lease <= ReservationDesk.SlowestFill then
                let refusal = $"a lease of {lease} doesn't outlast"

                invalidOp
                    $"{refusal} the slowest fill, {ReservationDesk.SlowestFill}"

            if status order = New then
                let now = clock.GetUtcNow()

                let fits =
                    now >= opens && desk.CanExecute(desk.Held(), quantity)

                if fits then
                    leases[order] <- now + lease

                set order (if fits then Approved else Rejected))

    /// An order filled: its quantity becomes position, unless the desk
    /// rejected it or has counted it. That's so whichever desk approved it,
    /// this one or the one before a release, and however late the fill.
    member _.Execute(order: string) =
        lock gate (fun () ->
            match status order with
            | Rejected
            | Done -> ()
            | _ ->
                position <- position + quantity
                leases.Remove order |> ignore
                set order Done)

    /// What's reserved: the quantity of every lease still running.
    member _.Reserved() = lock gate reserved

    /// An approved order whose lease ran out is expired: its room is free.
    member _.Status(order: string) = lock gate (fun () -> status order)
    // end snippet

    /// What the desk has executed.
    member _.Position = lock gate (fun () -> position)

    /// The limit, for a subclass that plants a bug in the check.
    member _.Limit = limit

    /// How long a reservation holds, for a subclass that plants a short one.
    abstract LeaseLength: unit -> TimeSpan
    default _.LeaseLength() = ReservationDesk.Lease

    /// position 80, reserved 15, {A=Approved}.
    override _.ToString() =
        lock gate (fun () ->
            let shown =
                seen |> Seq.map (fun order -> $"{order}={status order}")

            $"""position {position}, reserved {reserved ()}, {{{String.concat ", " shown}}}""")

// snippet: fsharp-race-desk
/// Check then execute: the check forgets what's reserved, so two orders
/// can pass it at once.
type RaceDesk(start, quantity, limit, clock: TimeProvider) =
    inherit ReservationDesk(start, quantity, limit, clock)
    override desk.Held() = desk.Position
// end snippet
