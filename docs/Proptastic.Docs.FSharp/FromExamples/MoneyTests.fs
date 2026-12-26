// From example tests in F#: a price format's example tests, the property that keeps them as
// examples and finds the amounts they missed, and one list of amounts both kinds of test read.
module Migrating.MoneyTests

open System
open System.Globalization
open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

/// Amounts of money as people write them: 12.34 for 1234 cents.
module Money =
    // snippet: fsharp-money
    let format (cents: int) = $"{cents / 100}.{cents % 100}"

    let parse (text: string) =
        int (Decimal.Parse(text, CultureInfo.InvariantCulture) * 100m)
// end snippet

// snippet: fsharp-money-examples
[<Theory>]
[<InlineData(150, "1.50")>]
[<InlineData(1099, "10.99")>]
[<InlineData(99, "0.99")>]
let ``formats a price`` (cents: int, shown: string) =
    Assert.Equal(shown, Money.format cents)
// end snippet

[<FailsOnPurpose("from-example-tests")>]
// snippet: fsharp-money-property
[<Fact>]
let ``a price reads back as its cents`` () =
    forAll (integers () |> Domain.atLeast 0 |> Domain.atMost 1_000_000)
    |> example 150
    |> example 1_099
    |> example 99
    |> check (fun cents ->
        Assert.Equal(cents, Money.parse (Money.format cents)))
// end snippet

/// The fixed format the shared cases run against: the cents padded to two digits.
module PaddedMoney =
    let format (cents: int) = $"{cents / 100}.{cents % 100:D2}"

    let parse (text: string) = Money.parse text

// snippet: fsharp-money-shared
let amounts = [ 150; 1_099; 99 ]

let amountRows = amounts |> List.map (fun cents -> [| box cents |])

[<Theory>]
[<MemberData(nameof amountRows)>]
let ``shows two decimals`` (cents: int) =
    Assert.Matches("^[0-9]+[.][0-9]{2}$", PaddedMoney.format cents)

[<Fact>]
let ``any amount reads back`` () =
    forAll (integers () |> Domain.atLeast 0 |> Domain.atMost 1_000_000)
    |> examples amounts
    |> check (fun cents ->
        Assert.Equal(cents, PaddedMoney.parse (PaddedMoney.format cents)))
// end snippet
