// A purse whose withdrawal is off by one, for steps drawn from the state.
namespace Books

// snippet: fsharp-stateful-purse
/// A purse that refuses a withdrawal of everything in it: it checks
/// amount >= Balance where it means amount > Balance.
type Purse() =
    member val Balance = 0L with get, set

    member purse.Deposit amount = purse.Balance <- purse.Balance + amount

    member purse.Withdraw amount =
        if amount >= purse.Balance then
            false
        else
            purse.Balance <- purse.Balance - amount
            true

    override purse.ToString() = $"holds {purse.Balance}"
// end snippet
