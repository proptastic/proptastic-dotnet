// The domains guide's properties, and the failures it shows.
module Desk.DomainsTests

open System
open Desk.Drawn
open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

// snippet: fsharp-two-lots
[<Fact>]
let ``a quantity splits into two lots`` () =
    forAll quantities
    |> check (fun quantity ->
        let firstLot = quantity / 2
        let secondLot = quantity - firstLot

        Assert.Equal(quantity, firstLot + secondLot))
// end snippet

// snippet: fsharp-names-are-never-blank
[<Fact>]
let ``an account name trims to something`` () =
    forAll accountNames |> check (fun name -> Assert.NotEmpty(name.Trim()))
// end snippet

// snippet: fsharp-round-lot-property
[<Fact>]
let ``a round lot is a whole number of hundreds`` () =
    forAll roundLots |> check (fun quantity -> Assert.Equal(0, quantity % 100))
// end snippet

// snippet: fsharp-excluding-zero
let divisors =
    integers ()
    |> Domain.atLeast -1_000
    |> Domain.atMost 1_000
    |> Domain.excluding [ 0 ]

[<Fact>]
let ``dividing then multiplying gives the number back`` () =
    // Int32.MinValue / -1 overflows: leave it out
    forAll (integers () |> Domain.greaterThan Int32.MinValue, divisors)
    |> check (fun number divisor ->
        let back = number / divisor * divisor + number % divisor
        Assert.Equal(number, back))
// end snippet

// snippet: fsharp-assume-a-range
[<Fact>]
let ``clamping keeps a value in its range`` () =
    forAll (integers (), integers (), integers ())
    |> check (fun value low high ->
        assume (low <= high)
        let clamped = clamp value low high
        Assert.InRange(clamped, low, high))
// end snippet

// snippet: fsharp-assume-xunit
[<Fact>]
let ``clamping keeps a value in its range, with xUnit`` () =
    forAll (integers (), integers (), integers ())
    |> check (fun value low high ->
        Assert.SkipUnless(low <= high, "an empty range")
        let clamped = clamp value low high
        Assert.InRange(clamped, low, high))
// end snippet

// snippet: fsharp-order-property
[<Fact>]
let ``an order names its symbol`` () =
    forAll orders
    |> check (fun order ->
        let description = Order.describe order

        Assert.Contains(
            Order.symbol order,
            description,
            StringComparison.Ordinal
        ))
// end snippet

// snippet: fsharp-any-order
[<Fact>]
let ``any order names its symbol`` () =
    forAll (any<Order>())
    |> check (fun order ->
        let description = Order.describe order

        Assert.Contains(
            Order.symbol order,
            description,
            StringComparison.Ordinal
        ))
// end snippet

[<Fact>]
let ``every domain on the page draws what it says`` () =
    forAll (notes, tickers, orderIds, baskets, watchlists, holdings)
    |> check (fun note ticker id basket watchlist holding ->
        Assert.InRange(note.EnumerateRunes() |> Seq.length, 0, 20)
        Assert.InRange(ticker.Length, 1, 5)
        Assert.Equal(12, id.Length)
        Assert.InRange(List.length basket, 1, 5)
        Assert.True(Set.isSubset watchlist (set [ "AAPL"; "MSFT"; "NVDA" ]))
        Assert.True(holding |> Map.forall (fun _ quantity -> quantity > 0)))

    forAll (trades, tradesByName, anyTrades)
    |> check (fun byPosition byName byType ->
        for trade in [ byPosition; byName; byType ] do
            Assert.InRange(trade.Quantity, 1, 10_000))

[<FailsOnPurpose("domains")>]
// snippet: fsharp-trade-value
[<Fact>]
let ``a trade's value is its quantity times its price`` () =
    forAll trades
    |> check (fun trade ->
        let expected = int64 trade.Quantity * int64 trade.PriceInCents

        Assert.Equal(expected, int64 trade.ValueInCents))
// end snippet

[<FailsOnPurpose("domains")>]
// snippet: fsharp-assume-too-much
[<Fact>]
let ``clamping into one value gives that value`` () =
    forAll (integers (), integers (), integers ())
    |> check (fun value low high ->
        assume (low = high)
        Assert.Equal(low, clamp value low high))
// end snippet
