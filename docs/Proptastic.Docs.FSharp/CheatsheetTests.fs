// The cheatsheet's code in F#: a property, the common domains, what a check can say and a
// stateful test, each as short as a printed page allows.
module Cheatsheet.CheatsheetTests

open System
open Proptastic
open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

type Trade = { Symbol: string; Quantity: int64 }

/// The numbers, smallest first.
let sort (numbers: int list) = List.sort numbers

/// Sorts through a set, which keeps a repeated number once.
let bySet (numbers: int list) = numbers |> Set.ofList |> Set.toList

// snippet: fsharp-cheatsheet-property
[<Fact>]
let ``sort keeps size`` () =
    forAll (lists (integers ())) // which inputs
    |> check (fun xs -> List.length (sort xs) = List.length xs)
// end snippet

[<Fact>]
let ``sort keeps size, tuned`` () =
    // snippet: fsharp-cheatsheet-chain
    forAll (lists (integers ()))
    |> example [ 0; 0 ] // runs first, every run
    |> tries 1_000 // random tries after the examples
    |> seed 0x5eedUL // the same tries every run
    |> check (fun xs -> Assert.Equal(List.length xs, List.length (sort xs)))
// end snippet

[<Fact>]
let ``two draws`` () =
    // snippet: fsharp-cheatsheet-two-draws
    forAll (integers (), integers ()) // two draws, or more
    |> example (0, 1) // a value for each
    |> check (fun one two -> one + two = two + one)
// end snippet

// Over rule 16's 25 lines when the limit came: recorded, to split.
// fsharplint:disable-next-line MaxLinesInFunction
[<Fact>]
let ``the domains`` () =
    // snippet: fsharp-cheatsheet-domains
    let counts =
        integersOf<int64>() |> Domain.atLeast 1L |> Domain.atMost 1_000L

    let prices = doubles () |> Domain.finite |> Domain.atLeast 0.0

    let codes =
        strings () |> Domain.ofLength 3 |> Domain.from [ Alphabets.uppercase ]

    let sides = elements [ "buy"; "sell" ]
    let baskets = lists counts |> Domain.ofSize (AtLeast 1)
    let tags = sets codes
    let stock = maps codes counts
    let notes = optionals (strings ())
    let nonZero = integers () |> Domain.excluding [ 0 ]
    let evens = integers () |> Domain.map (fun half -> half * 2)
    let small = integers () |> Domain.filter (fun number -> number < 100)
    let mixed = oneOf [ weighted 3 evens; nonZero ]

    let trades =
        domain {
            let! code = codes
            and! count = counts
            return { Symbol = code; Quantity = count }
        }

    let typed =
        any<Trade>() |> Domain.withMember <@ fun t -> t.Quantity @> counts

    let lengths = integers () |> Domain.atLeast 0 |> Domain.atMost 5

    let sized =
        lengths
        |> Domain.flatMap (fun size -> lists sides |> Domain.ofSize size)
    // end snippet
    forAll (prices, baskets, tags, stock, notes, small)
    |> tries 10
    |> check (fun _ basket _ _ _ _ -> Assert.NotEmpty basket)

    forAll (nonZero, mixed, trades, typed, sized)
    |> tries 10
    |> check (fun number _ trade any _ ->
        number <> 0 && trade.Quantity >= 1L && any.Quantity >= 1L)

[<Fact>]
let division () =
    // snippet: fsharp-cheatsheet-inside
    let numbers = integers () |> Domain.atLeast -1_000 |> Domain.atMost 1_000

    forAll (numbers, numbers)
    |> check (fun num den ->
        assume (den <> 0) // not a try: draw again
        classify (num = 0) "zero" // counted
        require 10.0 (num < 0) "negative" // or fail
        Assert.Equal(num, num / den * den + num % den))
// end snippet

[<FailsOnPurpose("cheatsheet")>]
// snippet: fsharp-cheatsheet-failing
[<Fact>]
let ``by set keeps size`` () =
    forAll (lists (integers ())) // sorts through a set
    |> check (fun xs -> List.length (bySet xs) = List.length xs)
// end snippet

[<Fact>]
let ``times and dates`` () =
    // snippet: fsharp-cheatsheet-dates
    let days = dates () |> Domain.atLeast (DateOnly(2026, 1, 1))
    let paydays = dates () |> Domain.on [ DayOfWeek.Friday ]

    let slots =
        times ()
        |> Domain.atLeast (TimeOnly(12, 0))
        |> Domain.every (TimeSpan.FromMinutes 15.0)

    let moments = instants ()
    let waits = durations () |> Domain.atLeast TimeSpan.Zero
    // end snippet
    forAll (days, paydays, slots, moments, waits)
    |> tries 10
    |> check (fun _ _ _ _ wait -> wait >= TimeSpan.Zero)

[<Fact>]
let ``numbers and formats`` () =
    // snippet: fsharp-cheatsheet-formats
    let prices = decimals () |> Domain.places 2 |> Domain.atLeast 0m
    let huge = bigIntegers ()
    let ids = uuids ()
    let cards = luhnNumbers ()
    let accounts = ibans ()
    let typos = isbns () |> Domain.mistyped
    let skus = strings () |> Domain.matching "[A-Z]{3}-[0-9]{4}"
    let payloads = bytes () |> Domain.ofSize (AtMost 64)
    // end snippet
    forAll (prices, huge, ids, cards, accounts, typos)
    |> tries 10
    |> check (fun price _ _ _ _ _ -> price >= 0m)

    forAll (skus, payloads)
    |> tries 10
    |> check (fun sku payload -> sku.Length = 8 && Array.length payload <= 64)
