// The batching counter in F#, following its Lean model, models/lean/Counter.lean, as the
// follow-a-model page shows: the counter with its bug, then fixed.
module Following.CounterLeanTests

open System.Text.Json.Serialization
open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

// snippet: fsharp-batched-counter
/// Counts, adding increments to the total four at a time.
type BatchedCounter() =
    let mutable total = 0L
    let mutable pending = 0

    member _.Increment() =
        pending <- pending + 1

        if pending = 4 then
            pending <- 0
            total <- total + int64 pending

    member _.Reset() =
        total <- 0L
        pending <- 0

    member _.Get() = total + int64 pending
// end snippet

// snippet: fsharp-counter-lean-ops
/// What a test does to the counter, as the Lean model's Op reads it.
type Op =
    | [<JsonPropertyName("INCREMENT")>] Increment
    | [<JsonPropertyName("RESET")>] Reset

/// The count after each operation, as the counter says it.
let counts (ops: Op list) =
    let counter = BatchedCounter()

    [
        for op in ops do
            match op with
            | Increment -> counter.Increment()
            | Reset -> counter.Reset()

            counter.Get()
    ]
// end snippet

[<FailsOnPurpose("counter-lean")>]
// snippet: fsharp-counter-lean-follows
[<Fact>]
let ``the counter follows its Lean model`` () =
    forAll (lists (any<Op>())) |> follows (lean "Counter", counts)
// end snippet

// snippet: fsharp-following-batched-counter-fixed
/// The counter, fixed: the batch is added, then cleared.
type FixedCounter() =
    let mutable total = 0L
    let mutable pending = 0

    member _.Increment() =
        pending <- pending + 1

        if pending = 4 then
            total <- total + int64 pending
            pending <- 0

    member _.Reset() =
        total <- 0L
        pending <- 0

    member _.Get() = total + int64 pending
// end snippet

let fixedCounts (ops: Op list) =
    let counter = FixedCounter()

    [
        for op in ops do
            match op with
            | Increment -> counter.Increment()
            | Reset -> counter.Reset()

            counter.Get()
    ]

[<NeedsLean>]
[<Fact>]
let ``the fixed counter follows its Lean model`` () =
    forAll (lists (any<Op>())) |> follows (lean "Counter", fixedCounts)
