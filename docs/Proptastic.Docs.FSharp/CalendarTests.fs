// The calendar in F#: business days by leaving weekends out, a cell's serial number read back,
// and the dates a predicate leaves out, as the dates guide shows.
module Calendar.CalendarTests

open System
open Proptastic
open Proptastic.FSharp
open Xunit

// snippet: fsharp-business-days
[<Fact>]
let ``a business day is never a weekend`` () =
    let businessDays =
        dates () |> Domain.excluding [ DayOfWeek.Saturday; DayOfWeek.Sunday ]

    forAll businessDays
    |> check (fun day ->
        day.DayOfWeek <> DayOfWeek.Saturday
        && day.DayOfWeek <> DayOfWeek.Sunday)
// end snippet

// snippet: fsharp-serials
[<Fact>]
let ``a date's cell is a whole day`` () =
    forAll (dates () |> Domain.inSerials Serial.Excel1900)
    |> tries 1_000
    |> check (fun serial -> serial >= 0.0 && serial = Math.Floor serial)
// end snippet

// snippet: fsharp-excluding-days
[<Fact>]
let ``a day is never the 13th`` () =
    forAll (dates () |> Domain.excluding (fun day -> day.Day = 13))
    |> check (fun day -> day.Day <> 13)
// end snippet
