// The concurrency guide in F#: an account whose withdrawal checks and takes under a named lock in
// two goes, its steps on two threads, a pin, the fix, and an account followed against a plain one;
// then steps that await, and accounts steps open and later steps use.
module Concurrency.SharedAccountTests

open System.Collections.Generic
open Proptastic.Docs.Support
open Proptastic.FSharp
open Proptastic.Sync
open Xunit

// snippet: fsharp-concurrency-account
/// What the account's callers use, from any thread.
type IAccount =
    abstract Deposit: amount: int64 -> unit
    /// Takes amount out if the balance covers it: whether it did.
    abstract Withdraw: amount: int64 -> bool
    abstract Balance: int64

/// The account as the guide inherits it: every read and write of the balance
/// holds the lock. A bug: a withdrawal checks and takes in two goes.
type SharedAccount(balance: int64, guard: Lock) =
    let mutable balance = balance

    new(balance) = SharedAccount(balance, Steps.lock "account")

    interface IAccount with
        member _.Withdraw amount =
            if lock guard (fun () -> balance >= amount) then
                lock guard (fun () -> balance <- balance - amount)
                true
            else
                false

        member _.Deposit amount =
            lock guard (fun () -> balance <- balance + amount)

        member _.Balance = lock guard (fun () -> balance)
// end snippet

// snippet: fsharp-concurrency-fix
/// The fix: a withdrawal holds the lock from its check to its take.
type HeldAccount(balance: int64, guard: Lock) =
    let mutable balance = balance

    interface IAccount with
        member _.Withdraw amount =
            lock guard (fun () ->
                if balance >= amount then
                    balance <- balance - amount
                    true
                else
                    false)

        member _.Deposit amount =
            lock guard (fun () -> balance <- balance + amount)

        member _.Balance = lock guard (fun () -> balance)
// end snippet

// snippet: fsharp-concurrency-trusting
/// An account that never checks: a withdrawal is always paid.
type TrustingAccount(balance: int64, guard: Lock) =
    let mutable balance = balance

    interface IAccount with
        member _.Withdraw amount =
            lock guard (fun () ->
                balance <- balance - amount
                true)

        member _.Deposit amount =
            lock guard (fun () -> balance <- balance + amount)

        member _.Balance = lock guard (fun () -> balance)
// end snippet

// snippet: fsharp-concurrency-model
/// What an account should do, for one thread at a time.
type PlainAccount(balance: int64) =
    let mutable balance = balance

    interface IAccount with
        member _.Deposit amount = balance <- balance + amount

        member _.Withdraw amount =
            if balance >= amount then
                balance <- balance - amount
                true
            else
                false

        member _.Balance = balance
// end snippet

// snippet: fsharp-concurrency-tests
[<Fact>]
let ``a withdrawal the balance covers is taken`` () =
    let account = SharedAccount 100L :> IAccount
    Assert.True(account.Withdraw 60L)
    Assert.Equal(40L, account.Balance)

[<Fact>]
let ``a withdrawal past the balance is refused`` () =
    let account = SharedAccount 100L :> IAccount
    Assert.True(account.Withdraw 60L)
    Assert.False(account.Withdraw 60L)
    Assert.Equal(40L, account.Balance)
// end snippet

// snippet: fsharp-concurrency-steps
let amounts = integersOf<int64>() |> Domain.atLeast 1L |> Domain.atMost 100L

/// Steps on an account that opened makes, guarded by a lock.
let anAccount (opened: Lock -> #IAccount) =
    steps (fun () -> opened (Steps.lock "account") :> IAccount)
    |> Steps.step "deposit" amounts (fun account amount ->
        account.Deposit amount)
    |> Steps.step "withdraw" amounts (fun account amount ->
        // records whether the account paid it
        Steps.record (account.Withdraw amount))
// end snippet

[<FailsOnPurpose("concurrency")>]
// snippet: fsharp-concurrency-check
[<Fact>]
let ``withdrawals at once keep the books`` () =
    forAll (anAccount (fun guard -> SharedAccount(100L, guard)))
    |> threads 2
    |> check ()
// end snippet

[<FailsOnPurpose("concurrency")>]
// snippet: fsharp-concurrency-pinned
[<Fact>]
let ``withdrawals at once keep the books, pinned`` () =
    forAll (anAccount (fun guard -> SharedAccount(100L, guard)))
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
// snippet: fsharp-concurrency-first
[<Fact>]
let ``withdrawals from an empty account keep the books`` () =
    forAll (anAccount (fun guard -> SharedAccount(0L, guard)))
    |> threads 2
    |> check ()
// end snippet

[<FailsOnPurpose("concurrency")>]
// snippet: fsharp-concurrency-follows
[<Fact>]
let ``withdrawals at once follow a plain account`` () =
    forAll (anAccount (fun guard -> TrustingAccount(100L, guard)))
    |> threads 2
    |> follows (fun () -> PlainAccount 100L :> IAccount)
// end snippet

// snippet: fsharp-concurrency-fixed
[<Fact>]
let ``the fix keeps the books`` () =
    forAll (anAccount (fun guard -> HeldAccount(100L, guard)))
    |> threads 2
    |> example
        [
            Steps.thread [ Step("withdraw", 60L) ]
            Steps.thread [ Step("withdraw", 60L) ]
        ]
    |> check ()
// end snippet

// snippet: fsharp-concurrency-follows-fixed
[<Fact>]
let ``the fix follows a plain account`` () =
    forAll (anAccount (fun guard -> HeldAccount(100L, guard)))
    |> threads 2
    |> follows (fun () -> PlainAccount 100L :> IAccount)
// end snippet

// snippet: fsharp-async-titles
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

// snippet: fsharp-concurrency-branch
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

// snippet: fsharp-concurrency-branch-pinned
[<Fact>]
let ``accounts opened as needed keep the books, pinned`` () =
    forAll (bank ())
    |> example [ Step("open"); Step("deposit", Handle("account", 1), 1L) ]
    |> tries 0
    |> check ()
// end snippet
