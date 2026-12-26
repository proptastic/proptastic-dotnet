// The concurrency guide: the account's own tests, then its steps on two threads, a pin, the fix,
// and the account followed against a plain one; each failure and pass the guide shows, captured.
using Proptastic;
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;
using Lock = Proptastic.Sync.Lock;

namespace Concurrency;

public class AccountTests
{
    // snippet: concurrency-tests
    [Fact]
    public void AWithdrawalTheBalanceCoversIsTaken()
    {
        var account = new SharedAccount(100);
        Assert.True(account.Withdraw(60));
        Assert.Equal(40, account.Balance);
    }

    [Fact]
    public void AWithdrawalPastTheBalanceIsRefused()
    {
        var account = new SharedAccount(100);
        Assert.True(account.Withdraw(60));
        Assert.False(account.Withdraw(60));
        Assert.Equal(40, account.Balance);
    }
    // end snippet
}

public static class Accounts
{
    // snippet: concurrency-steps
    /// <summary>
    /// Steps on an account that <c>open</c> makes, guarded by a lock.
    /// </summary>
    public static Steps<IAccount> AnAccount(Func<Lock, IAccount> open) =>
        Steps(() => open(Lock("account")))
            .Step("deposit", Amounts(),
                (IAccount account, long amount) => account.Deposit(amount))
            .Step("withdraw", Amounts(), Withdraw);

    /// <summary>A withdrawal, recording whether the account paid it.</summary>
    static void Withdraw(IAccount account, long amount) =>
        Record(account.Withdraw(amount));
    // end snippet

    public static Domain<long> Amounts() => Integers<long>().AtLeast(1).AtMost(100);
}

[FailsOnPurpose("concurrency")]
public class SharedAccountTests
{
    // snippet: concurrency-check
    [Fact]
    public void WithdrawalsAtOnceKeepTheBooks()
    {
        ForAll(Accounts.AnAccount(guard => new SharedAccount(100, guard)))
            .Threads(2)
            .Check();
    }
    // end snippet

    // snippet: concurrency-pinned
    [Fact]
    public void WithdrawalsAtOnceKeepTheBooksPinned()
    {
        ForAll(Accounts.AnAccount(guard => new SharedAccount(100, guard)))
            .Threads(2)
            .Example(Thread(Step("withdraw", 60L)), Thread(Step("withdraw", 60L)))
            .Tries(0)
            .Check();
    }
    // end snippet

    // snippet: concurrency-first
    [Fact]
    public void WithdrawalsFromAnEmptyAccountKeepTheBooks()
    {
        ForAll(Accounts.AnAccount(guard => new SharedAccount(0, guard)))
            .Threads(2)
            .Check();
    }
    // end snippet

    // snippet: concurrency-follows
    [Fact]
    public void WithdrawalsAtOnceFollowAPlainAccount()
    {
        ForAll(Accounts.AnAccount(guard => new TrustingAccount(100, guard)))
            .Threads(2)
            .Follows(() => new PlainAccount(100));
    }
    // end snippet
}

public class HeldAccountTests
{
    // snippet: concurrency-fixed
    [Fact]
    public void TheFixKeepsTheBooks()
    {
        ForAll(Accounts.AnAccount(guard => new HeldAccount(100, guard)))
            .Threads(2)
            .Example(Thread(Step("withdraw", 60L)), Thread(Step("withdraw", 60L)))
            .Check();
    }
    // end snippet

    // snippet: concurrency-follows-fixed
    [Fact]
    public void TheFixFollowsAPlainAccount()
    {
        ForAll(Accounts.AnAccount(guard => new HeldAccount(100, guard)))
            .Threads(2)
            .Follows(() => new PlainAccount(100));
    }
    // end snippet
}

public class ConcurrencyPageTests
{
    [Fact]
    public void The_failures_are_the_concurrency_pages() =>
        Failing.Capture(
            "concurrency",
            new Failing("at-once", "Concurrency.SharedAccountTests.WithdrawalsAtOnceKeepTheBooks") { Coloured = true },
            new Failing("pinned", "Concurrency.SharedAccountTests.WithdrawalsAtOnceKeepTheBooksPinned").Narrow(),
            new Failing("first", "Concurrency.SharedAccountTests.WithdrawalsFromAnEmptyAccountKeepTheBooks").Narrow(),
            new Failing("follows", "Concurrency.SharedAccountTests.WithdrawalsAtOnceFollowAPlainAccount").Narrow());

    [Fact]
    public void The_passes_are_the_concurrency_pages() =>
        Passing.Capture(
            "concurrency-passes",
            new Failing("fixed", "Concurrency.HeldAccountTests.TheFixKeepsTheBooks").Narrow(),
            new Failing("follows", "Concurrency.HeldAccountTests.TheFixFollowsAPlainAccount").Narrow());
}
