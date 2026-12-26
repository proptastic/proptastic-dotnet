// What the spec leaves out, in F#: the desk through a day of releases and slow fills, which the
// spec, with one desk that fills at once, never takes.
module Reservation.DeskThroughTheDayTests

open System
open Proptastic
open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

// snippet: fsharp-trading-day-steps
let orders = elements [ "A"; "B"; "C" ]

/// The day's steps, on a desk a release opens as reopens does.
let theDay (reopens: Reopens) =
    steps (fun () -> TradingDay reopens)
    |> Steps.step "reserve" orders (fun day order -> day.Reserve order)
    |> Steps.step "fill" orders (fun day order -> day.Fill order)
    |> Steps.step "fill slowly" orders (fun day order -> day.FillSlowly order)
    |> Steps.step "a lease passes" () (fun day -> day.ALeasePasses())
    |> Steps.step "restart" () (fun day -> day.Restart())
    |> Steps.invariant "counts every fill" (fun day -> day.CountsEveryFill())
    |> Steps.invariant "within the limit" (fun day -> day.WithinTheLimit())

[<Fact>]
let ``the desk keeps the limit through the day`` () =
    forAll (theDay ReservationDesk.Reopened) |> seed 0x5eedUL |> check ()
// end snippet

/// A desk restarted as new: what the one before reserved is forgotten.
let asNew (position, quantity, limit, clock: TimeProvider) =
    ReservationDesk(position, quantity, limit, clock)

[<Fact>]
let ``a desk restarted as new passes the limit`` () =
    let failure =
        Assert.Throws<PropertyFailedException>(fun () ->
            forAll (theDay asNew) |> seed 0x5eedUL |> check ())

    Assert.StartsWith("invariant \"within the limit\" broke", failure.Message)

/// The desk's old lease, 30 seconds, which a fill of 45 outlasts.
type ShortLeaseDesk(start, clock: TimeProvider) =
    inherit ReservationDesk(start, 15L, 100L, clock)
    override _.LeaseLength() = TimeSpan.FromSeconds 30.0

[<Fact>]
let ``a lease the slowest fill outlasts is refused`` () =
    let desk = ShortLeaseDesk(80L, ManualClock())

    let refused =
        Assert.Throws<InvalidOperationException>(fun () -> desk.Reserve "A")

    Assert.Equal(
        "a lease of 00:00:30 doesn't outlast the slowest fill, 00:00:45",
        refused.Message
    )

[<Fact>]
let ``a reopened desk waits a lease and counts fills it didn't approve`` () =
    let clock = ManualClock()
    let desk = ReservationDesk.Reopened(70L, 15L, 100L, clock)
    desk.Reserve "A"
    Assert.Equal(Rejected, desk.Status "A")
    desk.Execute "B"
    Assert.Equal(85L, desk.Position)
    clock.Advance ReservationDesk.Lease
    desk.Reserve "C"
    Assert.Equal(Approved, desk.Status "C")

[<FailsOnPurpose("trading-day")>]
// snippet: fsharp-trading-day-restarted
[<Fact>]
let ``a desk restarted as new doesn't`` () =
    let restartedAsNew (position, quantity, limit, clock: TimeProvider) =
        ReservationDesk(position, quantity, limit, clock)

    forAll (theDay restartedAsNew) |> seed 0x5eedUL |> check ()
// end snippet
