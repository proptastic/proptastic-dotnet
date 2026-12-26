// The follow-a-model page in F#: the batched counter's example test, which passes, then the counter
// and its model side by side as steps, which find the run where they disagree.
module Following.FollowingTests

open Following.CounterLeanTests
open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

// snippet: fsharp-following-examples
[<Fact>]
let ``counts up to three`` () =
    let counter = BatchedCounter()
    counter.Increment()
    counter.Increment()
    counter.Increment()
    Assert.Equal(3L, counter.Get())
// end snippet

// snippet: fsharp-following-counting
/// The counter and its model, side by side.
type Counting =
    {
        Counter: BatchedCounter
        // the model: how many increments since the last reset
        mutable I: int64
    }

    member counting.Agree() = counting.Counter.Get() = counting.I

    override counting.ToString() =
        $"Get() = {counting.Counter.Get()}, model I = {counting.I}"
// end snippet

// snippet: fsharp-following-steps
let theCounter =
    steps (fun () -> { Counter = BatchedCounter(); I = 0L })
    |> Steps.step "increment" () (fun counting ->
        counting.Counter.Increment()
        counting.I <- counting.I + 1L)
    |> Steps.step "reset" () (fun counting ->
        counting.Counter.Reset()
        counting.I <- 0L)
    |> Steps.invariant "Get() is the model's I" (fun counting ->
        counting.Agree())
// end snippet

[<FailsOnPurpose("following")>]
// snippet: fsharp-following-check
[<Fact>]
let ``the counter follows its model`` () = forAll theCounter |> check ()
// end snippet

[<FailsOnPurpose("following")>]
// snippet: fsharp-following-pinned
[<Fact>]
let ``the counter follows its model, pinned`` () =
    let increment = Step "increment"
    let found = [ increment; increment; increment; increment ]

    forAll theCounter
    |> example found // the run it found
    |> check ()
// end snippet
