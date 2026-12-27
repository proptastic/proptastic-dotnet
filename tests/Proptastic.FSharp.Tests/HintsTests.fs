/// What proptastic suggests, refuses and hints in F#'s words, as a failure prints F#'s values: each
/// hint as C# writes it, said in F#, and a run from F# that prints each in F#.
module Proptastic.FSharp.Tests.HintsTests

open System
open System.IO
open Proptastic
open Proptastic.FSharp
open Proptastic.Report
open Proptastic.Running
open Xunit

/// Each C# message, said in F#, is the F# beside it.
let private says (csharp: string) (fsharp: string) =
    Assert.Equal(fsharp, Hints.spoken csharp)

[<Fact>]
let ``a label too rare is drawn more often in F#'s words`` () =
    says
        Coverage.Hint
        ("draw it more often: weighted …, |> Domain.edges …, Domain.averageSize … or a domain of its own\n"
         + "or check one input you know every run: |> example …, in place of require")

    says
        Coverage.Settle
        ("more tries settle it, |> tries …, and so does drawing it more often: weighted …, |> Domain.edges …,\n"
         + "Domain.averageSize …, or a share asked for that the tries clear")

[<Fact>]
let ``a health check is allowed, and sizes bounded, in F#'s words`` () =
    says
        "bound the sizes: .OfSize(atMost: …), .OfLength(atMost: …) or .AverageSize(…)"
        "bound the sizes: |> Domain.ofSize (AtMost …), |> Domain.ofLength (AtMost …) or |> Domain.averageSize …"

    says "or say why it's fine: .Allow(\"slow\", \"…\")" "or say why it's fine: |> allow \"slow\" \"…\""

    says
        "look for costly work in Map, Filter or FlatMap: do it once, outside the domain, or in the check"
        "look for costly work in Domain.map, Domain.filter or Domain.flatMap: do it once, outside the domain, or in the check"

    says
        "Allow names a health check, one of filter, large, slow, nondeterministic, not nope"
        "allow names a health check, one of filter, large, slow, nondeterministic, not nope"

[<Fact>]
let ``every value, an outcome unreachable and an edge are F#'s words`` () =
    says ".Exhaustively()" "|> exhaustively"
    says ".Unreachable(\"century\", \"…\")" "|> unreachable \"century\" \"…\""
    says ".Unreachable" "unreachable"
    says "or add it with .Edges(…) or .Example(…)." "or add it with |> Domain.edges … or |> example …."
    says "name its domain with .Named(\"…\")" "name its domain with |> Domain.named \"…\""

[<Fact>]
let ``a bound refused names the domain as F# pipes it`` () =
    says
        ("proptastic: Integers().AtLeast(10).AtMost(1) has no values, because 10 is above 1.\n"
         + "Swap the bounds, or drop one:\n  Integers().AtLeast(1).AtMost(10)")
        ("proptastic: integers () |> Domain.atLeast 10 |> Domain.atMost 1 has no values, because 10 is above 1.\n"
         + "Swap the bounds, or drop one:\n  integers () |> Domain.atLeast 1 |> Domain.atMost 10")

    says
        "Integers<long>().AtLeast(-3).AtMost(long.MaxValue - 1)"
        "integersOf<int64> () |> Domain.atLeast (-3) |> Domain.atMost (Int64.MaxValue - 1)"

    says "Dates().AtLeast(new DateOnly(2001, 1, 1))" "dates () |> Domain.atLeast (DateOnly(2001, 1, 1))"
    says "GreaterThan(5) has no sizes" "GreaterThan 5 has no sizes"

[<Fact>]
let ``domains, steps and laws refused are F#'s words`` () =
    says
        "proptastic: Matching() sets a string's length and characters itself: call it on Strings() alone."
        "proptastic: Domain.matching sets a string's length and characters itself: call it on strings () alone."

    says
        "proptastic: Weighted(…) needs a weight of 1 or more, not 0"
        "proptastic: weighted … needs a weight of 1 or more, not 0"

    says "proptastic: .Threads(n) takes 1 to 8 threads: 16" "proptastic: |> threads n takes 1 to 8 threads: 16"

    says
        "proptastic: Steps(…) needs at least one .Step(…) to take"
        "proptastic: steps … needs at least one |> Steps.step … to take"

    says
        "proptastic: CheckEquals() draws three values, a, b and c: pin them as .Example(a, b, c)"
        "proptastic: checkEquals draws three values, a, b and c: pin them as |> example (a, b, c)"

    says "CheckOrdering(…) draws one, pinned as .Example(a)" "checkOrderingBy … draws one, pinned as |> example a"

    says
        ".Via(…) says where an example came from: put it after .Example(…)"
        "|> via … says where an example came from: put it after |> example …"

[<Fact>]
let ``what a message quotes, and code that isn't proptastic's, stays as it is`` () =
    let unchanged text = says text text

    unchanged "there's no step called \"Weighted(…)\""
    unchanged "an example of these steps is Step(name, arguments…), such as Step(\"deposit\", \"alice\", 1L)"
    unchanged "Assert.Equal(a.Equals(b), Models.Build()) at Integers.cs:12"
    unchanged "Steps on threads share one state, and Doubles can't draw it"

/// What <paramref name="run"/> printed.
let private printed (run: unit -> unit) =
    use out = new StringWriter()

    do
        use _ = Printed.To(out, TextWriter.Null)
        run ()

    out.ToString().Replace("\r", "")

/// The message of what <paramref name="said"/> refuses, as it's said or as it runs.
let private refused (said: unit -> unit) =
    use _ = Own.start ()
    (Assert.ThrowsAny<Exception> said).Message

[<Fact>]
let ``a run from F# hints in F#'s words`` () =
    let report =
        Failures.report (fun () ->
            forAll (integers ())
            |> seed 0x5eedUL
            |> check (fun number -> require 50.0 (number = 7) "seven"))

    Assert.Contains("weighted …, |> Domain.edges …, Domain.averageSize …", report)
    Assert.Contains("|> example …, in place of require", report)

    let filtered =
        refused (fun () ->
            forAll (integers () |> Domain.filter (fun number -> number % 1000 = 1))
            |> seed 0x5eedUL
            |> check ignore)

    Assert.Contains("or say why it's fine: |> allow \"filter\" \"…\"", filtered)

[<Fact>]
let ``a pass that tried every way suggests exhaustively`` () =
    let told = printed (fun () -> forAll (booleans ()) |> check ignore)
    Assert.Contains("this draws 2 ways: |> exhaustively checks them all", told)

// Over rule 16's 25 lines when the limit came: recorded, to split.
// fsharplint:disable-next-line MaxLinesInFunction
[<Fact>]
let ``a refusal from F# names F#'s words`` () =
    Assert.Contains(
        "integers () |> Domain.atLeast 10 |> Domain.atMost 1 has no values",
        refused (fun () -> forAll (integers () |> Domain.atLeast 10 |> Domain.atMost 1) |> check ignore)
    )

    Assert.Contains(
        "Domain.matching can't draw a lookaround",
        refused (fun () -> strings () |> Domain.matching "(?!word)[a-z]{4}" |> ignore)
    )

    Assert.Contains(
        "weighted … needs a weight of 1 or more, not 0",
        refused (fun () -> forAll (weighted 0 (integers ())) |> check ignore)
    )

    Assert.Contains(
        "allow names a health check",
        refused (fun () -> forAll (integers ()) |> allow "nope" "…" |> ignore)
    )

    Assert.Contains(
        "|> via … says where an example came from: put it after |> example …",
        refused (fun () -> forAll (integers ()) |> via "issue 1" |> ignore)
    )

    let counting =
        steps (fun () -> ref 0)
        |> Steps.step "add" () (fun count -> count.Value <- count.Value + 1)

    Assert.Contains(
        "|> threads n takes 1 to 8 threads: 16",
        refused (fun () -> forAll counting |> threads 16 |> check ())
    )

[<Fact>]
let ``a pin of steps by name notes Steps.each only where a union could be its steps`` () =
    let report =
        Failures.report (fun () ->
            steps (fun () -> ref 0)
            |> Steps.step "add" () (fun count ->
                count.Value <- count.Value + 1
                Assert.True(count.Value < 3))
            |> forAll
            |> seed 0x5eedUL
            |> check ())

    Assert.Contains("// typed pins come from steps as a union, Steps.each", report)

[<Fact>]
let ``a type with no domain is drawn by F#'s words`` () =
    says
        ("proptastic: no domain for Object: a scalar, an enum, a record, a nullable type or a collection of one can be "
         + "drawn by type; for an abstract type with no records of its own, OneOf(Any<…>(), …) its records, or for "
         + "another, Domain(source => …)")
        ("proptastic: no domain for Object: a scalar, an enum, a record, a nullable type or a collection of one can be "
         + "drawn by type; for an abstract type with no records of its own, oneOf [ any<…> (); … ] its records, or for "
         + "another, Domain.ofSource (fun source -> …)")

    says "proptastic: OneOf(…) needs at least one domain" "proptastic: oneOf [ … ] needs at least one domain"

    Assert.Contains(
        "oneOf [ any<…> (); … ] its records, or for another, Domain.ofSource (fun source -> …)",
        refused (fun () -> forAll (any<obj>()) |> check ignore)
    )

    // the words the hint names, as it names them
    let picked: Domain<int> = oneOf [ any<int>(); Domain.ofSource (fun _ -> 1) ]
    Assert.NotNull picked
