// "A type from another library": NodaMoney's amounts kept whole by adding and splitting, and the
// two failures the guide shows: a settlement that lands on a Sunday, and a fee that rounds away.
module AnotherLibrary.AnotherLibraryTests

open NodaMoney
open NodaTime
open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

// snippet: fsharp-foreign-money-properties
[<Fact>]
let ``adding then taking away gives the amount back`` () =
    forAll (Foreign.amounts, Foreign.minorUnits 1_000_000L)
    |> check (fun amount minor ->
        let other = Money.FromMinorUnits(minor, amount.Currency)

        Assert.Equal(amount, amount + other - other))

[<Fact>]
let ``a split sums back to the whole`` () =
    forAll (
        Foreign.amounts,
        integers () |> Domain.atLeast 1 |> Domain.atMost 12
    )
    |> check (fun amount parts ->
        let minor = amount.ToMinorUnits()
        let share = Money.FromMinorUnits(minor / int64 parts, amount.Currency)
        let others = share * decimal (parts - 1)
        let last = amount - others

        Assert.Equal(amount, others + last)
        let over = abs ((last - share).ToMinorUnits())
        Assert.True(over < int64 parts))
// end snippet

[<FailsOnPurpose("another-library")>]
// snippet: fsharp-foreign-settles-on-a-weekday
[<Fact>]
let ``a trade settles on a weekday`` () =
    forAll Foreign.weekdays
    |> check (fun trade ->
        let settled = (Foreign.settle trade).DayOfWeek
        Assert.True(settled <= IsoDayOfWeek.Friday, $"settles on {settled}"))
// end snippet

[<FailsOnPurpose("another-library")>]
// snippet: fsharp-foreign-money-fee
[<Fact>]
let ``a fee is never zero`` () =
    let amounts =
        Foreign.amounts |> Domain.filter (fun amount -> amount.Amount <> 0m)

    forAll amounts
    |> check (fun amount ->
        let fee = amount * 0.01m
        Assert.True(fee.Amount <> 0m, "the fee rounds to nothing"))
// end snippet
