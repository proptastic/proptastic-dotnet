// The bank-account guide's bank in F#: accounts by name, in cents, kept in a map; a transfer with
// a bug in its fee; and the operations a customer asks of it, as a union.
namespace Banking

open System

/// Accounts by name, in cents.
type Bank = Map<string, int64>

module Bank =
    /// A bank of these accounts, each with its balance.
    let ofList (accounts: (string * int64) list) : Bank = Map.ofList accounts

    let balance name (bank: Bank) =
        bank |> Map.tryFind name |> Option.defaultValue 0L

    let deposit payee amount (bank: Bank) : Bank =
        bank |> Map.add payee (balance payee bank + amount)

    /// A withdrawal the payer can't afford does nothing.
    let withdraw payer amount (bank: Bank) : Bank =
        if balance payer bank >= amount then
            bank |> Map.add payer (balance payer bank - amount)
        else
            bank

    // snippet: fsharp-transfer
    /// A transfer the payer can't afford does nothing.
    let transfer payer payee amount (bank: Bank) : Bank =
        if balance payer bank >= amount then
            bank |> withdraw payer amount |> deposit payee amount
        else
            bank
    // end snippet

    let total (bank: Bank) = bank |> Map.values |> Seq.sum

    // snippet: fsharp-transfer-with-a-fee
    /// Keeps one percent of the transfer in "fees". A bug: it charges the fee
    /// rounded down, and keeps it rounded to the nearest cent.
    let transferWithAFee payer payee amount (bank: Bank) : Bank =
        let charged = amount + amount / 100L

        let kept =
            Math.Round(float amount / 100.0, MidpointRounding.AwayFromZero)

        if balance payer bank >= charged then
            bank
            |> withdraw payer charged
            |> deposit payee amount
            |> deposit "fees" (int64 kept)
        else
            bank
    // end snippet

// snippet: fsharp-transfer-record
type Transfer =
    {
        From: string
        To: string
        Amount: int64
    }
// end snippet

// snippet: fsharp-deposit
type Deposit = { To: string; Amount: int64 }
// end snippet

// snippet: fsharp-withdrawal
type Withdrawal = { From: string; Amount: int64 }
// end snippet

// snippet: fsharp-operation
/// One thing a customer asks the bank to do.
type Operation =
    | Deposit of Deposit
    | Withdrawal of Withdrawal
    | Transfer of Transfer

module Operation =
    let apply bank operation =
        match operation with
        | Deposit asked -> bank |> Bank.deposit asked.To asked.Amount
        | Withdrawal asked -> bank |> Bank.withdraw asked.From asked.Amount
        | Transfer asked ->
            bank |> Bank.transfer asked.From asked.To asked.Amount
// end snippet
