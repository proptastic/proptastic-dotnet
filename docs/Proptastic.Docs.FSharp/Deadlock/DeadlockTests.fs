// The deadlock guide in F#: the desk's own tests, then its moves on two threads, the fix, and the
// trace TLC found pinned.
module Deadlock.DeadlockTests

open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

// snippet: fsharp-deadlock-tests
[<Fact>]
let ``a move takes from one book and gives to the other`` () =
    let london = Book("London", 80L, 100L)
    let newYork = Book("NewYork", 80L, 100L)
    TransferDesk.move london newYork 15L
    Assert.Equal(65L, london.Position)
    Assert.Equal(95L, newYork.Position)

[<Fact>]
let ``a move that would pass the limit does nothing`` () =
    let london = Book("London", 80L, 100L)
    let newYork = Book("NewYork", 90L, 100L)
    TransferDesk.move london newYork 15L
    Assert.Equal(80L, london.Position)
    Assert.Equal(90L, newYork.Position)

[<Fact>]
let ``moves go both ways`` () =
    let london = Book("London", 80L, 100L)
    let newYork = Book("NewYork", 80L, 100L)
    TransferDesk.move london newYork 15L
    TransferDesk.move newYork london 15L
    Assert.Equal(80L, london.Position)
    Assert.Equal(80L, newYork.Position)
// end snippet

// snippet: fsharp-deadlock-steps
let bookNames = elements [ "London"; "NewYork" ]

let quantities = integersOf<int64>() |> Domain.atLeast 1L |> Domain.atMost 20L

/// Moves between the two books, on whichever desk is given.
let movesOn (desk: Transfers) =
    let moves =
        domain {
            let! from = bookNames
            and! into = bookNames
            and! quantity = quantities
            return Move(from, into, quantity)
        }

    steps (fun () -> Books desk)
    |> Steps.each moves (fun books (Move(from, into, quantity)) ->
        books.Move(from, into, quantity))
    |> Steps.invariant "no book passes its limit" (fun books ->
        books.WithinLimits())
// end snippet

[<FailsOnPurpose("deadlock")>]
// snippet: fsharp-deadlock-threads
[<Fact>]
let ``the inherited desk never deadlocks`` () =
    forAll (movesOn TransferDesk.move) |> threads 2 |> check ()
// end snippet

// snippet: fsharp-deadlock-fixed
[<Fact>]
let ``the fix never deadlocks`` () =
    forAll (movesOn OrderedTransferDesk.move) |> threads 2 |> check ()
// end snippet

// snippet: fsharp-deadlock-pinned
[<Fact>]
let ``the trace TLC found stays fixed`` () =
    forAll (movesOn OrderedTransferDesk.move)
    |> threads 2
    |> example
        [ // the trace TLC found
            Steps.thread [ Move("London", "NewYork", 15L) ]
            Steps.thread [ Move("NewYork", "London", 15L) ]
        ]
    |> check ()
// end snippet
