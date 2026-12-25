// The counter the follow-a-model page starts from, fixed: the batch is added, then cleared.
namespace Following.Fixed;

// snippet: following-batched-counter-fixed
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
            total = total + pending;
            pending = 0;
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
