// The failure output page's layouts in F#: a test shown by a display name, an order whose pin
// breaks across lines, and a name whose direction character is escaped.
[<Proptastic.Docs.Support.FailsOnPurpose("layout")>]
module Concepts.LayoutTests

open System
open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

let rightToLeft = "\u202e"

// snippet: fsharp-a-test-shown-by-name
[<Fact(DisplayName = "sorting keeps every element")>]
let ``keeps size named`` () =
    forAll (lists (integers ()))
    |> check (fun xs -> Assert.Equal(List.length xs, Set.count (set xs)))
// end snippet

// snippet: fsharp-a-long-order
let bigPrices = integers () |> Domain.atLeast 50_000 |> Domain.atMost 999_999

[<Fact>]
let ``a long order stays under a million`` () =
    forAll (lists bigPrices |> Domain.ofSize (AtLeast 10))
    |> check (fun prices -> Assert.InRange(List.sum prices, 0, 999_999))
// end snippet

// snippet: fsharp-a-name-shown-safely
[<Fact>]
let ``a name has no control characters`` () =
    forAll (strings () |> Domain.from [ "ab" + rightToLeft ])
    |> check (fun name ->
        Assert.DoesNotContain(rightToLeft, name, StringComparison.Ordinal))
// end snippet
