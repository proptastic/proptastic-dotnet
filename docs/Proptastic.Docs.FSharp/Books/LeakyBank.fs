// The stateful testing guide's banks in F#: a bank by name that leaks, and the ledger it's checked
// against.
namespace Books

open System.Collections.Generic

// snippet: fsharp-stateful-leaky-bank
/// A bank whose withdrawal checks what was ever paid in, not what's
/// there: after a transfer out, a withdrawal can pay out money the
/// account no longer has.
type LeakyBank() =
    let balances = Dictionary<string, int64>()
    let paidIn = Dictionary<string, int64>()

    let get (accounts: Dictionary<string, int64>) name =
        match accounts.TryGetValue name with
        | true, cents -> cents
        | false, _ -> 0L

    member _.Deposit(into: string, amount: int64) =
        balances[into] <- get balances into + amount
        paidIn[into] <- get paidIn into + amount

    member _.Withdraw(from: string, amount: int64) =
        if get paidIn from >= amount then
            balances[from] <- get balances from - amount
            paidIn[from] <- get paidIn from - amount

    member _.Transfer(from: string, into: string, amount: int64) =
        if get balances from >= amount then
            balances[from] <- get balances from - amount
            balances[into] <- get balances into + amount
    // end snippet

    member _.Total() = Seq.sum balances.Values

    member _.Balances = balances :> IReadOnlyDictionary<string, int64>

// snippet: fsharp-stateful-ledger
/// What each balance should be: the model the bank is checked against.
type Ledger() =
    let balances = Dictionary<string, int64>()

    member _.Balance(name: string) =
        match balances.TryGetValue name with
        | true, cents -> cents
        | false, _ -> 0L

    member ledger.Deposit(into: string, amount: int64) =
        balances[into] <- ledger.Balance into + amount

    member ledger.Withdraw(from: string, amount: int64) =
        if ledger.Balance from >= amount then
            balances[from] <- ledger.Balance from - amount

    member ledger.Transfer(from: string, into: string, amount: int64) =
        if ledger.Balance from >= amount then
            balances[from] <- ledger.Balance from - amount
            balances[into] <- ledger.Balance into + amount

    member _.Total() = Seq.sum balances.Values
// end snippet
