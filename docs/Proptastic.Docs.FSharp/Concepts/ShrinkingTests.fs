// The shrinking page in F#: a basket whose failure shrinks to its boundary, a name that shrinks to
// plain letters, and a cache kept between tries, whose failure doesn't come back.
module Concepts.ShrinkingTests

open System.Collections.Generic
open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

[<FailsOnPurpose("shrinking")>]
// snippet: fsharp-a-small-basket
[<Fact>]
let ``a small basket costs under a hundred`` () =
    let baskets =
        lists (integers () |> Domain.atLeast 0 |> Domain.atMost 1_000)
        |> Domain.ofSize (AtMost 5)

    forAll baskets
    |> check (fun prices -> Assert.InRange(List.sum prices, 0, 99))
// end snippet

[<FailsOnPurpose("shrinking")>]
// snippet: fsharp-a-short-name
[<Fact>]
let ``a name fits the field`` () =
    forAll (strings ()) |> check (fun name -> Assert.InRange(name.Length, 0, 5))
// end snippet

let listPrice sku = sku + 100

/// A cache that answers 0 the first time it's asked for a price.
type PriceCache() =
    let asked = HashSet<int>()

    member _.Price sku =
        if asked.Add sku then 0 else listPrice sku

[<FailsOnPurpose("shrinking")>]
// snippet: fsharp-a-cache-property
[<Fact>]
let ``the cache answers the list price`` () =
    let cache = PriceCache() // one cache for every try, kept between them

    forAll (integers () |> Domain.atLeast 1 |> Domain.atMost 1_000)
    |> check (fun sku -> Assert.Equal(listPrice sku, cache.Price sku))
// end snippet
