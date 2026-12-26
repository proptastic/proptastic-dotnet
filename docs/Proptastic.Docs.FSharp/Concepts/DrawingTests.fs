// How values are drawn in F#: the page's domains, each drawn here, and the claims its prose makes
// of them, held by a run; a SKU drawn from a regular expression, which a buggy parser can't read
// back; and baskets that hold twenty items too rarely for a require.
module Concepts.DrawingTests

open System
open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

// snippet: fsharp-quantities
let quantities = integers () |> Domain.atLeast 1 |> Domain.atMost 10_000
// end snippet

// snippet: fsharp-a-nan-bug
let largest (numbers: float list) =
    numbers
    |> List.fold
        (fun largest number -> if number > largest then number else largest)
        Double.NegativeInfinity
// end snippet

// snippet: fsharp-mostly-buying
let sidesMostlyBuying = elements [ "BUY"; "BUY"; "BUY"; "SELL" ]
// end snippet

// snippet: fsharp-weighted-sides
let sidesWeighted =
    oneOf [ weighted 3 (elements [ "BUY" ]); elements [ "SELL" ] ]
// end snippet

// snippet: fsharp-century-edges
let years =
    integers ()
    |> Domain.atLeast 1
    |> Domain.atMost 3000
    |> Domain.edges [ 1600; 1700; 1800; 1900; 2000; 2100 ]
// end snippet

// snippet: fsharp-near-the-break
let quantitiesNearTheBreak =
    oneOf [ quantities; elements [ 999; 1_000; 1_001 ] ]
// end snippet

// snippet: fsharp-sequences
let sequences =
    strings ()
    |> Domain.from [ "ACGT" ]
    |> Domain.ofLength (AtLeast 1, AtMost 12)
// end snippet

// snippet: fsharp-longer-baskets
let longerBaskets =
    lists (integers () |> Domain.atLeast 1 |> Domain.atMost 99)
    |> Domain.averageSize 20.0
// end snippet

[<Fact>]
let ``every domain on the page draws inside its bounds`` () =
    forAll (quantities, sidesMostlyBuying, sidesWeighted)
    |> check (fun quantity mostly weighted ->
        Assert.InRange(quantity, 1, 10_000)
        Assert.Contains(mostly, [ "BUY"; "SELL" ])
        Assert.Contains(weighted, [ "BUY"; "SELL" ]))

[<Fact>]
let ``the rest draw inside theirs too`` () =
    forAll (years, quantitiesNearTheBreak, sequences)
    |> check (fun year quantity sequence ->
        Assert.InRange(year, 1, 3000)
        Assert.InRange(quantity, 1, 10_000)
        Assert.Matches("^[ACGT]{1,12}$", sequence))

[<Fact>]
let ``longer baskets hold their prices`` () =
    forAll longerBaskets
    |> check (fun basket ->
        Assert.All(basket, (fun price -> Assert.InRange(price, 1, 99))))

/// A stock-keeping unit, three letters and four digits, read and written back.
type Sku =
    {
        Letters: string
        Number: int
    }

    /// A bug: the number is read as a number, so its leading zeros are lost.
    static member Parse(text: string) =
        {
            Letters = text[..2]
            Number = int text[4..]
        }

    member sku.Text = $"{sku.Letters}-{sku.Number}"

// snippet: fsharp-skus
let skus = strings () |> Domain.matching "[A-Z]{3}-[0-9]{4}"
// end snippet

[<FailsOnPurpose("drawing")>]
// snippet: fsharp-sku-round-trip
[<Fact>]
let ``a sku reads back as written`` () =
    forAll skus |> check (fun sku -> Assert.Equal(sku, (Sku.Parse sku).Text))
// end snippet

[<FailsOnPurpose("drawing")>]
// snippet: fsharp-half-the-baskets
[<Fact>]
let ``half the longer baskets hold twenty`` () =
    let prices = integers () |> Domain.atLeast 1 |> Domain.atMost 99

    forAll (lists prices |> Domain.averageSize 20.0)
    |> check (fun basket ->
        require 50.0 (List.length basket >= 20) "twenty items or more")
// end snippet
