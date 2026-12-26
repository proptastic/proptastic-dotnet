// A spreadsheet importer's date conversion in F#, as code under test would write it.
namespace Desk

open System

/// Which day a sheet's serial 0 is: the importer's own setting.
type DateSystem =
    | Excel1900
    | Excel1904

module Cells =
    let private millisADay = 86_400_000.0

    let private zero system =
        match system with
        | Excel1900 -> DateTime(1899, 12, 30)
        | Excel1904 -> DateTime(1904, 1, 1)

    let toSerial (time: DateTime) system =
        let millis = (time - zero system).Ticks / TimeSpan.TicksPerMillisecond
        float millis / millisADay

    let fromSerial (serial: float) system =
        (zero system).AddMilliseconds(Math.Round(serial * millisADay))

    // snippet: fsharp-import-export
    let private march1900 = DateOnly(1900, 3, 1)

    /// The date of a 1900-system cell: Excel's serial 1 is 1 January 1900.
    let importDate (serial: float) =
        let day = int (floor serial)

        if day < 61 then
            DateOnly(1899, 12, 31).AddDays day
        else
            DateOnly(1899, 12, 30).AddDays day

    /// A date's 1900-system serial, a day lower before March 1900.
    let exportDate (day: DateOnly) =
        let zero =
            if day < march1900 then
                DateOnly(1899, 12, 31)
            else
                DateOnly(1899, 12, 30)

        float (day.DayNumber - zero.DayNumber)
// end snippet
