/// FsUnit and proptastic opened in one file: FsUnit's greaterThan and lessThan stay FsUnit's, as
/// proptastic's refinements are in Domain, so neither hides the other.
module Proptastic.FSharp.Tests.FsUnitTests

open FsUnit.Xunit
open Proptastic.FSharp
open Xunit

[<Fact>]
let ``FsUnit's greaterThan beside Domain.greaterThan`` () =
    forAll (integers () |> Domain.greaterThan 5)
    |> check (fun number -> number |> should be (greaterThan 5))

[<Fact>]
let ``FsUnit's lessThan beside Domain.lessThan`` () =
    forAll (lists (integers () |> Domain.lessThan 0) |> Domain.nonEmpty)
    |> check (fun xs -> List.max xs |> should be (lessThan 0))

[<Fact>]
let ``an FsUnit failure is a counterexample like any other`` () =
    let report =
        Failures.report (fun () ->
            forAll (integers () |> Domain.greaterThan 5)
            |> seed 1UL
            |> check (fun number -> number |> should be (lessThan 10)))

    Assert.Contains("  shrunk counterexample: number = 10", report)
    Assert.Contains("                 pin it: |> example 10", report)
