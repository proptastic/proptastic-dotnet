// The bank's operations as values, each done on the bank and its model alike.
namespace Books;

// snippet: stateful-operation
/// <summary>
/// One thing a customer asks the bank to do, done on the bank and its
/// model alike.
/// </summary>
public abstract record Operation
{
    public abstract void ApplyTo(Accounts accounts);
}

public record Deposit(string To, long Amount) : Operation
{
    public override void ApplyTo(Accounts accounts) =>
        accounts.Deposit(To, Amount);
}

public record Withdrawal(string From, long Amount) : Operation
{
    public override void ApplyTo(Accounts accounts) =>
        accounts.Withdraw(From, Amount);
}

public record Transfer(string From, string To, long Amount) : Operation
{
    public override void ApplyTo(Accounts accounts) =>
        accounts.Transfer(From, To, Amount);
}
// end snippet
