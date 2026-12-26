// The follow-a-model guide in F#: the desk's decision follows a model run as a process of its own,
// which finds the order that exactly fills the limit.
module DeskOrders.DeskFollowsTheModelTests

open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

// snippet: fsharp-follows-orders
/// Orders whose limit is drawn near what they'd hold, so one that
/// exactly fills it comes up.
let orders =
    domain {
        let! held =
            integersOf<int64>() |> Domain.atLeast 0L |> Domain.atMost 100L

        and! quantity =
            integersOf<int64>() |> Domain.atLeast 1L |> Domain.atMost 20L

        and! slack =
            integersOf<int64>() |> Domain.atLeast -2L |> Domain.atMost 2L

        return
            {
                Held = held
                Quantity = quantity
                Limit = held + quantity + slack
            }
    }
// end snippet

// snippet: fsharp-follows-check
/// The desk's model, a program of the docs' own.
let deskModel = command "dotnet" [ "models/desk/DeskModel.dll" ]

/// What the desk says of an order: the answer the model is asked for.
let approves order =
    Desk.canExecute order.Held order.Quantity order.Limit

[<FailsOnPurpose("follows")>]
[<Fact>]
let ``the desk follows the model`` () =
    forAll orders |> follows (deskModel, approves)
// end snippet

// snippet: fsharp-follows-unreachable
/// Orders far below their limit: none can breach it.
let smallOrders =
    domain {
        let! held =
            integersOf<int64>() |> Domain.atLeast 0L |> Domain.atMost 10L

        and! quantity =
            integersOf<int64>() |> Domain.atLeast 1L |> Domain.atMost 10L

        return
            {
                Held = held
                Quantity = quantity
                Limit = 1_000L
            }
    }

[<Fact>]
let ``small orders all fit`` () =
    forAll smallOrders
    |> unreachable "breach" "these orders are all far below the limit"
    |> follows (deskModel, approves)
// end snippet
