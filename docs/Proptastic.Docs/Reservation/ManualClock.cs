namespace Reservation;

/// <summary>
/// A clock that stands still until a test moves it on: time passing is a step
/// the test takes.
/// </summary>
public sealed class ManualClock : TimeProvider
{
    private DateTimeOffset now = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => now;

    public void Advance(TimeSpan time) => now += time;
}
