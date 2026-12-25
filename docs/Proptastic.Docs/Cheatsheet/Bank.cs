// The cheatsheet's bank, which lets an account go below zero, and a counter that lets its lock go
// between a read and a write.
using Proptastic;
using Lock = Proptastic.Sync.Lock;

namespace Cheatsheet;

// snippet: cheatsheet-step-builder
[StepBuilder]
public interface IBanking
{
    [Handle("account")]
    long Open();

    void Deposit([Handle("account")] long account, long amount);

    void Withdraw([Handle("account")] long account, long amount);
}
// end snippet

/// <summary>A bank that lets an account go below zero: its withdraw never checks the balance.</summary>
public sealed class Bank : IBanking
{
    private readonly SortedDictionary<long, long> balances = [];

    public long Open()
    {
        long account = balances.Count + 1;
        balances[account] = 0;
        return account;
    }

    public void Deposit(long account, long amount) => balances[account] += amount;

    public void Withdraw(long account, long amount) => balances[account] -= amount;

    /// <summary>Whether every balance is zero or more.</summary>
    public bool NoneBelowZero() => balances.Values.All(balance => balance >= 0);

    /// <summary>The balances, <c>account 1 holds -1</c>: what a failure shows after its last step.</summary>
    public override string ToString() =>
        string.Join(", ", balances.Select(account => $"account {account.Key} holds {account.Value}"));
}

/// <summary>A counter that reads and writes under its lock, but lets it go in between.</summary>
public sealed class Counter(Lock guard)
{
    private long count;

    /// <summary>The next number: one more than the last.</summary>
    public long Next()
    {
        long seen = Read();
        Write(seen + 1);
        return seen + 1;
    }

    private long Read()
    {
        using (guard.EnterScope())
        {
            return count;
        }
    }

    private void Write(long value)
    {
        using (guard.EnterScope())
        {
            count = value;
        }
    }
}
