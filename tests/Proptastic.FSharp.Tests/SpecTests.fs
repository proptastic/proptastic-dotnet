/// Following a TLA+ spec from F#: the docs' Counter spec by its graph, a counter that follows it
/// and one whose batching doesn't, an action said unreachable, and F#'s values as TLA+ reads them.
module Proptastic.FSharp.Tests.SpecTests

open System.IO
open Proptastic
open Proptastic.FSharp
open Proptastic.Modelling
open Proptastic.Report
open Proptastic.Running
open Xunit

/// The graph TLC dumped from the docs' Counter spec, models/tla/Counter.dot.
let private graph =
    Path.GetFullPath(
        Path.Combine(__SOURCE_DIRECTORY__, "..", "..", "docs", "Proptastic.Docs", "models", "tla", "Counter.dot")
    )

/// A counter, and one that adds its increments four at a time, wrongly.
type Counter(batched: bool) =
    let mutable total = 0L
    let mutable pending = 0

    member _.Increment() =
        pending <- pending + 1

        if pending = 4 then
            pending <- 0
            total <- total + (if batched then int64 pending else 4L)

    member _.Reset() =
        total <- 0L
        pending <- 0

    member _.Get() = total + int64 pending

let private counting batched =
    steps (fun () -> Counter batched)
    |> Steps.step "increment" () (fun counter -> counter.Increment())
    |> Steps.step "reset" () (fun counter -> counter.Reset())

let private counter =
    spec ("Counter", graph) (fun (counter: Counter) -> {| i = counter.Get() |}) (fun counter -> counter.Get() <= 8L)

/// What <paramref name="run"/> printed.
let private printed (run: unit -> unit) =
    use out = new StringWriter()

    do
        use _ = Printed.To(out, TextWriter.Null)
        run ()

    out.ToString().Replace("\r", "")

[<Fact>]
let ``steps that follow the spec pass, saying what they followed`` () =
    let told =
        printed (fun () -> forAll (counting false) |> seed 0x5eedUL |> follows counter)

    Assert.StartsWith("followed spec Counter", told)

[<Fact>]
let ``a step the spec doesn't allow fails, shrunk and pinned in F#`` () =
    let report =
        Failures.report (fun () -> forAll (counting true) |> seed 0x5eedUL |> follows counter)

    Assert.Contains("is not one spec Counter allows", report)

    Assert.Contains(
        """|> example [Step("increment"); Step("increment"); Step("increment"); Step("increment")]""",
        report
    )

    Assert.Contains("typed pins come from steps as a union, Steps.each", report)

[<Fact>]
let ``an action said unreachable needn't come up`` () =
    let told =
        printed (fun () ->
            steps (fun () -> Counter false)
            |> Steps.step "increment" () (fun counter -> counter.Increment())
            |> Steps.onlyWhen (fun counter -> counter.Get() < 8L)
            |> forAll
            |> seed 0x5eedUL
            |> unreachable "Reset" "these steps never reset"
            |> follows counter)

    Assert.Contains("these steps never reset", told)

[<Fact>]
let ``spec finds its graph by its name in models/tla, where PROPTASTIC_MODELS says`` () =
    let models = Path.GetDirectoryName(Path.GetDirectoryName graph)

    use _ =
        Settings.Within(System.Collections.Generic.Dictionary<string, string>(dict [ "PROPTASTIC_MODELS", models ]))

    let told =
        printed (fun () ->
            forAll (counting false)
            |> seed 0x5eedUL
            |> follows (
                spec "Counter" (fun (counter: Counter) -> {| i = counter.Get() |}) (fun counter -> counter.Get() <= 8L)
            ))

    Assert.StartsWith("followed spec Counter", told)

/// The counter's steps as a union's cases: each case is the action of its name.
type CounterStep =
    | Increment
    | Reset

let private countingEach batched =
    steps (fun () -> Counter batched)
    |> Steps.each (elements [ Increment; Reset ]) (fun counter step ->
        match step with
        | Increment -> counter.Increment()
        | Reset -> counter.Reset())

[<Fact>]
let ``steps as a union's cases follow the spec, each case its action`` () =
    let told =
        printed (fun () -> forAll (countingEach false) |> seed 0x5eedUL |> follows counter)

    Assert.StartsWith("followed spec Counter", told)

    let report =
        Failures.report (fun () -> forAll (countingEach true) |> seed 0x5eedUL |> follows counter)

    Assert.Contains("is not one spec Counter allows", report)
    Assert.Contains("|> example [Increment; Increment; Increment; Increment]", report)

[<Fact>]
let ``a union's cases pinned follow the spec as the cases drawn do`` () =
    let told =
        printed (fun () ->
            forAll (countingEach false)
            |> example [ Increment; Reset; Increment ]
            |> tries 0
            |> follows counter)

    Assert.StartsWith("followed spec Counter", told)

type Light =
    | Red
    | Amber of seconds: int

[<Fact>]
let ``F#'s values are a spec's state as TLA+ reads C#'s`` () =
    use _ = Dialect.Spoken(FSharpDialect [ typeof<Light> ])
    Assert.Equal("\"Red\"", Written.Of(Red, true).Line)
    Assert.Equal("""{"seconds":3}""", Written.Of(Amber 3, true).Line)
    Assert.Equal("""{"light":"Red","waits":[1,2]}""", Written.Of({| light = Red; waits = [ 1; 2 ] |}, true).Line)
