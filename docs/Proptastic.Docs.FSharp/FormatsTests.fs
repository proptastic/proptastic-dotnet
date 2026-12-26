// Formats in F#: base64 drawn by construction and as a strict decoder must refuse it, paths
// under a profile, number-like text, and the internet's words at the test's own hosts, as the
// formats guide and the internet reference show.
module Formats.FormatsTests

open System
open System.Globalization
open Proptastic
open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

// snippet: fsharp-base64-round-trip
[<Fact>]
let ``a base64 text decodes and encodes back`` () =
    forAll (bytes () |> Domain.inBase64)
    |> check (fun text ->
        let bytes = Convert.FromBase64String text
        Assert.Equal(text, Convert.ToBase64String bytes))
// end snippet

/// The bytes a strict decoder reads from the text, or none where it refuses it.
let decoded (text: string) =
    try
        Some(Convert.FromBase64String text)
    with :? FormatException ->
        None

[<FailsOnPurpose("formats")>]
// snippet: fsharp-base64-non-canonical
[<Fact>]
let ``only one text decodes to these bytes`` () =
    forAll (
        bytes () |> Domain.nonEmpty |> Domain.inBase64 |> Domain.nonCanonical
    )
    |> check (fun text ->
        match decoded text with
        | Some bytes -> Assert.Equal(text, Convert.ToBase64String bytes)
        | None -> ()) // refusing it is right
// end snippet

// snippet: fsharp-hex-round-trip
[<Fact>]
let ``a hex text decodes and encodes back`` () =
    forAll (bytes () |> Domain.inHex)
    |> check (fun text ->
        let bytes = Convert.FromHexString text

        String.Equals(
            text,
            Convert.ToHexString bytes,
            StringComparison.OrdinalIgnoreCase
        ))
// end snippet

/// A checkout's one rule here: it never writes into .git, a name it compares exactly.
module Checkout =
    // snippet: fsharp-checkout-accepts
    let accepts (path: string) =
        not (path.Split '/' |> Array.contains ".git")
    // end snippet

/// A colour parser's one rule here: #rgb and #rgba are the short forms.
module Colours =
    let isShort (colour: string) = colour.Length = 4 || colour.Length = 5

/// Quantities typed into an order form.
module Quantities =
    // snippet: fsharp-quantity-parse
    /// The quantity typed, or none if it isn't a whole number.
    let parse (text: string) =
        let invariant = CultureInfo.InvariantCulture

        match Int32.TryParse(text.Trim(), invariant) with
        | true, typed -> Some typed
        | false, _ -> None
    // end snippet

[<FailsOnPurpose("formats")>]
// snippet: fsharp-paths-checkout
[<Fact>]
let ``a checkout never writes into .git`` () =
    forAll (paths ())
    |> check (fun path ->
        if Checkout.accepts path then
            for name in path.Split '/' do
                Assert.NotEqual<string>(".git", name.ToLowerInvariant()))
// end snippet

// snippet: fsharp-numerals
[<Fact>]
let ``a number's text parses, or is refused`` () =
    forAll (numerals ())
    |> check (fun text ->
        match Int32.TryParse text with
        | true, typed -> typed.ToString() |> ignore
        | false, _ -> ())
// end snippet

[<FailsOnPurpose("formats")>]
// snippet: fsharp-numerals-quantity
[<Fact>]
let ``a quantity reads as it was typed`` () =
    forAll (numerals ())
    |> check (fun text ->
        match Quantities.parse text with
        | Some typed ->
            let shown = typed.ToString(CultureInfo.InvariantCulture)
            Assert.Equal(text, shown)
        | None -> ())
// end snippet

// snippet: fsharp-hex-colour
let hex = "[0-9a-fA-F]"
let colour = $"#({hex}{{3,4}}|{hex}{{6}}|{hex}{{8}})"

[<Fact>]
let ``a colour parses to its rgb`` () =
    forAll (
        strings ()
        |> Domain.matching colour
        |> Domain.edges [ "#000000"; "#FFFFFF"; "#fff" ]
    )
    |> check (fun colour ->
        let shortForm = colour.Length <= 5
        Assert.Equal(shortForm, Colours.isShort colour))
// end snippet

[<FailsOnPurpose("formats")>]
// snippet: fsharp-locales
[<Fact>]
let ``a title lowers the same everywhere`` () =
    let cultures =
        elements
            [
                CultureInfo.InvariantCulture
                CultureInfo.GetCultureInfo "tr"
                CultureInfo.GetCultureInfo "az"
                CultureInfo.GetCultureInfo "lt"
            ]

    forAll cultures
    |> check (fun culture ->
        let lowered = "TITLE".ToLower culture
        Assert.Equal("title", lowered))
// end snippet

// snippet: fsharp-internet-hosts
[<Fact>]
let ``a sign-up email is at one of the test's hosts`` () =
    let hosts = elements [ "example.com"; "example.org" ]

    forAll (emails hosts, urls (domains (elements [ "test" ])))
    |> check (fun email url ->
        (email.EndsWith ".com" || email.EndsWith ".org")
        && Uri(url).Host.EndsWith ".test")
// end snippet
