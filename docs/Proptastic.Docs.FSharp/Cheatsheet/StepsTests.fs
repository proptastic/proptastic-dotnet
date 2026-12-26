// The cheatsheet's steps in F#: a bank that lets an account go below zero, its steps by name with
// the accounts it opens kept as handles, and a counter that lets its lock go between a read and a
// write, on two threads.
[<Proptastic.Docs.Support.FailsOnPurpose("cheatsheet")>]
module Cheatsheet.StepsTests

open System.Collections.Generic
open Proptastic.FSharp
open Proptastic.Sync
open Xunit

/// A bank that lets an account go below zero: its withdraw never checks the balance.
type Bank() =
    let balances = SortedDictionary<int64, int64>()

    member _.Open() =
        let account = int64 balances.Count + 1L
        balances[account] <- 0L
        account

    member _.Deposit(account, amount) =
        balances[account] <- balances[account] + amount

    member _.Withdraw(account, amount) =
        balances[account] <- balances[account] - amount

    /// Whether every balance is zero or more.
    member _.NoneBelowZero() =
        balances.Values |> Seq.forall (fun held -> held >= 0L)

    /// The balances, "account 1 holds -1": what a failure shows after its last step.
    override _.ToString() =
        balances
        |> Seq.map (fun account ->
            $"account {account.Key} holds {account.Value}")
        |> String.concat ", "

let amounts = integersOf<int64>() |> Domain.atLeast 1L |> Domain.atMost 100L

// snippet: fsharp-cheatsheet-built-steps
let built () =
    let accounts = Steps.handles<int64> "account"

    steps Bank
    |> Steps.step "open" () (fun bank -> accounts.Keep(bank.Open()) |> ignore)
    |> Steps.step "deposit" (accounts, amounts) (fun bank account amount ->
        bank.Deposit(account, amount))
    |> Steps.step "withdraw" (accounts, amounts) (fun bank account amount ->
        bank.Withdraw(account, amount))
    |> Steps.invariant "never below zero" (fun bank -> bank.NoneBelowZero())
// end snippet

// snippet: fsharp-cheatsheet-built-check
[<Fact>]
let ``the bank keeps its books`` () = forAll (built ()) |> check ()
// end snippet

[<Fact>]
let ``the bank keeps its books, pinned`` () =
    // snippet: fsharp-cheatsheet-built-pinned
    forAll (built ())
    // pasted
    |> example [ Step("open"); Step("withdraw", Handle("account", 1), 1L) ]
    |> check ()
// end snippet

/// A counter that reads and writes under its lock, but lets it go in between.
type Counter(guard: Lock) =
    let mutable count = 0L

    /// The next number: one more than the last.
    member _.Next() =
        let seen = lock guard (fun () -> count)
        lock guard (fun () -> count <- seen + 1L)
        seen + 1L

// snippet: fsharp-cheatsheet-threads
let aCounter () =
    steps (fun () -> Counter(Steps.lock "counter"))
    |> Steps.step "next" () (fun counter -> Steps.record (counter.Next()))
// end snippet

// snippet: fsharp-cheatsheet-threads-check
[<Fact>]
let ``each next is new`` () =
    forAll (aCounter ()) |> threads 2 |> check ()
// end snippet
