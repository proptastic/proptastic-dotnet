// When a write fails in F#: a payment tried again under a key of its own each time, which a bank
// that charged before timing out charges twice, and tried again under the order's one key.
module FailingWrites.PaymentsTests

open System
open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

// snippet: fsharp-failing-fake-bank
/// A bank whose first calls fail, before the charge or after it.
type Bank(fails: int, charged: bool) =
    let mutable charges = Map.empty
    let mutable calls = 0

    /// Charges once for each key, however often it's asked.
    member _.Charge(key: string, cents: int) =
        let failing = calls < fails
        calls <- calls + 1

        if not failing || charged then
            charges <- Map.add key cents charges

        if failing then
            raise (TimeoutException "timed out")

    member _.Total = charges |> Map.values |> Seq.sum
// end snippet

// snippet: fsharp-failing-pay-again
/// Pays the order, trying again when the call times out: up to three tries.
let pay (bank: Bank) order cents =
    let rec attempt tried =
        try
            bank.Charge($"{order}/{tried}", cents)
        with :? TimeoutException when tried < 3 ->
            attempt (tried + 1)

    attempt 1
// end snippet

// snippet: fsharp-failing-charged-once
let amounts = integers () |> Domain.atLeast 1 |> Domain.atMost 100_000
let failures = integers () |> Domain.atLeast 0 |> Domain.atMost 2

[<Fact; FailsOnPurpose("failing")>]
let ``an order is charged once`` () =
    forAll (amounts, failures, booleans ())
    |> check (fun cents fails charged ->
        let bank = Bank(fails, charged)
        pay bank "order-1" cents
        Assert.Equal(cents, bank.Total))
// end snippet

// snippet: fsharp-failing-pay-once
/// Pays the order under one key, so the bank knows a retry: up to three
/// tries.
let payOnce (bank: Bank) order cents =
    let rec attempt tried =
        try
            bank.Charge(order, cents)
        with :? TimeoutException when tried < 3 ->
            attempt (tried + 1)

    attempt 1
// end snippet

[<Fact>]
let ``an order paid under one key is charged once`` () =
    forAll (amounts, failures, booleans ())
    |> check (fun cents fails charged ->
        let bank = Bank(fails, charged)
        payOnce bank "order-1" cents
        Assert.Equal(cents, bank.Total))
