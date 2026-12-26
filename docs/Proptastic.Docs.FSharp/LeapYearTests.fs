// proptastic.io's calendar in F#: a leap-year rule that forgets every 400th year, followed
// against a model of the rule, which a pass of a few tries can't tell apart and its four cases
// can. The model is the C# docs' (docs/LeapYear), as a reader's would be a program of their own.
module HowSure.LeapYearTests

open System.IO
open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

// snippet: fsharp-calendar
/// Which years have a 29 February.
module Calendar =
    /// Every fourth year is a leap year, but a century isn't.
    let isLeap year = year % 4 = 0 && year % 100 <> 0
// end snippet

/// Years from 1 to 3,000.
let years () =
    integers () |> Domain.atLeast 1 |> Domain.atMost 3_000

/// Years from 1 to 3,000, with the rule's edges drawn often.
let yearsAndCenturies () =
    years () |> Domain.edges [ 100; 400; 1900; 2000 ]

/// The model's program, the C# docs' build of docs/LeapYear, by its full path: proptastic starts a
/// command's model in the folder of the test project's .csproj, and this one's is an .fsproj.
let private leapYear =
    Path.Combine(
        __SOURCE_DIRECTORY__,
        "..",
        "Proptastic.Docs",
        "models",
        "leap",
        "LeapYear.dll"
    )
    |> Path.GetFullPath

/// The model of the rule, with two outcomes: leap and common.
let rule () = command "dotnet" [ leapYear ]

/// The model of the rule, with its four cases as its outcomes.
let byRule () = command "dotnet" [ leapYear; "cases" ]

/// Run with PROPTASTIC_TRIES=10, then 100: it passes on both.
[<FailsOnPurpose("calendar")>]
[<Fact>]
let ``the calendar follows the model`` () =
    forAll (years ()) |> follows (rule (), Calendar.isLeap)

[<FailsOnPurpose("calendar")>]
[<Fact>]
let ``every case`` () =
    // snippet: fsharp-every-case
    let model = byRule ()

    forAll (yearsAndCenturies ())
    |> tries 1_000
    |> follows (model, Calendar.isLeap)
// end snippet
