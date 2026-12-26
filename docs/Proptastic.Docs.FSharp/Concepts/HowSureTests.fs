// The calendar "How sure is a pass?" checks in F#: its rule missing a case, the rule whole, and
// the page's runs, each a step up from the one before: more tries, then other domains, a model
// that names its cases, and every year.
module Concepts.HowSureTests

open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

// snippet: fsharp-how-sure-calendar
/// Which years have a 29 February.
module Calendar =
    /// Every fourth year is a leap year, but a century isn't.
    let isLeap year = year % 4 = 0 && year % 100 <> 0
// end snippet

// snippet: fsharp-how-sure-fixed
/// Which years have a 29 February, the rule whole.
module FixedCalendar =
    /// Every fourth year, but not a century, unless it's every 400th.
    let isLeap year =
        year % 4 = 0 && (year % 100 <> 0 || year % 400 = 0)
// end snippet

// snippet: fsharp-how-sure-years
/// Years from 1 to 3,000.
let years = integers () |> Domain.atLeast 1 |> Domain.atMost 3_000

/// The leap-year rule's model: leap or common.
let rule = command "dotnet" [ "models/leap/LeapYear.dll" ]
// end snippet

/// The model with the rule's four cases as its outcomes.
let ruleByCase = command "dotnet" [ "models/leap/LeapYear.dll"; "cases" ]

// snippet: fsharp-how-sure-this-century
/// The years the app is used in: this century's.
let yearsThisCentury = integers () |> Domain.atLeast 2001 |> Domain.atMost 2099
// end snippet

// snippet: fsharp-how-sure-edges
/// Years from 1 to 3,000, with the rule's edges drawn one try in 8.
let yearsAndCenturies = years |> Domain.edges [ 100; 400; 1900; 2000 ]
// end snippet

// The rule is wrong on purpose, so each run that follows it may fail, and passes only with the
// page's seed: the page's runs take it, and its tries.

[<FailsOnPurpose("calendar")>]
// snippet: fsharp-how-sure-follows
[<Fact>]
let ``the calendar follows the model`` () =
    forAll years |> follows (rule, Calendar.isLeap)
// end snippet

[<FailsOnPurpose("calendar")>]
// snippet: fsharp-how-sure-this-century-test
[<Fact>]
let ``this century`` () =
    forAll yearsThisCentury |> tries 1_000 |> follows (rule, Calendar.isLeap)
// end snippet

[<FailsOnPurpose("calendar")>]
// snippet: fsharp-how-sure-by-rule
[<Fact>]
let ``this century by rule`` () =
    forAll yearsThisCentury
    |> tries 1_000
    |> follows (ruleByCase, Calendar.isLeap)
// end snippet

[<FailsOnPurpose("calendar")>]
// snippet: fsharp-how-sure-every-case
[<Fact>]
let ``every case`` () =
    forAll yearsAndCenturies
    |> tries 1_000
    |> follows (ruleByCase, Calendar.isLeap)
// end snippet

[<FailsOnPurpose("calendar")>]
[<Fact>]
let ``every case, fixed`` () =
    forAll yearsAndCenturies
    |> tries 1_000
    |> follows (ruleByCase, FixedCalendar.isLeap)

[<FailsOnPurpose("calendar")>]
// snippet: fsharp-how-sure-every-year
[<Fact>]
let ``every year`` () =
    forAll years |> exhaustively |> follows (rule, FixedCalendar.isLeap)
// end snippet
