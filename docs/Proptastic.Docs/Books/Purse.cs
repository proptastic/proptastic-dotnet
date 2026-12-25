// A purse whose withdrawal is off by one, for steps drawn from the state.
namespace Books;

// snippet: stateful-purse
/// <summary>
/// A purse that refuses a withdrawal of everything in it: it checks
/// <c>amount &gt;= Balance</c> where it means <c>amount &gt; Balance</c>.
/// </summary>
public sealed class Purse
{
    public long Balance { get; private set; }

    public void Deposit(long amount) => Balance += amount;

    public bool Withdraw(long amount)
    {
        if (amount >= Balance)
        {
            return false;
        }
        Balance -= amount;
        return true;
    }

    public override string ToString() => $"holds {Balance}";
}
// end snippet
