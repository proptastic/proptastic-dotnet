/// inEveryState and omnistatewise in F#: every state a small model reaches (decision 223), told
/// apart by F#'s own equality, and its messages in F#'s words.
module Proptastic.FSharp.Tests.InEveryStateTests

open System
open Proptastic
open Proptastic.FSharp
open Xunit

/// A row of switches, each on or off, as a set of those on.
type Row = { mutable On: Set<int> }

/// Switches numbered from 0, each set on or off.
let switches count =
    steps (fun () -> { On = Set.empty })
    |> Steps.step "set" (integers () |> Domain.atLeast 0 |> Domain.atMost (count - 1), booleans ()) (fun row at on ->
        row.On <- if on then row.On.Add at else row.On.Remove at)

/// What a passing check printed, trimmed.
let printed (check: unit -> unit) =
    use said = new IO.StringWriter()

    using (Running.Printed.To(said, IO.TextWriter.Null)) (fun _ -> check ())
    said.ToString().Trim()

[<Fact>]
let ``a pass says how many states it visited, with a set telling them apart`` () =
    let said =
        printed (fun () -> switches 3 |> forAll |> inEveryState (fun row -> row.On) |> check ())

    Assert.EndsWith("passed in every state: 8, the furthest 3 steps in", said)

[<Fact>]
let ``omnistatewise is the same`` () =
    let report =
        Failures.report (fun () ->
            switches 2
            |> Steps.invariant "not both on" (fun row -> row.On.Count < 2)
            |> forAll
            |> omnistatewise (fun row -> row.On)
            |> check ())

    Assert.StartsWith("invariant \"not both on\" broke after step 2: set(", report)

[<Fact>]
let ``a state that leaves something out fails in F#'s words`` () =
    let report =
        Failures.report (fun () ->
            steps (fun () -> { On = Set.empty })
            |> Steps.step "press" () (fun row ->
                row.On <- if row.On.Count < 3 then row.On.Add row.On.Count else row.On)
            |> forAll
            |> inEveryState (fun row -> row.On.Count > 1)
            |> check ())

    Assert.Contains("two runs reach one state, then go on differently", report)
    Assert.Contains("! the next step depends on something |> inEveryState … leaves out: add it", report)

/// A dial of 400 places turned by up to 299, 120,000 ways, so its last runs walk on.
let dial turn =
    steps (fun () -> ref 0)
    |> Steps.step "turn" (integers () |> Domain.atLeast 0 |> Domain.atMost 299) (fun (at: int ref) by ->
        turn at.Value by
        at.Value <- (at.Value + by) % 400)
    |> forAll
    |> inEveryState (fun at -> at.Value)
    |> limit 200_000

[<Fact>]
let ``a search past 100,000 runs visits every state`` () =
    let said = printed (fun () -> dial (fun _ _ -> ()) |> check ())

    Assert.EndsWith(
        "passed in every state: 400, the furthest 2 steps in · 334 of 119,601 other runs to them compared",
        said
    )

[<Fact>]
let ``a failure past 100,000 runs takes the fewest steps`` () =
    let report =
        Failures.report (fun () -> dial (fun at by -> Assert.False((at = 398 && by = 7), "sticks")) |> check ())

    Assert.Contains("1. turn(99)", report)
    Assert.Contains("3. turn(7)", report)
    Assert.DoesNotContain("4. turn(", report)

[<Fact>]
let ``it doesn't go with threads`` () =
    let refused =
        Assert.Throws<ArgumentException>(fun () ->
            switches 2
            |> forAll
            |> inEveryState (fun row -> row.On)
            |> threads 2
            |> check ())

    Assert.Contains("|> inEveryState … visits states one step at a time", refused.Message)

[<Fact>]
let ``a limit says how many runs it may take, and running out names it`` () =
    let visited runs () =
        switches 2
        |> forAll
        |> inEveryState (fun row -> row.On)
        |> limit runs
        |> check ()

    // two runs of no steps, and four ways on from each of four states
    Assert.EndsWith("the furthest 2 steps in · 5 of 13 other runs to them compared", printed (visited 18))
    let report = Failures.report (visited 17)
    Assert.Contains("failed: 17 runs didn't reach every state", report)
    Assert.Contains("allow more with |> limit …, or take it off to sample runs", report)

[<Fact>]
let ``a limit needs every state`` () =
    let refused =
        Assert.Throws<ArgumentException>(fun () -> switches 2 |> forAll |> limit 9 |> check ())

    Assert.Contains("|> limit … is how many runs |> inEveryState … may take", refused.Message)
