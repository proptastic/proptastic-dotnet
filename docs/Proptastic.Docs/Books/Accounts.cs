// The bank under test beside its ledger, and the steps a bank takes.
using Proptastic;

namespace Books;

// snippet: stateful-banking
/// <summary>
/// The steps a bank takes: each method is one, named as it is.
/// </summary>
[StepBuilder]
public interface IBanking
{
    void Deposit(string into, long amount);

    void Withdraw(string from, long amount);

    void Transfer(string from, string into, long amount);
}
// end snippet

// snippet: stateful-accounts
/// <summary>The bank under test, and what each balance should be.</summary>
public sealed class Accounts : IBanking
{
    public LeakyBank Bank { get; } = new();

    public Ledger Model { get; } = new();

    public void Deposit(string into, long amount)
    {
        Bank.Deposit(into, amount);
        Model.Deposit(into, amount);
    }

    public void Withdraw(string from, long amount)
    {
        Bank.Withdraw(from, amount);
        Model.Withdraw(from, amount);
    }

    public void Transfer(string from, string into, long amount)
    {
        Bank.Transfer(from, into, amount);
        Model.Transfer(from, into, amount);
    }

    /// <summary>
    /// Whether the bank holds as much money as the model says.
    /// </summary>
    public bool MoneyIsConserved() => Bank.Total() == Model.Total();

    /// <summary>Whether every balance in the bank is zero or more.</summary>
    public bool NoneBelowZero() =>
        Bank.Balances.Values.All(cents => cents >= 0);

    /// <summary>
    /// The bank's balances, <c>alice = -1, bob = 1</c>: what a failure
    /// shows after its last step.
    /// </summary>
    public override string ToString() =>
        string.Join(", ", Bank.Balances.Select(
            account => $"{account.Key} = {account.Value}"));
}
// end snippet
