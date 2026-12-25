// The quickstart's test file in F#, as a reader's project has it: a test of one example, and a
// property beside it that fails, as the page shows.
// snippet: fsharp-quickstart-test
module Sorting.Tests.SortTests

open Proptastic.FSharp
open Sorting.Sorter
open Xunit

// end snippet
open Proptastic.Docs.Support

// snippet: fsharp-quickstart-property
[<Fact>]
let ``sorts three numbers`` () =
    Assert.Equal<int list>([ 1; 2; 3 ], sort [ 3; 1; 2 ])
// end snippet

[<FailsOnPurpose("quickstart")>]
// snippet: fsharp-quickstart-keeps-size
[<Fact>]
let ``sort keeps size`` () =
    forAll (lists (integers ()))
    |> check (fun xs -> Assert.Equal(List.length xs, List.length (sort xs)))
// end snippet
