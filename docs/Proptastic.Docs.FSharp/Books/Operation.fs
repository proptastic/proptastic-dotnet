// The bank's operations as values, each done on the bank and its model alike.
namespace Books.Operations

open Books

// snippet: fsharp-stateful-operation
type Deposit = { To: string; Amount: int64 }
type Withdrawal = { From: string; Amount: int64 }

type Transfer =
    {
        From: string
        To: string
        Amount: int64
    }

/// One thing a customer asks the bank to do, done on the bank and its
/// model alike.
type Operation =
    | Deposit of Deposit
    | Withdrawal of Withdrawal
    | Transfer of Transfer

module Operation =
    let applyTo (accounts: Accounts) operation =
        match operation with
        | Deposit asked -> accounts.Deposit(asked.To, asked.Amount)
        | Withdrawal asked -> accounts.Withdraw(asked.From, asked.Amount)
        | Transfer asked ->
            accounts.Transfer(asked.From, asked.To, asked.Amount)
// end snippet
