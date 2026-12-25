// The stateful testing guide: steps by hand, from the state, as values, built from an interface,
// and with handles; each failure the guide shows, captured.
using Proptastic;
using Proptastic.Docs.Support;
using Xunit;
using static Books.BankingStep;
using static Books.BranchingStep;
using static Proptastic.Properties;

namespace Books;

public static class Drawn
{
    public static Domain<string> People() => Elements("alice", "bob");

    public static Domain<long> Amounts() => Integers<long>().AtLeast(1).AtMost(100);
}

[FailsOnPurpose("stateful")]
public class StatefulBankTests
{
    // snippet: stateful-the-bank
    static Steps<Accounts> TheBank() =>
        Steps(() => new Accounts())
            .Step("deposit", Drawn.People(), Drawn.Amounts(),
                (Accounts accounts, string into, long amount) =>
                    accounts.Deposit(into, amount))
            .Step("withdraw", Drawn.People(), Drawn.Amounts(),
                (Accounts accounts, string from, long amount) =>
                    accounts.Withdraw(from, amount))
            .Step("transfer", Drawn.People(), Drawn.People(), Drawn.Amounts(),
                (Accounts accounts, string from, string into, long amount) =>
                    accounts.Transfer(from, into, amount))
            .When(accounts => accounts.Bank.Total() > 0)
            .Invariant("money is conserved",
                accounts => accounts.MoneyIsConserved())
            .Invariant("no balance goes below zero",
                accounts => accounts.NoneBelowZero());
    // end snippet

    // snippet: stateful-check
    [Fact]
    public void TheBankKeepsItsBooks()
    {
        ForAll(TheBank()).Check();
    }
    // end snippet

    // snippet: stateful-pinned
    [Fact]
    public void TheBankKeepsItsBooksPinned()
    {
        ForAll(TheBank())
            .Example(
                Step("deposit", "alice", 1L),
                Step("transfer", "alice", "bob", 1L),
                Step("withdraw", "alice", 1L))
            .Tries(0)
            .Check();
    }
    // end snippet
}

[FailsOnPurpose("stateful")]
public class FromStateTests
{
    // snippet: stateful-from-state
    static Steps<Purse> APurse() =>
        Steps(() => new Purse())
            .Step("deposit", Drawn.Amounts(),
                (Purse purse, long amount) => purse.Deposit(amount))
            .Step("withdraw",
                FromState((Purse purse) =>
                    Integers<long>().AtLeast(1).AtMost(purse.Balance)),
                Withdraw)
            .When(purse => purse.Balance > 0);

    /// <summary>A withdrawal the purse covers, which it must pay.</summary>
    static void Withdraw(Purse purse, long amount) =>
        Assert.True(purse.Withdraw(amount), "a covered withdrawal is paid");
    // end snippet

    // snippet: stateful-from-state-check
    [Fact]
    public void AWithdrawalThePurseCoversIsPaid()
    {
        ForAll(APurse()).Check();
    }
    // end snippet
}

[FailsOnPurpose("stateful")]
public class OperationsTests
{
    // snippet: stateful-operations
    static Steps<Accounts> TheBank() =>
        Steps(
            () => new Accounts(),
            Any<Operation>()
                .With((Deposit deposit) => deposit.To, Drawn.People())
                .With((Deposit deposit) => deposit.Amount, Drawn.Amounts())
                .With((Withdrawal withdrawal) => withdrawal.From, Drawn.People())
                .With((Withdrawal withdrawal) => withdrawal.Amount, Drawn.Amounts())
                .With((Transfer transfer) => transfer.From, Drawn.People())
                .With((Transfer transfer) => transfer.To, Drawn.People())
                .With((Transfer transfer) => transfer.Amount, Drawn.Amounts()),
            (Accounts accounts, Operation operation) => operation.ApplyTo(accounts))
            .Invariant("no balance goes below zero",
                accounts => accounts.NoneBelowZero());

    [Fact]
    public void EveryOperationKeepsTheBooks()
    {
        ForAll(TheBank()).Check();
    }
    // end snippet
}

[FailsOnPurpose("stateful")]
public class BuiltStepsTests
{
    // snippet: stateful-built
    static BankingSteps<Accounts> TheBank() =>
        BankingSteps.Steps(() => new Accounts())
            .Deposit(Drawn.People(), Drawn.Amounts())
            .Withdraw(Drawn.People(), Drawn.Amounts())
            .Transfer(Drawn.People(), Drawn.People(), Drawn.Amounts())
            .When(accounts => accounts.Bank.Total() > 0)
            .Invariant("money is conserved",
                accounts => accounts.MoneyIsConserved())
            .Invariant("no balance goes below zero",
                accounts => accounts.NoneBelowZero());
    // end snippet

    [Fact]
    public void TheBankKeepsItsBooks()
    {
        ForAll(TheBank()).Check();
    }

    // snippet: stateful-built-pinned
    [Fact]
    public void TheBankKeepsItsBooksPinned()
    {
        ForAll(TheBank())
            .Example(
                Deposit("alice", 1L), // pasted from the failure, as it printed it
                Transfer("alice", "bob", 1L),
                Withdraw("alice", 1L))
            .Tries(0)
            .Check();
    }
    // end snippet
}

[FailsOnPurpose("stateful")]
public class HandlesTests
{
    // snippet: stateful-handles
    static Steps<Branch> TheBank()
    {
        var accounts = Handles<long>("account");
        return Steps(() => new Branch())
            .Step("open", branch => accounts.Keep(branch.Open()))
            .Step("deposit", accounts, Drawn.Amounts(),
                (Branch branch, long account, long amount) =>
                    branch.Deposit(account, amount))
            .Step("transfer", accounts, accounts, Drawn.Amounts(),
                (Branch branch, long from, long into, long amount) =>
                    branch.Transfer(from, into, amount))
            .Step("close", accounts, (Branch branch, long account) =>
            {
                branch.Close(account);
                accounts.Drop(account);
            })
            .Invariant("money is conserved", branch => branch.MoneyIsConserved());
    }
    // end snippet

    // snippet: stateful-handles-check
    [Fact]
    public void AccountsOpenedAsNeededKeepTheBooks()
    {
        ForAll(TheBank()).Check();
    }
    // end snippet

    // snippet: stateful-handles-pinned
    [Fact]
    public void AccountsOpenedAsNeededKeepTheBooksPinned()
    {
        ForAll(TheBank())
            .Example(
                Step("open"),
                Step("deposit", Handle("account", 1), 1L),
                Step("transfer", Handle("account", 1), Handle("account", 1), 1L))
            .Tries(0)
            .Check();
    }
    // end snippet
}

[FailsOnPurpose("stateful")]
public class BuiltHandlesTests
{
    // snippet: stateful-handles-built
    static BranchingSteps<Branch> TheBank()
    {
        var accounts = Handles<long>("account");
        return BranchingSteps.Steps(() => new Branch())
            .Open()
            .Deposit(Drawn.Amounts())
            .Transfer(Drawn.Amounts())
            .Step("close", accounts, (Branch branch, long account) =>
            {
                branch.Close(account);
                accounts.Drop(account);
            })
            .Invariant("money is conserved", branch => branch.MoneyIsConserved());
    }
    // end snippet

    [Fact]
    public void AccountsOpenedAsNeededKeepTheBooks()
    {
        ForAll(TheBank()).Check();
    }

    // snippet: stateful-handles-built-pinned
    [Fact]
    public void AccountsOpenedAsNeededKeepTheBooksPinned()
    {
        ForAll(TheBank())
            .Example(
                Open(), // pasted from the failure, as it printed it
                Deposit(Account(1), 1L),
                Transfer(Account(1), Account(1), 1L))
            .Tries(0)
            .Check();
    }
    // end snippet

    // snippet: stateful-handles-by-name
    [Fact]
    public void AStepByNameTakesTheSameReference()
    {
        ForAll(TheBank())
            .Example(
                Open(),
                Deposit(Account(1), 1L),
                Open(),
                Step("close", Account(2)),
                Transfer(Account(1), Account(1), 1L))
            .Tries(0)
            .Check();
    }
    // end snippet
}

public class StatefulPageTests
{
    [Fact]
    public void The_failures_are_the_stateful_pages() =>
        Failing.Capture(
            "stateful",
            new Failing("by-hand", "Books.StatefulBankTests.TheBankKeepsItsBooks"),
            new Failing("pinned", "Books.StatefulBankTests.TheBankKeepsItsBooksPinned"),
            new Failing("from-state", "Books.FromStateTests.AWithdrawalThePurseCoversIsPaid"),
            new Failing("as-values", "Books.OperationsTests.EveryOperationKeepsTheBooks"),
            new Failing("built", "Books.BuiltStepsTests.TheBankKeepsItsBooks"),
            new Failing("built-pinned", "Books.BuiltStepsTests.TheBankKeepsItsBooksPinned"),
            new Failing("handles", "Books.HandlesTests.AccountsOpenedAsNeededKeepTheBooks"),
            new Failing("handles-pinned", "Books.HandlesTests.AccountsOpenedAsNeededKeepTheBooksPinned"),
            new Failing("handles-built", "Books.BuiltHandlesTests.AccountsOpenedAsNeededKeepTheBooks"),
            new Failing("handles-built-pinned", "Books.BuiltHandlesTests.AccountsOpenedAsNeededKeepTheBooksPinned"),
            new Failing("handles-by-name", "Books.BuiltHandlesTests.AStepByNameTakesTheSameReference"));
}
