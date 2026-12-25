// The bank-account guide's bank: accounts by name, in cents, a bank with a bug in its fee, and the
// operations a customer asks of it.
namespace Banking;

/// <summary>Accounts by name, in cents. A withdrawal or a transfer the payer can't afford does nothing.</summary>
public sealed class Bank
{
    private readonly Dictionary<string, long> balances = [];

    public void Open(string name, long balance) => balances[name] = balance;

    public long Balance(string name) => balances.GetValueOrDefault(name);

    public void Deposit(string to, long amount) => balances[to] = Balance(to) + amount;

    public void Withdraw(string from, long amount)
    {
        if (Balance(from) >= amount)
        {
            balances[from] = Balance(from) - amount;
        }
    }

    // snippet: transfer
    public void Transfer(string from, string to, long amount)
    {
        if (Balance(from) >= amount)
        {
            balances[from] = Balance(from) - amount;
            balances[to] = Balance(to) + amount;
        }
    }
    // end snippet

    public long Total() => balances.Values.Sum();
}

/// <summary>
/// The bank, keeping one percent of each transfer in an account of its own. Its bug: it charges the
/// fee rounded down and keeps it rounded to the nearest cent.
/// </summary>
public sealed class BankWithAFee
{
    private readonly Dictionary<string, long> balances = [];

    public void Open(string name, long balance) => balances[name] = balance;

    public long Balance(string name) => balances.GetValueOrDefault(name);

    // snippet: transfer-with-a-fee
    public void Transfer(string from, string to, long amount)
    {
        var charged = amount + amount / 100;
        var kept = Math.Round(amount / 100.0, MidpointRounding.AwayFromZero);
        if (Balance(from) >= charged)
        {
            balances[from] = Balance(from) - charged;
            balances[to] = Balance(to) + amount;
            balances["fees"] = Balance("fees") + (long)kept;
        }
    }
    // end snippet

    public long Total() => balances.Values.Sum();
}

// snippet: operation
/// <summary>One thing a customer asks the bank to do.</summary>
public abstract record Operation
{
    public abstract void ApplyTo(Bank bank);
}
// end snippet

// snippet: transfer-record
public sealed record Transfer(string From, string To, long Amount) : Operation
{
    public override void ApplyTo(Bank bank) => bank.Transfer(From, To, Amount);
}
// end snippet

// snippet: deposit
public sealed record Deposit(string To, long Amount) : Operation
{
    public override void ApplyTo(Bank bank) => bank.Deposit(To, Amount);
}
// end snippet

// snippet: withdrawal
public sealed record Withdrawal(string From, long Amount) : Operation
{
    public override void ApplyTo(Bank bank) => bank.Withdraw(From, Amount);
}
// end snippet
