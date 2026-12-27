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
