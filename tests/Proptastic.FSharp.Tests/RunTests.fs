/// What a run does with an F# property as with a C# one: every value once, its corpus key, a
/// score to climb, preconditions, a saved counterexample replayed, and a search fuzz arms.
module Proptastic.FSharp.Tests.RunTests

open System
open System.Collections.Generic
open System.IO
open System.Text.Json.Nodes
open Proptastic
open Proptastic.FSharp
open Proptastic.Running
open Proptastic.Search
open Xunit

[<Fact>]
let ``exhaustively tries every value once, in place of random tries`` () =
    let seen = ResizeArray()

    forAll (booleans (), elements [ 1; 2; 3 ])
    |> exhaustively
    |> allow "nondeterministic" "counts its checks"
    |> check (fun flag number -> seen.Add((flag, number)))

    Assert.Equal(6, seen.Count)
    Assert.Equal(6, Set.ofSeq seen |> Set.count)

[<Fact>]
let ``withId keys the corpus, and refuses a key a folder can't hold`` () =
    forAll (integers ())
    |> withId "sums.of-two"
    |> check (fun number -> number + 0 = number)

    Assert.Throws<ArgumentException>(fun () -> forAll (integers ()) |> withId "a b" |> ignore)
    |> ignore

[<Fact>]
let ``target climbs toward a score, inside a check`` () =
    let report =
        Failures.report (fun () ->
            forAll (integers () |> Domain.atLeast 0 |> Domain.atMost 1_000_000)
            |> seed 1UL
            |> check (fun number ->
                target (float number) "size"
                number < 999_000))

    Assert.Contains("number = 999000", report)

type Gate =
    {
        mutable Open: bool
        mutable Passed: int
    }

[<Fact>]
let ``Steps.onlyWhen skips a step its state doesn't allow`` () =
    steps (fun () -> { Open = false; Passed = 0 })
    |> Steps.step "open" () (fun gate -> gate.Open <- true)
    |> Steps.step "close" () (fun gate -> gate.Open <- false)
    |> Steps.step "pass" () (fun gate ->
        Assert.True gate.Open
        gate.Passed <- gate.Passed + 1)
    |> Steps.onlyWhen (fun gate -> gate.Open)
    |> forAll
    |> check ()

[<Fact>]
let ``a failure is saved, and replayed first by the next run`` () =
    let failure seedValue =
        Assert
            .Throws<PropertyFailedException>(fun () ->
                forAll (integers ()) |> seed seedValue |> check (fun number -> number < 100))
            .Message

    let shrunk (report: string) =
        report.Split '\n'
        |> Array.find (fun line -> line.Contains "shrunk counterexample")

    let first = failure 0x5eedUL
    let again = failure 0x1UL
    Assert.Contains("failed on its saved counterexample (seed 0x5eed)", again)
    Assert.Equal(shrunk first, shrunk again)

/// An order with no source form, so nothing can pin one.
type private Order(held: int) =
    member _.Held = held
    override _.ToString() = $"held {held}"

[<Fact>]
let ``a replay token runs its one input, which a pin can't hold`` () =
    let orders = integers () |> Domain.atLeast 0 |> Domain.map Order

    let failure () =
        Assert
            .Throws<PropertyFailedException>(fun () ->
                forAll orders
                |> seed 0x5eedUL
                |> example (Order 5000)
                |> check (fun order -> order.Held < 1000 || order.Held = 5000))
            .Message.Split
            '\n'

    let replayed =
        failure ()
        |> Array.find (fun line -> line.Contains "replay: PROPTASTIC_REPLAY=pt1_")

    let token =
        replayed.Split('=', ' ') |> Array.find (fun word -> word.StartsWith "pt1_")

    use _ =
        Settings.Within(Dictionary<string, string>(dict [ "PROPTASTIC_REPLAY", token ]))

    let again = failure ()
    Assert.Contains("a replay token runs its one input, which a pin can't hold failed on the replayed input", again)
    Assert.Contains("  counterexample: order = held 1000", again)
    Assert.DoesNotContain(again, fun line -> line.Contains "pin it:")

/// The answers a search gives, as fuzz reads them.
type private Heard() =
    member val Lines = ResizeArray<string>()

    interface IAnswers with
        member this.Say(fields: string array) =
            this.Lines.Add(String.Join('\t', fields))

        member _.Stopping = false

// Over rule 16's 25 lines when the limit came: recorded, to split.
// fsharplint:disable-next-line MaxLinesInFunction
[<Fact>]
let ``fuzz arms an F# property as it arms a C# one`` () =
    let kept = Settings.Said "PROPTASTIC_DIR"

    let property () =
        forAll (integers ())
        |> allow "nondeterministic" "counts its checks"
        |> check (fun number -> number + 0 = number)

    property ()

    let manifest =
        JsonNode.Parse(File.ReadAllText(Path.Combine(kept, "properties.json")))

    let listed = manifest["properties"].AsArray()
    let first = listed[0]
    let id = first["id"].GetValue<string>()
    let heard = Heard()

    let armed =
        Settings.Within(
            Dictionary<string, string>(
                dict
                    [
                        "PROPTASTIC_DIR", kept
                        "PROPTASTIC_CORPUS", Settings.Said "PROPTASTIC_CORPUS"
                        "PROPTASTIC_FUZZ", id
                        "PROPTASTIC_FUZZ_SEED", "0x5eed"
                        "PROPTASTIC_TRIES", "300"
                    ]
            )
        )

    do
        use _ = armed
        use _ = Armed.Answering(fun () -> heard :> IAnswers)
        property ()

    Assert.Equal($"STARTED\t{id}\t0", heard.Lines[0])
    Assert.StartsWith("SEARCHED\t300\t300\t", heard.Lines[heard.Lines.Count - 1])

[<Fact>]
let ``the test's assembly is its frame's, or the entry assembly where no frame is the test's`` () =
    let own = typeof<FactAttribute>.Assembly
    let entry = typeof<obj>.Assembly
    Assert.Same(own, Proptastic.FSharp.Running.testsOf (Some own) entry)
    Assert.Same(entry, Proptastic.FSharp.Running.testsOf None entry)

[<Fact>]
let ``a host with no entry assembly and no frame of the test's is refused, not run with none`` () =
    let refused =
        Assert.Throws<InvalidOperationException>(fun () -> Proptastic.FSharp.Running.testsOf None null |> ignore)

    Assert.Contains("no entry assembly", refused.Message)
