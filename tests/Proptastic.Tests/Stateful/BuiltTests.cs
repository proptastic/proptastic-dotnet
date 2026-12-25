using System.Collections.Generic;
using System.Linq;
using Xunit;
using static Proptastic.Properties;
using static Proptastic.Tests.Stateful.BankingStep;
using static Proptastic.Tests.Stateful.LedgersStep;
using static Proptastic.Tests.Stateful.StepsTests;

namespace Proptastic.Tests.Stateful;

/// <summary>A bank's steps, each a kind of method a step can be.</summary>
[StepBuilder]
public interface IBanking
{
    void Deposit(string person, long amount);

    /// <summary>A result, dropped.</summary>
    long Withdraw(long amount, string from);

    void Close();

    /// <summary>A method with a body: not a step.</summary>
    bool Open() => true;
}

/// <summary>A bank with one kind of account, that lets a withdrawal overdraw it.</summary>
public sealed class Banked : IBanking
{
    public SortedDictionary<string, long> Balances { get; } = [];

    public void Deposit(string person, long amount) => Balances[person] = Balances.GetValueOrDefault(person) + amount;

    public long Withdraw(long amount, string from) => Balances[from] = Balances.GetValueOrDefault(from) - amount;

    public void Close() => Balances.Clear();

    public override string ToString() => "[" + string.Join(", ", Balances.Select(balance => $"{balance.Key}: {balance.Value}")) + "]";
}

/// <summary>A ledger of numbered accounts, whose transfer to oneself makes money.</summary>
[StepBuilder]
public interface ILedgers
{
    [Handle("account")]
    int Open();

    void Pay([Handle("account")] int account, long amount);

    void Transfer([Handle("account")] int payer, [Handle("account")] int payee, long amount);
}

public sealed class Ledger : ILedgers
{
    public List<long> Balances { get; } = [];

    public long PaidIn { get; private set; }

    public int Open()
    {
        Balances.Add(0);
        return Balances.Count - 1;
    }

    public void Pay(int account, long amount)
    {
        Balances[account] += amount;
        PaidIn += amount;
    }

    public void Transfer(int payer, int payee, long amount)
    {
        var held = Balances[payer];
        Balances[payee] += amount;
        if (payer != payee)
        {
            Balances[payer] = held - amount;
        }
    }
}

/// <summary>Steps a step builder wrote, and the pins it wrote for them (decisions 38 and 105).</summary>
public class BuiltTests
{
    private static BankingSteps<Banked> ABank() =>
        BankingSteps.Steps(() => new Banked())
            .Deposit(Elements("alice"), Cents())
            .Withdraw(Cents(), Elements("alice"))
            .When(bank => bank.Balances.Count > 0)
            .Close()
            .Invariant("never overdrawn", bank => bank.Balances.Values.All(cents => cents >= 0));

    [Fact]
    public void A_failure_of_typed_steps_pins_them_as_their_methods_and_names_the_using()
    {
        Assert.Equal(
            """
            invariant "never overdrawn" broke after step 2: Withdraw(2, "alice")

            Typed failed after 12 tries (seed 0x5eed)
              shrunk steps:
                1. Deposit("alice", 1)
                2. Withdraw(2, "alice")    ← [alice: -1]
              pin it:
                .Example(Deposit("alice", 1L), Withdraw(2L, "alice"))
                // using static Proptastic.Tests.Stateful.BankingStep;
            """,
            Failure(ForAll(ABank()), "Typed"));
    }

    [Fact]
    public void A_typed_pin_replays_the_steps_it_names()
    {
        var pinned = ForAll(ABank()).Tries(0)
            .Example(Close(), Withdraw(1, "nobody"))
            .Example(Deposit("bob", 3), Withdraw(4, "bob"));
        Assert.Equal(
            """
            invariant "never overdrawn" broke after step 2: Withdraw(4, "bob")

            Pinned failed on example 2 of 2
              steps:
                1. Deposit("bob", 3)
                2. Withdraw(4, "bob")    ← [bob: -1]
            """,
            Failure(pinned, "Pinned"));
    }

    [Fact]
    public void A_hand_written_step_follows_the_typed_ones()
    {
        var built = BankingSteps.Steps(() => new Banked())
            .Deposit(Elements("alice"), Cents())
            .Step("audit", bank => bank.Balances["audit"] = 0)
            .Close();
        Assert.Equal(["Deposit", "audit", "Close"], built.Steps.Kinds.Select(kind => kind.Name.Name));
    }

    [Fact]
    public void Handles_a_step_builder_names_pin_by_their_reference()
    {
        var ledger = LedgersSteps.Steps(() => new Ledger())
            .Open()
            .Pay(Cents())
            .Transfer(Cents())
            .Invariant("money is conserved", ledger => ledger.Balances.Sum() == ledger.PaidIn);
        var failure = Failure(ForAll(ledger), "Handled");
        Assert.Contains("1. var account1 = Open()\n", failure, System.StringComparison.Ordinal);
        Assert.Contains(".Example(Open(), Transfer(Account(1), Account(1), 1L))", failure, System.StringComparison.Ordinal);
        Assert.EndsWith("// using static Proptastic.Tests.Stateful.LedgersStep;", failure, System.StringComparison.Ordinal);
        var pinned = ForAll(ledger).Tries(0).Example(Open(), Pay(Account(1), 2), Transfer(Account(1), Account(1), 3));
        Assert.StartsWith(
            "invariant \"money is conserved\" broke after step 3: Transfer(account1, account1, 3)\n",
            Failure(pinned, "PinnedHandles"),
            System.StringComparison.Ordinal);
    }
}
