namespace Walkthrough;

// snippet: walkthrough-reservation
/// <summary>
/// An order of <c>Quantity</c> at a desk holding <c>Position</c> and
/// <c>Reserved</c>.
/// </summary>
public sealed record Reservation(
    long Position, long Reserved, long Quantity, long Limit)
{
    /// <summary>
    /// What the order is checked beside: the position and every reservation.
    /// </summary>
    public long Held() => Position + Reserved;
}
// end snippet
