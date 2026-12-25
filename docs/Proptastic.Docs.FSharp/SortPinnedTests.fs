// Step 4 of the quickstart in F#: the counterexample pinned, so the property fails on it before
// drawing anything.
module Sorting.Tests.SortPinnedTests

open Proptastic.Docs.Support
open Proptastic.FSharp
open Sorting.Sorter
open Xunit

[<FailsOnPurpose("quickstart")>]
// snippet: fsharp-quickstart-pinned
[<Fact>]
let ``sort keeps size`` () =
    forAll (lists (integers ()))
    |> example [ 0; 0 ] // the input proptastic found
    |> check (fun xs -> Assert.Equal(List.length xs, List.length (sort xs)))
// end snippet
