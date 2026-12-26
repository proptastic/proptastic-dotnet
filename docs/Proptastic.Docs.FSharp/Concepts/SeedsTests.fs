// Seeds and replay in F#: a seed written in decimal, refused with what it meant to say.
module Concepts.SeedsTests

open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

[<FailsOnPurpose("seeds"); Fact>]
let ``a decimal seed`` () =
    forAll (integers ())
    |> check (fun number -> Assert.True(abs (int64 number) >= 0L))
