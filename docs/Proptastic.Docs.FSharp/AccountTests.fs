// A stateful test in F#: an account's steps as a union, drawn by any, taken by one function, and
// an invariant the bug breaks, as the stateful testing page shows; and a cart's named steps,
// whose total a bug in any of them would break.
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
// snippet: fsharp-stateful-account-check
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
    // snippet: fsharp-stateful-account-pinned
    steps Account
    |> Steps.each anyStep take
    |> Steps.invariant "never below zero" (fun account -> account.Balance >= 0)
    |> forAll
    |> example [ Withdraw 1 ]
    |> check ()
// end snippet

// snippet: fsharp-stateful-cart
type Cart() =
    let prices = ResizeArray<int>()
    member val Total = 0 with get, set
    member _.Prices = List.ofSeq prices

    member cart.Add(price, count) =
        for _ in 1..count do
            prices.Add price

        cart.Total <- cart.Total + price * count

    member cart.Remove price =
        if prices.Remove price then
            cart.Total <- cart.Total - price

    member cart.Clear() =
        prices.Clear()
        cart.Total <- 0

// end snippet

[<Fact>]
let ``the total is the prices' sum`` () =
    // snippet: fsharp-stateful-named
    let prices = integers () |> Domain.atLeast 0 |> Domain.atMost 1000
    let counts = integers () |> Domain.atLeast 1 |> Domain.atMost 5

    steps Cart
    |> Steps.step "add" (prices, counts) (fun cart price count ->
        cart.Add(price, count))
    |> Steps.step "remove" prices (fun cart price -> cart.Remove price)
    |> Steps.step "clear" () (fun cart -> cart.Clear())
    |> Steps.invariant "the total is the prices' sum" (fun cart ->
        cart.Total = List.sum cart.Prices)
    |> forAll
    |> check ()
// end snippet
