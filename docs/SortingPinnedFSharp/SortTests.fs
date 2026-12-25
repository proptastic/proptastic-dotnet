// The F# quickstart's test file after its step 4, as a reader's project has it: SortTests, with
// the counterexample its property found pinned, so it fails on that before drawing anything.
module Sorting.Tests.SortTests

open Proptastic.Docs.Support
open Proptastic.FSharp
open Sorting.Sorter
open Xunit

[<Fact>]
let ``sorts three numbers`` () =
    Assert.Equal<int list>([ 1; 2; 3 ], sort [ 3; 1; 2 ])

[<FailsOnPurpose("quickstart")>]
// snippet: fsharp-quickstart-pinned
[<Fact>]
let ``sort keeps size`` () =
    forAll (lists (integers ()))
    |> example [ 0; 0 ] // the input proptastic found
    |> check (fun xs -> Assert.Equal(List.length xs, List.length (sort xs)))
// end snippet
