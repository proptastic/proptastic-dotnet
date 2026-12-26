// The recursive guide's search tree in F#, whose branches are told which keys are left.
module Nested.SearchTreeTests

open Proptastic.Docs.Support
open Proptastic
open Proptastic.FSharp
open Xunit

// snippet: fsharp-nested-tree
type Tree =
    | Empty
    | Node of left: Tree * key: int * right: Tree
// end snippet

let rec keys tree =
    match tree with
    | Empty -> []
    | Node(left, key, right) -> keys left @ [ key ] @ keys right

// snippet: fsharp-nested-remove
let rec remove key tree =
    match tree with
    | Empty -> Empty
    | Node(left, at, right) when key < at -> Node(remove key left, at, right)
    | Node(left, at, right) when key > at -> Node(left, at, remove key right)
    | Node(Empty, _, right) -> right
    | Node(left, _, _) -> left // loses the right
// end snippet

// snippet: fsharp-nested-told
type KeysLeft = { Low: int; High: int }

let branch
    keys // the ones left for this branch
    (inner: KeysLeft -> Domain<Tree>)
    =
    Domain.ofSource (fun source ->
        if keys.Low > keys.High || not (source.Draw(booleans ())) then
            Empty
        else
            let key =
                source.Draw(
                    integers ()
                    |> Domain.atLeast keys.Low
                    |> Domain.atMost keys.High
                )

            let left = source.Draw(inner { keys with High = key - 1 })
            let right = source.Draw(inner { keys with Low = key + 1 })
            Node(left, key, right))

let trees = recursive { Low = 0; High = 9 } branch // the top may hold any key
// end snippet

[<FailsOnPurpose("recursive")>]
// snippet: fsharp-nested-only-that-key
[<Fact>]
let ``removing a key keeps the others`` () =
    forAll (trees, integers () |> Domain.atLeast 0 |> Domain.atMost 9)
    |> tries 1_000
    |> check (fun tree key ->
        let others = keys tree |> List.filter (fun each -> each <> key)
        Assert.Equal<int list>(others, keys (remove key tree)))
// end snippet
