// The property once the bill is fixed, its pin kept: it passes.
module Billing.BillTests

open Billing.Bill
open Proptastic.FSharp
open Xunit

let bills = integersOf<int64>() |> Domain.atLeast 0L |> Domain.atMost 100_000L
let people = integers () |> Domain.atLeast 1 |> Domain.atMost 12

[<Fact>]
let ``splitting a bill keeps every cent`` () =
    // snippet: fsharp-bill-pinned
    forAll (bills, people)
    |> example ( (* totalInCents *) 1L, (* people *) 2)
    |> check (fun totalInCents people ->
        let paid = split totalInCents people |> List.sum
        Assert.Equal(totalInCents, paid))
// end snippet
