// The pattern pages' properties in F#, each failing on the bug its page finds.
[<Proptastic.Docs.Support.FailsOnPurpose("patterns")>]
module Patterns.PatternsTests

open System
open Billing
open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

// snippet: fsharp-commutativity
let baskets =
    maps
        (elements [ "apple"; "pear" ])
        (integers () |> Domain.atLeast 1 |> Domain.atMost 9)

[<Fact>]
let ``combining baskets in either order agrees`` () =
    forAll (baskets, baskets)
    |> check (fun mine yours ->
        let oneWay = Baskets.combine mine yours
        let otherWay = Baskets.combine yours mine
        Assert.Equal<Basket>(oneWay, otherWay))
// end snippet

// snippet: fsharp-conservation
[<Fact>]
let ``splitting a bill keeps every cent`` () =
    let totals =
        integersOf<int64>() |> Domain.atLeast 0L |> Domain.atMost 100_000L

    forAll (totals, integers () |> Domain.atLeast 1 |> Domain.atMost 12)
    |> check (fun totalInCents people ->
        let shares = Bill.split totalInCents people
        let paid = List.sum shares

        Assert.Equal(totalInCents, paid))
// end snippet

// snippet: fsharp-names
/// Names as people type them: words, with any number of spaces around them.
let names =
    lists (elements [ "Ada"; " "; "Lovelace" ])
    |> Domain.ofSize (AtMost 12)
    |> Domain.map (String.concat "")
// end snippet

// snippet: fsharp-idempotence
[<Fact>]
let ``tidying twice is tidying once`` () =
    forAll names
    |> check (fun name ->
        let once = Names.tidy name
        let twice = Names.tidy once

        Assert.Equal(once, twice))
// end snippet

// snippet: fsharp-changes
let songs = elements [ "Blackbird"; "Yesterday" ]

let changes =
    oneOf [ songs |> Domain.map AddSong; songs |> Domain.map RemoveSong ]
// end snippet

// snippet: fsharp-invariant
[<Fact>]
let ``a playlist never holds more than five songs`` () =
    forAll (lists changes |> Domain.ofSize (AtMost 20))
    |> check (fun changes ->
        // the playlist after each change, in turn
        for playlist in List.scan PlaylistChange.apply [] changes do
            let count = List.length playlist
            Assert.True(count <= 5, $"the playlist holds {count}"))
// end snippet

// snippet: fsharp-order-laws
[<Fact>]
let ``by priority is an order`` () =
    forAll (integers ()) |> checkOrderingBy Tasks.byPriority
// end snippet

// snippet: fsharp-equality-laws
[<Fact>]
let ``identifiers are equal as they hash`` () =
    let identifiers =
        strings ()
        |> Domain.from [ Alphabets.letters; Alphabets.digits; "_-" ]
        |> Domain.map (fun text -> { Text = text })

    forAll identifiers |> checkEquals
// end snippet

// snippet: fsharp-metamorphic
[<Fact>]
let ``a heavier parcel never costs less`` () =
    let weights = integers () |> Domain.atLeast 1 |> Domain.atMost 10_000

    forAll (weights, weights)
    |> check (fun weightInGrams extraGrams ->
        let lighter = Shipping.costInCents weightInGrams
        let heavier = Shipping.costInCents (weightInGrams + extraGrams)

        let message = $"the heavier parcel costs {heavier}"
        Assert.True(heavier >= lighter, message))
// end snippet

// snippet: fsharp-reference
let digits = integers () |> Domain.atLeast 0 |> Domain.atMost 9

let sortedLists = lists digits |> Domain.map List.sort

[<Fact>]
let ``binary search agrees with a scan`` () =
    forAll (sortedLists, digits)
    |> check (fun sorted target ->
        let expected = List.contains target sorted

        Assert.Equal(expected, Search.contains sorted target))
// end snippet

// snippet: fsharp-round-trip
[<Fact>]
let ``parsing undoes formatting`` () =
    forAll (integers () |> Domain.atLeast 0 |> Domain.atMost 1_000_000)
    |> check (fun cents ->
        Assert.Equal(cents, Money.parse (Money.format cents)))
// end snippet

// snippet: fsharp-time-round-trip
[<Fact>]
let ``a time reads back as it was written`` () =
    forAll (times () |> Domain.every (TimeSpan.FromMinutes 1.0))
    |> check (fun time ->
        let read = Stamps.readTime (Stamps.writeTime time)
        Assert.Equal(time.ToTimeSpan(), read.ToTimeSpan()))
// end snippet

// snippet: fsharp-date-round-trip
[<Fact>]
let ``a date reads back as it was written`` () =
    forAll (dates ())
    |> check (fun date ->
        let text = Stamps.writeDate date
        Assert.Equal(date, Stamps.readDate text))
// end snippet
