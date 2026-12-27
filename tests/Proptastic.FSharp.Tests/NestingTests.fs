/// How deep a type that holds itself is drawn, as the contract's nesting says every edition draws
/// it (decision 221): each case's types written in F#, and the most of their values, one inside
/// the next, that 4,000 draws hold.
module Proptastic.FSharp.Tests.NestingTests

open Proptastic
open Proptastic.FSharp
open Xunit

/// A record of an integer and two optionals of itself.
type Twig =
    {
        Value: int
        Left: Twig option
        Right: Twig option
    }

/// A union of an integer, one of itself, and two of itself.
type Term =
    | Number of int
    | Negated of Term
    | Sum of Term * Term

/// Two records that hold each other.
type Folder = { Files: Files option }

and Files = { Folder: Folder option }

/// Three records in a ring: an hour holds two minutes, a minute a second, a second an hour.
type Hour =
    {
        First: Minute option
        Second: Minute option
    }

and Minute = { Next: Second option }

and Second = { Next: Hour option }

let private rowOf row = Option.map row >> Option.defaultValue 0

let rec private twigRow (twig: Twig) =
    1 + max (rowOf twigRow twig.Left) (rowOf twigRow twig.Right)

let rec private termRow (term: Term) =
    match term with
    | Number _ -> 1
    | Negated inner -> 1 + termRow inner
    | Sum(left, right) -> 1 + max (termRow left) (termRow right)

let rec private folderRow (folder: Folder) = 1 + rowOf filesRow folder.Files

and private filesRow (files: Files) = 1 + rowOf folderRow files.Folder

let rec private hourRow (hour: Hour) =
    1 + max (rowOf minuteRow hour.First) (rowOf minuteRow hour.Second)

and private minuteRow (minute: Minute) = 1 + rowOf secondRow minute.Next

and private secondRow (second: Second) = 1 + rowOf hourRow second.Next

/// The longest row of <paramref name="row"/> over 4,000 draws of any 'T.
let private longestOf<'T> (row: 'T -> int) () =
    seq { for seed in 0UL .. 3_999UL -> row ((Source.Random(0x5eedUL + seed)).Draw(any<'T>())) }
    |> Seq.max

/// Each case's types, as the contract describes them, and the longest row 4,000 draws of them hold.
let private longest =
    dict
        [
            "a record of an integer and two optionals of itself", longestOf twigRow
            "a sum type of an integer, one of itself, and two of itself", longestOf termRow
            "two records, each of an optional of the other", longestOf folderRow
            "three records in a ring, each of one or two optionals of the next", longestOf hourRow
        ]

/// The contract's nesting section.
let private nesting () =
    ConformanceTests.contract.Value["nesting"]

[<Fact>]
let ``a draw comes back into a type as many times as the contract says`` () =
    // F#'s deepest is private to Any.fs: a case past it nests deeper than its longest
    let section = nesting ()
    Assert.Equal(4, section["levels"].GetValue<int>())

[<Fact>]
let ``each case nests as deep as the contract says`` () =
    let section = nesting ()

    for case in section["cases"].AsArray() do
        let types = case["types"].GetValue<string>()
        Assert.True(longest.ContainsKey types, $"no F# types for the contract's case: {types}")
        Assert.Equal((types, case["longest"].GetValue<int>()), (types, longest[types]()))
