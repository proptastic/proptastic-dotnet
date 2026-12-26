/// The public shrinking challenge, github.com/jlink/shrinking-challenge: eleven failures that are
/// hard to shrink, each written in F#'s own words, records, unions, lists, domain { } and
/// any<'T>, as they build their draws, and run as a test runs a property, from many seeds. Every
/// seed's failure must end at the smallest answer, the one C#, Java, Rust and Swift end at.
/// PROPTASTIC_CHALLENGE_SEEDS=1000 takes that many seeds, from PROPTASTIC_CHALLENGE_FROM on, and
/// writes what each check's failures ended at to PROPTASTIC_CHALLENGE_OUT, as the editions'
/// results are measured.
module Proptastic.FSharp.Tests.ShrinkingChallengeTests

open System
open System.Collections.Generic
open System.IO
open Proptastic
open Proptastic.FSharp
open Proptastic.Running
open Xunit

let private given name =
    match Environment.GetEnvironmentVariable name with
    | null
    | "" -> None
    | said -> Some(UInt64.Parse said)

let private measuring = given "PROPTASTIC_CHALLENGE_SEEDS"

let private seeds = defaultArg measuring 50UL

let private from = defaultArg (given "PROPTASTIC_CHALLENGE_FROM") 1UL

/// How many tries a seed has to fail in, as the other editions give it.
let private tries' = 10_000

/// What a run here leaves alone: no saved counterexample replayed, no corpus, no files, and no
/// redraws after the shrink, so the counterexample is printed whole, and on one line.
let private plain =
    Dictionary<string, string>(
        dict
            [
                "PROPTASTIC_REPLAY", "false"
                "PROPTASTIC_CORPUS", "off"
                "PROPTASTIC_EVENTS", "false"
                "PROPTASTIC_REDRAWS", "0"
                "COLUMNS", "1000"
            ]
    )

/// The shrunk counterexample the failure of <paramref name="property"/> printed, or None where it passed.
let private shrunk (property: unit -> unit) =
    let line = "shrunk counterexample: "

    try
        property ()
        None
    with :? PropertyFailedException as failure ->
        failure.Message.Split '\n'
        |> Array.map _.Trim()
        |> Array.tryFind _.StartsWith(line, StringComparison.Ordinal)
        |> Option.map _.Substring(line.Length)
        |> Option.orElse (Some failure.Message)

/// What the property <paramref name="run"/> checks from each seed ended at, for each seed whose tries found a failure.
/// Each is the counterexample the failure printed, and the runs its shrink took.
let private ends (run: uint64 -> unit) =
    use _ = Settings.Within plain
    let runs = ref 0
    use _ = ShrinkRuns.Told(fun took -> runs.Value <- took)

    [ from .. from + seeds - 1UL ]
    |> List.choose (fun each -> shrunk (fun () -> run each) |> Option.map (fun value -> value, runs.Value))

let private said name smallest (ends: (string * int) list) =
    let counts = ends |> List.countBy fst |> List.sortByDescending snd
    let atSmallest = ends |> List.filter (fst >> (=) smallest) |> List.length
    let runs = ends |> List.map snd

    let lines =
        $"{name}: {ends.Length} failures, {counts.Length} ways to end, {atSmallest} at the smallest, %.0f{List.averageBy float runs} runs, {List.max runs} at most"
        :: $"  smallest: {smallest}"
        :: [ for answer, count in List.truncate 5 counts -> $"  {count}  {answer}" ]

    let file =
        match Environment.GetEnvironmentVariable "PROPTASTIC_CHALLENGE_OUT" with
        | null
        | "" -> Path.Combine(Path.GetTempPath(), "proptastic-challenge-fsharp.txt")
        | named -> named

    File.AppendAllLines(file, lines)

/// Holds that every seed's failure ended at <paramref name="smallest"/>, or, where a person
/// measures, writes what they ended at.
let private every name (smallest: string) (ends: (string * int) list) =
    match measuring with
    | Some _ -> said name smallest ends
    | None -> Assert.Equal<string list>(List.replicate (int seeds) smallest, List.map fst ends)

/// A list's sum as a 16-bit number, wrapping as the challenge's shorts wrap.
let private sum (list: int16 list) = List.fold (+) 0s list

[<Fact>]
let bound5 () =
    let shorts = lists (integersOf<int16>())

    ends (fun each ->
        forAll (shorts, shorts, shorts, shorts, shorts)
        |> seed each
        |> tries tries'
        |> check (fun a b c d e ->
            let sums = [ sum a; sum b; sum c; sum d; sum e ]
            not (sums |> List.forall (fun total -> total < 256s) && sum sums >= 5s * 256s)))
    |> every "bound5" "a = [], b = [], c = [], d = [-1], e = [-32768]"

/// A number, or two expressions added or divided.
type Exp =
    | Number of int
    | Add of Exp * Exp
    | Divide of Exp * Exp

/// Its value, None where it divides by 0.
let rec private value exp =
    match exp with
    | Number number -> Some number
    | Add(left, right) -> Option.map2 (+) (value left) (value right)
    | Divide(left, right) ->
        match value left, value right with
        | Some _, Some 0 -> None
        | Some left, Some -1 -> Some(-left)
        | Some left, Some right -> Some(left / right)
        | _ -> None

let rec private dividesByALiteral0 exp =
    match exp with
    | Number _ -> false
    | Divide(_, Number 0) -> true
    | Add(left, right)
    | Divide(left, right) -> dividesByALiteral0 left || dividesByALiteral0 right

[<Fact>]
let calculator () =
    ends (fun each ->
        forAll (any<Exp>())
        |> seed each
        |> tries tries'
        |> check (fun exp -> dividesByALiteral0 exp || (value exp).IsSome))
    |> every "calculator" "exp = Divide (Number 0, Add (Number 0, Number 0))"

[<Fact>]
let coupling () =
    let indexes = lists (integers () |> Domain.atLeast 0 |> Domain.atMost 10)

    ends (fun each ->
        forAll indexes
        |> seed each
        |> tries tries'
        |> check (fun list ->
            List.exists (fun index -> index >= list.Length) list
            || not (
                list
                |> List.indexed
                |> List.exists (fun (at, index) -> index <> at && list[index] = at)
            )))
    |> every "coupling" "list = [1; 0]"

/// A list and a number to delete from it once.
type Deleted = { List: int list; Number: int }

[<Fact>]
let deletion () =
    ends (fun each ->
        forAll (any<Deleted>())
        |> seed each
        |> tries tries'
        |> check (fun deleted ->
            let at = List.tryFindIndex ((=) deleted.Number) deleted.List

            let left =
                at
                |> Option.map (fun at -> List.removeAt at deleted.List)
                |> Option.defaultValue deleted.List

            not (List.contains deleted.Number left)))
    |> every "deletion" "deleted = { List = [0; 0]; Number = 0 }"

/// Two numbers from 1.
type Pair = { A: int; B: int }

let private pairs =
    let positive = integers () |> Domain.atLeast 1

    domain {
        let! a = positive
        and! b = positive
        return { A = a; B = b }
    }

let private differences (fails: Pair -> bool) =
    ends (fun each ->
        forAll pairs
        |> seed each
        |> tries tries'
        |> check (fun pair -> not (fails pair)))

let private apart pair = abs (pair.A - pair.B)

[<Fact>]
let difference () =
    differences (fun pair -> pair.A >= 10 && apart pair = 0)
    |> every "difference 1" "pair = { A = 10; B = 10 }"

    differences (fun pair -> pair.A >= 10 && apart pair >= 1 && apart pair <= 4)
    |> every "difference 2" "pair = { A = 10; B = 6 }"

    differences (fun pair -> pair.A >= 10 && apart pair = 1)
    |> every "difference 3" "pair = { A = 10; B = 9 }"

[<Fact>]
let distinct () =
    ends (fun each ->
        forAll (lists (integers ()))
        |> seed each
        |> tries tries'
        |> check (fun list -> (List.distinct list).Length < 3))
    |> every "distinct" "list = [0; 1; -1]"

[<Fact>]
let ``large union list`` () =
    ends (fun each ->
        forAll (lists (lists (integers ())))
        |> seed each
        |> tries tries'
        |> check (fun lists -> (lists |> List.concat |> List.distinct).Length <= 4))
    |> every "large union list" "lists = [[0; 1; -1; 2; -2]]"

[<Fact>]
let ``length list`` () =
    let sized =
        domain {
            let! length = integers () |> Domain.atLeast 1 |> Domain.atMost 100

            return!
                lists (integers () |> Domain.atLeast 0 |> Domain.atMost 1000)
                |> Domain.ofSize length
        }

    ends (fun each ->
        forAll sized
        |> seed each
        |> tries tries'
        |> check (fun list -> list |> List.forall (fun number -> number < 900)))
    |> every "length list" "list = [900]"

[<Fact>]
let ``nested lists`` () =
    ends (fun each ->
        forAll (lists (lists (integers ())))
        |> seed each
        |> tries tries'
        |> check (fun lists -> List.sumBy List.length lists <= 10))
    |> every "nested lists" "lists = [[0; 0; 0; 0; 0; 0; 0; 0; 0; 0; 0]]"

[<Fact>]
let reverse () =
    ends (fun each ->
        forAll (lists (integers ()))
        |> seed each
        |> tries tries'
        |> check (fun list -> List.rev list = list))
    |> every "reverse" "list = [0; 1]"

/// A heap of numbers, each at most those below it.
type Heap =
    {
        Top: int
        Left: Heap option
        Right: Heap option
    }

/// Heaps of numbers from <paramref name="least"/>, at most <paramref name="depth"/> deep.
let rec private heaps (least: int) (depth: int) : Domain<Heap option> =
    domain {
        let! present = if depth = 0 then domain { return false } else booleans ()

        if not present then
            return None
        else
            let! top = integers () |> Domain.atLeast least
            let! left = heaps top (depth - 1)
            let! right = heaps top (depth - 1)

            return
                Some
                    {
                        Top = top
                        Left = left
                        Right = right
                    }
    }

let rec private merged (one: Heap option) (other: Heap option) =
    match one, other with
    | None, only
    | only, None -> only
    | Some low, Some high when low.Top <= high.Top ->
        Some
            { low with
                Left = merged low.Right other
                Right = low.Left
            }
    | Some high, Some low ->
        Some
            { low with
                Left = merged low.Right (Some high)
                Right = low.Left
            }

/// Every number in the heap, in no order: the right side before the left.
let rec private numbers (heap: Heap option) =
    match heap with
    | None -> []
    | Some heap -> heap.Top :: numbers heap.Right @ numbers heap.Left

[<Fact>]
let ``wrong heap`` () =
    ends (fun each ->
        forAll (heaps 0 6)
        |> seed each
        |> tries tries'
        |> check (fun heap ->
            match heap with
            | None -> true
            | Some top ->
                // Wrong: only the top is taken in order.
                let list = top.Top :: numbers (merged top.Left top.Right)
                list = List.sort list))
    |> every
        "wrong heap"
        "heap = Some { Top = 0; Left = None; Right = Some { Top = 0; Left = Some { Top = 0; Left = None; Right = None }; Right = Some { Top = 1; Left = None; Right = None } } }"
