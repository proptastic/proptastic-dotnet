// The concurrency guide's accounts: the one it inherits, whose withdrawal checks and takes under
// the lock in two goes; the fix; one that never checks; and the plain account each should act as.
using static Proptastic.Properties;
using Lock = Proptastic.Sync.Lock;

namespace Concurrency;

/// <summary>What the account's callers use, from any thread.</summary>
public interface IAccount
{
    /// <summary>Pays in <c>amount</c>.</summary>
    void Deposit(long amount);

    /// <summary>Takes <c>amount</c> out if the balance covers it: whether it did.</summary>
    bool Withdraw(long amount);

    /// <summary>What's in the account.</summary>
    long Balance { get; }
}

/// <summary>The account as the guide inherits it: every read and write of the balance holds the lock.</summary>
public sealed class SharedAccount(long balance, Lock guard) : IAccount
{
    public SharedAccount(long balance)
        : this(balance, Lock("account"))
    {
    }

    // snippet: concurrency-account
    public bool Withdraw(long amount)
    {
        if (!Covers(amount))
        {
            return false;
        }
        Take(amount);
        return true;
    }

    private bool Covers(long amount)
    {
        using (guard.EnterScope())
        {
            return balance >= amount;
        }
    }

    private void Take(long amount)
    {
        using (guard.EnterScope())
        {
            balance -= amount;
        }
    }
    // end snippet

    public void Deposit(long amount)
    {
        using (guard.EnterScope())
        {
            balance += amount;
        }
    }

    public long Balance
    {
        get
        {
            using (guard.EnterScope())
            {
                return balance;
            }
        }
    }
}

/// <summary>The fix: a withdrawal holds the lock from its check to its take.</summary>
public sealed class HeldAccount(long balance, Lock guard) : IAccount
{
    // snippet: concurrency-fix
    public bool Withdraw(long amount)
    {
        using (guard.EnterScope())
        {
            if (balance < amount)
            {
                return false;
            }
            balance -= amount;
            return true;
        }
    }
    // end snippet

    public void Deposit(long amount)
    {
        using (guard.EnterScope())
        {
            balance += amount;
        }
    }

    public long Balance
    {
        get
        {
            using (guard.EnterScope())
            {
                return balance;
            }
        }
    }
}

/// <summary>An account that never checks: a withdrawal is always paid.</summary>
public sealed class TrustingAccount(long balance, Lock guard) : IAccount
{
    // snippet: concurrency-trusting
    public bool Withdraw(long amount)
    {
        using (guard.EnterScope())
        {
            balance -= amount;
            return true;
        }
    }
    // end snippet

    public void Deposit(long amount)
    {
        using (guard.EnterScope())
        {
            balance += amount;
        }
    }

    public long Balance
    {
        get
        {
            using (guard.EnterScope())
            {
                return balance;
            }
        }
    }
}

// snippet: concurrency-model
/// <summary>What an account should do, for one thread at a time.</summary>
public sealed class PlainAccount(long balance) : IAccount
{
    public void Deposit(long amount) => balance += amount;

    public bool Withdraw(long amount)
    {
        if (balance < amount)
        {
            return false;
        }
        balance -= amount;
        return true;
    }

    public long Balance => balance;
}
// end snippet
