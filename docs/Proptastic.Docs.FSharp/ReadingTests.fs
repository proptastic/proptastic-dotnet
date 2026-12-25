// Reading a failure in F#: two draws named by the check's parameters, and a check that returns
// a bool, as the page on reading a failure shows.
module Reading.ReadingTests

open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

/// The first count items, with a bug: one too many where there are more.
let firstOf count (xs: int list) = List.truncate (count + 1) xs

[<FailsOnPurpose("reading")>]
// snippet: fsharp-reading-two-draws
[<Fact>]
let ``first takes at most the count`` () =
    forAll (lists (integers ()), integers () |> Domain.atLeast 0)
    |> check (fun xs count ->
        Assert.True(List.length (firstOf count xs) <= count))
// end snippet

[<FailsOnPurpose("reading")>]
// snippet: fsharp-reading-bool
[<Fact>]
let ``reversing twice is the list`` () =
    // a bug: it reverses once
    forAll (lists (integers ())) |> check (fun xs -> List.rev xs = xs)
// end snippet
