// The bank-account guide, step by step: one transfer keeps the total, the same property on a bank
// with a bug in it, a list of transfers, and a rule checked after every step.
using Proptastic;
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;

namespace Banking;

public class BankAccountTests
{
    // snippet: step-1
    [Fact]
    public void ATransferKeepsTheTotal()
    {
        ForAll(Balances(), Balances(), Amounts())
            .Check((aliceHas, bobHas, amount) =>
            {
                var bank = new Bank();
                bank.Open("alice", aliceHas);
                bank.Open("bob", bobHas);
                var totalBefore = bank.Total();

                bank.Transfer("alice", "bob", amount);

                Assert.Equal(totalBefore, bank.Total());
            });
    }
    // end snippet

    // snippet: balances-and-amounts
    static Domain<long> Balances() => Integers<long>().AtLeast(0).AtMost(1_000_000);

    static Domain<long> Amounts() => Integers<long>().AtLeast(1).AtMost(1_000_000);
    // end snippet

    // snippet: an-example-test
    [Fact]
    public void ATransferOf100KeepsTheTotal()
    {
        var bank = new BankWithAFee();
        bank.Open("alice", 1000);
        bank.Open("bob", 0);

        bank.Transfer("alice", "bob", 100);

        Assert.Equal(1000, bank.Total());
    }
    // end snippet

    [FailsOnPurpose("bank-account")]
    // snippet: step-2
    [Fact]
    public void ATransferWithAFeeKeepsTheTotal()
    {
        ForAll(Balances(), Balances(), Amounts())
            .Check((aliceHas, bobHas, amount) =>
            {
                var bank = new BankWithAFee();
                bank.Open("alice", aliceHas);
                bank.Open("bob", bobHas);
                var totalBefore = bank.Total();

                bank.Transfer("alice", "bob", amount);

                Assert.Equal(totalBefore, bank.Total());
            });
    }
    // end snippet

    // snippet: step-3
    [Fact]
    public void TransfersKeepTheTotal()
    {
        ForAll(Lists(Transfers()).OfSize(AtMost(20)))
            .Check(transfers =>
            {
                var bank = new Bank();
                bank.Open("alice", 100);
                bank.Open("bob", 100);
                var totalBefore = bank.Total();

                foreach (var transfer in transfers)
                {
                    transfer.ApplyTo(bank);
                }

                Assert.Equal(totalBefore, bank.Total());
            });
    }
    // end snippet

    // snippet: transfers
    static Domain<Transfer> Transfers() =>
        Domain(People(), People(), SmallAmounts(),
            (from, to, amount) => new Transfer(from, to, amount));

    static Domain<string> People() => Elements("alice", "bob");

    static Domain<long> SmallAmounts() => Integers<long>().AtLeast(1).AtMost(200);
    // end snippet

    // snippet: step-4
    [Fact]
    public void NoBalanceGoesBelowZero()
    {
        ForAll(Lists(Operations()).OfSize(AtMost(20)))
            .Check(operations =>
            {
                var bank = new Bank();
                bank.Open("alice", 100);
                bank.Open("bob", 100);

                foreach (var operation in operations)
                {
                    operation.ApplyTo(bank);

                    Assert.True(bank.Balance("alice") >= 0);
                    Assert.True(bank.Balance("bob") >= 0);
                }
            });
    }
    // end snippet

    // snippet: operations
    static Domain<Operation> Operations() =>
        OneOf(
            Deposits(),
            Withdrawals(),
            Transfers().Map(Operation (transfer) => transfer));

    static Domain<Operation> Deposits() =>
        Domain(People(), SmallAmounts(),
            Operation (to, amount) => new Deposit(to, amount));

    static Domain<Operation> Withdrawals() =>
        Domain(People(), SmallAmounts(),
            Operation (from, amount) => new Withdrawal(from, amount));
    // end snippet
}

public class BankAccountPageTests
{
    [Fact]
    public void The_failure_is_the_bank_account_pages() =>
        Failing.Capture(
            "bank-account",
            new Failing("step-2", "Banking.BankAccountTests.ATransferWithAFeeKeepsTheTotal", "0x4f1c2a9e7b3d5f60"));
}
