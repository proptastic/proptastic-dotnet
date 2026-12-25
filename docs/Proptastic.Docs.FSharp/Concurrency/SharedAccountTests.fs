// The concurrency guide in F#: an account whose withdrawal checks and takes under F#'s own lock
// in two goes, its steps on two threads, a pin, the fix, and the account followed against
// the same account taken one step at a time; then steps that await, and accounts steps open and later steps use.
module Concurrency.SharedAccountTests

open System.Collections.Generic
open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

// snippet: fsharp-concurrency-account
type SharedAccount(balance: int64) =
    let guard = obj ()
    let mutable balance = balance

    /// A bug: it checks the balance and takes the amount in two goes.
    member _.Withdraw(amount: int64) =
        if lock guard (fun () -> balance >= amount) then
            lock guard (fun () -> balance <- balance - amount)
            true
        else
            false

    member _.Balance = lock guard (fun () -> balance)
// end snippet

// snippet: fsharp-concurrency-fix
type HeldAccount(balance: int64) =
    let guard = obj ()
    let mutable balance = balance

    member _.Withdraw(amount: int64) =
        lock guard (fun () ->
            if balance >= amount then
                balance <- balance - amount
                true
            else
                false)

    member _.Balance = lock guard (fun () -> balance)
// end snippet

// snippet: fsharp-concurrency-steps
let amounts = integersOf<int64>() |> Domain.atLeast 1L |> Domain.atMost 100L

/// Withdrawals from an account <c>opened</c> makes, recording whether it paid each.
let withdrawals
    (opened: unit -> 'Account)
    (withdraw: 'Account -> int64 -> bool)
    =
    steps opened
    |> Steps.step "withdraw" amounts (fun account amount ->
        Steps.record (withdraw account amount))
// end snippet

let shared () =
    withdrawals (fun () -> SharedAccount 100L) (fun account amount ->
        account.Withdraw amount)
    |> Steps.invariant "the balance is never below zero" (fun account ->
        account.Balance >= 0L)

[<FailsOnPurpose("concurrency")>]
// snippet: fsharp-concurrency-check
[<Fact>]
let ``withdrawals at once keep the books`` () =
    forAll (shared ()) |> threads 2 |> check ()
// end snippet

[<FailsOnPurpose("concurrency")>]
// snippet: fsharp-concurrency-pinned
[<Fact>]
let ``withdrawals at once keep the books, pinned`` () =
    forAll (shared ())
    |> threads 2
    |> example
        [
            Steps.thread [ Step("withdraw", 60L) ]
            Steps.thread [ Step("withdraw", 60L) ]
        ]
    |> tries 0
    |> check ()
// end snippet

[<FailsOnPurpose("concurrency")>]
// snippet: fsharp-concurrency-follows
[<Fact>]
let ``withdrawals at once follow the account one step at a time`` () =
    withdrawals (fun () -> SharedAccount 100L) (fun account amount ->
        account.Withdraw amount)
    |> forAll
    |> threads 2
    |> follows (fun () -> SharedAccount 100L)
// end snippet

// snippet: fsharp-concurrency-fixed
[<Fact>]
let ``the fix keeps the books`` () =
    withdrawals (fun () -> HeldAccount 100L) (fun account amount ->
        account.Withdraw amount)
    |> Steps.invariant "the balance is never below zero" (fun account ->
        account.Balance >= 0L)
    |> forAll
    |> threads 2
    |> check ()
// end snippet

// snippet: fsharp-async-steps
type Shelf() =
    let titles = HashSet<string>()

    member _.Save(title: string) =
        task {
            do! System.Threading.Tasks.Task.Yield()
            titles.Add title |> ignore
        }

    member _.Has title = titles.Contains title

[<Fact>]
let ``a saved title is on the shelf`` () =
    steps Shelf
    |> Steps.stepAsync "save" (strings ()) (fun shelf title ->
        task {
            do! shelf.Save title
            Assert.True(shelf.Has title)
        })
    |> forAll
    |> check ()
// end snippet

// snippet: fsharp-stateful-handles
type Branch() =
    let balances = Dictionary<int64, int64>()

    member _.Open() =
        let account = int64 balances.Count + 1L
        balances[account] <- 0L
        account

    member _.Deposit(account, amount) =
        balances[account] <- balances[account] + amount

    member _.Close(account: int64) = balances.Remove account |> ignore

let bank () =
    let accounts = Steps.handles<int64> "account"

    steps Branch
    |> Steps.step "open" () (fun branch ->
        accounts.Keep(branch.Open()) |> ignore)
    |> Steps.step "deposit" (accounts, amounts) (fun branch account amount ->
        branch.Deposit(account, amount))
    |> Steps.step "close" accounts (fun branch account ->
        branch.Close account
        accounts.Drop account)

[<Fact>]
let ``accounts opened as needed keep the books`` () =
    forAll (bank ()) |> check ()
// end snippet

// snippet: fsharp-stateful-handles-pinned
[<Fact>]
let ``accounts opened as needed keep the books, pinned`` () =
    forAll (bank ())
    |> example [ Step("open"); Step("deposit", Handle("account", 1), 1L) ]
    |> tries 0
    |> check ()
// end snippet
