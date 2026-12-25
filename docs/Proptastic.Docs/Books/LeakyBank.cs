// The stateful testing guide's banks: a bank by name that leaks, and the ledger it's checked
// against.
namespace Books;

// snippet: stateful-leaky-bank
/// <summary>
/// A bank whose withdrawal checks what was ever paid in, not what's
/// there: after a transfer out, a withdrawal can pay out money the
/// account no longer has.
/// </summary>
public sealed class LeakyBank
{
    private readonly Dictionary<string, long> balances = [];
    private readonly Dictionary<string, long> paidIn = [];

    public void Deposit(string to, long amount)
    {
        balances[to] = Balance(to) + amount;
        paidIn[to] = paidIn.GetValueOrDefault(to) + amount;
    }

    public void Withdraw(string from, long amount)
    {
        if (paidIn.GetValueOrDefault(from) >= amount)
        {
            balances[from] = Balance(from) - amount;
            paidIn[from] -= amount;
        }
    }

    public void Transfer(string from, string to, long amount)
    {
        if (Balance(from) >= amount)
        {
            balances[from] = Balance(from) - amount;
            balances[to] = Balance(to) + amount;
        }
    }
    // end snippet

    public long Balance(string name) => balances.GetValueOrDefault(name);

    public long Total() => balances.Values.Sum();

    public IReadOnlyDictionary<string, long> Balances => balances;
}

// snippet: stateful-ledger
/// <summary>
/// What each balance should be: the model the bank is checked against.
/// </summary>
public sealed class Ledger
{
    private readonly Dictionary<string, long> balances = [];

    public void Deposit(string to, long amount) =>
        balances[to] = Balance(to) + amount;

    public void Withdraw(string from, long amount)
    {
        if (Balance(from) >= amount)
        {
            balances[from] = Balance(from) - amount;
        }
    }

    public void Transfer(string from, string to, long amount)
    {
        if (Balance(from) >= amount)
        {
            balances[from] = Balance(from) - amount;
            balances[to] = Balance(to) + amount;
        }
    }

    public long Balance(string name) => balances.GetValueOrDefault(name);

    public long Total() => balances.Values.Sum();
}
// end snippet
