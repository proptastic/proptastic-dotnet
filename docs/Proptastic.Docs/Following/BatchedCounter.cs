// The counter the follow-a-model page starts from, with its bug in the batching.
namespace Following;

// snippet: following-batched-counter
/// <summary>Counts, adding increments to the total four at a time.</summary>
public sealed class BatchedCounter
{
    private long total;
    private int pending;

    public void Increment()
    {
        pending = pending + 1;
        if (pending == 4)
        {
            pending = 0;
            total = total + pending;
        }
    }

    public void Reset()
    {
        total = 0;
        pending = 0;
    }

    public long Get() => total + pending;
}
// end snippet
