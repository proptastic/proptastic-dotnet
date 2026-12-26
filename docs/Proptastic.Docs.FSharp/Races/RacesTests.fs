// Races in plain code in F#: the counter's lost update and the transfers' deadlock, found by steps
// on threads that switch inside code written without proptastic in it.
module Races.RacesTests

open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

[<FailsOnPurpose("races")>]
[<Fact>]
let ``a lost update is found`` () =
    // snippet: fsharp-plain-counter-property
    let increments =
        steps Counter
        |> Steps.step "increment" () (fun counter -> counter.Increment())

    forAll increments |> threads 2 |> check ()
// end snippet

[<FailsOnPurpose("races")>]
[<Fact>]
let ``a deadlock through locks names the fields`` () =
    // snippet: fsharp-plain-transfers-property
    let moves =
        steps Transfers
        |> Steps.step "move" (booleans ()) (fun transfers fromLondon ->
            transfers.Move fromLondon)

    forAll moves |> threads 2 |> check ()
// end snippet
