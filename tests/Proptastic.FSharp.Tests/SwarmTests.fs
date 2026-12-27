/// Steps as a union's cases, a random run keeping some of its cases (decision 222): so a bug only
/// a run of mostly one case finds is found from every seed.
module Proptastic.FSharp.Tests.SwarmTests

open System.Collections.Generic
open Proptastic
open Proptastic.FSharp
open Xunit

/// A buffer that holds 8 items and loses the 9th, the last overwritten.
type Buffer() =
    let items = List<int>()
    let mutable pushed = 0

    member _.KeepsEveryItem = items.Count = pushed

    member _.Count = items.Count

    member _.Push item =
        if items.Count < 8 then
            items.Add item
        else
            items[items.Count - 1] <- item

        pushed <- pushed + 1

    member _.Pop() =
        if items.Count > 0 then
            items.RemoveAt 0
            pushed <- pushed - 1

    member _.Clear() =
        items.Clear()
        pushed <- 0

/// One thing done to the buffer, pushing last.
type Chore =
    | Pop
    | Peek
    | Size
    | Clear
    | Push of int

/// The buffer's steps as the union's cases.
let chores () =
    steps Buffer
    |> Steps.each (any<Chore>()) (fun buffer chore ->
        match chore with
        | Pop -> buffer.Pop()
        | Peek
        | Size -> ignore buffer.Count
        | Clear -> buffer.Clear()
        | Push item -> buffer.Push item)
    |> Steps.invariant "keeps every item" (fun buffer -> buffer.KeepsEveryItem)

[<Fact>]
let ``the buffer is filled from each of 20 seeds, its steps a union's cases`` () =
    for drawn in 1UL .. 20UL do
        let report =
            Failures.report (fun () -> forAll (chores ()) |> seed drawn |> check ())

        Assert.StartsWith("invariant \"keeps every item\" broke after step 9", report)

/// What one run's steps took.
type Taken() =
    member val Values = ResizeArray<obj>()

/// Of 2,000 runs of the steps <paramref name="build"/> makes, those that took a value 6 times
/// or more, the share that took the same one every time: rare where each is drawn from all.
let sameEveryTime (build: (unit -> Taken) -> Steps<Taken>) =
    let runs = ResizeArray<Taken>()

    let start () =
        let taken = Taken()
        runs.Add taken
        taken

    forAll (build start) |> tries 2000 |> seed 1UL |> check ()
    let often = runs |> Seq.filter (fun taken -> taken.Values.Count >= 6) |> List.ofSeq

    let same =
        often |> List.filter (fun taken -> Seq.length (Seq.distinct taken.Values) = 1)

    Assert.True(often.Length > 100)
    float same.Length / float often.Length

[<Fact>]
let ``a named step's arguments are drawn from all their values in every run`` () =
    let named start =
        steps start
        |> Steps.step "put" (elements [ "a"; "b"; "c" ]) (fun (taken: Taken) item -> taken.Values.Add(box item))
        |> Steps.step "clear" () (fun (_: Taken) -> ())

    Assert.InRange(sameEveryTime named, 0.0, 0.03)

[<Fact>]
let ``a step domain of one case leaves nothing inside it out`` () =
    let values start =
        steps start
        |> Steps.each (elements [ 1; 2; 3 ]) (fun (taken: Taken) item -> taken.Values.Add(box item))

    Assert.InRange(sameEveryTime values, 0.0, 0.03)
