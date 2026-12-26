// The batching counter in F#, following its TLA+ spec, models/tla/Counter.tla, after every step;
// and BigCounter, the same spec counting to a million, which has no graph, so TLC judges the steps.
module Following.CounterSpecTests

open Proptastic.Docs.Support
open Proptastic.FSharp
open Following.CounterLeanTests
open Xunit

// snippet: fsharp-counter-spec-steps
let counting =
    steps BatchedCounter
    |> Steps.step "increment" () (fun counter -> counter.Increment())
    |> Steps.step "reset" () (fun counter -> counter.Reset())

/// The spec: its variable i is the counter's Get(), checked up to Max.
let counter =
    spec
        "Counter"
        (fun (counter: BatchedCounter) -> {| i = counter.Get() |})
        (fun counter -> counter.Get() <= 8L)
// end snippet

// snippet: fsharp-big-counter-follows
/// The same spec, counting to a million: no graph, so TLC judges the steps.
let bigCounter =
    spec
        "BigCounter"
        (fun (counter: BatchedCounter) -> {| i = counter.Get() |})
        (fun counter -> counter.Get() <= 1_000_000L)
// end snippet

[<FailsOnPurpose("counter-spec")>]
// snippet: fsharp-counter-spec-follows
[<Fact>]
let ``the counter follows its spec`` () = forAll counting |> follows counter
// end snippet

[<FailsOnPurpose("counter-spec")>]
// snippet: fsharp-big-counter-check
[<Fact>]
let ``the counter follows its spec past the graph`` () =
    forAll counting |> follows bigCounter
// end snippet

/// The fixed counter's steps, which follow the spec.
let fixedCounting =
    steps FixedCounter
    |> Steps.step "increment" () (fun counter -> counter.Increment())
    |> Steps.step "reset" () (fun counter -> counter.Reset())

[<Fact>]
let ``the fixed counter follows its spec`` () =
    forAll fixedCounting
    |> follows (
        spec
            "Counter"
            (fun (counter: FixedCounter) -> {| i = counter.Get() |})
            (fun counter -> counter.Get() <= 8L)
    )

[<Fact>]
let ``the fixed counter follows its spec past the graph`` () =
    Assert.SkipWhen(
        System.String.IsNullOrEmpty(
            System.Environment.GetEnvironmentVariable "PROPTASTIC_TLC"
        ),
        "PROPTASTIC_TLC names no TLC"
    )

    forAll fixedCounting
    |> follows (
        spec
            "BigCounter"
            (fun (counter: FixedCounter) -> {| i = counter.Get() |})
            (fun counter -> counter.Get() <= 1_000_000L)
    )
