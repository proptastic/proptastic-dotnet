// A bank of numbered accounts opened as they're needed, and the branch that checks it.
namespace Books

open System.Collections.Generic
open Proptastic.FSharp

// snippet: fsharp-stateful-numbered-bank
/// A bank whose accounts are opened as they're needed, each with a
/// number of its own: a transfer reads both balances before it writes
/// either, so a transfer to the same account pays it twice.
type NumberedBank() =
    let balances = Dictionary<int64, int64>()
    let mutable next = 1L

    let balance account =
        match balances.TryGetValue account with
        | true, cents -> cents
        | false, _ -> 0L

    member _.Open() =
        let number = next
        next <- next + 1L
        balances[number] <- 0L
        number

    member _.Deposit(account, amount) =
        balances[account] <- balance account + amount

    member _.Transfer(from, into, amount) =
        let fromBalance = balance from
        let intoBalance = balance into

        if fromBalance >= amount then
            balances[from] <- fromBalance - amount
            balances[into] <- intoBalance + amount

    /// Closes the account, paying out what's in it.
    member _.Close account =
        let paid = balance account
        balances.Remove account |> ignore
        paid
    // end snippet

    member _.Total() = Seq.sum balances.Values

// snippet: fsharp-stateful-branch
/// The bank under test, and what it should hold: paid in, less paid out.
type Branch() =
    let mutable held = 0L

    member val Bank = NumberedBank()

    member branch.Open() = branch.Bank.Open()

    member branch.Deposit(account, amount) =
        branch.Bank.Deposit(account, amount)
        held <- held + amount

    member branch.Transfer(from, into, amount) =
        branch.Bank.Transfer(from, into, amount)

    member branch.Close account =
        held <- held - branch.Bank.Close account

    member branch.MoneyIsConserved() = branch.Bank.Total() = held

    override branch.ToString() =
        $"holds {branch.Bank.Total()}, should hold {held}"
// end snippet

// snippet: fsharp-stateful-branching
/// A branch's steps: Open keeps an account, the others hold one.
[<RequireQualifiedAccess>]
type Branching =
    | Open
    | Deposit of account: Handle * amount: int64
    // into may be the same account as from
    | Transfer of from: Handle * into: Handle * amount: int64

module Branching =
    /// Takes the step on the branch, each handle the account it names.
    let take (accounts: Proptastic.Handles<int64>) (branch: Branch) step =
        match step with
        | Branching.Open -> accounts.Keep(branch.Open()) |> ignore
        | Branching.Deposit(account, amount) ->
            branch.Deposit(accounts[account], amount)
        | Branching.Transfer(from, into, amount) ->
            branch.Transfer(accounts[from], accounts[into], amount)
// end snippet
