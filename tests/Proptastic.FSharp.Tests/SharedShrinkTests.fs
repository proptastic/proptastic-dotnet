/// The contract's shrinks, <c>shrinks.traces</c>, <c>shrinks.recursive</c> and <c>shrinks.amounts</c>, each scenario's
/// domain written in F#'s words: the same start, through the same candidates in the same order,
/// to the same choices, as every edition's.
module Proptastic.FSharp.Tests.SharedShrinkTests

open System
open System.Collections.Generic
open System.Text.Json.Nodes
open Proptastic
open Proptastic.Choices
open Proptastic.FSharp
open Xunit

let private section (path: string list) =
    let read: JsonNode = ConformanceTests.contract.Value
    path |> List.fold (fun (node: JsonNode) key -> node[key]) read

/// What a shrink from a start came to: its runs, the runs it kept, the choices it found, and
/// a hash of every candidate it tried, as the contract writes them.
let private summary (runs: int) (steps: int) (found: string) (hash: uint64) =
    $"{runs} {steps} \"{found}\" \"{hash:x16}\""

/// The shrink of what <paramref name="draws"/> draws from <paramref name="start"/>, as the run shrinks it.
let private traced (draws: Source -> 'T) (fails: 'T -> bool) (start: string) =
    let candidates = List<string>()
    let first = Source.Spanned(ChoiceSequence.Parse(start).Choices)
    draws first |> ignore

    let shrunk =
        Shrinker.Shrink(
            first.Typed,
            fun candidate ->
                candidates.Add(ChoiceSequence(candidate).ToString())
                let source = Source.Spanned candidate
                let value = draws source

                if isNull source.Rejected && fails value then
                    Ran.Failing source.Typed
                else
                    Ran.Passing source.Drew
        )

    summary
        candidates.Count
        shrunk.Steps
        (ChoiceSequence(shrunk.Choices.Choices).ToString())
        (Random.Streams.Fnv1a(String.Join(';', candidates)))

/// The shrink of a property's one draw of <paramref name="domain"/>.
let private from (domain: Domain<'T>) (fails: 'T -> bool) =
    traced (fun source -> source.Draw(domain, Label.Draw)) fails

/// The shrink of a property's two draws of <paramref name="domain"/>.
let private twoDraws (domain: Domain<'T>) (fails: 'T -> 'T -> bool) =
    traced (fun source -> source.Draw(domain, Label.Draw), source.Draw(domain, Label.Draw)) (fun (first, second) ->
        fails first second)

let private smalls () =
    integersOf<uint32>() |> Domain.atMost 1000u

let private digits () =
    integersOf<uint32>() |> Domain.atMost 9u

let private digitRows (size: int) = lists (digits ()) |> Domain.ofSize size

let private centuries () =
    integers ()
    |> Domain.atLeast 0
    |> Domain.atMost 3_000
    |> Domain.edges [ 1_900; 2_000; 2_100 ]

let private pair first second =
    domain {
        let! one = first
        and! two = second
        return (one, two)
    }

let private triple first second third =
    domain {
        let! one = first
        and! two = second
        and! three = third
        return (one, two, three)
    }

/// Six digits, as a record of six fields.
let private six () =
    Domain.ofSource (fun source ->
        let record = source.Open Label.Record
        let fields = [ for _ in 1..6 -> source.Draw(digits (), Label.Field) ]
        source.Close record
        fields)

let private pickedSizeOrNone () =
    digits ()
    |> Domain.flatMap (fun size ->
        let fourOn = digitRows (max (int size) 4)
        Domain.ofSource (fun source -> if size < 4u then [ 7u; 7u ] else source.Draw fourOn))

let private eitherWayRound =
    [ [ 2u; 2u ], [ 1u ]; [ 1u ], [ 2u; 2u ]; [], [ 2u; 2u ] ]

let private nineThrees = List.replicate 9 3u
let private sum (items: uint32 list) = items |> List.sumBy int64

let private unevenSideBySide (rows: uint32 list list) =
    [
        [ [ 3u ]; [ 2u; 2u ]; [ 1u ] ]
        [ [ 2u; 2u ]; [ 3u ]; [ 1u ] ]
        [ [ 2u; 2u ]; [ 1u ]; [ 3u ] ]
    ]
    |> List.contains rows

let private hasBoth pairs =
    List.contains (3u, true) pairs && List.contains (5u, false) pairs

let private distinctCount items = items |> List.distinct |> List.length

/// Lists of digits and smaller numbers, and a map.
let private ofLists: (string * (string -> string)) list =
    [
        "sum", from (lists (smalls ())) (fun items -> sum items >= 3_500L)
        "distinct", from (lists (smalls ())) (fun items -> distinctCount items >= 8)
        "falls", from (lists (smalls ())) (List.pairwise >> List.exists (fun (first, next) -> first > next + 100u))
        "first above last",
        from (lists (smalls ())) (fun items -> List.length items >= 4 && List.head items > List.last items)
        "echoed", from (lists (digits ())) (fun items -> List.length items >= 3 && items[0] = items[2] && items[0] > 3u)
        "evens",
        from (lists (smalls () |> Domain.filter (fun item -> item % 2u = 0u))) (fun items -> sum items >= 1_101L)
        "two items or one", from (lists (smalls ())) (fun items -> items = [ 400u; 400u ] || items = [ 800u ])
        "map", from (maps (digits ()) (smalls ())) (fun map -> map |> Map.values |> List.ofSeq |> sum >= 1_500L)
    ]

/// Rows, records and fields, in order or not.
let private inOrder: (string * (string -> string)) list =
    [
        "in order or not", from (digitRows 2) (fun row -> row = [ 2u; 1u ] || row = [ 1u; 2u ])
        "only side by side",
        from (digitRows 3) (fun row -> List.contains row [ [ 3u; 2u; 1u ]; [ 2u; 3u; 1u ]; [ 2u; 1u; 3u ] ])
        "uneven rows side by side", from (lists (lists (digits ()) |> Domain.ofSize (AtMost 6))) unevenSideBySide
        "lists in a record in order or not",
        from (pair (lists (digits ())) (lists (digits ()))) (fun drawn -> List.contains drawn eitherWayRound)
        "fields in order or not",
        from (pair (digits ()) (digits ())) (fun drawn -> drawn = (2u, 1u) || drawn = (1u, 2u))
        "a field and the next one's",
        from
            (domain {
                let! first = digits ()
                and! rest = pair (digits ()) (digits ())
                return (first, fst rest, snd rest)
            })
            (fun drawn -> drawn = (5u, 3u, 0u) || drawn = (3u, 5u, 0u))
    ]

/// Tuples, and lists of pairs.
let private ofTuples: (string * (string -> string)) list =
    [
        "two equal",
        from (triple (digits ()) (digits ()) (digits ())) (fun (first, second, third) ->
            first = second && first >= 3u && third < 5u)
        "two that differ",
        from (triple (smalls ()) (smalls ()) (smalls ())) (fun (first, second, third) ->
            first <> second && second + third > 900u)
        "pairs", from (lists (pair (digits ()) (booleans ()))) hasBoth
        "two or more pairs", from (lists (pair (digits ()) (booleans ())) |> Domain.ofSize (AtLeast 2)) hasBoth
    ]

/// Sizes picked, and rows of rows.
let private ofSizes: (string * (string -> string)) list =
    [
        "picked size",
        from (digits () |> Domain.flatMap (fun size -> digitRows (int size))) (fun row ->
            List.length row >= 2 && List.exists (fun digit -> digit >= 5u) row)
        "picked size that may pick no list", from (pickedSizeOrNone ()) (List.exists (fun digit -> digit >= 5u))
        "rows",
        from (lists (lists (digits ()) |> Domain.ofSize (AtMost 6))) (fun rows -> List.sumBy List.length rows >= 10)
        "long rows",
        from (lists (pair (six ()) (triple (smalls ()) (smalls ()) (smalls ())))) (fun rows ->
            List.length rows >= 2 && (fst rows[1])[0] > 4u)
        "nine alike, then one",
        from (pair (digitRows 9) (digits ())) (fun (row, digit) ->
            (row = nineThrees || List.forall ((=) 0u) row) && digit = 1u)
        "two long rows or one",
        from (lists (digitRows 9)) (fun rows ->
            (List.length rows = 1 || List.length rows = 2)
            && List.forall ((=) nineThrees) rows)
    ]

/// Values from one of two domains, years mapped from numbers, and a fixed count of flags.
let private mapped: (string * (string -> string)) list =
    [
        "one of two",
        from (lists (oneOf [ smalls (); smalls () |> Domain.map (fun small -> small + 2_000u) ])) (fun items ->
            items |> List.filter (fun item -> item >= 2_000u) |> List.length >= 2)
        "centuries",
        from (lists (centuries ())) (fun years ->
            years |> List.filter (fun year -> year > 0 && year % 100 = 0) |> List.length
            >= 2)
        "one century", from (centuries ()) (fun year -> year = 2_000 || year = 2_100)
        "three flags",
        from (lists (booleans ()) |> Domain.ofSize 3) (fun flags -> flags |> List.filter id |> List.length >= 2)
    ]

/// Two draws, and two of a pair.
let private ofTwo: (string * (string -> string)) list =
    [
        "drawn lists in order or not",
        twoDraws (lists (digits ())) (fun first second -> List.contains (first, second) eitherWayRound)
        "draws in order or not",
        twoDraws (digits ()) (fun first second -> (first, second) = (2u, 1u) || (first, second) = (1u, 2u))
        "two flagged digits",
        from (lists (pair (booleans ()) (digits ())) |> Domain.ofSize 2) (fun two ->
            List.contains (true, 2u) two && List.contains (false, 5u) two)
        "two pairs of digits",
        from (lists (pair (digits ()) (digits ())) |> Domain.ofSize 2) (fun two ->
            List.contains (1u, 9u) two && List.contains (0u, 3u) two)
    ]

/// Longs, and rows of eight beside others.
let private ofLongs: (string * (string -> string)) list =
    [
        "longs",
        from (pair (integersOf<int64>()) (integersOf<int64>())) (fun (first, second) ->
            (first + second) % 7L = 3L && first > second)
        "two eights",
        from (pair (digitRows 8) (digitRows 8)) (fun (first, second) ->
            List.exists (fun digit -> digit >= 5u) first
            && List.exists (fun digit -> digit >= 5u) second)
        "an eight with two",
        from (pair (digitRows 8) (digitRows 8)) (fun (first, second) ->
            first[0] >= 5u
            && first[7] >= 5u
            && List.exists (fun digit -> digit >= 5u) second)
        "two digits, then an eight",
        from (triple (digits ()) (digits ()) (digitRows 8)) (fun (_, second, eight) ->
            second >= 1u && eight[0] >= 5u && eight[7] >= 5u)
    ]

/// Strings.
let private ofText: (string * (string -> string)) list =
    [
        "four characters", from (strings ()) (fun text -> text.EnumerateRunes() |> Seq.length >= 4)
        "words that differ",
        from (pair (strings ()) (strings ())) (fun (first, second) ->
            not (String.Equals(first, second, StringComparison.Ordinal)))
        "draws that differ",
        twoDraws (strings ()) (fun first second -> not (String.Equals(first, second, StringComparison.Ordinal)))
    ]

/// Each scenario of the contract's shrink traces, by its name.
let private shrinks: (string * (string -> string)) list =
    List.concat [ ofLists; inOrder; ofTuples; ofSizes; mapped; ofTwo; ofLongs; ofText ]

[<Fact>]
let ``each shrink follows the contract's trace, its domain in F#'s words`` () =
    let traces = (section [ "shrinks"; "traces" ]).AsArray()
    let found = Map.ofList shrinks

    let ran, expected =
        [
            for trace in traces do
                let scenario = trace["scenario"].GetValue<string>()
                let start = trace["start"].GetValue<string>()

                let wanted =
                    summary
                        (trace["runs"].GetValue<int>())
                        (trace["steps"].GetValue<int>())
                        (trace["found"].GetValue<string>())
                        (Convert.ToUInt64(trace["candidates"].GetValue<string>(), 16))

                $"{scenario}: {found[scenario] start}", $"{scenario}: {wanted}"
        ]
        |> List.unzip

    Assert.Equal(80, List.length ran)
    Assert.Equal<string list>(expected, ran)

[<Fact>]
let ``every scenario has a shrink and every shrink a scenario`` () =
    let scenarios =
        (section [ "shrinks"; "traces" ]).AsArray()
        |> Seq.map (fun trace -> trace["scenario"].GetValue<string>())
        |> Set.ofSeq

    Assert.Equal<Set<string>>(scenarios, shrinks |> List.map fst |> Set.ofList)

/// A node of a red-black tree.
type Node =
    {
        Red: bool
        Key: int
        Branches: Node list
    }

    member node.Size: int =
        1 + List.sumBy (fun (branch: Node) -> branch.Size) node.Branches

    member node.Has(wanted: int) : bool =
        node.Key = wanted
        || List.exists (fun (branch: Node) -> branch.Has wanted) node.Branches

    /// Whether wanted is somewhere below a red node.
    member node.BelowRed(wanted: int) : bool =
        node.Branches
        |> List.exists (fun branch -> (node.Red && branch.Has wanted) || branch.BelowRed wanted)

/// What a branch is told: its keys, the black nodes on every way down, and whether it may be red.
type Told =
    {
        Low: int
        High: int
        Black: int
        MayBeRed: bool
    }

let private branch (source: Source) (told: Told) (inner: Told -> Domain<Node option>) =
    let room black = (1 <<< black) - 1
    let fits = told.Low + room told.Black <= told.High - room told.Black
    let red = told.MayBeRed && fits && source.Draw(booleans ())

    if not red && told.Black = 0 then
        None
    else
        let black = if red then told.Black else told.Black - 1

        let key =
            source.Draw(
                integers ()
                |> Domain.atLeast (told.Low + room black)
                |> Domain.atMost (told.High - room black)
            )

        // No keys left are a range of one, where the height is 0 and none is drawn.
        let below lowest highest =
            {
                Low = min lowest highest
                High = highest
                Black = black
                MayBeRed = not red && lowest <= highest
            }

        let left = source.Draw(inner (below told.Low (key - 1)))
        let right = source.Draw(inner (below (key + 1) told.High))

        Some
            {
                Red = red
                Key = key
                Branches = List.choose id [ left; right ]
            }

/// A red-black tree, or none, up to three black nodes high, as shrinks.recursive says it's drawn.
let private balanced () =
    integers ()
    |> Domain.atLeast 0
    |> Domain.atMost 3
    |> Domain.flatMap (fun height ->
        recursive
            {
                Low = -1000
                High = 1000
                Black = height
                MayBeRed = false
            }
            (fun told inner -> Domain.ofSource (fun source -> branch source told inner)))

let private asked () =
    domain {
        let! tree = balanced ()
        and! key = integers ()
        return (tree, key)
    }

let private isBelowRed (tree: Node option, key) =
    match tree with
    | Some tree -> tree.Size >= 5 && tree.BelowRed key
    | None -> false

[<Fact>]
let ``a recursive shrink is every edition's, its domain in F#'s words`` () =
    let shrinks = (section [ "shrinks"; "recursive"; "shrinks" ]).AsArray()
    Assert.NotEmpty shrinks
    let domain = asked ()

    let run (source: Source) =
        if isBelowRed (source.Draw(domain, Label.Draw)) then
            Ran.Failing source.Typed
        else
            Ran.Passing source.Typed

    for each in shrinks do
        let first =
            run (Source.Spanned(ChoiceSequence.Parse(each["from"].GetValue<string>()).Choices))

        Assert.True first.Failed

        let ended =
            Shrinker.ShrinkRelated(
                first.Drawn,
                (fun candidate -> run (Source.Spanned candidate)),
                branched = (fun tree -> run (Source.Branched tree))
            )

        Assert.Equal(
            (each["found"].GetValue<string>(), each["runs"].GetValue<int>(), each["steps"].GetValue<int>()),
            (ChoiceSequence(ended.Choices.Choices).Text, ended.Runs, ended.Steps)
        )

/// Two whole numbers, as a record holds them.
type Pair = { Left: int64; Right: int64 }

let private pairOf (left: Domain<int64>) (right: Domain<int64>) =
    domain {
        let! one = left
        and! two = right
        return { Left = one; Right = two }
    }

let private longs least most =
    integersOf<int64>() |> Domain.atLeast least |> Domain.atMost most

let private to1000 pair = pair.Left + pair.Right = 1000L

/// Each of the contract's amounts shrinks, by its name: its domain in F#'s words, and when it fails.
let private amounts: (string * (Domain<Pair> * (Pair -> bool))) list =
    [
        "a pair that overflows",
        (pairOf (integersOf<int64>() |> Domain.atLeast 1L) (integersOf<int64>() |> Domain.atLeast 0L),
         fun pair -> pair.Left + pair.Right < 0L)
        "from 1 and from 0", (pairOf (longs 1L 1000L) (longs 0L 1000L), to1000)
        "one below 0", (pairOf (longs -1000L 1000L) (longs 0L 1000L), to1000)
        "unlike mosts", (pairOf (longs 1L 999L) (longs 1L 1000L), to1000)
        "unlike types",
        (domain {
            let! one = longs 1L 1000L
            and! two = integers () |> Domain.atLeast 0 |> Domain.atMost 1000
            return { Left = one; Right = int64 two }
         },
         to1000)
    ]

[<Fact>]
let ``an amounts shrink is every edition's, its domain in F#'s words`` () =
    let shrinks = (section [ "shrinks"; "amounts"; "shrinks" ]).AsArray()
    let found = Map.ofList amounts

    let names =
        [
            for each in shrinks do
                let name = each["name"].GetValue<string>()
                let domain, fails = found[name]

                let run (source: Source) =
                    if fails (source.Draw(domain, Label.Draw)) then
                        Ran.Failing source.Typed
                    else
                        Ran.Passing source.Typed

                let first =
                    run (Source.Spanned(ChoiceSequence.Parse(each["from"].GetValue<string>()).Choices))

                Assert.True first.Failed

                let ended =
                    Shrinker.ShrinkRelated(first.Drawn, (fun candidate -> run (Source.Spanned candidate)))

                Assert.Equal(
                    (name, each["found"].GetValue<string>(), each["runs"].GetValue<int>(), each["steps"].GetValue<int>()),
                    (name, ChoiceSequence(ended.Choices.Choices).Text, ended.Runs, ended.Steps)
                )

                name
        ]

    Assert.Equal<Set<string>>(amounts |> List.map fst |> Set.ofList, Set.ofList names)
