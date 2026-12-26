// The bill-splitting story proptastic.io tells, in F#: the example test that passes, and the
// property that doesn't, which runs only where its failure is captured (FSharpTests).
module Billing.BillTests

open Billing.Bill
open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

// snippet: fsharp-bill-example
[<Fact>]
let ``a bill of 1000 splits between four`` () =
    let shares = split 1000L 4
    Assert.Equal<int64 list>([ 250L; 250L; 250L; 250L ], shares)
// end snippet

[<FailsOnPurpose("bill")>]
// snippet: fsharp-bill-property
[<Fact>]
let ``splitting a bill keeps every cent`` () =
    // which inputs: any bill, between any 1 to 12 people
    let bills =
        integersOf<int64>() |> Domain.atLeast 0L |> Domain.atMost 100_000L

    let people = integers () |> Domain.atLeast 1 |> Domain.atMost 12

    forAll (bills, people)
    |> check (fun totalInCents people ->
        // split it, then add up what everyone paid
        let paid = split totalInCents people |> List.sum
        // the rule: together they paid the whole bill
        Assert.Equal(totalInCents, paid))
// end snippet
