// A restaurant bill, shared out, as proptastic.io's problem section shows it: each share is the
// total divided by the people, so the cents left over are lost.
module Billing.Bill

// snippet: fsharp-bill
/// Each person's share of the bill, in cents.
let split (totalInCents: int64) (people: int) : int64 list =
    List.replicate people (totalInCents / int64 people)
// end snippet
