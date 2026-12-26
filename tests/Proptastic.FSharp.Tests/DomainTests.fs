module Proptastic.FSharp.Tests.DomainTests

open System
open Proptastic
open Proptastic.Choices
open Proptastic.FSharp
open Xunit

/// What <paramref name="domain"/> draws from the random stream of <paramref name="seed"/>: its
/// value, the choices it took and the spans they fall in, as the shrinker reads them.
let private drawn (seed: uint64) (domain: Domain<'T>) =
    let random = Source.Random seed
    let value = random.Draw domain
    let choices = random.Choices
    let spanned = Source.Spanned choices.Choices
    spanned.Draw domain |> ignore
    value, choices.Text, spanned.Typed.Spans.Text

/// Whether <paramref name="fsharp"/> draws as <paramref name="csharp"/> does, seed by seed: the
/// same choices, the same spans, and the same value once converted.
let private drawsAs (csharp: Domain<'C>) (convert: 'C -> 'F) (fsharp: Domain<'F>) =
    for seed in 1UL .. 50UL do
        let csharpValue, csharpChoices, csharpSpans = drawn seed csharp
        let fsharpValue, fsharpChoices, fsharpSpans = drawn seed fsharp
        Assert.Equal((seed, csharpChoices, csharpSpans), (seed, fsharpChoices, fsharpSpans))
        Assert.Equal<'F>(convert csharpValue, fsharpValue)

[<Fact>]
let ``F#'s lists, sets, maps and options draw as C#'s collections do`` () =
    lists (integers ())
    |> drawsAs (Properties.Lists(Properties.Integers())) List.ofSeq

    sets (integers ()) |> drawsAs (Properties.Sets(Properties.Integers())) Set.ofSeq

    maps (integers ()) (strings ())
    |> drawsAs (Properties.Maps(Properties.Integers(), Properties.Strings())) (fun drawn ->
        drawn |> Seq.map (fun entry -> entry.Key, entry.Value) |> Map.ofSeq)

    optionals (strings ())
    |> drawsAs (Properties.Optionals(Properties.Strings())) Option.ofObj

[<Fact>]
let ``and! draws as C#'s Domain(a, b, make) does, each part in a field's span`` () =
    domain {
        let! number = integers ()
        and! text = strings ()
        return (number, text)
    }
    |> drawsAs (Properties.Domain(Properties.Integers(), Properties.Strings(), fun number text -> (number, text))) id

    domain {
        let! first = integers ()
        and! second = booleans ()
        and! third = strings ()
        return (first, second, third)
    }
    |> drawsAs
        (Properties.Domain(
            Properties.Integers(),
            Properties.Booleans(),
            Properties.Strings(),
            fun first second third -> (first, second, third)
        ))
        id

[<Fact>]
let ``let! draws as Domain.flatMap does`` () =
    domain {
        let! size = integers () |> Domain.atLeast 0 |> Domain.atMost 5
        let! items = lists (booleans ()) |> Domain.ofSize size
        return items
    }
    |> drawsAs
        (Properties
            .Integers()
            .AtLeast(0)
            .AtMost(5)
            .FlatMap(fun size ->
                Properties
                    .Lists(Properties.Booleans())
                    .OfSize(size)
                    .FlatMap(fun items -> Properties.Domain(fun _ -> items))))
        List.ofSeq

[<Fact>]
let ``the spans of and! and let! are pinned`` () =
    let _, _, merged =
        drawn
            1UL
            (domain {
                let! number = integers ()
                and! flag = booleans ()
                return (number, flag)
            })

    let _, _, bound =
        drawn
            1UL
            (domain {
                let! number = integers ()
                let! flag = booleans ()
                return (number, flag)
            })

    Assert.Equal("record[0,2){field[0,1) field[1,2)}", merged)
    Assert.Equal("", bound)

[<Fact>]
let ``ofSize takes a count, one bound of each kind, or two`` () =
    let sizes (domain: Domain<int list>) =
        [
            for seed in 1UL .. 200UL -> let value, _, _ = drawn seed domain in List.length value
        ]

    let numbers = lists (integers ())
    Assert.All(sizes (numbers |> Domain.ofSize 3), fun size -> Assert.Equal(3, size))
    Assert.All(sizes (numbers |> Domain.ofSize (AtLeast 2)), fun size -> Assert.True(size >= 2))
    Assert.All(sizes (numbers |> Domain.ofSize (AtMost 2)), fun size -> Assert.True(size <= 2))
    Assert.All(sizes (numbers |> Domain.ofSize (GreaterThan 2)), fun size -> Assert.True(size > 2))
    Assert.All(sizes (numbers |> Domain.ofSize (LessThan 2)), fun size -> Assert.True(size < 2))

    Assert.All(sizes (numbers |> Domain.ofSize (AtLeast 1, AtMost 3)), fun size -> Assert.InRange(size, 1, 3))

    Assert.All(sizes (numbers |> Domain.ofSize (GreaterThan 1, LessThan 4)), fun size -> Assert.InRange(size, 2, 3))

[<Fact>]
let ``ofLength takes a count, one bound of each kind, or two`` () =
    let lengths (domain: Domain<string>) =
        [
            for seed in 1UL .. 200UL -> let value, _, _ = drawn seed domain in value.Length
        ]

    let text = strings () |> Domain.from [ "ab" ]
    Assert.All(lengths (text |> Domain.ofLength 3), fun length -> Assert.Equal(3, length))
    Assert.All(lengths (text |> Domain.ofLength (AtLeast 2)), fun length -> Assert.True(length >= 2))
    Assert.All(lengths (text |> Domain.ofLength (AtMost 2)), fun length -> Assert.True(length <= 2))
    Assert.All(lengths (text |> Domain.ofLength (GreaterThan 2)), fun length -> Assert.True(length > 2))
    Assert.All(lengths (text |> Domain.ofLength (LessThan 2)), fun length -> Assert.True(length < 2))

    Assert.All(lengths (text |> Domain.ofLength (AtLeast 1, AtMost 3)), fun length -> Assert.InRange(length, 1, 3))

[<Fact>]
let ``a size on a domain with none is refused, naming it`` () =
    let refused =
        Assert.Throws<ArgumentException>(fun () -> integers () |> Domain.ofSize 3 |> ignore)

    Assert.Contains("Domain.ofSize refines lists, sets, maps, strings and bytes", refused.Message)

type Leaf = { Name: string }

type Tree =
    | Empty
    | Node of Tree * Leaf * Tree

type Shape =
    | Circle of radius: float
    | Rect of width: float * height: float

[<Fact>]
let ``any finds records, unions and F#'s collections, and every draw ends`` () =
    for seed in 1UL .. 200UL do
        let tree, _, _ = drawn seed (any<Tree>())
        let shapes, _, _ = drawn seed (any<Shape list>())
        let pair, _, _ = drawn seed (any<Map<int, string option> * Result<int, string>>())
        ignore (tree, shapes, pair)

/// A type a term holds, which holds itself too.
type Ty =
    | Base
    | Arrow of Ty * Ty

type Wrapped =
    | Leaf
    | Wrap of Ty * Wrapped

[<Fact>]
let ``any cuts a union short by the ways back into it, as C#'s Any does`` () =
    // The third Wrap is two ways back into Wrapped, so the Ty it holds is cut short four ways back
    // into a type being drawn, two Arrows in: before then any case is drawn.
    let choices = ChoiceSequence.Parse("1 0 1 0 1 1 1 0 0 0 0").Choices
    let drawn = Source.Replay(choices).Draw(any<Wrapped>())
    let deepest = Wrap(Arrow(Arrow(Base, Base), Base), Leaf)
    Assert.Equal(Wrap(Base, Wrap(Base, deepest)), drawn)

[<Fact>]
let ``any shrinks a union toward its first case`` () =
    let report =
        Failures.report (fun () -> forAll (any<Tree>()) |> seed 1UL |> check (fun tree -> tree = Empty))

    Assert.Contains("shrunk counterexample: tree = Node (_, { Name = _ }, _)", report)
    Assert.Contains("pin it: |> example (Node (Empty, { Name = \"\" }, Empty))", report)

[<Fact>]
let ``any draws a C# record's required members, and pins them as F# sets them`` () =
    let saves =
        [
            for seed in 1UL .. 200UL ->
                let save, _, _ = drawn seed (any<RequiredSample.SlotSave>())
                save
        ]

    Assert.Contains(saves, fun save -> save.Name.Length > 0 && save.Level <> 0 && save.Slot <> 0)
    Assert.Contains(saves, fun save -> save.Hard)

    let report =
        Failures.report (fun () ->
            forAll (any<RequiredSample.SlotSave>())
            |> seed 1UL
            |> check (fun save -> save.Level = 7))

    Assert.Contains("pin it: |> example (new SlotSave(Name = \"\", Level = 0, Hard = false, Slot = 0))", report)

    let seen = ResizeArray()

    forAll (any<RequiredSample.SlotSave>())
    |> example (RequiredSample.SlotSave(Name = "", Level = 0, Hard = false, Slot = 0))
    |> tries 1
    |> check (fun save -> seen.Add save)

    Assert.Equal(RequiredSample.SlotSave(Name = "", Level = 0, Hard = false, Slot = 0), seen[0])

[<Fact>]
let ``map, filter and flatMap pipe`` () =
    forAll (
        integers ()
        |> Domain.map (fun number -> number * 2)
        |> Domain.filter (fun number -> number <> 0)
    )
    |> check (fun even -> even % 2 = 0 && even <> 0)

    forAll (
        integers ()
        |> Domain.atLeast 0
        |> Domain.atMost 5
        |> Domain.flatMap (fun size -> lists (booleans ()) |> Domain.ofSize size)
    )
    |> check (fun flags -> List.length flags <= 5)

[<Fact>]
let ``refinements keep their domain's type, so they chain`` () =
    forAll (doubles () |> Domain.atLeast 0.0 |> Domain.lessThan 1.0 |> Domain.finite)
    |> check (fun fraction -> fraction >= 0.0 && fraction < 1.0)

    forAll (integersOf<int64>() |> Domain.greaterThan 0L)
    |> check (fun count -> count > 0L)

type Trade = { Symbol: string; Quantity: int }

[<Fact>]
let ``withMember gives a record's field a domain of its own`` () =
    forAll (
        any<Trade>()
        |> Domain.withMember <@ fun trade -> trade.Quantity @> (integers () |> Domain.atLeast 1)
        |> Domain.withMember <@ fun trade -> trade.Symbol @> (elements [ "ABC"; "XYZ" ])
    )
    |> check (fun trade -> trade.Quantity >= 1 && trade.Symbol.Length = 3)

[<Fact>]
let ``bytes as encoded text draw as C#'s do`` () =
    bytes () |> Domain.inBase64 |> drawsAs (Properties.Bytes().InBase64()) id

    bytes ()
    |> Domain.inBase64
    |> Domain.urlSafe
    |> Domain.unpadded
    |> drawsAs (Properties.Bytes().InBase64().UrlSafe().Unpadded()) id

    bytes () |> Domain.inHex |> drawsAs (Properties.Bytes().InHex()) id

    bytes ()
    |> Domain.inBase64
    |> Domain.nonCanonical
    |> drawsAs (Properties.Bytes().InBase64().NonCanonical()) id

    bytes ()
    |> Domain.inHex
    |> Domain.nonCanonical
    |> drawsAs (Properties.Bytes().InHex().NonCanonical()) id

[<Fact>]
let ``dates and date-times as serial numbers draw as C#'s do`` () =
    dates ()
    |> Domain.inSerials Serial.Excel1900
    |> drawsAs (Properties.Dates().InSerials Serial.Excel1900) id

    dateTimes ()
    |> Domain.inSerials Serial.OleAutomation
    |> drawsAs (Properties.DateTimes().InSerials Serial.OleAutomation) id

[<Fact>]
let ``the internet's words take the test's own hosts, as C#'s do`` () =
    domains () |> drawsAs (Internet.Domains()) id
    emails () |> drawsAs (Internet.Emails()) id
    urls () |> drawsAs (Internet.Urls()) id
    ipAddresses () |> drawsAs (Internet.IpAddresses()) id

    let hosts = elements [ "example.com"; "example.org" ]

    domains (elements [ "test" ])
    |> drawsAs (Internet.Domains(Properties.Elements("test"))) id

    emails hosts
    |> drawsAs (Internet.Emails(Properties.Elements("example.com", "example.org"))) id

    urls (domains ()) |> drawsAs (Internet.Urls(Internet.Domains())) id

[<Fact>]
let ``paths take a profile, as C#'s do`` () =
    paths () |> drawsAs (Properties.Paths()) id
    paths PathProfile.Posix |> drawsAs (Properties.Paths PathProfile.Posix) id
    paths PathProfile.Windows |> drawsAs (Properties.Paths PathProfile.Windows) id

[<Fact>]
let ``excluding keeps integers and dates what they were, and leaves out days`` () =
    integers ()
    |> Domain.excluding [ 0 ]
    |> Domain.atLeast -1
    |> Domain.atMost 1
    |> drawsAs (Properties.Integers().Excluding(0).AtLeast(-1).AtMost(1)) id

    dates ()
    |> Domain.excluding [ DayOfWeek.Saturday; DayOfWeek.Sunday ]
    |> Domain.on [ DayOfWeek.Monday; DayOfWeek.Saturday ]
    |> drawsAs
        (Properties.Dates().Excluding(DayOfWeek.Saturday, DayOfWeek.Sunday).On(DayOfWeek.Monday, DayOfWeek.Saturday))
        id

    forAll (dates () |> Domain.excluding (fun day -> day.Day = 13))
    |> check (fun day -> day.Day <> 13)

    strings ()
    |> Domain.excluding [ "" ]
    |> drawsAs (Properties.Strings().Excluding("")) id

[<Fact>]
let ``sizes, lengths and strings' refinements draw as C#'s do`` () =
    lists (integers ())
    |> Domain.averageSize 3.0
    |> drawsAs (Properties.Lists(Properties.Integers()).AverageSize 3.0) List.ofSeq

    strings ()
    |> Domain.averageLength 4.0
    |> drawsAs (Properties.Strings().AverageLength 4.0) id

    strings () |> Domain.nonBlank |> drawsAs (Properties.Strings().NonBlank()) id

    strings ()
    |> Domain.singleLine
    |> drawsAs (Properties.Strings().SingleLine()) id

    strings ()
    |> Domain.loneSurrogates
    |> drawsAs (Properties.Strings().LoneSurrogates()) id

[<Fact>]
let ``the calendar's, numbers' and identifiers' other words draw as C#'s do`` () =
    dateTimes () |> drawsAs (Properties.DateTimes()) id
    offsets () |> drawsAs (Properties.Offsets()) id
    numerals () |> drawsAs (Properties.Numerals()) id
    isins () |> drawsAs (Properties.Isins()) id

[<Fact>]
let ``named and writtenAs say how a failure shows the draw`` () =
    let report =
        Failures.report (fun () ->
            forAll (integers () |> Domain.atLeast 1 |> Domain.named "count")
            |> seed 1UL
            |> check (fun _ -> false))

    Assert.Contains("count = 1", report)

    let written =
        Failures.report (fun () ->
            forAll (
                integers ()
                |> Domain.atLeast 1
                |> Domain.writtenAs (fun count -> $"Count {count}")
            )
            |> seed 1UL
            |> check (fun count -> count < 0))

    Assert.Contains("|> example (Count 1)", written)

[<Fact>]
let ``a region zone's date-times, Proptastic.Zones's words, are F#'s too`` () =
    forAll ((dateTimes ()).InZones(Regions.Zones()))
    |> tries 20
    |> check (fun zoned -> not (isNull zoned.Zone))

[<Fact>]
let ``the internet's words take a refined domain of hosts`` () =
    emails (strings () |> Domain.from [ Alphabets.lowercase ] |> Domain.ofLength 3)
    |> drawsAs (Internet.Emails(Properties.Strings().From(Properties.Lowercase).OfLength(3))) id

type Expr =
    | Num of int
    | Minus of Expr * Expr

[<Fact>]
let ``recursive takes its rule as a lambda`` () =
    let expressions =
        recursive (integers () |> Domain.atLeast 0 |> Domain.atMost 9 |> Domain.map Num) (fun inner ->
            domain {
                let! left = inner
                and! right = inner
                return Minus(left, right)
            })

    let rec depth expr =
        match expr with
        | Num _ -> 0
        | Minus(left, right) -> 1 + max (depth left) (depth right)

    forAll expressions |> tries 50 |> check (fun expr -> depth expr < 100)

/// A record that holds itself through a list.
type Forest = { Trees: Forest list }

/// A union each case of which holds a forest, which holds forests but never a plot.
type Plot =
    | Wood of Forest
    | Copse of Forest

[<Fact>]
let ``any ends a union whose cases hold a type that holds itself`` () =
    let plots =
        [
            for seed in 1UL .. 200UL -> let plot, _, _ = drawn seed (any<Plot>()) in plot
        ]

    Assert.Contains(plots, (fun plot -> plot.IsWood))
    Assert.Contains(plots, (fun plot -> plot.IsCopse))

/// A record that may hold itself twice.
type Branch =
    {
        Value: int
        Left: Branch option
        Right: Branch option
    }

let rec private depth (branch: Branch option) =
    match branch with
    | None -> 0
    | Some branch -> 1 + max (depth branch.Left) (depth branch.Right)

[<Fact>]
let ``any ends a record that may hold itself twice past four levels`` () =
    let depths =
        [
            for seed in 1UL .. 500UL -> let branch, _, _ = drawn seed (any<Branch>()) in depth (Some branch)
        ]

    Assert.Contains(5, depths)
    Assert.All(depths, (fun each -> Assert.InRange(each, 1, 5)))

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
    let depths =
        [
            for seed in 1UL .. 500UL -> let grove, _, _ = drawn seed (any<Grove>()) in groveDepth grove
        ]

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
        [
            for seed in 1UL .. 4_000UL -> let shelf, _, _ = drawn seed (any<Shelf>()) in shelf
        ]
        |> List.choose (fun shelf -> shelf.Next |> Option.bind _.Next |> Option.bind _.Next |> Option.bind _.Next)

    Assert.All(fifths, (fun fifth -> Assert.True(fifth.Next.IsNone)))
    Assert.InRange(fifths |> List.averageBy (fun fifth -> float fifth.Books.Length), 5.5, 8.5)

    Assert.InRange(
        float (fifths |> List.filter _.Label.IsSome |> List.length)
        / float fifths.Length,
        0.65,
        0.85
    )
