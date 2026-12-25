using Proptastic;

namespace Reservation;

// snippet: spec-actions
/// <summary>
/// Spec Reserve's actions, as the test takes them: each method is one,
/// named for it, on an order.
/// </summary>
[StepBuilder]
public interface IReserve
{
    void Reserve(string order);

    void Execute(string order);

    void Crash(string order);

    void Expire(string order);
}
// end snippet
