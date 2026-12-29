namespace Proptastic.FSharp

open System
open System.Collections.Generic
open System.Threading.Tasks
open Proptastic

open Proptastic.Report
open Proptastic.Running

/// <summary>
/// A stateful property, made by <c>forAll</c> from steps: run by <c>check ()</c>, as it takes no
/// check of its own; its examples are the steps to take, <c>example [Push 1; Pop]</c>.
/// </summary>
[<Sealed>]
type StatefulProperty<'State> internal (inner: Proptastic.StatefulProperty<'State>) =

    member internal _.Inner = inner

    /// <summary>The steps to take before any random try: a list of the values steps are drawn as, or of <c>Step</c>s.</summary>
    member _.Example(steps: 'Step list) =
        // In F#'s dialect, so a union's case pinned names the action its case does, as drawn.
        use _ = Dialect.Spoken(FSharpDialect [ typeof<'State> ])
        StatefulProperty<'State>(inner.Example(Pins.ofList steps))

    /// <summary>The steps run on <paramref name="count"/> threads at once, sharing one state: <c>threads 2</c>.</summary>
    member _.Threads(count: int) =
        ThreadedProperty<'State>(inner.Threads count)

    /// <summary>Where the example before came from: <c>example [Push 1] |> via "issue 123"</c>.</summary>
    member _.Via(text: string) =
        StatefulProperty<'State>(Said.inFSharp (fun () -> inner.Via text))

    /// <summary>The seed the random tries are drawn from.</summary>
    member _.Seed(value: uint64) =
        StatefulProperty<'State>(inner.Seed value)

    /// <summary>How many random tries to make.</summary>
    member _.Tries(count: int) =
        StatefulProperty<'State>(inner.Tries count)

    /// <summary>
    /// Every state the steps reach, in place of random tries, told apart by what
    /// <paramref name="state"/> gives of each: <c>inEveryState (fun desk -> desk.Snapshot)</c>.
    /// </summary>
    member _.InEveryState(state: 'State -> 'Key) =
        StatefulProperty<'State>(inner.InEveryState(Func<'State, 'Key>(state)))

    /// <summary><c>InEveryState</c> by another name: <c>omnistatewise (fun desk -> desk.Snapshot)</c>.</summary>
    member _.Omnistatewise(state: 'State -> 'Key) =
        StatefulProperty<'State>(inner.Omnistatewise(Func<'State, 'Key>(state)))

    /// <summary>The most runs <c>InEveryState</c> may take to visit every state, 100,000 unless it says: <c>limit 1_000_000</c>.</summary>
    member _.Limit(runs: int) =
        StatefulProperty<'State>(inner.Limit runs)

    /// <summary>An action of the spec the steps follow that can't come up, and why: printed, and a failure if it does.</summary>
    member _.Unreachable(action: string, reason: string) =
        StatefulProperty<'State>(inner.Unreachable(action, reason))

    /// <summary>
    /// Runs the steps now following a TLA+ spec, in place of <c>check ()</c>: after every step,
    /// the state must be one the spec's step for that action allows, and every action must come up.
    /// </summary>
    member _.Follows(spec: Spec<'State>) =
        let tests, at = Running.tests ()
        use _ = Dialect.Spoken(FSharpDialect [ typeof<'State> ])
        inner.Followed(spec, tests, at)

    /// <summary>Runs it now: the examples, then the random tries, each on a new state.</summary>
    member _.Check(()) =
        let tests, at = Running.tests ()
        use _ = Dialect.Spoken(FSharpDialect [ typeof<'State> ])
        inner.Checked(tests, at)

/// <summary>
/// A stateful test's steps on threads, from <c>forAll steps |> threads 2</c>: <c>tries</c>,
/// <c>seed</c> and <c>example</c> as on any property, then <c>check ()</c>, or <c>follows</c> a
/// plain state. Each word returns a new property.
/// </summary>
and [<Sealed>] ThreadedProperty<'State> internal (inner: Proptastic.ThreadedProperty<'State>) =

    member internal _.Inner = inner

    /// <summary>The steps to take before any random try, a part for each thread: <c>|> example [ Steps.first [ … ]; Steps.thread [ … ]; Steps.thread [ … ] ]</c>.</summary>
    member _.Example(parts: Part list) =
        use _ = Dialect.Spoken(FSharpDialect [ typeof<'State> ])
        ThreadedProperty<'State>(inner.Example(Array.ofList parts))

    /// <summary>Where the example before came from.</summary>
    member _.Via(text: string) =
        ThreadedProperty<'State>(Said.inFSharp (fun () -> inner.Via text))

    /// <summary>The seed the random tries are drawn from.</summary>
    member _.Seed(value: uint64) =
        ThreadedProperty<'State>(inner.Seed value)

    /// <summary>How many random tries to make, each played on many schedules.</summary>
    member _.Tries(count: int) =
        ThreadedProperty<'State>(inner.Tries count)

    /// <summary>Runs it now: the examples, then the random tries, each on every schedule within the bound.</summary>
    member _.Check(()) =
        let tests, at = Running.tests ()
        use _ = Dialect.Spoken(FSharpDialect [ typeof<'State> ])
        inner.Checked(tests, at, null)

    /// <summary>
    /// Runs it now, as <c>check ()</c> does, and checks each step's answer against a model too: a
    /// plain state <paramref name="model"/> makes, the steps one at a time on it, must give each
    /// answer a step <c>Steps.record</c>s.
    /// </summary>
    member _.Follows(model: unit -> 'State) =
        let tests, at = Running.tests ()
        use _ = Dialect.Spoken(FSharpDialect [ typeof<'State> ])
        inner.Checked(tests, at, Func<'State>(model))
