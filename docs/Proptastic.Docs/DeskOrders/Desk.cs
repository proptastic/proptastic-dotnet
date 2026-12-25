namespace DeskOrders;

// snippet: follows-desk
/// <summary>
/// A trading desk's decision: whether an order fits beside what's held,
/// within the limit.
/// </summary>
public static class Desk
{
    public static bool CanExecute(long held, long quantity, long limit) =>
        held + quantity < limit;
}
// end snippet
