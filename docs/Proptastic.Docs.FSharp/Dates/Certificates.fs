// A certificate's expiry in F#, as the 2012 code worked it out, and as DateOnly does.
// snippet: fsharp-valid-to
module Desk.Certificates

open System

/// A year after it's issued: the same day and month, a year on.
let validTo (issued: DateOnly) =
    let nextYear = issued.Year + 1
    DateOnly(nextYear, issued.Month, issued.Day)
// end snippet

let validToFixed (issued: DateOnly) = issued.AddYears 1
