// Reading a failure in F#: two draws named by the check's parameters, a check that returns
// a bool, a pinned example that fails, and a basket that's a class, not a record, so its pin is
// the seed, as the page on reading a failure shows.
module Reading.ReadingTests

open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

/// The first count items, with a bug: one too many where there are more.
let firstOf count (xs: int list) = List.truncate (count + 1) xs

[<FailsOnPurpose("reading")>]
// snippet: fsharp-reading-two-draws
[<Fact>]
let ``first takes at most the count`` () =
    forAll (lists (integers ()), integers () |> Domain.atLeast 0)
    |> check (fun xs count ->
        Assert.True(List.length (firstOf count xs) <= count))
// end snippet

[<FailsOnPurpose("reading")>]
// snippet: fsharp-reading-bool
[<Fact>]
let ``reversing twice is the list`` () =
    // a bug: it reverses once
    forAll (lists (integers ())) |> check (fun xs -> List.rev xs = xs)
// end snippet

// snippet: fsharp-a-basket-class
/// A class, not a record: no F# source writes one.
type Basket(prices: int list) =
    member _.Total = List.sum prices

    override _.ToString() =
        prices |> List.map string |> String.concat ", " |> sprintf "Basket [%s]"
// end snippet

[<FailsOnPurpose("reading")>]
// snippet: fsharp-a-basket-with-no-source
[<Fact>]
let ``a basket costs under a thousand`` () =
    let baskets =
        lists (integers () |> Domain.atLeast 1 |> Domain.atMost 500)
        |> Domain.map Basket

    forAll baskets |> check (fun basket -> Assert.InRange(basket.Total, 0, 999))
// end snippet

/// Sorts through a set, which keeps a repeated number once.
let sortBySet (xs: int list) = xs |> Set.ofList |> Set.toList

[<FailsOnPurpose("reading")>]
// snippet: fsharp-a-pin-that-fails
[<Fact>]
let ``sort by set keeps size`` () =
    forAll (lists (integers ()))
    |> example [ 0; 0 ]
    |> check (fun xs ->
        Assert.Equal(List.length xs, List.length (sortBySet xs)))
// end snippet
