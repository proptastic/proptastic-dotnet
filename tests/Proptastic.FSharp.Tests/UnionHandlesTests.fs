/// Steps as a union's cases holding handles the run kept: shown by name and pinned as Handle,
/// skipped where a handle isn't live, and pinned by name where a run mixes the two.
module Proptastic.FSharp.Tests.UnionHandlesTests

open System
open System.Collections.Generic
open Proptastic
open Proptastic.FSharp
open Xunit

/// A bank whose accounts are numbered as they open: a transfer reads both balances before it
/// writes either, so one to the same account pays it twice.
type Bank() =
    let balances = Dictionary<int64, int64>()
    let mutable held = 0L

    member _.Open() =
        let number = int64 balances.Count + 1L
        balances[number] <- 0L
        number

    member _.Deposit(account, amount) =
        balances[account] <- balances[account] + amount
        held <- held + amount

    member _.Transfer(from, into, amount) =
        let fromBalance = balances[from]
        let intoBalance = balances[into]

        if fromBalance >= amount then
            balances[from] <- fromBalance - amount
            balances[into] <- intoBalance + amount

    member _.Close account =
        held <- held - balances[account]
        balances.Remove account |> ignore

    member _.Conserved() = Seq.sum balances.Values = held

type Branching =
    | Open
    | Deposit of account: Handle * amount: int64
    | Transfer of from: Handle * into: Handle * amount: int64

// Over rule 16's 25 lines when the limit came: recorded, to split.
// fsharplint:disable-next-line MaxLinesInFunction
let private bank () =
    let accounts = Steps.handles<int64> "account"
    let amounts = integersOf<int64>() |> Domain.atLeast 1L |> Domain.atMost 10L

    let branching =
        oneOf
            [
                elements [ Open ]
                domain {
                    let! account = Domain.ofHandles accounts
                    and! amount = amounts
                    return Deposit(account, amount)
                }
                domain {
                    let! from = Domain.ofHandles accounts
                    and! into = Domain.ofHandles accounts
                    and! amount = amounts
                    return Transfer(from, into, amount)
                }
            ]

    steps Bank
    |> Steps.each branching (fun bank step ->
        match step with
        | Open -> accounts.Keep(bank.Open()) |> ignore
        | Deposit(account, amount) -> bank.Deposit(accounts[account], amount)
        | Transfer(from, into, amount) -> bank.Transfer(accounts[from], accounts[into], amount))
    |> Steps.invariant "money is conserved" (fun bank -> bank.Conserved())

[<Fact>]
let ``union steps hold handles the run kept, shown by name and pinned as Handle`` () =
    let report =
        Failures.report (fun () -> forAll (bank ()) |> seed 0x5eedUL |> check ())

    Assert.Contains(
        "1. var account1 = Open\n    2. Deposit (account1, 1)\n    3. Transfer (account1, account1, 1)",
        report
    )

    Assert.Contains("Transfer (Handle(\"account\", 1), Handle(\"account\", 1), 1L);", report)

    let pinned =
        Failures.report (fun () ->
            forAll (bank ())
            |> example
                [
                    Open
                    Deposit(Handle("account", 1), 1L)
                    Transfer(Handle("account", 1), Handle("account", 1), 1L)
                ]
            |> tries 0
            |> check ())

    Assert.Contains("failed on example 1 of 1", pinned)

[<Fact>]
let ``a union step holding a handle that isn't live is skipped`` () =
    forAll (bank ())
    |> example [ Deposit(Handle("account", 1), 1L); Open; Deposit(Handle("account", 2), 1L) ]
    |> tries 0
    |> check ()

[<Fact>]
let ``a union's Handle field any draws is refused until it's given its handles`` () =
    let refused =
        Assert.Throws<ArgumentException>(fun () ->
            steps Bank |> Steps.each (any<Branching>()) (fun _ _ -> ()) |> ignore)

    Assert.StartsWith(
        "proptastic: the field account holds a Handle, so give it its handles: Domain.withMember",
        refused.Message
    )

    let accounts = Steps.handles<int64> "account"

    let given =
        any<Branching>()
        |> Domain.withMember
            <@
                function
                | Deposit(account = account) -> account
                | _ -> Handle("account", 0)
            @>
            (Domain.ofHandles accounts)

    let stillRefused =
        Assert.Throws<ArgumentException>(fun () -> steps Bank |> Steps.each given (fun _ _ -> ()) |> ignore)

    Assert.StartsWith("proptastic: the field from holds a Handle", stillRefused.Message)

[<Fact>]
let ``handles outside steps are refused`` () =
    let refused =
        Assert.Throws<InvalidOperationException>(fun () ->
            forAll (Domain.ofHandles (Steps.handles<int64> "account")) |> check ignore)

    Assert.Contains("are drawn by steps", refused.Message)

// Over rule 16's 25 lines when the limit came: recorded, to split.
// fsharplint:disable-next-line MaxLinesInFunction
[<Fact>]
let ``a step by name names a union's case, and a run that mixes them pins every step by name`` () =
    let accounts = Steps.handles<int64> "account"

    let mixed =
        bank ()
        |> Steps.step "close" accounts (fun bank account ->
            bank.Close account
            accounts.Drop account)

    let report =
        Failures.report (fun () ->
            forAll mixed
            |> example
                [
                    Step("Open")
                    Step("Deposit", Handle("account", 1), 1L)
                    Step("Open")
                    Step("close", Handle("account", 2))
                    Step("Transfer", Handle("account", 1), Handle("account", 1), 1L)
                ]
            |> tries 0
            |> check ())

    Assert.Contains("failed on example 1 of 1", report)
    Assert.Contains("5. Transfer (account1, account1, 1)", report)

    let closing =
        bank ()
        |> Steps.step "close" accounts (fun _ account -> Assert.True(account < 0L, "an account never closes"))

    let drawn = Failures.report (fun () -> forAll closing |> seed 0x5eedUL |> check ())

    Assert.Contains("|> example [Step(\"Open\"); Step(\"close\", Handle(\"account\", 1))]", drawn)
    Assert.Contains("// typed pins come from steps as a union, Steps.each", drawn)

    let replayed =
        Failures.report (fun () ->
            forAll closing
            |> example [ Step("Open"); Step("close", Handle("account", 1)) ]
            |> tries 0
            |> check ())

    Assert.Contains("an account never closes", replayed)

[<Fact>]
let ``a step by name that names no case is refused`` () =
    let refused =
        Assert.Throws<ArgumentException>(fun () ->
            forAll (bank ()) |> example [ Step("Deposit", 1L) ] |> tries 0 |> check ())

    Assert.Equal("proptastic: there's no step called \"Deposit\"", refused.Message)
