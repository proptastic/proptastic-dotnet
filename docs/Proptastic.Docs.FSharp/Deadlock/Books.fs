// The deadlock guide's desk in F#: a book's position under its lock, the desk the guide inherits,
// which locks the books in the order it's given them, and the fix, which locks them in one order.
namespace Deadlock

open System
open Proptastic.FSharp
open Proptastic.Sync

// snippet: fsharp-deadlock-book
/// One book's position in a stock, its limit, and the lock that guards them.
type Book(name: string, start: int64, limit: int64, guard: Lock) =
    new(name, start, limit) = Book(name, start, limit, Steps.lock name)

    member _.Name = name
    member val Position = start with get, set
    member _.Limit = limit

    /// Runs work holding this book's lock, waiting for it if need be.
    member _.WhileLocked(work: unit -> unit) = lock guard work

    /// Moves quantity to other, if it fits within its limit.
    member book.GiveTo(other: Book, quantity) =
        if other.Position + quantity <= other.Limit then
            book.Position <- book.Position - quantity
            other.Position <- other.Position + quantity
// end snippet

/// A desk: what moves quantity from one book to the other.
type Transfers = Book -> Book -> int64 -> unit

/// The desk as the guide inherits it: it locks the two books in the order it's
/// given them.
module TransferDesk =
    // snippet: fsharp-deadlock-desk
    /// Moves quantity from one book to the other, holding both.
    let move (from: Book) (into: Book) quantity =
        from.WhileLocked(fun () ->
            into.WhileLocked(fun () -> from.GiveTo(into, quantity)))
// end snippet

/// The fix: whichever way a move goes, the books are locked in one order, by name.
module OrderedTransferDesk =
    // snippet: fsharp-deadlock-fix
    /// Moves quantity from one book to the other, holding both, and always
    /// locking the book whose name comes first first.
    let move (from: Book) (into: Book) quantity =
        let first, second =
            if String.CompareOrdinal(from.Name, into.Name) < 0 then
                from, into
            else
                into, from

        first.WhileLocked(fun () ->
            second.WhileLocked(fun () -> from.GiveTo(into, quantity)))
// end snippet

// snippet: fsharp-deadlock-booking
/// What the desk's callers do to the books: one step, a move.
type Booking = Move of from: string * into: string * quantity: int64
// end snippet

/// London and New York, each guarded by a lock proptastic schedules, and the
/// desk that moves between them.
type Books(desk: Transfers) =
    let london = Book("London", 80L, 100L)
    let newYork = Book("NewYork", 80L, 100L)

    let named name =
        if name = "London" then london else newYork

    let fits (book: Book) = book.Position <= book.Limit

    // snippet: fsharp-deadlock-books
    /// Moves quantity between the books named, on the desk.
    member _.Move(from: string, into: string, quantity: int64) =
        if from <> into then
            desk (named from) (named into) quantity

    /// Whether both books are within their limits: the spec's Within.
    member _.WithinLimits() = fits london && fits newYork

    /// What the books hold: London's position, then New York's.
    member _.Positions = london.Position, newYork.Position

    /// Whether other holds what these books hold: the books the threads
    /// leave are compared, by this, with some order of the moves, one at a
    /// time.
    override books.Equals other =
        match other with
        | :? Books as others -> others.Positions = books.Positions
        | _ -> false

    override books.GetHashCode() = hash books.Positions
    // end snippet

    override _.ToString() =
        $"London {london.Position}, NewYork {newYork.Position}"
