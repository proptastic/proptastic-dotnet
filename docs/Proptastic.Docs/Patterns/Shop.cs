// The code the pattern pages test, each with the bug its page finds: baskets combined, a bill split,
// a sorted list searched and a parcel's postage.
namespace Patterns;

/// <summary>Fruit by name, with how many of each.</summary>
public static class Baskets
{
    // snippet: combine
    /// <summary>Everything in both baskets.</summary>
    public static Dictionary<string, int> Combine(
        params Dictionary<string, int>[] baskets)
    {
        var all = new Dictionary<string, int>();
        foreach (var basket in baskets)
        {
            foreach (var (fruit, count) in basket)
            {
                all[fruit] = count;
            }
        }
        return all;
    }
    // end snippet
}

/// <summary>A restaurant bill, shared out.</summary>
public static class Bill
{
    // snippet: split
    /// <summary>Each person's share of the bill, in cents.</summary>
    public static List<long> Split(long totalInCents, int people) =>
        [.. Enumerable.Repeat(totalInCents / people, people)];
    // end snippet
}

/// <summary>Looking a value up in a sorted list.</summary>
public static class Search
{
    // snippet: binary-search
    /// <summary>
    /// Whether <paramref name="sorted"/> holds <paramref name="target"/>,
    /// halving the range it looks in each time.
    /// </summary>
    public static bool Contains(List<int> sorted, int target)
    {
        var low = 0;
        var high = sorted.Count - 1;
        while (low < high)
        {
            var middle = (low + high) >>> 1;
            var value = sorted[middle];
            if (value == target)
            {
                return true;
            }
            if (value < target)
            {
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }
        return false;
    }
    // end snippet
}

/// <summary>What it costs to send a parcel.</summary>
public static class Shipping
{
    // snippet: shipping
    public static int CostInCents(int weightInGrams)
    {
        if (weightInGrams <= 1_000)
        {
            return 400;
        }
        if (weightInGrams <= 5_000)
        {
            return 900;
        }
        return 400 + 50 * (weightInGrams / 1_000);
    }
    // end snippet
}
