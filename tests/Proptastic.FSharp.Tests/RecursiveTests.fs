module Proptastic.FSharp.Tests.RecursiveTests

open Proptastic
open Proptastic.FSharp
open Xunit

/// What <paramref name="domain"/> draws from the random stream of <paramref name="seed"/>.
let private drawn (seed: uint64) (domain: Domain<'T>) = (Source.Random seed).Draw domain

/// A record that reaches itself through an option of another, which holds a list of it.
type Grove = { Stand: Stand option }

and Stand = { Groves: Grove list }

let rec private groveDepth (grove: Grove) =
    1
    + (grove.Stand
       |> Option.map (fun stand -> stand.Groves |> List.map groveDepth |> List.fold max 0)
       |> Option.defaultValue 0)

[<Fact>]
let ``any ends an option that reaches its record through another past four levels`` () =
    let depths = [ for seed in 1UL .. 500UL -> groveDepth (drawn seed (any<Grove>())) ]

    Assert.Contains(depths, (fun each -> each >= 3))
    Assert.All(depths, (fun each -> Assert.InRange(each, 1, 5)))

/// A record that holds itself through an option, and a list and an option that don't lead back.
type Shelf =
    {
        Books: int list
        Label: int option
        Next: Shelf option
    }

[<Fact>]
let ``what doesn't reach the type again is drawn as ever past four levels`` () =
    let fifths =
        [ for seed in 1UL .. 4_000UL -> drawn seed (any<Shelf>()) ]
        |> List.choose (fun shelf -> shelf.Next |> Option.bind _.Next |> Option.bind _.Next |> Option.bind _.Next)

    Assert.All(fifths, (fun fifth -> Assert.True(fifth.Next.IsNone)))
    Assert.InRange(fifths |> List.averageBy (fun fifth -> float fifth.Books.Length), 5.5, 8.5)

    Assert.InRange(
        float (fifths |> List.filter _.Label.IsSome |> List.length)
        / float fifths.Length,
        0.65,
        0.85
    )

/// Three records in a ring: an hour holds two minutes, a minute a second, a second an hour.
type Hour =
    {
        First: Minute option
        Second: Minute option
    }

and Minute = { Next: Second option }

and Second = { Next: Hour option }

let rec private hourRow (hour: Hour) =
    1 + max (minuteRow hour.First) (minuteRow hour.Second)

and private minuteRow (minute: Minute option) =
    minute
    |> Option.map (fun each -> 1 + secondRow each.Next)
    |> Option.defaultValue 0

and private secondRow (second: Second option) =
    second
    |> Option.map (fun each -> 1 + (each.Next |> Option.map hourRow |> Option.defaultValue 0))
    |> Option.defaultValue 0

[<Fact>]
let ``coming back into any type of a ring is a level deeper`` () =
    // an hour, a minute and a second, then each again a level deeper: past four, an hour holds no minute, as in Rust and Swift
    let rows = [ for seed in 1UL .. 4_000UL -> hourRow (drawn seed (any<Hour>())) ]

    Assert.Equal(7, List.max rows)

/// Two records that hold each other.
type Folder = { Files: Files option }

and Files = { Folder: Folder option }

let rec private folderRow (folder: Folder) =
    1 + (folder.Files |> Option.map filesRow |> Option.defaultValue 0)

and private filesRow (files: Files) =
    1 + (files.Folder |> Option.map folderRow |> Option.defaultValue 0)

[<Fact>]
let ``two types that hold each other end six deep`` () =
    // a folder and its files, then each again a level deeper: past four, files hold no folder, as in Rust
    let rows = [ for seed in 1UL .. 4_000UL -> folderRow (drawn seed (any<Folder>())) ]

    Assert.Equal(6, List.max rows)
