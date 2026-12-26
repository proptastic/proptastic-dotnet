/// Steps as a union's cases, Steps.each's, as C#'s typed steps are: pinned on threads as the
/// cases, each case with a precondition of its own, holding handles the run kept, and drawn by
/// any with a case's field given a domain of its own.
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

    Assert.Contains("Move (\"London\", \"London\", 1)", report)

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

/// A move between two books, its leg a union of its own.
type Leg =
    | Out of book: string
    | Back

/// A union whose cases hold a string, a union and a list.
type Moved =
    | Moved of leg: Leg * amount: int64
    | Moves of amounts: int64 list
    | Nothing

/// A record one of whose fields can be set after.
type Tally = { mutable Count: int }

/// A record of fields set only as it's made.
type Settled = { Account: string; Amount: int64 }

[<Fact>]
let ``a union's case or a record that can't change is spelled for an event once read`` () =
    for value in
        [
            box (Moved(Out "London", 1L))
            box Nothing
            box (Moves [ 1L ])
            box { Account = "a"; Amount = 1L }
        ] do
        Assert.True(Stateful.Unchanging.Is(value.GetType()), string (value.GetType()))

    Assert.False(Stateful.Unchanging.Is(typeof<Tally>))

/// A purse's operations: four cases, two holding a field.
type Purse =
    | Pay of cents: int64
    | Spend of cents: int64
    | Audit
    | Close

/// How many runs <paramref name="property"/> starts, each from a new list, seeded 1.
let private runs (property: (unit -> List<int64>) -> StatefulProperty<List<int64>>) =
    let mutable starts = 0

    property (fun () ->
        starts <- starts + 1
        List<int64>())
    |> seed 1UL
    |> check ()

    starts

/// Steps as values from <paramref name="purses"/>, each paying in, spending or nothing.
let private purses (domain: Domain<Purse>) (start: unit -> List<int64>) =
    steps start
    |> Steps.each domain (fun held step ->
        match step with
        | Pay cents -> held.Add cents
        | Spend cents -> held.Add -cents
        | Audit
        | Close -> ())

/// The runs the nondeterministic check starts again after the tries: 10, or every try where there are fewer.
let private again tries = min 10 tries

let private cents () =
    integersOf<int64>() |> Domain.atLeast 1L |> Domain.atMost 100L

[<Fact>]
let ``steps as any of a union count its cases, 500 tries each`` () =
    Assert.Equal(4, (any<Purse>()).Cases)
    Assert.Equal(2_000 + again 2_000, runs (fun start -> purses (any<Purse>()) start |> forAll))

[<Fact>]
let ``steps as oneOf count what their parts count, a case with its own domain one`` () =
    let cases =
        oneOf
            [
                cents () |> Domain.map Pay
                cents () |> Domain.map Spend
                elements [ Audit; Close ]
            ]

    Assert.Equal(4, cases.Cases)
    Assert.Equal(2, (oneOf [ cents () |> Domain.map Pay; weighted 3 (elements [ Audit; Audit ]) ]).Cases)
    Assert.Equal(2_000 + again 2_000, runs (fun start -> purses cases start |> forAll))

[<Fact>]
let ``elements count the distinct cases among their values`` () =
    Assert.Equal(2, (elements [ Pay 1L; Pay 2L; Close ]).Cases)
    Assert.Equal(4, (elements [ Pay 1L; Spend 1L; Audit; Close ]).Cases)
    Assert.Equal(1, (elements [ 1; 2; 3 ]).Cases)
    Assert.Equal(1, (elements [ "buy"; "sell" ]).Cases)

[<Fact>]
let ``a name, filter or withMember counts what the domain does, a map one`` () =
    let operations = any<Purse>()
    Assert.Equal(4, (operations |> Domain.named "operation").Cases)
    Assert.Equal(4, (operations |> Domain.filter (fun step -> step <> Audit)).Cases)

    Assert.Equal(
        4,
        (operations
         |> Domain.withMember
             <@
                 function
                 | Pay cents -> cents
                 | _ -> 0L
             @>
             (cents ()))
            .Cases
    )

    Assert.Equal(1, (operations |> Domain.map id).Cases)
    Assert.Equal(1_000 + again 1_000, runs (fun start -> purses (cents () |> Domain.map Pay) start |> forAll))

[<Fact>]
let ``tries n wins over the cases`` () =
    Assert.Equal(7 + again 7, runs (fun start -> purses (any<Purse>()) start |> forAll |> tries 7))
