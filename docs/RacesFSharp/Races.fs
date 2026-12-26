// Races in plain code, in F#: a counter with no lock at all, and two books a move locks in the
// order it's given them, which the build step rewrites so steps on threads switch inside them.
namespace Races

// snippet: fsharp-plain-counter
type Counter() =
    let mutable count = 0

    member _.Increment() = count <- count + 1
    // end snippet

    member _.Count = count

    /// Counters are equal by their count, so the one the threads leave is checked.
    override _.Equals other =
        match other with
        | :? Counter as counter -> counter.Count = count
        | _ -> false

    override _.GetHashCode() = count

    override _.ToString() = $"count {count}"

// snippet: fsharp-plain-transfers
type Transfers() =
    let london = obj ()
    let newYork = obj ()
    let mutable moved = 0L

    member _.Move(fromLondon: bool) =
        if fromLondon then
            lock london (fun () -> lock newYork (fun () -> moved <- moved + 1L))
        else
            lock newYork (fun () -> lock london (fun () -> moved <- moved + 1L))
    // end snippet

    member _.Moved = moved
