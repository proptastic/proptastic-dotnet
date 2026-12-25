namespace DeskOrders;

// snippet: follows-order
/// <summary>
/// An order of <c>Quantity</c> at a desk holding <c>Held</c>, with its
/// <c>Limit</c>.
/// </summary>
public sealed record Order(long Held, long Quantity, long Limit);
// end snippet
