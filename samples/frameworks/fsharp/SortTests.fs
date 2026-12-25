// snippet: fsharp-test
module SortTests

open Proptastic.FSharp
open Xunit

/// A sort with a bug: a set drops repeated values.
let sort (xs: int list) = xs |> Set.ofList |> Set.toList

[<Fact>]
let ``sort keeps length`` () =
    forAll (lists (integers ()))
    |> check (fun xs -> Assert.Equal(List.length xs, List.length (sort xs)))
// end snippet
