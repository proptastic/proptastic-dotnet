// Classify and require in F#: how often each kind of basket came up, a share asked for that a run
// falls short of, one it can't tell either way, and the one basket an example checks every run.
module Concepts.ClassifyTests

open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

let quantities = integers () |> Domain.atLeast 1 |> Domain.atMost 10_000

// snippet: fsharp-see-the-draws
[<Fact>]
let ``quantities reach both ends`` () =
    forAll quantities
    |> check (fun quantity ->
        classify (quantity = 1) "the least"
        classify (quantity = 10_000) "the most"
        classify (quantity > 1 && quantity < 10_000) "between")
// end snippet

let prices = integers () |> Domain.atLeast 1 |> Domain.atMost 99

// snippet: fsharp-require-full-baskets
[<Fact; FailsOnPurpose("classify")>]
let ``full baskets come up`` () =
    forAll (lists prices)
    |> check (fun basket ->
        require 20.0 (List.length basket >= 20) "twenty items or more"
        Assert.True(List.sum basket >= List.length basket))
// end snippet

// snippet: fsharp-require-eighteen
[<Fact>]
let ``baskets of eighteen come up`` () =
    forAll (lists prices)
    |> check (fun basket ->
        require 10.0 (List.length basket >= 18) "eighteen items or more"
        Assert.True(List.sum basket >= List.length basket))
// end snippet

// snippet: fsharp-require-longer-baskets
[<Fact>]
let ``full baskets come up when baskets are longer`` () =
    forAll (lists prices |> Domain.averageSize 20.0)
    |> check (fun basket ->
        require 10.0 (List.length basket >= 20) "twenty items or more"
        Assert.True(List.sum basket >= List.length basket))
// end snippet

// snippet: fsharp-require-an-example
[<Fact>]
let ``a full basket is checked every run`` () =
    forAll (lists prices)
    |> example (List.replicate 20 99)
    |> check (fun basket -> Assert.True(List.sum basket >= List.length basket))
// end snippet
