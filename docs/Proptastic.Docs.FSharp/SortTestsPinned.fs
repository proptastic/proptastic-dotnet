// The F# quickstart's property after its step 4, with the counterexample it found pinned, so it
// fails on that before drawing anything. The page shows it in `sort keeps size`'s place;
// FSharpTests writes the file that makes, line for line, to docs/SortingPinnedFSharp, where its
// failure is captured.
module Sorting.Tests.SortTestsPinned

open Proptastic.Docs.Support
open Proptastic.FSharp
open Sorting.Sorter
open Xunit

// snippet: fsharp-quickstart-pinned
[<Fact; FailsOnPurpose("quickstart")>]
let ``sort keeps size`` () =
    forAll (lists (integers ()))
    |> example [ 0; 0 ] // the input proptastic found
    |> check (fun xs -> Assert.Equal(List.length xs, List.length (sort xs)))
// end snippet
