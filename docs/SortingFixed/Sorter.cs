// snippet: quickstart-sort-fixed
namespace Sorting;

public static class Sorter
{
    /// <summary>The numbers, smallest first.</summary>
    public static List<int> Sort(IEnumerable<int> numbers) =>
        [.. numbers.Order()];
}
// end snippet
