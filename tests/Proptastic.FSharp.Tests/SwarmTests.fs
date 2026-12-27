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
