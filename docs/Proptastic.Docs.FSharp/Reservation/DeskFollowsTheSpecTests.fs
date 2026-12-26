// The desk's steps following spec Reserve in F#, as TLC checked it: the desk the design chose
// follows it, and a check-then-execute desk doesn't.
module Reservation.DeskFollowsTheSpecTests

open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

// snippet: fsharp-spec-trading
let orders = [ "A"; "B"; "C" ]

/// Each order's status, as the spec spells it: A :> "crashed".
let statuses (floor: TradingFloor) =
    orders |> List.map (fun order -> order, floor.Status order) |> Map.ofList

/// Spec Reserve, as TLC checked it with three orders: the floor's state
/// named as the spec names it.
let reserveSpec =
    spec
        "Reserve"
        (fun (floor: TradingFloor) ->
            {|
                position = floor.Desk.Position
                reserved = floor.Desk.Reserved()
                status = statuses floor
            |})
        (fun _ -> true)

/// What the world does to a desk: the spec's actions, on any order.
let theDesk (desks: ManualClock -> ReservationDesk) =
    let order = elements orders

    let actions =
        oneOf
            [
                order |> Domain.map Reserve
                order |> Domain.map Execute
                order |> Domain.map Crash
                order |> Domain.map Expire
            ]

    steps (fun () -> TradingFloor desks)
    |> Steps.each actions (fun floor action ->
        match action with
        | Reserve order -> floor.Reserve order
        | Execute order -> floor.Execute order
        | Crash order -> floor.Crash order
        | Expire order -> floor.Expire order)
    |> Steps.onlyWhen (fun floor action ->
        match action with
        | Expire _ -> floor.NoLiveLease()
        | _ -> true)
// end snippet

// snippet: fsharp-spec-follows
[<Fact>]
let ``the desk follows the spec`` () =
    theDesk (fun clock -> ReservationDesk(80L, 15L, 100L, clock))
    |> forAll
    |> seed 0x5eedUL
    |> follows reserveSpec
// end snippet

/// With room for two approved orders, time passing for a dead worker's lease
/// would expire a live one's too, a step the spec's Expire(o) doesn't allow.
/// So time passes only once no live worker holds a lease.
[<Fact>]
let ``time passes only once no live worker holds a lease`` () =
    let floor =
        TradingFloor(fun clock -> ReservationDesk(0L, 15L, 1_000L, clock))

    floor.Reserve "A"
    floor.Reserve "B"
    floor.Crash "A"
    Assert.False(floor.NoLiveLease())
    floor.Execute "B"
    Assert.True(floor.NoLiveLease())
    floor.Expire "A"
    Assert.Equal("expired", (statuses floor)["A"])
    Assert.Equal("done", (statuses floor)["B"])

[<FailsOnPurpose("reserve")>]
// snippet: fsharp-spec-race
[<Fact>]
let ``a check-then-execute desk doesn't`` () =
    theDesk (fun clock -> RaceDesk(80L, 15L, 100L, clock))
    |> forAll
    |> follows reserveSpec
// end snippet

// snippet: fsharp-keep-the-fix
[<Fact>]
let ``the fix keeps the race out`` () =
    theDesk (fun clock -> ReservationDesk(80L, 15L, 100L, clock))
    |> forAll
    |> example [ Reserve "A"; Reserve "B" ] // the race
    |> seed 0x5eedUL
    |> follows reserveSpec
// end snippet
