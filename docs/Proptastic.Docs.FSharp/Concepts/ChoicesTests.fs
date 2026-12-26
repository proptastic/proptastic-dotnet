// Domains and choices in F#: digits that add up to ten or more, and the choices that drew them.
module Concepts.ChoicesTests

open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

[<FailsOnPurpose("choices")>]
// snippet: fsharp-choices-digits
[<Fact>]
let ``digits add up to under ten`` () =
    forAll (lists (integers () |> Domain.atLeast 0 |> Domain.atMost 9))
    |> check (fun digits -> Assert.InRange(List.sum digits, 0, 9))
// end snippet
