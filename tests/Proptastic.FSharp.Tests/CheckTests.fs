module Proptastic.FSharp.Tests.CheckTests

open System
open System.Collections.Generic
open System.Threading.Tasks
open Proptastic.FSharp
open Xunit

/// The report's lines, as a property's own test reads them.
let private reported (property: unit -> unit) =
    (Failures.report property).Replace("\r", "").Split '\n' |> List.ofArray

[<Fact>]
let ``a property that holds passes`` () =
    forAll (lists (integers ()))
    |> check (fun xs -> Assert.Equal(List.length xs, List.length (List.rev xs)))

[<Fact>]
let ``a failure prints its counterexample and pin in F#`` () =
    let report =
        reported (fun () ->
            forAll (lists (integers ()))
            |> seed 1UL
            |> check (fun xs -> Assert.Equal(List.length xs, List.length (List.distinct xs))))

    Assert.Equal<string list>(
        [
            "↳ Assert.Equal(List.length xs, List.length (List.distinct xs))   CheckTests.fs:24"
            ""
            "a failure prints its counterexample and pin in F# failed after 3 tries (seed 0x1)"
            "  shrunk counterexample: xs = [0; 0]"
            "                 pin it: |> example [0; 0]"
        ],
        report
    )

[<Fact>]
let ``a check that returns false fails, saying so where it is`` () =
    let report =
        reported (fun () ->
            forAll (lists (integers ()))
            |> seed 1UL
            |> check (fun xs -> xs = List.distinct xs))

    Assert.Equal<string list>(
        [
            "↳ xs = List.distinct xs returned false   CheckTests.fs:43"
            ""
            "a check that returns false fails, saying so where it is failed after 1 try (seed 0x1)"
            "  shrunk counterexample: xs = [0; 0]"
            "                 pin it: |> example [0; 0]"
        ],
        report
    )

[<Fact>]
let ``a false check over several lines shows the expression it returned, on its own line`` () =
    let report =
        reported (fun () ->
            forAll (lists (integers ()))
            |> seed 1UL
            |> check (fun xs ->
                let distinct = List.distinct xs
                // the last expression is what's returned
                xs = distinct))

    Assert.Equal("↳ xs = distinct returned false   CheckTests.fs:65", List.head report)

[<Fact>]
let ``a returned expression over several lines is shown from its first, joined and cut`` () =
    let report =
        reported (fun () ->
            forAll (lists (integers ()))
            |> seed 1UL
            |> check (fun xs ->
                let distinct = List.distinct xs

                List.length xs = List.length distinct
                && List.isEmpty xs = List.isEmpty distinct
                && List.forall (fun x -> List.contains x distinct) xs
                && xs = distinct))

    Assert.Equal(
        "↳ List.length xs = List.length distinct && List.isEmpty xs = List… returned false   CheckTests.fs:78",
        List.head report
    )

[<Fact>]
let ``a check that isn't a lambda is shown by its call`` () =
    let distinct (xs: int list) = xs = List.distinct xs

    let report =
        reported (fun () -> forAll (lists (integers ())) |> seed 1UL |> check distinct)

    Assert.Equal(
        "↳ forAll (lists (integers ())) |> seed 1UL |> check distinct returned false   CheckTests.fs:93",
        List.head report
    )

[<Fact>]
let ``a check that returns false is never a pass: the bool form is the one bound`` () =
    // were it bound to the form that returns nothing, the false would be dropped and it would pass
    Assert.Throws<Proptastic.PropertyFailedException>(fun () ->
        forAll (lists (integers ()))
        // The property is that reversing twice is the list, so it can't be written as the list.
        // fsharplint:disable-next-line Hints
        |> check (fun xs -> List.rev (List.rev xs) = 1 :: xs))
    |> ignore

[<Fact>]
let ``a check that returns true passes`` () =
    // The property is that reversing twice is the list, so it can't be written as the list.
    // fsharplint:disable-next-line Hints
    forAll (lists (integers ())) |> check (fun xs -> List.rev (List.rev xs) = xs)

[<Fact>]
let ``several draws are named by the check's parameters and pinned as a tuple`` () =
    let report =
        reported (fun () ->
            forAll (lists (integers ()), integers () |> Domain.atLeast 0)
            |> seed 1UL
            |> check (fun xs limit -> Assert.True(List.length xs <= limit)))

    Assert.Contains("  shrunk counterexample: xs = [_], limit = 0", report)
    Assert.Contains("                 pin it: |> example ((* xs *) [0], (* limit *) 0)", report)

[<Fact>]
let ``an example pinned as a tuple runs first`` () =
    let report =
        reported (fun () ->
            forAll (lists (integers ()), integers ())
            |> example ([ 1; 2 ], 7)
            |> check (fun xs limit -> Assert.True(List.length xs + limit < 9)))

    Assert.Contains("  counterexample: xs = [1; 2], limit = 7", report)

[<Fact>]
let ``an example runs first, and a failure on it says so`` () =
    let report =
        reported (fun () ->
            forAll (integers ())
            |> example 5
            |> via "issue 5"
            |> check (fun number -> Assert.NotEqual(5, number)))

    Assert.Contains("  counterexample: number = 5", report)

[<Fact>]
let ``a check that awaits a task runs each try to its end`` () : Task =
    let seen = HashSet<int>()

    task {
        do!
            forAll (integers ())
            |> tries 20
            |> checkAsync (fun number ->
                task {
                    do! Task.Yield()
                    lock seen (fun () -> seen.Add number |> ignore)
                })

        Assert.NotEmpty seen
    }

[<Fact>]
let ``a check that's an async fails as a task does`` () : Task =
    task {
        let! failure =
            Assert.ThrowsAsync<Proptastic.PropertyFailedException>(fun () ->
                forAll (integers ())
                |> seed 1UL
                |> checkAsync (fun number -> async { Assert.True(number < 100) }))

        Assert.Contains("number = 100", failure.Message)
    }

[<Fact>]
let ``a cancelled async fails the try, as a cancelled task does`` () : Task =
    task {
        let! failure =
            Assert.ThrowsAsync<Proptastic.PropertyFailedException>(fun () ->
                forAll (integers ())
                |> seed 1UL
                |> checkAsync (fun number ->
                    async {
                        if number > 100 then
                            let! token = Async.CancellationToken
                            use cancelling = new Threading.CancellationTokenSource()
                            cancelling.Cancel()
                            do! Async.AwaitTask(Task.Delay(1000, cancelling.Token))
                            ignore token
                    }))

        Assert.Contains("number = 101", failure.Message)

        Assert.IsAssignableFrom<OperationCanceledException>(failure.InnerException)
        |> ignore
    }

[<Fact>]
let ``inside a check: assume skips a try, classify counts it`` () =
    forAll (integers ())
    |> check (fun number ->
        assume (number <> 0)
        classify (number > 0) "positive"
        Assert.NotEqual(0, number))

type Purse = { mutable Coins: int }

type Op =
    | Add of int
    | Spend

let private apply (purse: Purse) (op: Op) =
    match op with
    | Add coin -> purse.Coins <- purse.Coins + coin
    | Spend -> purse.Coins <- 0

[<Fact>]
let ``steps as a union run by check (), pinned as the union's cases`` () =
    let report =
        Failures.report (fun () ->
            steps (fun () -> { Coins = 0 })
            |> Steps.each (any<Op>()) apply
            |> Steps.invariant "under 3" (fun purse -> purse.Coins < 3)
            |> forAll
            |> seed 1UL
            |> check ())

    Assert.Contains("|> example [Add 3]", report)

[<Fact>]
let ``steps pinned by an example run it first`` () =
    let report =
        Failures.report (fun () ->
            steps (fun () -> { Coins = 0 })
            |> Steps.each (elements [ Add 1; Spend ]) apply
            |> Steps.invariant "under 2" (fun purse -> purse.Coins < 2)
            |> forAll
            |> example [ Add 1; Add 1 ]
            |> check ())

    Assert.Contains("failed on example 1 of 1", report)

[<Fact>]
let ``steps pinned by an example say where it came from`` () =
    let report =
        Failures.report (fun () ->
            steps (fun () -> { Coins = 0 })
            |> Steps.each (elements [ Add 1; Spend ]) apply
            |> Steps.invariant "under 2" (fun purse -> purse.Coins < 2)
            |> forAll
            |> example [ Add 1; Add 1 ]
            |> via "proptastic: c263c8df3"
            |> check ())

    Assert.Contains("failed on example 1 of 1 (via \"proptastic: c263c8df3\")", report)

[<Fact>]
let ``equality's laws hold of F#'s structural equality`` () =
    forAll (any<{| A: int; B: string |}>()) |> checkEquals

[<Fact>]
let ``an order's laws hold of F#'s compare`` () =
    forAll (lists (integers ())) |> checkOrdering

[<CustomEquality; NoComparison>]
type Odd =
    {
        Value: int
    }

    override this.Equals(other) =
        match other with
        | :? Odd as odd -> odd.Value % 2 = this.Value % 2 && this.Value > 0
        | _ -> false

    override this.GetHashCode() = this.Value % 2

[<Fact>]
let ``broken equality fails its laws`` () =
    let report =
        Failures.report (fun () ->
            forAll (integers () |> Domain.map (fun value -> { Value = value }))
            |> seed 1UL
            |> checkEquals)

    Assert.Contains("    |> example ((* a *) { Value = 0 }, (* b *) { Value = 0 }, (* c *) { Value = 0 })", report)

[<Fact>]
let ``a seed draws in F# what it draws in C#`` () =
    let inFSharp = ResizeArray<int list * string>()
    let inCSharp = ResizeArray<int list * string>()

    forAll (lists (integers ()), strings ())
    |> seed 7UL
    |> tries 30
    |> check (fun xs text -> inFSharp.Add((xs, text)))

    Proptastic.Properties
        .ForAll(Proptastic.Properties.Lists(Proptastic.Properties.Integers()), Proptastic.Properties.Strings())
        .Seed(7UL)
        .Tries(30)
        .Check(fun xs text -> inCSharp.Add((List.ofSeq xs, text)))

    Assert.Equal<(int list * string) seq>(inCSharp, inFSharp)

[<Fact>]
let ``a property that gives up leaves its event, as its F# test`` () =
    let failure =
        Assert.Throws<Proptastic.PropertyFailedException>(fun () ->
            forAll (integers ())
            |> tries 1
            |> check (fun number -> assume (number = 7 && number <> 7)))

    let events =
        IO.Path.Combine(Proptastic.Running.Settings.Said "PROPTASTIC_DIR", "events")

    let told =
        Text.Json.Nodes.JsonNode.Parse(IO.File.ReadAllText(Assert.Single(IO.Directory.GetFiles events)))

    let field (name: string) = string (told[name])

    Assert.Equal("property-inconclusive", field "reason")
    Assert.Equal("gaveUp", field "why")
    let names = told["names"]
    Assert.Equal("Assume", string (names[0]))
    Assert.Equal("CheckTests#a property that gives up leaves its event, as its F# test", field "property")
    Assert.Equal(failure.Message, field "rendered")

[<Fact>]
let ``a property that gives up shows building values in F#`` () =
    let failure =
        Assert.Throws<Proptastic.PropertyFailedException>(fun () ->
            forAll (integers ())
            |> tries 1
            |> check (fun number -> assume (number = 7 && number <> 7)))

    Assert.EndsWith(
        "\n  forAll (domain {\n      let! a = integers ()\n      and! b = integers ()\n      return (min a b, max a b) })",
        failure.Message
    )
    // the example the message shows compiles, and every pair it draws is ordered
    forAll (
        domain {
            let! a = integers ()
            and! b = integers ()
            return (min a b, max a b)
        }
    )
    |> tries 20
    |> check (fun (low, high) -> low <= high)

/// The ↳ line of what <paramref name="property"/> fails with, without its file and line.
let private lead (property: unit -> unit) =
    let line = List.head (reported property)
    line.Substring(0, line.LastIndexOf "   ")

[<Fact>]
let ``an assert with || is shown whole, though F# places it at the right of the ||`` () =
    Assert.Equal(
        "↳ Assert.True(n < 5 || n > 1_000_000_000)",
        lead (fun () ->
            forAll (integers ())
            |> seed 1UL
            |> check (fun n -> Assert.True(n < 5 || n > 1_000_000_000)))
    )

    Assert.Equal(
        "↳ Assert.True(n < 5 || n > big, \"too big\")",
        lead (fun () ->
            forAll (integers ())
            |> seed 1UL
            |> check (fun n ->
                let big = 1_000_000_000
                Assert.True(n < 5 || n > big, "too big")))
    )

[<Fact>]
let ``a statement Fantomas wraps is joined as it would be written on one line`` () =
    Assert.Equal(
        "↳ Assert.True(n < 5 || n > 1_000_000_000, $\"{n} too big\")",
        lead (fun () ->
            forAll (integers ())
            |> seed 1UL
            |> check (fun n -> Assert.True(n < 5 || n > 1_000_000_000, $"{n} too big")))
    )

    Assert.Equal(
        "↳ Assert.True(n < 5 || n > 1_000_000_000)",
        lead (fun () ->
            forAll (integers ())
            |> seed 1UL
            |> check (fun n -> Assert.True(n < 5 || n > 1_000_000_000)))
    )

[<Fact>]
let ``type arguments with a comma don't end the statement`` () =
    Assert.Equal(
        "↳ Assert.Equal<Map<string, int>>(Map.empty, Map.ofList [ \"a\", n ])",
        lead (fun () ->
            forAll (integers ())
            |> seed 1UL
            |> check (fun n -> Assert.Equal<Map<string, int>>(Map.empty, Map.ofList [ "a", n ])))
    )

[<Fact>]
let ``a false check on one line is shown by its own lambda`` () =
    Assert.Equal(
        "↳ n < 5 || n > 1_000_000_000 returned false",
        lead (fun () -> forAll (integers ()) |> seed 1UL |> check (fun n -> n < 5 || n > 1_000_000_000))
    )
