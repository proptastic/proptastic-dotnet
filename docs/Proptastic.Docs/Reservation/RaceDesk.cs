namespace Reservation;

// snippet: race-desk
/// <summary>
/// Check then execute: the check forgets what's reserved, so two orders
/// can pass it at once.
/// </summary>
public sealed class RaceDesk(
    long start, long quantity, long limit, TimeProvider clock)
    : ReservationDesk(start, quantity, limit, clock)
{
    protected override long Held() => Position;
}
// end snippet
