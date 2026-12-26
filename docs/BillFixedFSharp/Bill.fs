// proptastic.io's bill once it's fixed, in F#: the leftover cents go to the first few people, one
// each.
module Billing.Bill

// snippet: fsharp-bill-fixed
/// Each person's share. The first few pay the leftover cents.
let split (totalInCents: int64) (people: int) : int64 list =
    let share = totalInCents / int64 people
    let leftOver = totalInCents % int64 people

    List.init people (fun person ->
        if int64 person < leftOver then share + 1L else share)
// end snippet
