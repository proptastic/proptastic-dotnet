// snippet: fsharp-quickstart-sort
module Sorting.Sorter

/// The numbers, smallest first.
let sort (numbers: int list) = numbers |> Set.ofList |> Set.toList
// end snippet

/// The sort fixed, as step 5 has it.
module Fixed =
    // snippet: fsharp-quickstart-sort-fixed
    /// The numbers, smallest first.
    let sort (numbers: int list) = List.sort numbers
// end snippet
