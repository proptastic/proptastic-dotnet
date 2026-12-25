// A bank of numbered accounts opened as they're needed, and the branch that checks it.
using Proptastic;

namespace Books;

// snippet: stateful-numbered-bank
/// <summary>
/// A bank whose accounts are opened as they're needed, each with a
/// number of its own: a transfer reads both balances before it writes
/// either, so a transfer to the same account pays it twice.
/// </summary>
public sealed class NumberedBank
{
    private readonly Dictionary<long, long> balances = [];
    private long next = 1;

    public long Open()
    {
        var number = next++;
        balances[number] = 0;
        return number;
    }

    public void Deposit(long account, long amount) =>
        balances[account] = balances.GetValueOrDefault(account) + amount;

    public void Transfer(long from, long to, long amount)
    {
        long fromBalance = balances.GetValueOrDefault(from);
        long toBalance = balances.GetValueOrDefault(to);
        if (fromBalance >= amount)
        {
            balances[from] = fromBalance - amount;
            balances[to] = toBalance + amount;
        }
    }

    /// <summary>Closes the account, paying out what's in it.</summary>
    public long Close(long account)
    {
        var paid = balances.GetValueOrDefault(account);
        balances.Remove(account);
        return paid;
    }
    // end snippet

    public long Total() => balances.Values.Sum();
}

// snippet: stateful-branching
/// <summary>
/// A branch's steps: Open keeps an account, the others draw one.
/// </summary>
[StepBuilder]
public interface IBranching
{
    [Handle("account")]
    long Open();

    void Deposit([Handle("account")] long account, long amount);

    void Transfer(
        [Handle("account")] long from,
        [Handle("account")] long into, // perhaps the same account
        long amount);
}
// end snippet

// snippet: stateful-branch
/// <summary>
/// The bank under test, and what it should hold: paid in, less paid out.
/// </summary>
public sealed class Branch : IBranching
{
    private long held;

    public NumberedBank Bank { get; } = new();

    public long Open() => Bank.Open();

    public void Deposit(long account, long amount)
    {
        Bank.Deposit(account, amount);
        held += amount;
    }

    public void Transfer(long from, long into, long amount) =>
        Bank.Transfer(from, into, amount);

    public void Close(long account) => held -= Bank.Close(account);

    public bool MoneyIsConserved() => Bank.Total() == held;

    public override string ToString() =>
        $"holds {Bank.Total()}, should hold {held}";
}
// end snippet
