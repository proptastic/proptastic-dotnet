// "A type from another library": NodaTime's dates and NodaMoney's amounts, drawn as proptastic's
// own values and mapped to theirs, each domain saying how its values are written; and a desk's
// settlement code, on NodaTime's dates.
module AnotherLibrary.Foreign

open System
open NodaMoney
open NodaTime
open Proptastic.FSharp

// snippet: fsharp-foreign-dates
let weekdays =
    dates ()
    |> Domain.atLeast (DateOnly(2026, 1, 1))
    |> Domain.atMost (DateOnly(2026, 12, 31))
    |> Domain.excluding [ DayOfWeek.Saturday; DayOfWeek.Sunday ]
    |> Domain.map LocalDate.FromDateOnly
    |> Domain.writtenAs (fun day ->
        $"LocalDate({day.Year}, {day.Month}, {day.Day})")
// end snippet

// snippet: fsharp-foreign-money
let currencies =
    [ "USD"; "JPY"; "GBP"; "BHD"; "KWD" ] |> List.map Currency.FromCode

let minorUnits most =
    integersOf<int64>() |> Domain.atLeast (-most) |> Domain.atMost most

/// An amount drawn as minor units: always valid for its currency.
let amounts =
    domain {
        let! currency = elements currencies
        and! minor = minorUnits 1_000_000_000L
        return Money.FromMinorUnits(minor, currency)
    }
    |> Domain.writtenAs (fun amount ->
        $"Money.FromMinorUnits({amount.ToMinorUnits()}L, "
        + $"Currency.FromCode(\"{amount.Currency.Code}\"))")
// end snippet

// snippet: fsharp-foreign-settle
/// The next business day: a day on, and past a Saturday.
let settle (trade: LocalDate) =
    let next = trade.PlusDays 1

    if next.DayOfWeek = IsoDayOfWeek.Saturday then
        next.PlusDays 1
    else
        next
// end snippet
