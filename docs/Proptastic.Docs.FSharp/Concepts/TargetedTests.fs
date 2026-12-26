// Targeted tries in F#: a score each try gives, which the run climbs toward the baskets that cost
// the most, where the one bug is.
module Concepts.TargetedTests

open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

let total (basket: int list) = basket |> List.sumBy int64

/// Free delivery is a promise for baskets under 15,000 cents, said to hold for every basket.
let deliveredFree basket = total basket < 15_000L

// snippet: fsharp-target-totals
[<Fact; FailsOnPurpose("targeted")>]
let ``delivery is free for every basket`` () =
    forAll (lists (integers () |> Domain.atLeast 0 |> Domain.atMost 1_000))
    |> check (fun basket ->
        target (float (total basket)) "total"
        classify (total basket >= 10_000L) "10,000 cents or more"
        Assert.True(deliveredFree basket))
// end snippet
