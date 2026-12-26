// The bank under test beside its ledger, and the steps a bank takes as a union.
namespace Books

// snippet: fsharp-stateful-accounts
/// The bank under test, and what each balance should be.
type Accounts() =
    member val Bank = LeakyBank()
    member val Model = Ledger()

    member accounts.Deposit(into, amount) =
        accounts.Bank.Deposit(into, amount)
        accounts.Model.Deposit(into, amount)

    member accounts.Withdraw(from, amount) =
        accounts.Bank.Withdraw(from, amount)
        accounts.Model.Withdraw(from, amount)

    member accounts.Transfer(from, into, amount) =
        accounts.Bank.Transfer(from, into, amount)
        accounts.Model.Transfer(from, into, amount)

    /// Whether the bank holds as much money as the model says.
    member accounts.MoneyIsConserved() =
        accounts.Bank.Total() = accounts.Model.Total()

    /// Whether every balance in the bank is zero or more.
    member accounts.NoneBelowZero() =
        accounts.Bank.Balances.Values |> Seq.forall (fun cents -> cents >= 0L)

    /// The bank's balances, alice = -1, bob = 1: what a failure shows
    /// after its last step.
    override accounts.ToString() =
        accounts.Bank.Balances
        |> Seq.map (fun account -> $"{account.Key} = {account.Value}")
        |> String.concat ", "
// end snippet

// snippet: fsharp-stateful-banking
/// The steps a bank takes: each case is one, named as the member it calls.
type Banking =
    | Deposit of into: string * amount: int64
    | Withdraw of from: string * amount: int64
    | Transfer of from: string * into: string * amount: int64

module Banking =
    /// Takes the step on the accounts.
    let take (accounts: Accounts) step =
        match step with
        | Deposit(into, amount) -> accounts.Deposit(into, amount)
        | Withdraw(from, amount) -> accounts.Withdraw(from, amount)
        | Transfer(from, into, amount) -> accounts.Transfer(from, into, amount)
// end snippet
