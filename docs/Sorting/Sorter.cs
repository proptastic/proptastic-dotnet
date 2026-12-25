// snippet: quickstart-sort
namespace Sorting;

public static class Sorter
{
    /// <summary>The numbers, smallest first.</summary>
    public static List<int> Sort(IEnumerable<int> numbers) =>
        [.. new SortedSet<int>(numbers)];
}
// end snippet
