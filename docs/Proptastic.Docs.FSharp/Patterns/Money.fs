// The round-trip page's code: money written as people write it, and times and dates as text.
namespace Patterns

open System
open System.Globalization

/// Amounts of money as people write them: 12.34 for 1234 cents. The page shows
/// fsharp-money, the from-example-tests guide's twin of the same code.
module Money =
    let format cents =
        sprintf "%d.%d" (cents / 100) (cents % 100)

    let parse (text: string) =
        int (Decimal.Parse(text, CultureInfo.InvariantCulture) * 100m)

/// A time and a date written as text and read back.
module Stamps =
    // snippet: fsharp-stamps
    let writeTime (time: TimeOnly) =
        time.ToString("hh:mm", CultureInfo.InvariantCulture)

    let readTime (text: string) =
        TimeOnly.ParseExact(text, "hh:mm", CultureInfo.InvariantCulture)

    let writeDate (date: DateOnly) =
        let year = ISOWeek.GetYear(date.ToDateTime TimeOnly.MinValue)
        let monthAndDay = date.ToString("MM-dd", CultureInfo.InvariantCulture)
        $"{year:D4}-{monthAndDay}"

    let readDate (text: string) =
        DateOnly.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture)
    // end snippet
