// A stateful test in F#: an account's steps as a union, drawn by any, taken by one function, and
// an invariant the bug breaks, as the stateful testing page shows.
module Banking.AccountTests

open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

// snippet: fsharp-stateful-account
type Account() =
    member val Balance = 0 with get, set

    member account.Deposit amount =
        account.Balance <- account.Balance + amount

    /// A bug: it lets the balance go below zero.
    member account.Withdraw amount =
        account.Balance <- account.Balance - amount
// end snippet

// snippet: fsharp-stateful-steps
type Step =
    | Deposit of amount: int
    | Withdraw of amount: int

let take (account: Account) step =
    match step with
    | Deposit amount -> account.Deposit amount
    | Withdraw amount -> account.Withdraw amount

let amounts = integers () |> Domain.atLeast 1 |> Domain.atMost 100

let anyStep =
    oneOf [ amounts |> Domain.map Deposit; amounts |> Domain.map Withdraw ]
// end snippet

[<FailsOnPurpose("stateful")>]
// snippet: fsharp-stateful-check
[<Fact>]
let ``the balance never goes below zero`` () =
    steps Account
    |> Steps.each anyStep take
    |> Steps.invariant "never below zero" (fun account -> account.Balance >= 0)
    |> forAll
    |> check ()
// end snippet

[<Fact; FailsOnPurpose("stateful")>]
let ``a pinned run of steps`` () =
    // snippet: fsharp-stateful-pinned
    steps Account
    |> Steps.each anyStep take
    |> Steps.invariant "never below zero" (fun account -> account.Balance >= 0)
    |> forAll
    |> example [ Withdraw 1 ]
    |> check ()
// end snippet

[<Fact>]
let ``named steps with arguments`` () =
    // snippet: fsharp-stateful-named
    steps (fun () -> ResizeArray<int>())
    |> Steps.step "push" (integers ()) (fun stack item -> stack.Add item)
    |> Steps.step "clear" () (fun stack -> stack.Clear())
    |> Steps.invariant "never negative" (fun stack -> stack.Count >= 0)
    |> forAll
    |> check ()
// end snippet
