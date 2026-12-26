// Every value in F#: a small domain run once each, a fee waived where it shouldn't be, the hint a
// pass gives where every value would fit, and draws too many to run them all.
module Concepts.EveryValueTests

open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

type Side =
    | Buy
    | Sell

/// The fee in cents: 1 per lot, waived for an urgent buy of up to 2 lots.
let fee side lots urgent =
    if side = Buy && urgent && lots < 2 then 0 else lots

// snippet: fsharp-exhaustively-fee
[<Fact>]
let ``a fee is never more than a lot each`` () =
    let oneToTen = integers () |> Domain.atLeast 1 |> Domain.atMost 10

    forAll (any<Side>(), oneToTen, booleans ())
    |> exhaustively
    |> check (fun side lots rush -> Assert.True(fee side lots rush <= lots))
// end snippet

// snippet: fsharp-exhaustively-waived
[<Fact; FailsOnPurpose("every-value")>]
let ``an urgent buy of up to two lots is free`` () =
    forAll (integers () |> Domain.atLeast 1 |> Domain.atMost 10)
    |> exhaustively
    |> check (fun lots -> Assert.True(lots > 2 || fee Buy lots true = 0))
// end snippet

// snippet: fsharp-exhaustively-hint
[<Fact>]
let ``a fee is never more than a lot`` () =
    forAll (integers () |> Domain.atLeast 1 |> Domain.atMost 10, booleans ())
    |> check (fun lots rush -> Assert.True(fee Sell lots rush <= lots))
// end snippet

// snippet: fsharp-exhaustively-too-many
[<Fact; FailsOnPurpose("every-value")>]
let ``a fee is never more than a lot for any count`` () =
    forAll (integers () |> Domain.atLeast 1, booleans ())
    |> exhaustively
    |> check (fun lots rush -> Assert.True(fee Sell lots rush <= lots))
// end snippet
