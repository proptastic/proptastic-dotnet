/// Steps on threads from F#: an account whose withdrawal checks and takes in two goes, under a
/// named lock and under F#'s own lock; the fix; a pin in F#'s form; and a run followed against a
/// plain account. The build step rewrites this assembly, so F#'s lock is a point a schedule sees.
module Proptastic.FSharp.Tests.ThreadsTests

open System
open Proptastic
open Proptastic.FSharp
open Xunit

/// An account guarded by a named lock, which checks the balance and takes the amount in two
/// goes when <paramref name="racing"/>, and in one when not.
type Account(balance: int64, guard: Proptastic.Sync.Lock, racing: bool) =
    let mutable balance = balance

    let held (body: unit -> 'T) =
        guard.Enter()

        try
            body ()
        finally
            guard.Exit()

    member _.Withdraw(amount: int64) =
        if racing then
            if held (fun () -> balance >= amount) then
                held (fun () -> balance <- balance - amount)
                true
            else
                false
        else
            held (fun () ->
                if balance >= amount then
                    balance <- balance - amount
                    true
                else
                    false)

    member _.Balance = held (fun () -> balance)

/// The same account under F#'s own lock, which the build step makes a point a schedule sees.
type Purse(balance: int64) =
    let guard = obj ()
    let mutable balance = balance

    member _.Withdraw(amount: int64) =
        if lock guard (fun () -> balance >= amount) then
            lock guard (fun () -> balance <- balance - amount)
            true
        else
            false

/// What an account should do, one step at a time.
type Plain(balance: int64) =
    let mutable balance = balance

    member _.Withdraw(amount: int64) =
        if balance >= amount then
            balance <- balance - amount
            true
        else
            false

let private amounts = integersOf<int64>() |> Domain.atLeast 1L |> Domain.atMost 100L

let private accounts racing =
    steps (fun () -> Account(100L, Steps.lock "account", racing))
    |> Steps.step "withdraw" amounts (fun account amount -> Steps.record (account.Withdraw amount))
    |> Steps.invariant "the balance is never below zero" (fun account -> account.Balance >= 0L)

[<Fact>]
let ``withdrawals at once that check and take in two goes fail, pinned as F# pins threads`` () =
    let report =
        Failures.report (fun () -> forAll (accounts true) |> threads 2 |> seed 0x5eedUL |> check ())

    // The pin as printed, and below, the same text compiled: F#'s Steps.thread and Step, nothing opened.
    Assert.Contains(
        """|> example [Steps.thread [Step("withdraw", 1L)]; Steps.thread [Step("withdraw", 100L)]]""",
        report
    )

    // Steps on threads pinned by name say a union's cases would pin as themselves.
    Assert.Contains("// typed pins come from steps as a union, Steps.each", report)

    let pinned =
        Failures.report (fun () ->
            forAll (accounts true)
            |> threads 2
            |> example
                [
                    Steps.thread [ Step("withdraw", 1L) ]
                    Steps.thread [ Step("withdraw", 100L) ]
                ]
            |> tries 0
            |> check ())

    Assert.Contains("the balance is never below zero", pinned)

[<Fact>]
let ``a pin of threads runs as it's written`` () =
    let report =
        Failures.report (fun () ->
            forAll (accounts true)
            |> threads 2
            |> example
                [
                    Steps.thread [ Step("withdraw", 60L) ]
                    Steps.thread [ Step("withdraw", 60L) ]
                ]
            |> tries 0
            |> check ())

    Assert.Contains("the balance is never below zero", report)

[<Fact>]
let ``steps first run before the threads`` () =
    let report =
        Failures.report (fun () ->
            forAll (accounts true)
            |> threads 2
            |> example
                [
                    Steps.first [ Step("withdraw", 50L) ]
                    Steps.thread [ Step("withdraw", 30L) ]
                    Steps.thread [ Step("withdraw", 30L) ]
                ]
            |> tries 0
            |> check ())

    Assert.Contains("withdraw(50)", report)

[<Fact>]
let ``the fix keeps the books`` () =
    forAll (accounts false)
    |> threads 2
    |> example
        [
            Steps.thread [ Step("withdraw", 60L) ]
            Steps.thread [ Step("withdraw", 60L) ]
        ]
    |> tries 20
    |> check ()

[<Fact>]
let ``F#'s own lock is a point a schedule sees`` () =
    let purses =
        steps (fun () -> Purse 100L)
        |> Steps.step "withdraw" amounts (fun purse amount -> Steps.record (purse.Withdraw amount))

    let report =
        Failures.report (fun () -> forAll purses |> threads 2 |> seed 0x5eedUL |> follows (fun () -> Purse 100L))

    Assert.Contains("Steps.thread", report)

[<Fact>]
let ``the answers steps record follow a plain state's`` () =
    let plain =
        steps (fun () -> Plain 100L)
        |> Steps.step "withdraw" amounts (fun account amount -> Steps.record (account.Withdraw amount))

    forAll plain |> threads 1 |> tries 10 |> follows (fun () -> Plain 100L)

[<Fact>]
let ``a race against a plain state fails following it`` () =
    let report =
        Failures.report (fun () ->
            forAll (accounts true)
            |> threads 2
            |> example
                [
                    Steps.thread [ Step("withdraw", 60L) ]
                    Steps.thread [ Step("withdraw", 60L) ]
                ]
            |> tries 0
            |> follows (fun () -> Account(100L, Steps.lock "account", false)))

    Assert.Contains("withdraw", report)

[<Fact>]
let ``record off threads does nothing`` () = Steps.record true

[<Fact>]
let ``threads refuses a count past the most`` () =
    Assert.Throws<ArgumentException>(fun () -> forAll (accounts false) |> threads 0 |> check ())
    |> ignore

[<Fact>]
let ``this assembly is rewritten, so its F# code switches`` () =
    let rewritten =
        typeof<Purse>.Assembly.GetCustomAttributes(true)
        |> Array.exists (fun attribute -> attribute.GetType().Name = "SwitchPointsAttribute")

    Assert.True rewritten

/// A counter on Proptastic.Sync's atomics, each hit giving the count it made: one that reads,
/// then writes, and one that adds.
type Hits(adds: bool) =
    let count = Proptastic.Sync.Atomic<int64>(0L)

    member _.Hit() =
        if adds then
            Proptastic.Sync.Atomics.Increment count
        else
            let seen = count.Read()
            Proptastic.Sync.Switch.Here()
            count.Write(seen + 1L)
            seen + 1L

let private hits adds =
    steps (fun () -> Hits adds)
    |> Steps.step "hit" () (fun counter -> Steps.record (counter.Hit()))

[<Fact>]
let ``Proptastic.Sync's atomics and switch points are F#'s as they are`` () =
    let report =
        Failures.report (fun () ->
            forAll (hits false)
            |> threads 2
            |> example [ Steps.thread [ Step("hit") ]; Steps.thread [ Step("hit") ] ]
            |> tries 0
            |> follows (fun () -> Hits true))

    Assert.Contains("hit", report)

    forAll (hits true) |> threads 2 |> tries 10 |> follows (fun () -> Hits true)

/// What every run's steps count, outside their state, so no schedule resets it.
let mutable private taken = 0

/// Counts one more in <c>taken</c>: a step that wrote it itself would be PT0014, which reads the
/// step's own body, not what it calls.
let private counted () =
    taken <- taken + 1
    taken

[<Fact>]
let ``steps that share state outside theirs say so when none overlapped`` () =
    let counted =
        steps (fun () -> obj ())
        |> Steps.step "next" () (fun _ -> Steps.record (counted ()))

    let report =
        Failures.report (fun () ->
            forAll counted
            |> threads 2
            |> example [ Steps.thread [ Step("next") ]; Steps.thread [ Step("next") ] ]
            |> tries 0
            |> check ())

    Assert.Contains(
        "  no two of the threads' steps overlapped, yet run again in that order they ended otherwise: they\n"
        + "  use something outside their state, such as what every run shares, a clock, a random number or the\n"
        + "  thread they run on\n",
        report
    )

/// A counter declared in the tests' own assembly, as a test project may hold the code it tests:
/// unguarded, and calling nothing of proptastic's.
type OwnLedger() =
    let mutable count = 0

    member _.Bump() =
        count <- count + 1
        count

[<Fact>]
let ``a plain field of a class the tests declare is a race named where it paused`` () =
    let ledgers =
        steps (fun () -> OwnLedger())
        |> Steps.step "bump" () (fun ledger -> Steps.record (ledger.Bump()))

    let report =
        Failures.report (fun () ->
            forAll ledgers
            |> threads 2
            |> example [ Steps.thread [ Step("bump") ]; Steps.thread [ Step("bump") ] ]
            |> tries 0
            |> check ())

    Assert.Matches(@"paused before it (reads|writes) OwnLedger\.count at ThreadsTests\.fs:\d+", report)

/// Two threads that each count by <paramref name="next"/> in a ref cell the steps make, which
/// the code under test reads then writes: the report of the race found.
let private raced (next: int ref -> int) =
    let counters =
        steps (fun () -> ref 0)
        |> Steps.step "next" () (fun count -> Steps.record (next count))

    Failures.report (fun () ->
        forAll counters
        |> threads 2
        |> example [ Steps.thread [ Step("next") ]; Steps.thread [ Step("next") ] ]
        |> tries 0
        |> check ())

[<Fact>]
let ``a race through a ref cell in the code under test is found, however F# reads and writes it`` () =
    for next in
        [
            RefCellSample.Counters.byValue
            RefCellSample.Counters.byContents
            RefCellSample.Counters.byOperators
            RefCellSample.Counters.byIncr
        ] do
        Assert.StartsWith("no order of the threads' steps, one at a time, gives what they saw", raced next)

/// Two accounts a transfer locks one inside the other with F#'s lock, each lock in a closure:
/// the order differs by direction, so two transfers at once can deadlock.
type Transfers() =
    let london = obj ()
    let newYork = obj ()

    member _.ToNewYork() =
        lock london (fun () -> lock newYork (fun () -> ()))

    member _.ToLondon() =
        lock newYork (fun () -> lock london (fun () -> ()))

[<Fact>]
let ``F#'s lock in a closure is named by the field that holds it`` () =
    let transfers =
        steps (fun () -> Transfers())
        |> Steps.step "to New York" amounts (fun transfers _ -> transfers.ToNewYork())
        |> Steps.step "to London" amounts (fun transfers _ -> transfers.ToLondon())

    let report =
        Failures.report (fun () -> forAll transfers |> threads 2 |> seed 0x5eedUL |> check ())

    Assert.Contains("monitor of Transfers.london", report)
    Assert.Contains("monitor of Transfers.newYork", report)
    Assert.DoesNotContain("monitor of Object", report)
