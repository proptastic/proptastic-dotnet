/// The leap-year rule, as the model says it: the four kinds of year it tells apart.
module LeapYear.Rule

// snippet: fsharp-how-sure-cases
/// The rule's four cases: the kinds of year it tells apart.
type YearKind =
    | Common
    | Leap
    | Century
    | Every400th

/// Which case a year is, written as the rule is said.
let decide year =
    if year % 400 = 0 then Every400th
    elif year % 100 = 0 then Century
    elif year % 4 = 0 then Leap
    else Common

/// Whether a year of the case is a leap year.
let isLeap found =
    match found with
    | Leap
    | Every400th -> true
    | Common
    | Century -> false

/// The case as the rule says it.
let about found =
    match found with
    | Common -> "not a multiple of 4"
    | Leap -> "a multiple of 4, not of 100"
    | Century -> "a multiple of 100, not of 400"
    | Every400th -> "a multiple of 400"
// end snippet

/// A case's name as an outcome: every-400th.
let label found =
    match found with
    | Common -> "common"
    | Leap -> "leap"
    | Century -> "century"
    | Every400th -> "every-400th"
