module Sorting.Tests.SortTests

open Proptastic.FSharp
open Sorting.Sorter
open Xunit

[<Fact>]
let ``sorts three numbers`` () =
    Assert.Equal<int list>([ 1; 2; 3 ], sort [ 3; 1; 2 ])

[<Fact; FailsOnPurpose("quickstart")>]
let ``sort keeps size`` () =
    forAll (lists (integers ()))
    |> example [ 0; 0 ] // the input proptastic found
    |> check (fun xs -> Assert.Equal(List.length xs, List.length (sort xs)))
