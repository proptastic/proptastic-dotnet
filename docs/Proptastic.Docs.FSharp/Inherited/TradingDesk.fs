// The trading desk "From code to design" inherits, in F#: an order is checked against the
// position, and executed later.
namespace Inherited

/// An order's state: label is how the spec spells it.
type DeskStatus =
    | New
    | Approved
    | Rejected
    | Done

module DeskStatus =
    /// The spec's string for the status: "approved".
    let label (status: DeskStatus) = (string status).ToLowerInvariant()

/// The trading desk as the guide inherits it: an order is checked against the
/// position, and executed later. Each member takes the desk's lock, so no two
/// run at once, but other orders' steps can run between one order's check and
/// its execution.
type TradingDesk(start: int64, quantity: int64, limit: int64) =
    let gate = obj ()
    let statuses = System.Collections.Generic.Dictionary<string, DeskStatus>()
    let seen = ResizeArray<string>()
    let fills = ResizeArray<string>()
    let mutable position = start

    let status name =
        match statuses.TryGetValue name with
        | true, status -> status
        | false, _ -> New

    let set name status =
        if not (statuses.ContainsKey name) then
            seen.Add name

        statuses[name] <- status

    // snippet: fsharp-inherited-desk
    /// Approves a new order if it fits beside the position, else rejects it.
    member _.Check(order: string) =
        lock gate (fun () ->
            if status order = New then
                let fits = position + quantity <= limit
                set order (if fits then Approved else Rejected))

    /// Executes an approved order: the position takes its quantity.
    member _.Execute(order: string) =
        lock gate (fun () ->
            if status order = Approved then
                position <- position + quantity
                set order Done
                fills.Add order)
    // end snippet

    member _.Status(name: string) = lock gate (fun () -> status name)

    member _.Position = lock gate (fun () -> position)

    /// The orders executed, in the order they were: the record reports read.
    member _.Fills() = lock gate (fun () -> List.ofSeq fills)

    override _.ToString() =
        lock gate (fun () ->
            let shown =
                seen |> Seq.map (fun name -> $"{name}={statuses[name]}")

            $"""position {position}, {{{String.concat ", " shown}}}""")
