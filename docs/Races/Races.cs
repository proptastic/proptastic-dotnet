// Races in plain code: a counter with no lock at all, and two books a move locks in the order it's
// given them, which the build step rewrites so steps on threads switch inside them.
namespace Races;

// snippet: plain-counter
public sealed class Counter
{
    private int count;

    public void Increment()
    {
        count = count + 1;
    }
    // end snippet

    public int Count => count;

    /// <summary>Counters are equal by their count, so the one the threads leave is checked.</summary>
    public override bool Equals(object? obj) => obj is Counter counter && counter.count == count;

    public override int GetHashCode() => count;

    public override string ToString() => $"count {count}";
}

// snippet: plain-transfers
public sealed class Transfers
{
    private readonly object london = new();
    private readonly object newYork = new();
    private long moved;

    public void Move(bool fromLondon)
    {
        var first = fromLondon ? london : newYork;
        var second = fromLondon ? newYork : london;
        lock (first)
        {
            lock (second)
            {
                moved++;
            }
        }
    }
    // end snippet

    public long Moved => moved;
}
