// A restaurant bill, shared out, as proptastic.io's problem section shows it: each share is the
// total divided by the people, so the cents left over are lost.
namespace Billing;

/// <summary>A restaurant bill, shared out.</summary>
public static class Bill
{
    // snippet: bill
    /// <summary>Each person's share of the bill, in cents.</summary>
    public static IReadOnlyList<long> Split(long totalInCents, int people) =>
        [.. Enumerable.Repeat(totalInCents / people, people)];
    // end snippet
}
