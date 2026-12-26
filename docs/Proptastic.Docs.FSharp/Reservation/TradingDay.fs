// What the spec leaves out, in F#: a day on the floor, where releases restart the desk and the
// market takes its time. The spec gives a desk one life and fills an order the moment it's
// executed; a real day has both, and each is a way past the limit.
namespace Reservation

open System
open System.Collections.Generic
open Proptastic.FSharp

/// How a release opens the desk again, from the position the market has
/// filled: ReservationDesk.Reopened, or a new desk that starts as new.
type Reopens = int64 * int64 * int64 * TimeProvider -> ReservationDesk

/// A day whose desk opens at the start, and after each release as reopens
/// opens it.
type TradingDay(reopens: Reopens) =
    static let start, quantity, limit = 80L, 15L, 100L
    let clock = ManualClock()
    let placed = HashSet<string>()
    // the orders out at the market, the first sent first
    let sent = ResizeArray<string * DateTimeOffset>()
    let mutable desk = ReservationDesk(start, quantity, limit, clock)
    let mutable filled = 0L

    let isSent order =
        sent |> Seq.exists (fun (out, _) -> out = order)

    // snippet: fsharp-trading-day
    /// A worker places an order, once a day, and sends it to the market
    /// once the desk approves it.
    member _.Reserve(order: string) =
        if placed.Add order then
            desk.Reserve order

            if desk.Status order = Approved then
                sent.Add((order, clock.GetUtcNow()))

    /// The market fills an order it was sent, and the worker executes it.
    member _.Fill(order: string) =
        if isSent order then
            sent.RemoveAll(fun (out, _) -> out = order) |> ignore
            filled <- filled + quantity
            desk.Execute order

    /// The market takes as long as it ever has: the slowest fill, for the
    /// order sent first, as every other order still fills in time.
    member day.FillSlowly(order: string) =
        assume (sent.Count > 0 && fst sent[0] = order)
        let due = snd sent[0] + ReservationDesk.SlowestFill

        if due > clock.GetUtcNow() then
            clock.Advance(due - clock.GetUtcNow())

        day.Fill order

    /// A lease passes, while no order is out at the market.
    member _.ALeasePasses() =
        if sent.Count = 0 then
            clock.Advance ReservationDesk.Lease

    /// A release: the desk starts again from the position the market has
    /// filled, and what it held in memory is gone.
    member _.Restart() =
        desk <- reopens (start + filled, quantity, limit, clock)

    /// The market never takes the position past the limit.
    member _.WithinTheLimit() = start + filled <= limit

    /// The desk counts every fill.
    member _.CountsEveryFill() = desk.Position = start + filled
    // end snippet

    override _.ToString() =
        let out = sent |> Seq.map fst |> String.concat ", "
        $"filled {start + filled}, sent [{out}], desk {desk}"
