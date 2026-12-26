// Business days in F#: every day but the weekend and the holidays the calendar is given.
namespace Desk

open System

// snippet: fsharp-business-calendar
type BusinessCalendar =
    {
        Weekend: Set<DayOfWeek>
        Holidays: Set<DateOnly>
    }

module BusinessCalendar =
    let isBusinessDay calendar (day: DateOnly) =
        not (calendar.Weekend.Contains day.DayOfWeek)
        && not (calendar.Holidays.Contains day)

    /// The day itself if it's a business day, else the next one.
    let rec following calendar (day: DateOnly) =
        if isBusinessDay calendar day then
            day
        else
            following calendar (day.AddDays 1)

    /// The business day before the day.
    let rec before calendar (day: DateOnly) =
        let previous = day.AddDays -1

        if isBusinessDay calendar previous then
            previous
        else
            before calendar previous

    /// Following, unless that leaves the month: then the business day before.
    let modifiedFollowing calendar (day: DateOnly) =
        let next = following calendar day
        if next.Month = day.Month then next else before calendar day

    /// days business days after day; before it when negative.
    let plusBusinessDays calendar (day: DateOnly) days =
        let rec step (at: DateOnly) left =
            if left = 0 then
                at
            else
                let next = at.AddDays(sign days)

                step
                    next
                    (if isBusinessDay calendar next then left - 1 else left)

        step day (abs days)

    /// The business days in [from, until), negative when until is before from.
    let rec businessDaysBetween calendar (from: DateOnly) (until: DateOnly) =
        if until < from then
            -(businessDaysBetween calendar until from)
        else
            Seq.initInfinite from.AddDays
            |> Seq.takeWhile (fun day -> day < until)
            |> Seq.filter (isBusinessDay calendar)
            |> Seq.length
// end snippet
