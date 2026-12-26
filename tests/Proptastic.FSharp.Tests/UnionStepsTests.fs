/// Steps as a union's cases, Steps.each's, as C#'s typed steps are: pinned on threads as the
/// cases, each case with a precondition of its own, and drawn by any with a case's field given a
/// domain of its own.
module Proptastic.FSharp.Tests.UnionStepsTests

open System
open System.Collections.Generic
open Proptastic
open Proptastic.FSharp
open Xunit

/// Two books under their own locks, locked in the order a move names them.
type Books() =
    let london = Steps.lock "London"
    let newYork = Steps.lock "NewYork"

    let named name =
        if name = "London" then london else newYork

    member _.Move(from: string, into: string) =
        if from <> into then
            let first = named from
            let second = named into
            first.Enter()

            try
                second.Enter()
                second.Exit()
            finally
                first.Exit()

type Booking = Move of from: string * into: string * quantity: int64

let private bookNames = elements [ "London"; "NewYork" ]

let private moves =
    steps Books
    |> Steps.each
        (domain {
            let! from = bookNames
            and! into = bookNames
            and! quantity = integersOf<int64>() |> Domain.atLeast 1L |> Domain.atMost 20L
            return Move(from, into, quantity)
        })
        (fun books (Move(from, into, _)) -> books.Move(from, into))

[<Fact>]
let ``union steps on threads pin as the union's cases, which run as written`` () =
    let report =
        Failures.report (fun () -> forAll moves |> threads 2 |> seed 0x5eedUL |> check ())

    // The pin as printed, and below, the same text compiled: the cases in Steps.thread.
    Assert.Contains(
        """|> example [
        Steps.thread [Move ("NewYork", "London", 1L)];
        Steps.thread [Move ("London", "NewYork", 1L)];
    ]""",
        report
    )

    let pinned =
        Failures.report (fun () ->
            forAll moves
            |> threads 2
            |> example
                [
                    Steps.thread [ Move("NewYork", "London", 1L) ]
                    Steps.thread [ Move("London", "NewYork", 1L) ]
                ]
            |> tries 0
            |> check ())

    Assert.StartsWith("deadlock: thread 1 holds \"NewYork\", waits for \"London\"", pinned)
    Assert.Contains("failed on example 1 of 1", pinned)

[<Fact>]
let ``steps first and on threads take the union's cases`` () =
    let report =
        Failures.report (fun () ->
            forAll moves
            |> threads 2
            |> example
                [
                    Steps.first [ Move("London", "London", 1L) ]
                    Steps.thread [ Move("London", "NewYork", 1L) ]
                    Steps.thread [ Move("NewYork", "London", 1L) ]
                ]
            |> tries 0
            |> check ())

    Assert.Contains("Move (\"London\", \"London\", 1L)", report)

[<Fact>]
let ``a union's case pinning steps by name is refused, as on one thread`` () =
    let named =
        steps Books
        |> Steps.step "move" (bookNames, bookNames) (fun books from into -> books.Move(from, into))

    let refused =
        Assert.Throws<ArgumentException>(fun () ->
            forAll named
            |> threads 2
            |> example [ Steps.thread [ Move("London", "NewYork", 1L) ]; Steps.thread [] ]
            |> check ())

    Assert.StartsWith("proptastic: an example of these steps is Step(", refused.Message)

/// A stack whose pop fails when it's empty.
type Op =
    | Push of int
    | Pop

let private take (stack: Stack<int>) op =
    match op with
    | Push item -> stack.Push item
    | Pop -> stack.Pop() |> ignore

[<Fact>]
let ``onlyWhen after each takes a precondition on the state and the case`` () =
    steps Stack<int>
    |> Steps.each (any<Op>()) take
    |> Steps.onlyWhen (fun stack op ->
        match op with
        | Pop -> stack.Count > 0
        | Push _ -> true)
    |> forAll
    |> tries 300
    |> check ()

[<Fact>]
let ``a case its precondition skips isn't in the steps a failure shows`` () =
    let report =
        Failures.report (fun () ->
            steps Stack<int>
            |> Steps.each (any<Op>()) take
            |> Steps.onlyWhen (fun stack op ->
                match op with
                | Pop -> stack.Count > 0
                | Push _ -> true)
            |> Steps.invariant "at most one item" (fun stack -> stack.Count <= 1)
            |> forAll
            |> example [ Pop; Push 1; Pop; Push 2; Push 3 ]
            |> tries 0
            |> check ())

    Assert.Contains("1. Push 1\n    2. Pop\n    3. Push 2\n    4. Push 3", report)

[<Fact>]
let ``a precondition on the state alone after each is refused, naming the per-case form`` () =
    let refused =
        Assert.Throws<ArgumentException>(fun () ->
            steps Stack<int>
            |> Steps.each (any<Op>()) take
            |> Steps.onlyWhen (fun stack -> stack.Count > 0)
            |> forAll
            |> check ())

    Assert.Equal(
        "proptastic: a precondition of steps as values is on the step drawn too: Steps.onlyWhen (fun state step -> …)",
        refused.Message
    )

[<Fact>]
let ``a precondition on the case for steps by name is refused`` () =
    let refused =
        Assert.Throws<ArgumentException>(fun () ->
            steps Stack<int>
            |> Steps.step "pop" () (fun stack -> stack.Pop() |> ignore)
            |> Steps.onlyWhen (fun stack (_: Op) -> stack.Count > 0)
            |> forAll
            |> check ())

    Assert.StartsWith("proptastic: a precondition on the step drawn is for steps as values", refused.Message)

/// A desk's orders, of several cases.
type Desk =
    | Reserve of order: string
    | Expire of order: string
    | Crash of string

[<Fact>]
let ``withMember gives a single case's field a domain of its own`` () =
    forAll (
        any<Booking>()
        |> Domain.withMember
            <@ fun (Move(quantity = quantity)) -> quantity @>
            (integersOf<int64>() |> Domain.atLeast 1L |> Domain.atMost 5L)
        |> Domain.withMember <@ fun (Move(from = from)) -> from @> (elements [ "London" ])
    )
    |> check (fun (Move(from, _, quantity)) -> from = "London" && quantity >= 1L && quantity <= 5L)

[<Fact>]
let ``withMember gives a field of one of several cases a domain of its own`` () =
    forAll (
        any<Desk>()
        |> Domain.withMember
            <@
                function
                | Expire order -> order
                | _ -> ""
            @>
            (elements [ "A" ])
        |> Domain.withMember
            <@
                function
                | Crash order -> order
                | _ -> ""
            @>
            (elements [ "C" ])
    )
    |> check (fun desk ->
        match desk with
        | Expire order -> order = "A"
        | Crash order -> order = "C"
        | Reserve _ -> true)

[<Fact>]
let ``withMember refuses a quotation that names no member`` () =
    let refused =
        Assert.Throws<ArgumentException>(fun () ->
            any<Desk>() |> Domain.withMember <@ fun _ -> "A" @> (elements [ "A" ]) |> ignore)

    Assert.StartsWith("proptastic: Domain.withMember names a member", refused.Message)
