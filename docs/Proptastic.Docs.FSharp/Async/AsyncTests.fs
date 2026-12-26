// The async guide in F#: steps that await, one at a time, then takes on two threads at once, a
// pin and the fix; each failure and pass the guide shows, captured as the C#'s are.
namespace Async

open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

// snippet: fsharp-async-steps-state
/// A shelf, and what it should hold: each step checks one against the
/// other.
type Stocked() =
    member val Shelf = Shelf 100
    member val Expected = 100 with get, set

    /// Puts quantity on the shelf, and counts it.
    member stocked.PutAsync quantity =
        task {
            do! stocked.Shelf.PutAsync quantity
            stocked.Expected <- stocked.Expected + quantity
            Assert.Equal(stocked.Expected, stocked.Shelf.Held)
        }

    /// Takes quantity if the shelf says it can, and counts it.
    member stocked.TakeAsync quantity =
        task {
            let! took = stocked.Shelf.TakeAsync quantity

            if took then
                stocked.Expected <- stocked.Expected - quantity

            Assert.Equal(stocked.Expected, stocked.Shelf.Held)
        }
// end snippet

module Shelves =
    let amounts = integers () |> Domain.atLeast 1 |> Domain.atMost 100

    // snippet: fsharp-async-steps
    let aStockedShelf =
        steps Stocked
        |> Steps.stepAsync "put" amounts (fun stocked quantity ->
            stocked.PutAsync quantity)
        |> Steps.stepAsync "take" amounts (fun stocked quantity ->
            stocked.TakeAsync quantity)
    // end snippet

    // snippet: fsharp-async-tasks
    /// Takes from a shelf that opened opens, each recording whether it was
    /// filled.
    let takes (opened: unit -> #IStocking) =
        steps (fun () -> opened () :> IStocking)
        |> Steps.stepAsync "take" amounts (fun shelf quantity ->
            task {
                let! took = shelf.TakeAsync quantity
                Steps.record took
            })
    // end snippet

module ShelfTests =
    // snippet: fsharp-async-steps-check
    [<Fact>]
    let ``the shelf keeps count`` () =
        forAll Shelves.aStockedShelf |> check ()
    // end snippet

[<FailsOnPurpose("async-code")>]
module AsyncTests =
    // snippet: fsharp-async-tasks-check
    [<Fact>]
    let ``takes at once keep the shelf`` () =
        forAll (Shelves.takes (fun () -> Shelf 100)) |> threads 2 |> check ()
    // end snippet

    // snippet: fsharp-async-tasks-pinned
    [<Fact>]
    let ``takes at once keep the shelf, pinned`` () =
        forAll (Shelves.takes (fun () -> Shelf 100))
        |> threads 2
        |> example
            [
                Steps.thread [ Step("take", 60) ]
                Steps.thread [ Step("take", 60) ]
            ]
        |> tries 0
        |> check ()
    // end snippet

module FixedShelfTests =
    // snippet: fsharp-async-tasks-fixed
    [<Fact>]
    let ``the fix keeps the shelf`` () =
        forAll (Shelves.takes (fun () -> FixedShelf 100))
        |> threads 2
        |> example
            [
                Steps.thread [ Step("take", 60) ]
                Steps.thread [ Step("take", 60) ]
            ]
        |> check ()
    // end snippet
