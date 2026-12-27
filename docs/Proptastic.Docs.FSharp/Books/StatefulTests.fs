// The stateful testing guide in F#: steps by name, from the state, as values, as a union, and with
// handles; each failure the guide shows, captured as the C#'s are.
namespace Books

open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

// snippet: fsharp-stateful-the-bank
module Drawn =
    let people = elements [ "alice"; "bob" ]
    let amounts = integersOf<int64>() |> Domain.atLeast 1L |> Domain.atMost 100L

module StatefulBankTests =
    let theBank =
        steps Accounts
        |> Steps.step
            "deposit"
            (Drawn.people, Drawn.amounts)
            (fun accounts into amount -> accounts.Deposit(into, amount))
        |> Steps.step
            "withdraw"
            (Drawn.people, Drawn.amounts)
            (fun accounts from amount -> accounts.Withdraw(from, amount))
        |> Steps.step
            "transfer"
            (Drawn.people, Drawn.people, Drawn.amounts)
            (fun accounts from into amount ->
                accounts.Transfer(from, into, amount))
        |> Steps.onlyWhen (fun accounts -> accounts.Bank.Total() > 0L)
        |> Steps.invariant "money is conserved" (fun accounts ->
            accounts.MoneyIsConserved())
        |> Steps.invariant "no balance goes below zero" (fun accounts ->
            accounts.NoneBelowZero())
    // end snippet

    // snippet: fsharp-stateful-check
    [<Fact; FailsOnPurpose("stateful")>]
    let ``the bank keeps its books`` () = forAll theBank |> check ()
    // end snippet

    // snippet: fsharp-stateful-pinned
    [<Fact; FailsOnPurpose("stateful")>]
    let ``the bank keeps its books, pinned`` () =
        forAll theBank
        |> example
            [
                Step("deposit", "alice", 1L)
                Step("transfer", "alice", "bob", 1L)
                Step("withdraw", "alice", 1L)
            ]
        |> tries 0
        |> check ()
    // end snippet

[<FailsOnPurpose("stateful")>]
module FromStateTests =
    // snippet: fsharp-stateful-from-state
    /// A withdrawal the purse covers, which it must pay.
    let withdraw (purse: Purse) amount =
        Assert.True(purse.Withdraw amount, "a covered withdrawal is paid")

    let aPurse =
        steps Purse
        |> Steps.step "deposit" Drawn.amounts (fun purse amount ->
            purse.Deposit amount)
        |> Steps.step
            "withdraw"
            (Steps.fromState (fun (purse: Purse) ->
                integersOf<int64>()
                |> Domain.atLeast 1L
                |> Domain.atMost purse.Balance))
            withdraw
        |> Steps.onlyWhen (fun purse -> purse.Balance > 0L)
    // end snippet

    // snippet: fsharp-stateful-from-state-check
    [<Fact>]
    let ``a withdrawal the purse covers is paid`` () = forAll aPurse |> check ()
    // end snippet

[<FailsOnPurpose("stateful")>]
module OperationsTests =
    open Books.Operations

    // Rule 16: a table of the three operations, which the page shows whole, as C#'s one Any is.
    // fsharplint:disable MaxLinesInValue
    // snippet: fsharp-stateful-operations
    let operations =
        oneOf
            [
                domain {
                    let! into = Drawn.people
                    and! amount = Drawn.amounts
                    return Deposit { To = into; Amount = amount }
                }
                domain {
                    let! from = Drawn.people
                    and! amount = Drawn.amounts
                    return Withdrawal { From = from; Amount = amount }
                }
                domain {
                    let! from = Drawn.people
                    and! into = Drawn.people
                    and! amount = Drawn.amounts

                    return
                        Transfer
                            {
                                From = from
                                To = into
                                Amount = amount
                            }
                }
            ]

    let theBank =
        steps Accounts
        |> Steps.each operations Operation.applyTo
        |> Steps.invariant "no balance goes below zero" (fun accounts ->
            accounts.NoneBelowZero())

    [<Fact>]
    let ``every operation keeps the books`` () = forAll theBank |> check ()
    // end snippet
    // fsharplint:enable MaxLinesInValue

[<FailsOnPurpose("stateful")>]
module BuiltStepsTests =
    // snippet: fsharp-stateful-built
    let banking =
        oneOf
            [
                domain {
                    let! into = Drawn.people
                    and! amount = Drawn.amounts
                    return Deposit(into, amount)
                }
                domain {
                    let! from = Drawn.people
                    and! amount = Drawn.amounts
                    return Withdraw(from, amount)
                }
                domain {
                    let! from = Drawn.people
                    and! into = Drawn.people
                    and! amount = Drawn.amounts
                    return Transfer(from, into, amount)
                }
            ]

    let theBank =
        steps Accounts
        |> Steps.each banking Banking.take
        |> Steps.invariant "money is conserved" (fun accounts ->
            accounts.MoneyIsConserved())
        |> Steps.invariant "no balance goes below zero" (fun accounts ->
            accounts.NoneBelowZero())
    // end snippet

    [<Fact>]
    let ``the bank keeps its books`` () = forAll theBank |> check ()

    // snippet: fsharp-stateful-built-pinned
    [<Fact>]
    let ``the bank keeps its books, pinned`` () =
        forAll theBank
        |> example
            [
                Deposit("alice", 1L) // pasted from the failure, as it printed it
                Transfer("alice", "bob", 1L)
                Withdraw("alice", 1L)
            ]
        |> tries 0
        |> check ()
    // end snippet

[<FailsOnPurpose("stateful")>]
module HandlesTests =
    // snippet: fsharp-stateful-handles
    let theBank () =
        let accounts = Steps.handles<int64> "account"

        steps Branch
        |> Steps.step "open" () (fun branch ->
            accounts.Keep(branch.Open()) |> ignore)
        |> Steps.step
            "deposit"
            (accounts, Drawn.amounts)
            (fun branch account amount -> branch.Deposit(account, amount))
        |> Steps.step
            "transfer"
            (accounts, accounts, Drawn.amounts)
            (fun branch from into amount -> branch.Transfer(from, into, amount))
        |> Steps.step "close" accounts (fun branch account ->
            branch.Close account
            accounts.Drop account)
        |> Steps.invariant "money is conserved" (fun branch ->
            branch.MoneyIsConserved())
    // end snippet

    // snippet: fsharp-stateful-handles-check
    [<Fact>]
    let ``accounts opened as needed keep the books`` () =
        forAll (theBank ()) |> check ()
    // end snippet

    // snippet: fsharp-stateful-handles-pinned
    [<Fact>]
    let ``accounts opened as needed keep the books, pinned`` () =
        forAll (theBank ())
        |> example
            [
                Step("open")
                Step("deposit", Handle("account", 1), 1L)
                Step("transfer", Handle("account", 1), Handle("account", 1), 1L)
            ]
        |> tries 0
        |> check ()
    // end snippet

[<FailsOnPurpose("stateful")>]
module BuiltHandlesTests =
    // snippet: fsharp-stateful-handles-built
    let theBank () =
        let accounts = Steps.handles<int64> "account"

        let branching =
            oneOf
                [
                    elements [ Branching.Open ]
                    domain {
                        let! account = Domain.ofHandles accounts
                        and! amount = Drawn.amounts
                        return Branching.Deposit(account, amount)
                    }
                    domain {
                        let! from = Domain.ofHandles accounts
                        and! into = Domain.ofHandles accounts
                        and! amount = Drawn.amounts
                        return Branching.Transfer(from, into, amount)
                    }
                ]

        steps Branch
        |> Steps.each branching (Branching.take accounts)
        |> Steps.step "close" accounts (fun branch account ->
            branch.Close account
            accounts.Drop account)
        |> Steps.invariant "money is conserved" (fun branch ->
            branch.MoneyIsConserved())
    // end snippet

    [<Fact>]
    let ``accounts opened as needed keep the books`` () =
        forAll (theBank ()) |> check ()

    // snippet: fsharp-stateful-handles-built-pinned
    [<Fact>]
    let ``accounts opened as needed keep the books, pinned`` () =
        forAll (theBank ())
        |> example
            [
                Branching.Open // pasted from the failure, as it printed it
                Branching.Deposit(Handle("account", 1), 1L)
                Branching.Transfer(
                    Handle("account", 1),
                    Handle("account", 1),
                    1L
                )
            ]
        |> tries 0
        |> check ()
    // end snippet

    // snippet: fsharp-stateful-handles-by-name
    [<Fact>]
    let ``a step by name takes the same reference`` () =
        forAll (theBank ())
        |> example
            [ // a union's case by name, as a run with a step by name pins it
                Step("Open")
                Step("Deposit", Handle("account", 1), 1L)
                Step("Open")
                Step("close", Handle("account", 2))
                Step("Transfer", Handle("account", 1), Handle("account", 1), 1L)
            ]
        |> tries 0
        |> check ()
    // end snippet
