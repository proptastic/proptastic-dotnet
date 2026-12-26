// The async guide's shelf in F#: stock that orders take from, telling its supplier of each take,
// and the fix that checks and takes under a lock before it awaits.
namespace Async

open System.Threading.Tasks

/// A shelf an order takes from, as Shelf and FixedShelf are.
type IStocking =
    /// What the shelf holds.
    abstract Held: int
    /// Takes quantity if the shelf holds enough, and says whether it did.
    abstract TakeAsync: quantity: int -> Task<bool>

/// Who a shelf tells of each take, so it can send more.
type Supplier() =
    let mutable ordered = 0

    /// How much the shelf's takes have taken.
    member _.Ordered = ordered

    /// Hears of a take, as a call to another service would: it awaits
    /// before it counts.
    member _.TookAsync(quantity: int) =
        task {
            do! Task.Yield()
            ordered <- ordered + quantity
        }

/// A shelf of stock.
type Shelf(holding: int) =
    let supplier = Supplier()
    let mutable held = holding

    /// Puts quantity on the shelf.
    member _.PutAsync(quantity: int) =
        held <- held + quantity
        Task.CompletedTask

    member _.Held = held

    // snippet: fsharp-async-take
    /// Takes quantity if the shelf holds enough, and says whether it did.
    member _.TakeAsync(quantity: int) =
        task {
            if held < quantity then
                return false
            else
                do! supplier.TookAsync quantity
                held <- held - quantity
                return true
        }
    // end snippet

    interface IStocking with
        member shelf.Held = shelf.Held
        member shelf.TakeAsync quantity = shelf.TakeAsync quantity

/// The shelf, fixed: it checks and takes under a lock, before it awaits
/// the supplier.
type FixedShelf(holding: int) =
    let gate = obj ()
    let supplier = Supplier()
    let mutable held = holding

    member _.Held = held

    // snippet: fsharp-async-take-fixed
    /// Takes quantity if the shelf holds enough, and says whether it did.
    member _.TakeAsync(quantity: int) =
        task {
            let took =
                lock gate (fun () ->
                    if held < quantity then
                        false
                    else
                        held <- held - quantity
                        true)

            if took then
                do! supplier.TookAsync quantity

            return took
        }
    // end snippet

    interface IStocking with
        member shelf.Held = shelf.Held
        member shelf.TakeAsync quantity = shelf.TakeAsync quantity
