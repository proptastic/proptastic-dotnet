// Every state in F#: a stateful test of a small model visits each state once in place of random
// runs, two traffic lights at a crossing, one that turns green too soon, and a state that leaves
// the other light out.
module Concepts.EveryStateTests

open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

// snippet: fsharp-every-state-crossing
type Light =
    | Red
    | Green
    | Amber

/// What a light steps to: green has to wait for the other's red.
let next light other =
    match light with
    | Red -> if other = Red then Green else Red
    | Green -> Amber
    | Amber -> Red

/// Two lights at a crossing, each stepping red, green, amber, as `change` says.
type Crossing(change: Light -> Light -> Light) =
    member val North = Red with get, set
    member val East = Red with get, set

    member this.ChangeNorth() =
        this.North <- change this.North this.East

    member this.ChangeEast() =
        this.East <- change this.East this.North

    member this.OneIsRed = this.North = Red || this.East = Red
// end snippet

/// The same, but green as soon as the other isn't.
let hasty light other =
    if light = Red && other <> Green then
        Green
    else
        next light other

/// The crossing's steps, its lights changing as `change` says.
let crossing change =
    steps (fun () -> Crossing change)
    |> Steps.step "north" () (fun crossing -> crossing.ChangeNorth())
    |> Steps.step "east" () (fun crossing -> crossing.ChangeEast())
    |> Steps.invariant "one light is red" (fun crossing -> crossing.OneIsRed)

// snippet: fsharp-every-state-passes
[<Fact>]
let ``one light is always red`` () =
    crossing next
    |> forAll
    |> inEveryState (fun crossing -> crossing.North, crossing.East)
    |> check ()
// end snippet

// snippet: fsharp-every-state-hasty
[<Fact; FailsOnPurpose("every-state")>]
let ``one hasty light is always red`` () =
    crossing hasty
    |> forAll
    |> inEveryState (fun crossing -> crossing.North, crossing.East)
    |> check ()
// end snippet

// snippet: fsharp-every-state-left-out
[<Fact; FailsOnPurpose("every-state")>]
let ``one light is always red by the north alone`` () =
    crossing next
    |> forAll
    |> inEveryState (fun crossing -> crossing.North)
    |> check ()
// end snippet
