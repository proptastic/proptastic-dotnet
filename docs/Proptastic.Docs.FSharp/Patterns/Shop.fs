// The code the pattern pages test, each with the bug its page finds: baskets combined, a sorted
// list searched and a parcel's postage. The bill the conservation page splits is proptastic.io's,
// Billing.Bill.
namespace Patterns

// snippet: fsharp-combine
/// Fruit by name, with how many of each.
type Basket = Map<string, int>

module Baskets =
    /// Everything in both baskets.
    let combine (mine: Basket) (yours: Basket) : Basket =
        (mine, yours)
        ||> Map.fold (fun all fruit count -> Map.add fruit count all)
// end snippet

/// Looking a value up in a sorted list.
module Search =
    // snippet: fsharp-binary-search
    /// Whether sorted holds target, halving the range it looks in each time.
    let contains (sorted: int list) target =
        let values = Array.ofList sorted

        let rec within low high =
            if low >= high then
                false
            else
                let middle = (low + high) / 2

                if values[middle] = target then true
                elif values[middle] < target then within (middle + 1) high
                else within low (middle - 1)

        within 0 (values.Length - 1)
    // end snippet

/// What it costs to send a parcel.
module Shipping =
    // snippet: fsharp-shipping
    let costInCents weightInGrams =
        if weightInGrams <= 1_000 then 400
        elif weightInGrams <= 5_000 then 900
        else 400 + 50 * (weightInGrams / 1_000)
    // end snippet
