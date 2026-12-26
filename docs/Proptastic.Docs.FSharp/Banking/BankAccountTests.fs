// The bank-account guide in F#, step by step: one transfer keeps the total, the same property on a
// bank with a bug in its fee, a list of transfers, and a rule checked after every step.
module Banking.BankAccountTests

open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

// snippet: fsharp-balances-and-amounts
let balances =
    integersOf<int64>() |> Domain.atLeast 0L |> Domain.atMost 1_000_000L

let amounts =
    integersOf<int64>() |> Domain.atLeast 1L |> Domain.atMost 1_000_000L
// end snippet

// snippet: fsharp-step-1
[<Fact>]
let ``a transfer keeps the total`` () =
    forAll (balances, balances, amounts)
    |> check (fun aliceHas bobHas amount ->
        let bank = Bank.ofList [ "alice", aliceHas; "bob", bobHas ]

        let after = bank |> Bank.transfer "alice" "bob" amount

        Assert.Equal(Bank.total bank, Bank.total after))
// end snippet

// snippet: fsharp-an-example-test
[<Fact>]
let ``a transfer of 100 keeps the total`` () =
    let bank = Bank.ofList [ "alice", 1000L; "bob", 0L ]

    let after = bank |> Bank.transferWithAFee "alice" "bob" 100L

    Assert.Equal(1000L, Bank.total after)
// end snippet

[<FailsOnPurpose("bank-account")>]
// snippet: fsharp-step-2
[<Fact>]
let ``a transfer with a fee keeps the total`` () =
    forAll (balances, balances, amounts)
    |> check (fun aliceHas bobHas amount ->
        let bank = Bank.ofList [ "alice", aliceHas; "bob", bobHas ]

        let after = bank |> Bank.transferWithAFee "alice" "bob" amount

        Assert.Equal(Bank.total bank, Bank.total after))
// end snippet

// snippet: fsharp-transfers
let people = elements [ "alice"; "bob" ]

let smallAmounts =
    integersOf<int64>() |> Domain.atLeast 1L |> Domain.atMost 200L

let transfers =
    domain {
        let! payer = people
        and! payee = people
        and! amount = smallAmounts

        return
            {
                From = payer
                To = payee
                Amount = amount
            }
    }
// end snippet

// snippet: fsharp-step-3
[<Fact>]
let ``transfers keep the total`` () =
    forAll (lists transfers |> Domain.ofSize (AtMost 20))
    |> check (fun transfers ->
        let bank = Bank.ofList [ "alice", 100L; "bob", 100L ]

        let after =
            (bank, transfers)
            ||> List.fold (fun bank transfer ->
                bank
                |> Bank.transfer transfer.From transfer.To transfer.Amount)

        Assert.Equal(Bank.total bank, Bank.total after))
// end snippet

// snippet: fsharp-operations
let deposits =
    domain {
        let! payee = people
        and! amount = smallAmounts
        return Deposit { To = payee; Amount = amount }
    }

let withdrawals =
    domain {
        let! payer = people
        and! amount = smallAmounts
        return Withdrawal { From = payer; Amount = amount }
    }

let operations =
    oneOf [ deposits; withdrawals; transfers |> Domain.map Transfer ]
// end snippet

// snippet: fsharp-step-4
[<Fact>]
let ``no balance goes below zero`` () =
    forAll (lists operations |> Domain.ofSize (AtMost 20))
    |> check (fun operations ->
        let bank = Bank.ofList [ "alice", 100L; "bob", 100L ]

        // the bank after each operation, in turn
        for after in List.scan Operation.apply bank operations do
            Assert.True(Bank.balance "alice" after >= 0L)
            Assert.True(Bank.balance "bob" after >= 0L))
// end snippet
