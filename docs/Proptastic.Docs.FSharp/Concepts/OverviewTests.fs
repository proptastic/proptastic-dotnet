// The properties page in F#: sorting keeps a list's size, with the input a failure found pinned.
module Concepts.OverviewTests

open Proptastic.FSharp
open Xunit

let sort (xs: int list) = List.sort xs

// snippet: fsharp-sort-keeps-size
[<Fact>]
let ``sort keeps size`` () =
    forAll (lists (integers ()))
    |> example [ 0; 0 ]
    |> check (fun xs -> Assert.Equal(List.length xs, List.length (sort xs)))
// end snippet
