// The fuzzing page's properties in F#: any bytes read as a header or as none, which a plain run
// seldom fails, and headers built whole, which a plain run fails at once.
module Concepts.FuzzingTests

open Concepts.Header
open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

// snippet: fsharp-fuzzing-property
[<Fact>]
let ``any bytes read as a header or none`` () =
    forAll (bytes () |> Domain.ofSize (AtLeast 6, AtMost 12))
    |> check (fun bytes -> read bytes |> ignore)
// end snippet

// snippet: fsharp-fuzzing-headers
/// Headers built whole: the magic bytes, then any count and size.
let headers = bytes () |> Domain.ofSize 2 |> Domain.map (Array.append magic)

[<Fact; FailsOnPurpose("fuzzing")>]
let ``any header reads or none`` () =
    forAll headers |> check (fun header -> read header |> ignore)
// end snippet
