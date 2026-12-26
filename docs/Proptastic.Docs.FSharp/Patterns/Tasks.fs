// The laws page's code: tasks ordered by priority, and identifiers equal whatever their case.
namespace Patterns

open System

/// Tasks in a queue, the most urgent first.
module Tasks =
    // snippet: fsharp-by-priority
    /// Lower priorities first: the difference says which is smaller.
    let byPriority (one: int) (other: int) = one - other
    // end snippet

// snippet: fsharp-identifier
/// An ASCII identifier, the same whatever its letters' case.
[<CustomEquality; NoComparison>]
type Identifier =
    {
        Text: string
    }

    override identifier.Equals other =
        match other with
        | :? Identifier as other ->
            String.Equals(
                other.Text,
                identifier.Text,
                StringComparison.OrdinalIgnoreCase
            )
        | _ -> false

    /// A hash of the text, the same on every run.
    override identifier.GetHashCode() =
        identifier.Text
        |> Seq.fold (fun hash letter -> 31 * hash + int letter) 0
// end snippet
