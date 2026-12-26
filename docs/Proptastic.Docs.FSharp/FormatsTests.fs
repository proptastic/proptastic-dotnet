// Formats in F#: base64 drawn by construction and as a strict decoder must refuse it, paths
// under a profile, number-like text, and the internet's words at the test's own hosts, as the
// formats guide and the internet reference show.
module Formats.FormatsTests

open System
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
let accepts (path: string) =
    not (path.Split '/' |> Array.contains ".git")

[<FailsOnPurpose("formats")>]
// snippet: fsharp-paths-checkout
[<Fact>]
let ``a checkout never writes into .git`` () =
    forAll (paths PathProfile.Windows)
    |> check (fun path ->
        if accepts path then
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

// snippet: fsharp-internet-hosts
[<Fact>]
let ``a sign-up email is at one of the test's hosts`` () =
    let hosts = elements [ "example.com"; "example.org" ]

    forAll (emails hosts, urls (domains (elements [ "test" ])))
    |> check (fun email url ->
        (email.EndsWith ".com" || email.EndsWith ".org")
        && Uri(url).Host.EndsWith ".test")
// end snippet
