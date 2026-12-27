/// The words stateful steps have in F# beyond step and invariant: steps that await, values steps
/// keep for later steps and the pins that name them, arguments drawn from the state, and steps a
/// step builder wrote.
module Proptastic.FSharp.Tests.StepsTests

open System.Collections.Generic
open System.Threading.Tasks
open Proptastic
open Proptastic.FSharp
open Xunit

/// A shelf whose saves are awaited.
type Shelf() =
    let titles = ResizeArray<string>()

    member _.Save(title: string) =
        task {
            do! Task.Yield()
            titles.Add title
        }

    member _.Count = titles.Count

[<Fact>]
let ``a step that returns a task is taken to its end before the next`` () =
    steps Shelf
    |> Steps.stepAsync "save" (strings ()) (fun shelf title -> shelf.Save title)
    |> Steps.stepAsync "save twice" (strings (), strings ()) (fun shelf first second ->
        task {
            do! shelf.Save first
            do! shelf.Save second
        })
    |> Steps.stepAsync "wait" () (fun _ -> Task.Delay 0)
    |> Steps.invariant "nothing is lost" (fun shelf -> shelf.Count >= 0)
    |> forAll
    |> tries 20
    |> check ()

[<Fact>]
let ``a step that returns an async is taken to its end`` () =
    let report =
        Failures.report (fun () ->
            steps Shelf
            |> Steps.stepAsync "save" (strings ()) (fun shelf title ->
                async {
                    do! shelf.Save title |> Async.AwaitTask
                    failwith "saved"
                })
            |> forAll
            |> check ())

    Assert.Contains("step 1 threw: save(\"\")", report)

/// A bank whose accounts are numbered as they open.
type Branch() =
    let balances = Dictionary<int64, int64>()

    member _.Open() =
        let account = int64 balances.Count + 1L
        balances[account] <- 0L
        account

    member _.Deposit(account: int64, amount: int64) =
        balances[account] <- balances[account] + amount

    member _.Close(account: int64) = balances.Remove account |> ignore

    member _.Balance(account: int64) = balances[account]

let private amounts = integersOf<int64>() |> Domain.atLeast 1L |> Domain.atMost 10L

let private bank (deposit: Branch -> int64 -> int64 -> unit) =
    let accounts = Steps.handles<int64> "account"

    steps Branch
    |> Steps.step "open" () (fun branch -> accounts.Keep(branch.Open()) |> ignore)
    |> Steps.step "deposit" (accounts, amounts) deposit
    |> Steps.step "close" accounts (fun branch account ->
        branch.Close account
        accounts.Drop account)

[<Fact>]
let ``values steps keep are later steps' arguments`` () =
    bank (fun branch account amount -> branch.Deposit(account, amount))
    |> forAll
    |> tries 50
    |> check ()

[<Fact>]
let ``a failure pins a kept value as F#'s Handle, which runs as written`` () =
    let wrong (branch: Branch) account amount =
        branch.Deposit(account, amount)
        Assert.True(branch.Balance account < 5L)

    let report =
        Failures.report (fun () -> bank wrong |> forAll |> seed 0x5eedUL |> check ())

    Assert.Contains("""Step("deposit", Handle("account", 1), 5L)""", report)
    // Steps that take handles can be a union's cases too, so the pin says so.
    Assert.Contains("// typed pins come from steps as a union, Steps.each", report)

    let pinned =
        Failures.report (fun () ->
            bank wrong
            |> forAll
            |> example [ Step("open"); Step("deposit", Handle("account", 1), 5L) ]
            |> tries 0
            |> check ())

    Assert.Contains("example 1", pinned)

/// A purse whose spending is drawn from what it holds.
type Purse() =
    member val Cents = 100L with get, set

[<Fact>]
let ``an argument drawn from the state is drawn as the state is then`` () =
    steps Purse
    |> Steps.step
        "spend"
        (Steps.fromState (fun (purse: Purse) -> integersOf<int64>() |> Domain.atLeast 0L |> Domain.atMost purse.Cents))
        (fun purse cents ->
            Assert.True(cents <= purse.Cents)
            purse.Cents <- purse.Cents - cents)
    |> Steps.invariant "never overspent" (fun purse -> purse.Cents >= 0L)
    |> forAll
    |> tries 50
    |> check ()

/// Steps as a step builder writes them, here by hand.
type PurseSteps(steps: Steps<Purse>) =
    inherit BuiltSteps<Purse>(steps)

[<Fact>]
let ``steps a step builder wrote run as any steps`` () =
    PurseSteps(
        steps Purse
        |> Steps.step "spend one" () (fun purse -> purse.Cents <- purse.Cents - 1L)
    )
    |> forAll
    |> tries 5
    |> check ()

[<Fact>]
let ``a Step prints as C#'s and pins as it`` () =
    Assert.Equal(
        string (Properties.Step("deposit", Handle("account", 1), 5L)),
        string (Step("deposit", Handle("account", 1), 5L))
    )

[<Fact>]
let ``a step that kept a value is shown as F# declares it, and its event's values as every edition lists it`` () =
    let wrong (branch: Branch) account amount =
        branch.Deposit(account, amount)
        Assert.True(branch.Balance account < 5L)

    let report =
        (Assert.Throws<PropertyFailedException>(fun () -> bank wrong |> forAll |> seed 0x5eedUL |> check ())).Message

    Assert.Contains("1. let account1 = open()\n", report)
    Assert.DoesNotContain("var account1", report)

    let events =
        System.IO.Path.Combine(Proptastic.Running.Settings.Said "PROPTASTIC_DIR", "events")

    let told =
        System.Text.Json.Nodes.JsonNode.Parse(
            System.IO.File.ReadAllText(Assert.Single(System.IO.Directory.GetFiles events))
        )

    // the steps as the event's values list them, as every edition writes them (N17)
    let values = told["counterexample"]["values"]
    let first = values[0]
    let listed = string first["text"]
    Assert.Contains("1. var account1 = open()", listed)
