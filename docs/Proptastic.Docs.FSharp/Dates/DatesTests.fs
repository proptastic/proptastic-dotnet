// The dates guide in F#: the leap day, business days, settlement, a clock, zones and serials; each
// failure the guide shows is captured by Proptastic.Docs.
namespace Desk

open System
open NodaTime
open Proptastic
open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

module Desks =
    // snippet: fsharp-holidays
    /// The desk's holidays in 2025: a fixed past year, which can't go stale.
    let holidays2025 =
        set
            [
                DateOnly(2025, 1, 1)
                DateOnly(2025, 1, 20)
                DateOnly(2025, 2, 17)
                DateOnly(2025, 5, 26)
                DateOnly(2025, 6, 19)
                DateOnly(2025, 7, 4)
                DateOnly(2025, 9, 1)
                DateOnly(2025, 10, 13)
                DateOnly(2025, 11, 11)
                DateOnly(2025, 11, 27)
                DateOnly(2025, 12, 25)
            ]

    let desk =
        {
            Weekend = set [ DayOfWeek.Saturday; DayOfWeek.Sunday ]
            Holidays = holidays2025
        }
    // end snippet

    // snippet: fsharp-days-in-2025
    let daysIn2025 () =
        let first = DateOnly(2025, 1, 1)
        let last = DateOnly(2025, 12, 31)
        dates () |> Domain.atLeast first |> Domain.atMost last

    let businessDays () =
        daysIn2025 ()
        |> Domain.excluding [ DayOfWeek.Saturday; DayOfWeek.Sunday ]
        |> Domain.excluding (List.ofSeq holidays2025)
    // end snippet

    // snippet: fsharp-stopwatch
    /// Times a run by adding up the clock's ticks.
    let elapsed (ticks: TimeSpan list) = List.fold (+) TimeSpan.Zero ticks
    // end snippet

    // snippet: fsharp-an-hour-later
    /// The reminder for a meeting: an hour after it starts, on the wall clock.
    let anHourLater (start: ZonedDateTime) =
        let wall = start.LocalDateTime.PlusHours 1L
        wall.InZoneLeniently start.Zone
    // end snippet

module DatesTests =
    let private desk = Desks.desk

    [<Fact>]
    let ``the fix is AddYears`` () =
        forAll (dates ())
        |> check (fun issued ->
            Assert.Equal(issued.AddYears 1, Certificates.validToFixed issued))

    // snippet: fsharp-adjusting
    [<Fact>]
    let ``an adjusted day is a business day in its month`` () =
        forAll (Desks.daysIn2025 ())
        |> check (fun day ->
            let adjusted = BusinessCalendar.modifiedFollowing desk day
            Assert.True(BusinessCalendar.isBusinessDay desk adjusted)
            Assert.Equal(day.Month, adjusted.Month)

            Assert.Equal(
                adjusted,
                BusinessCalendar.modifiedFollowing desk adjusted
            ))
    // end snippet

    // snippet: fsharp-counting
    [<Fact>]
    let ``counting and stepping agree`` () =
        let steps = integers () |> Domain.atLeast -20 |> Domain.atMost 20

        forAll (Desks.businessDays (), steps)
        |> check (fun day steps ->
            let later = BusinessCalendar.plusBusinessDays desk day steps
            let between = BusinessCalendar.businessDaysBetween desk
            Assert.Equal(steps, between day later)
            Assert.Equal(-steps, between later day))

    [<Fact>]
    let ``stepping further never lands sooner`` () =
        let steps = integers () |> Domain.atLeast 0 |> Domain.atMost 20

        forAll (Desks.businessDays (), steps, steps)
        |> check (fun day some more ->
            let sooner = BusinessCalendar.plusBusinessDays desk day some

            let later =
                BusinessCalendar.plusBusinessDays desk day (some + more)

            Assert.True(later >= sooner, "stepping further landed sooner"))
    // end snippet

    // snippet: fsharp-settlement
    let settle trade =
        BusinessCalendar.plusBusinessDays desk trade 1

    [<Fact>]
    let ``a trade settles on the next business day`` () =
        forAll (Desks.businessDays () |> Domain.atLeast (DateOnly(2025, 5, 28)))
        |> check (fun trade ->
            let settles = settle trade
            Assert.True(BusinessCalendar.isBusinessDay desk settles)

            Assert.Equal(
                1,
                BusinessCalendar.businessDaysBetween desk trade settles
            ))
    // end snippet

    // snippet: fsharp-serial-round-trip
    let toTheMillisecond () =
        dateTimes ()
        |> Domain.atLeast (DateTime(1904, 1, 1))
        |> Domain.every (TimeSpan.FromMilliseconds 1.0)

    [<Fact>]
    let ``a cell's date round-trips`` () =
        let systems = elements [ Excel1900; Excel1904 ]

        forAll (toTheMillisecond (), systems)
        |> check (fun time system ->
            let serial = Cells.toSerial time system
            Assert.Equal(time, Cells.fromSerial serial system))
    // end snippet

[<FailsOnPurpose("dates")>]
module DateFailures =
    let private desk = Desks.desk

    // snippet: fsharp-a-year-on
    [<Fact>]
    let ``a certificate is valid for a year`` () =
        forAll (dates ())
        |> tries 1_000
        |> check (fun issued ->
            let expires = Certificates.validTo issued
            Assert.Equal(issued.AddYears 1, expires))
    // end snippet

    // snippet: fsharp-plus-months
    [<Fact>]
    let ``a month on and back is the same day`` () =
        forAll (dates ())
        |> check (fun day ->
            let back = day.AddMonths(1).AddMonths(-1)
            Assert.Equal(day, back))
    // end snippet

    // snippet: fsharp-there-and-back
    [<Fact>]
    let ``stepping there and back returns`` () =
        let weekends =
            Desks.daysIn2025 ()
            |> Domain.on [ DayOfWeek.Saturday; DayOfWeek.Sunday ]

        forAll (weekends, integers () |> Domain.atLeast 1 |> Domain.atMost 5)
        |> check (fun day steps ->
            let there = BusinessCalendar.plusBusinessDays desk day steps
            let back = BusinessCalendar.plusBusinessDays desk there -steps
            Assert.Equal(day, back))
    // end snippet

    // snippet: fsharp-clock-backwards
    [<Fact>]
    let ``a run never takes less than nothing`` () =
        let second = TimeSpan.FromSeconds 1.0

        let ticks =
            durations () |> Domain.atLeast -second |> Domain.atMost second

        forAll (lists ticks |> Domain.ofSize (AtMost 10))
        |> check (fun readings ->
            let took = Desks.elapsed readings
            Assert.True(took >= TimeSpan.Zero, $"the run took {took}"))
    // end snippet

    // snippet: fsharp-an-hour-later-test
    [<Fact>]
    let ``a reminder comes an hour after the start`` () =
        forAll (dateTimes () |> Domain.inZones (zones ()))
        |> check (fun start ->
            let waited = Desks.anHourLater start - start
            Assert.Equal(Duration.FromHours 1, waited))
    // end snippet

    // snippet: fsharp-serial-nanoseconds
    [<Fact>]
    let ``a cell's date round-trips to the tick`` () =
        forAll (dateTimes () |> Domain.atLeast (DateTime(1904, 1, 1)))
        |> check (fun time ->
            let serial = Cells.toSerial time Excel1900
            Assert.Equal(time, Cells.fromSerial serial Excel1900))
    // end snippet

    // snippet: fsharp-importing-cells
    [<Fact>]
    let ``an imported cell exports as it was`` () =
        forAll (dates () |> Domain.inSerials Serial.Excel1900)
        |> tries 1_000
        |> check (fun serial ->
            let day = Cells.importDate serial
            Assert.Equal(serial, Cells.exportDate day))
    // end snippet
