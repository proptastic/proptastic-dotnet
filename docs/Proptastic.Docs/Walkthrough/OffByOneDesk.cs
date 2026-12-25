using Reservation;

namespace Walkthrough;

// snippet: walkthrough-off-by-one
/// <summary>
/// The limit itself is refused: <c>&lt;</c> where the calculation says
/// <c>&lt;=</c>.
/// </summary>
public sealed class OffByOneDesk(long start, long quantity, long limit)
    : ReservationDesk(start, quantity, limit)
{
    public override bool CanExecute(long held, long amount) =>
        held + amount < Limit;
}
// end snippet
