module Proptastic.FSharp.Tests.ConformanceTests

open System
open System.IO
open System.Text.Json.Nodes
open System.Text.RegularExpressions
open Proptastic
open Proptastic.FSharp
open Xunit

/// The pinned contract, found from the build's folder up to the repository's.
let contract =
    lazy
        (let rec root (folder: DirectoryInfo) =
            if File.Exists(Path.Combine(folder.FullName, "Proptastic.slnx")) then
                folder.FullName
            else
                root folder.Parent

         JsonNode.Parse(
             File.ReadAllText(Path.Combine(root (DirectoryInfo AppContext.BaseDirectory), "contract/v1.json"))
         ))

/// The contract's conformance scenarios.
let private contracted () =
    let read: JsonNode = contract.Value
    let conformance = read["conformance"]
    conformance["scenarios"].AsArray()

/// C11's counter, a class as C#'s is, so neither shows a state after a step.
type Counter() =
    member val Value = 0 with get, set

/// C1 to C4: a list, an integer, a string and a boolean, each checked as drawn.
let private plain: (string * (unit -> unit)) list =
    [
        "C1",
        fun () ->
            forAll (lists (integers ()))
            |> seed 1UL
            |> check (fun xs -> Assert.Equal(List.length xs, List.length (List.distinct xs)))
        "C2",
        (fun () ->
            forAll (integers ())
            |> seed 1UL
            |> check (fun number -> Assert.True(number < 100)))
        "C3",
        (fun () ->
            forAll (strings ())
            |> seed 1UL
            |> check (fun text -> Assert.True(text.Length < 3)))
        "C4", (fun () -> forAll (booleans ()) |> seed 1UL |> check (fun flag -> Assert.False flag))
    ]

/// C5 to C7: the bounds a number reaches, pinned, summed or infinite.
let private bounds: (string * (unit -> unit)) list =
    [
        "C5",
        fun () ->
            forAll (integers ())
            |> example 5
            |> seed 1UL
            |> check (fun number -> Assert.NotEqual(5, number))
        "C6",
        (fun () ->
            forAll (lists (integers ()))
            |> seed 1UL
            |> check (fun xs -> Assert.True(List.sum xs < 100)))
        "C7",
        fun () ->
            forAll (doubles ())
            |> seed 1UL
            |> check (fun number -> Assert.False(Double.IsInfinity number))
    ]

/// C8 to C10: numbers written as F# writes them, doubles, floats and bounded waits.
let private literals: (string * (unit -> unit)) list =
    [
        "C8",
        fun () ->
            forAll (lists (doubles ()))
            |> example [ 1.0E-5; 1.0E-4; 0.001; 9999999.0; 1.0E7; 0.30000000000000004 ]
            |> seed 1UL
            |> check (fun numbers -> Assert.Empty numbers)
        "C9",
        fun () ->
            forAll (lists (floats ()))
            |> example [ 2.4414062E-4f; 1.0E-5f; 1.4E-45f; 1.6777216E7f ]
            |> seed 1UL
            |> check (fun numbers -> Assert.Empty numbers)
        "C10",
        fun () ->
            forAll (lists (integers () |> Domain.atLeast 0 |> Domain.atMost 100) |> Domain.ofSize 5)
            |> seed 1UL
            |> check (fun waits -> Assert.True(List.sum waits < 9))
    ]

/// C11: steps, as a class C#'s counter is.
let private ofSteps: (string * (unit -> unit)) list =
    [
        "C11",
        fun () ->
            steps (fun () -> Counter())
            |> Steps.step "add" (integers ()) (fun counter amount ->
                assume (amount > 0)
                counter.Value <- counter.Value + amount)
            |> Steps.invariant "stays below 2" (fun counter -> counter.Value < 2)
            |> forAll
            |> example
                [
                    Properties.Step("add", 0)
                    Properties.Step("add", 1)
                    Properties.Step("add", 1)
                ]
            |> seed 1UL
            |> check ()
    ]

/// C12: a domain { } of two numbers joined.
let private ofDomain: (string * (unit -> unit)) list =
    [
        "C12",
        fun () ->
            let versions =
                domain {
                    let! major = integers () |> Domain.atLeast 0 |> Domain.atMost 5
                    and! minor = integers () |> Domain.atLeast 0 |> Domain.atMost 5
                    return $"{major}.{minor}"
                }

            forAll (lists versions)
            |> seed 1UL
            |> check (fun versions ->
                Assert.All(versions, (fun version -> Assert.StartsWith("0", version, StringComparison.Ordinal))))
    ]

/// The contract's scenarios as F# properties, each as C#'s ConformanceTests writes it.
let private scenarios: (string * (unit -> unit)) list =
    List.concat [ plain; bounds; literals; ofSteps; ofDomain ]

/// The masks' regexes, as the C# edition's are.
let private test = Regex("^(?<test>.+?) failed (?=after|on)")
let private tries = Regex(" failed after (?<tries>1 try|[\\d,]+ tries) ")
let private seedIn = Regex("\\(seed (?<seed>0x[0-9a-f]+)\\)")

let private drawNames =
    Regex("(?<before>counterexample: |, )(?<name>[a-z][A-Za-z0-9_]*) = ")

let private stacked = Regex("^(?<indent> *)(?<key>pin it|rerun|failed at|saved):$")
let private pin = Regex("^(?<key> *pin it: ).*$")
let private facts = Regex("^ *(?<key>rerun|failed at|saved): .*$")

/// The report after the lead a failure may have, a blank line between: as Java's report() is.
let private report (message: string) =
    let message = message.Replace("\r", "")
    let lead = message.IndexOf "\n\n"

    if lead >= 0 && not (message.Substring(0, lead).Contains " failed ") then
        message.Substring(lead + 2)
    else
        message

/// Each stacked fact's lines put on its key's line, as a fact that fits is printed.
let private unstacked (report: string) =
    let lines = Collections.Generic.List<string>()
    let mutable stackedAt = -1

    for line in report.Split '\n' do
        let indent = line.Length - line.TrimStart(' ').Length

        if stackedAt >= 0 && indent > stackedAt then
            lines[lines.Count - 1] <- lines[lines.Count - 1] + " " + line.Trim()
        else
            let opened = stacked.Match line

            stackedAt <-
                if opened.Success then
                    opened.Groups["indent"].Length
                else
                    -1

            lines.Add line

    List.ofSeq lines

let private masked (line: string) =
    let header =
        tries.Replace(test.Replace(line, "<test> failed ", 1), " failed after <tries> ", 1)

    let unnamed =
        drawNames.Replace(seedIn.Replace(header, "(seed <seed>)", 1), (fun found -> found.Groups["before"].Value))

    pin.Replace(unnamed, (fun found -> found.Groups["key"].Value + "<pin>"), 1)

/// <paramref name="line"/> of the contract's report in F#'s literals: a list's items a
/// semicolon apart, F#'s <c>infinity</c>; the only differences the F# edition registers.
let private inFSharp (line: string) =
    let lists = Regex("\\[[^\\]]*\\]")
    lists.Replace(line, (fun found -> found.Value.Replace(", ", "; "))).Replace("Infinity", "infinity")

[<Fact>]
let ``each scenario is an F# property`` () =
    let ids =
        contracted ()
        |> Seq.map (fun scenario -> scenario["id"].GetValue<string>())
        |> Seq.sort
        |> List.ofSeq

    Assert.Equal<string list>(ids, scenarios |> List.map fst |> List.sort)

[<Fact>]
let ``each scenario reports what the contract says, in F#'s literals`` () =
    for scenario in contracted () do
        let id = scenario["id"].GetValue<string>()
        let property = scenarios |> List.find (fun (named, _) -> named = id) |> snd
        let failure = Failures.report property

        let expected =
            scenario["report"].AsArray()
            |> Seq.map (fun line -> inFSharp (line.GetValue<string>()))
            |> List.ofSeq

        let reported =
            unstacked (report failure)
            |> List.filter (fun line -> not (facts.IsMatch line))
            |> List.map masked

        Assert.Equal((id, String.Join("\n", expected)), (id, String.Join("\n", reported)))
