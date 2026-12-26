// "From code to design" in F#: the inherited desk follows the spec backed out of it, and doesn't
// follow the design meant for it.
module Inherited.InheritedDeskTests

open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

let orders = [ "A"; "B"; "C" ]

/// Each order's status, as the spec spells it: A :> "approved".
let statuses (desk: TradingDesk) =
    orders
    |> List.map (fun order -> order, DeskStatus.label (desk.Status order))
    |> Map.ofList

// snippet: fsharp-inherited-follows
/// The spec backed out of the desk: what the code does, not what it should.
let checkThenExecute =
    spec
        "CheckThenExecute"
        (fun (desk: TradingDesk) ->
            {|
                position = desk.Position
                status = statuses desk
            |})
        (fun _ -> true)

/// The desk's steps, named as the spec names them, on any of three orders.
let theInheritedDesk =
    steps (fun () -> TradingDesk(80L, 15L, 100L))
    |> Steps.step "check" (elements orders) (fun desk order -> desk.Check order)
    |> Steps.step "execute" (elements orders) (fun desk order ->
        desk.Execute order)
// end snippet

// snippet: fsharp-inherited-follows-test
[<Fact>]
let ``the desk follows the spec backed out of it`` () =
    forAll theInheritedDesk |> follows checkThenExecute
// end snippet

// snippet: fsharp-inherited-reserve
/// What spec Reserve calls reserved: 15 for each approved order not yet
/// executed. The inherited desk keeps no such number, but it holds the
/// capacity all the same.
let reserved (desk: TradingDesk) =
    15L
    * int64
        (orders |> List.filter (fun order -> desk.Status order = Approved))
            .Length

/// Spec Reserve, the intended design, with the inherited desk's state.
let reserveSpec =
    spec
        "Reserve"
        (fun (desk: TradingDesk) ->
            {|
                position = desk.Position
                reserved = reserved desk
                status = statuses desk
            |})
        (fun _ -> true)

/// The inherited desk's check is where the design reserves.
let asTheDesignNamesIt =
    steps (fun () -> TradingDesk(80L, 15L, 100L))
    |> Steps.step "reserve" (elements orders) (fun desk order ->
        desk.Check order)
    |> Steps.step "execute" (elements orders) (fun desk order ->
        desk.Execute order)
// end snippet

[<FailsOnPurpose("inherited")>]
// snippet: fsharp-inherited-reserve-test
[<Fact>]
let ``the inherited desk doesn't follow the design`` () =
    forAll asTheDesignNamesIt |> follows reserveSpec
// end snippet
