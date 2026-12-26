/// Steps that write state every run shares, each in a way F# has, and steps that keep to their own.
module SharedSample.Shared

open Proptastic.FSharp

/// A count every run shares, as a mutable of the module.
let mutable total = 0

/// A purse, the steps' own state.
type Purse() =
    member val Cents = 0 with get, set

/// Writes a captured ref cell.
let capturedCell () =
    let taken = ref 0

    steps (fun () -> Purse())
    |> Steps.step "pay" () (fun purse ->
        taken.Value <- taken.Value + 1
        purse.Cents <- purse.Cents + 1)

/// Writes a mutable of the module.
let moduleMutable () =
    steps (fun () -> Purse())
    |> Steps.step "pay" (integers ()) (fun purse cents ->
        total <- total + cents
        purse.Cents <- cents)

/// Writes a field of the test class, and a static mutable of it.
type Tests() =
    static let mutable runs = 0
    let mutable seen = 0

    member _.Steps() =
        steps (fun () -> Purse())
        |> Steps.step "see" () (fun purse -> seen <- purse.Cents)
        |> Steps.stepAsync "run" () (fun purse -> task { runs <- runs + 1 })

/// Keeps to its own state: its locals, the state, and a cell of its own.
let quiet () =
    let start = ref 0
    start.Value <- 1

    steps (fun () -> Purse())
    |> Steps.step "pay" () (fun purse ->
        let mine = ref start.Value
        mine.Value <- mine.Value + 1
        purse.Cents <- mine.Value + total)
