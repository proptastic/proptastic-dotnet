// proptastic.io's bill once it's fixed: the leftover cents go to the first few people, one each.
namespace Billing;

/// <summary>A restaurant bill, shared out, every cent paid.</summary>
public static class Bill
{
    // snippet: bill-fixed
    /// <summary>
    /// Each person's share. The first few pay the leftover cents.
    /// </summary>
    public static IReadOnlyList<long> Split(long totalInCents, int people)
    {
        var share = totalInCents / people;
        var leftOver = totalInCents % people;
        return [.. Enumerable.Range(0, people)
            .Select(person => person < leftOver ? share + 1 : share)];
    }
    // end snippet
}
