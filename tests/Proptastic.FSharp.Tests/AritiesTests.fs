/// The properties of three to six draws take every word one or two do: each runs every value
/// once, its examples before its tries, an awaited check, and a failure printed with its pin.
module Proptastic.FSharp.Tests.AritiesTests

open System.Threading.Tasks
open Proptastic.FSharp
open Xunit

let private flags = booleans ()

let private small = integers () |> Domain.atLeast 0 |> Domain.atMost 9

[<Fact>]
let ``three draws run every value once, examples first, and print a failure's pin`` () : Task =
    let seen = ResizeArray()

    forAll (flags, flags, flags)
    |> exhaustively
    |> allow "nondeterministic" "counts its checks"
    |> check (fun first second third -> seen.Add((first, second, third)))

    Assert.Equal(8, Set.ofSeq seen |> Set.count)
    let ran = ResizeArray()

    forAll (small, small, small)
    |> example (7, 8, 9)
    |> via "a three's own example"
    |> examples [ (1, 2, 3) ]
    |> seed 0x5eedUL
    |> tries 3
    |> withId "arities.three"
    |> check (fun first second third -> ran.Add((first, second, third)))

    Assert.Equal<(int * int * int) list>([ (7, 8, 9); (1, 2, 3) ], List.ofSeq ran |> List.take 2)

    let report =
        Failures.report (fun () ->
            forAll (small, small, small)
            |> seed 1UL
            |> check (fun first second third -> first + second + third < 5))

    Assert.Contains("third = 5", report)
    Assert.Contains("|> example (", report)

    task {
        let awaited = ResizeArray()

        do!
            forAll (small, small, small)
            |> tries 4
            |> allow "nondeterministic" "counts its checks"
            |> checkAsync (fun first _ _ -> task { lock awaited (fun () -> awaited.Add first) })

        Assert.Equal(4, awaited.Count)
    }

[<Fact>]
let ``four draws run every value once, examples first, and print a failure's pin`` () : Task =
    let seen = ResizeArray()

    forAll (flags, flags, flags, flags)
    |> exhaustively
    |> allow "nondeterministic" "counts its checks"
    |> check (fun first second third fourth -> seen.Add((first, second, third, fourth)))

    Assert.Equal(16, Set.ofSeq seen |> Set.count)
    let ran = ResizeArray()

    forAll (small, small, small, small)
    |> example (6, 7, 8, 9)
    |> via "a four's own example"
    |> examples [ (1, 2, 3, 4) ]
    |> seed 0x5eedUL
    |> tries 3
    |> withId "arities.four"
    |> check (fun first second third fourth -> ran.Add((first, second, third, fourth)))

    Assert.Equal<(int * int * int * int) list>([ (6, 7, 8, 9); (1, 2, 3, 4) ], List.ofSeq ran |> List.take 2)

    let report =
        Failures.report (fun () ->
            forAll (small, small, small, small)
            |> seed 1UL
            |> check (fun first second third fourth -> first + second + third + fourth < 5))

    Assert.Contains("fourth = 5", report)
    Assert.Contains("|> example (", report)

    task {
        let awaited = ResizeArray()

        do!
            forAll (small, small, small, small)
            |> tries 4
            |> allow "nondeterministic" "counts its checks"
            |> checkAsync (fun first _ _ _ -> task { lock awaited (fun () -> awaited.Add first) })

        Assert.Equal(4, awaited.Count)
    }

[<Fact>]
let ``five draws run every value once, examples first, and print a failure's pin`` () : Task =
    let seen = ResizeArray()

    forAll (flags, flags, flags, flags, flags)
    |> exhaustively
    |> allow "nondeterministic" "counts its checks"
    |> check (fun first second third fourth fifth -> seen.Add((first, second, third, fourth, fifth)))

    Assert.Equal(32, Set.ofSeq seen |> Set.count)
    let ran = ResizeArray()

    forAll (small, small, small, small, small)
    |> example (5, 6, 7, 8, 9)
    |> via "a five's own example"
    |> examples [ (1, 2, 3, 4, 5) ]
    |> seed 0x5eedUL
    |> tries 3
    |> withId "arities.five"
    |> check (fun first second third fourth fifth -> ran.Add((first, second, third, fourth, fifth)))

    Assert.Equal<(int * int * int * int * int) list>(
        [ (5, 6, 7, 8, 9); (1, 2, 3, 4, 5) ],
        List.ofSeq ran |> List.take 2
    )

    let report =
        Failures.report (fun () ->
            forAll (small, small, small, small, small)
            |> seed 1UL
            |> check (fun first second third fourth fifth -> first + second + third + fourth + fifth < 5))

    Assert.Contains("fifth = 5", report)
    Assert.Contains("|> example (", report)

    task {
        let awaited = ResizeArray()

        do!
            forAll (small, small, small, small, small)
            |> tries 4
            |> allow "nondeterministic" "counts its checks"
            |> checkAsync (fun first _ _ _ _ -> task { lock awaited (fun () -> awaited.Add first) })

        Assert.Equal(4, awaited.Count)
    }

[<Fact>]
let ``six draws run every value once, examples first, and print a failure's pin`` () : Task =
    let seen = ResizeArray()

    forAll (flags, flags, flags, flags, flags, flags)
    |> exhaustively
    |> allow "nondeterministic" "counts its checks"
    |> check (fun first second third fourth fifth sixth -> seen.Add((first, second, third, fourth, fifth, sixth)))

    Assert.Equal(64, Set.ofSeq seen |> Set.count)
    let ran = ResizeArray()

    forAll (small, small, small, small, small, small)
    |> example (4, 5, 6, 7, 8, 9)
    |> via "a six's own example"
    |> examples [ (1, 2, 3, 4, 5, 6) ]
    |> seed 0x5eedUL
    |> tries 3
    |> withId "arities.six"
    |> check (fun first second third fourth fifth sixth -> ran.Add((first, second, third, fourth, fifth, sixth)))

    Assert.Equal<(int * int * int * int * int * int) list>(
        [ (4, 5, 6, 7, 8, 9); (1, 2, 3, 4, 5, 6) ],
        List.ofSeq ran |> List.take 2
    )

    let report =
        Failures.report (fun () ->
            forAll (small, small, small, small, small, small)
            |> seed 1UL
            |> check (fun first second third fourth fifth sixth -> first + second + third + fourth + fifth + sixth < 5))

    Assert.Contains("shrunk counterexample", report)
    Assert.Contains("|> example (", report)

    task {
        let awaited = ResizeArray()

        do!
            forAll (small, small, small, small, small, small)
            |> tries 4
            |> allow "nondeterministic" "counts its checks"
            |> checkAsync (fun first _ _ _ _ _ -> task { lock awaited (fun () -> awaited.Add first) })

        Assert.Equal(4, awaited.Count)
    }
