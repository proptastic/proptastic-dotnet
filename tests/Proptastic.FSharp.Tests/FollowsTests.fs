/// Following a model from F#: a command model, LeapModel, followed by one draw and by two, its
/// outcomes said unreachable, and F#'s values written as a model's JSON reads them.
module Proptastic.FSharp.Tests.FollowsTests

open System
open System.Collections.Generic
open System.IO
open System.Reflection
open System.Text.Json.Serialization
open Proptastic
open Proptastic.FSharp
open Proptastic.Modelling
open Proptastic.Report
open Proptastic.Running
open Xunit

/// The leap-year model this repository builds, tests/LeapModel.
let private leap =
    Assembly.GetExecutingAssembly().GetCustomAttributes<AssemblyMetadataAttribute>()
    |> Seq.find (fun said -> said.Key = "LeapModel")
    |> fun said -> said.Value

let private years () =
    integers () |> Domain.atLeast 1 |> Domain.atMost 3_000

/// What <paramref name="run"/> printed.
let private printed (run: unit -> unit) =
    use out = new StringWriter()

    do
        use _ = Printed.To(out, TextWriter.Null)
        run ()

    out.ToString().Replace("\r", "")

[<Fact>]
let ``follows runs each try against a command model`` () =
    let told =
        printed (fun () ->
            forAll (years ())
            |> seed 0x5eedUL
            |> follows (command "dotnet" [ leap ], fun year -> DateTime.IsLeapYear year))

    Assert.StartsWith("followed model Leap on 100 tries (command) · outcomes leap ", told)

[<Fact>]
let ``an answer the model doesn't give fails, named by the answer's parameter`` () =
    let report =
        Failures.report (fun () ->
            forAll (years ())
            |> seed 0x5eedUL
            |> follows (command "dotnet" [ leap ], fun year -> year % 4 = 0))

    Assert.StartsWith(
        "does not follow model Leap (command)\nmodel Leap said false, code said true (outcome common)",
        report.Replace("\r", "")
    )

    Assert.Contains("shrunk counterexample: year = 100", report)
    Assert.Contains("pin it: |> example 100", report)

[<Fact>]
let ``follows takes two draws, as C#'s does`` () =
    let told =
        printed (fun () ->
            forAll (years (), booleans ())
            |> seed 0x5eedUL
            |> follows (command "dotnet" [ leap ], fun year _ -> DateTime.IsLeapYear year))

    Assert.StartsWith("followed model Leap on 100 tries (command)", told)

[<Fact>]
let ``unreachable says why an outcome can't come up, and fails a pass where it did`` () =
    let report =
        Failures.report (fun () ->
            forAll (years ())
            |> seed 0x5eedUL
            |> unreachable "leap" "these years are all odd"
            |> follows (command "dotnet" [ leap ], fun year -> DateTime.IsLeapYear year))

    Assert.Contains("but .Unreachable said: these years are all odd", report)

    let told =
        printed (fun () ->
            forAll (years () |> Domain.map (fun year -> year * 2 + 1))
            |> seed 0x5eedUL
            |> unreachable "leap" "these years are all odd"
            |> follows (command "dotnet" [ leap ], fun year -> DateTime.IsLeapYear year))

    Assert.Contains("these years are all odd", told)

[<Fact>]
let ``lean names a model built in models/lean, or a project and its program`` () =
    Assert.Equal("Lean(Counter)", string (lean "Counter"))
    Assert.Equal("Lean(counter)", string (lean ("models/lean", "counter")))
    Assert.Equal("dotnet model.dll --quiet", string (command "dotnet" [ "model.dll"; "--quiet" ]))

type Op =
    | [<JsonPropertyName("INCREMENT")>] Increment
    | Reset

type Move =
    | Deposit of amount: int
    | Transfer of int * string

type Account = { Owner: string; Balance: int64 }

/// <paramref name="value"/> as a model's JSON line, F# spoken.
let private json (value: obj) =
    use _ = Dialect.Spoken(FSharpDialect [ value.GetType() ])
    Written.Of(value).Line

[<Fact>]
let ``F#'s values are written as a model's JSON reads C#'s`` () =
    Assert.Equal("""["INCREMENT","Reset"]""", json [ Increment; Reset ])
    Assert.Equal("""{"Deposit":{"amount":5}}""", json (Deposit 5))
    Assert.Equal("""{"Transfer":{"item1":5,"item2":"bob"}}""", json (Transfer(5, "bob")))
    Assert.Equal("""{"owner":"ann","balance":3}""", json { Owner = "ann"; Balance = 3L })
    Assert.Equal("[1,null]", json [ Some 1; None ])
    Assert.Equal("""{"a":1,"b":2}""", json (Map.ofList [ "b", 2; "a", 1 ]))
    Assert.Equal("[1,2]", json (set [ 2; 1 ]))
    Assert.Equal("[1,\"a\"]", json (1, "a"))
    Assert.Equal("[2,null]", json [ ValueSome 2; ValueNone ])
