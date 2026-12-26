// The recursive guide's JSON and folders in F#, and how deep a draw goes.
module Nested.ShapesTests

open Proptastic
open Proptastic.FSharp
open Xunit

// snippet: fsharp-nested-folders
type Folder = { Name: string; Inside: Folder list }
// end snippet

// snippet: fsharp-nested-json
type Json =
    | Flag of bool
    | Number of int64
    | Text of string
    | List of Json list
    | Object of Map<string, Json>

let plain =
    oneOf
        [
            booleans () |> Domain.map Flag
            integersOf<int64>() |> Domain.map Number
            strings () |> Domain.map Text
        ]

/// A list or an object of values inner draws.
let holding (inner: Domain<Json>) =
    oneOf
        [
            lists inner |> Domain.map List
            maps (strings ()) inner |> Domain.map Object
        ]

let json = recursive plain holding
// end snippet

// snippet: fsharp-nested-folders-drawn
let names = elements [ "docs"; "old"; "src"; "tmp" ]

let empty = names |> Domain.map (fun name -> { Name = name; Inside = [] })

/// A folder holding the folders inner draws.
let folder (inner: Domain<Folder>) =
    domain {
        let! name = names
        and! inside = lists inner
        return { Name = name; Inside = inside }
    }

let folders = recursive empty folder
// end snippet

let rec jsonDepth json =
    match json with
    | List items -> 1 + (items |> List.map jsonDepth |> List.fold max 0)
    | Object fields ->
        1 + (fields |> Map.values |> Seq.map jsonDepth |> Seq.fold max 0)
    | _ -> 0

let rec folderDepth folder =
    1 + (folder.Inside |> List.map folderDepth |> List.fold max 0)

[<Fact>]
let ``json holds at most four levels`` () =
    forAll json |> check (fun json -> Assert.True(jsonDepth json <= 4))

[<Fact>]
let ``folders hold at most six levels`` () =
    forAll folders |> check (fun folder -> Assert.True(folderDepth folder <= 6))
