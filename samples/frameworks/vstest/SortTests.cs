// snippet: vstest-test
using Xunit;
using static Proptastic.Properties;

public class SortTests
{
    [Fact]
    public void Sort_keeps_size() =>
        ForAll(Lists(Integers())).Check(xs => Assert.Equal(xs.Count, Sort(xs).Count));

    /// <summary>A sort with a bug: a set drops repeated values.</summary>
    private static List<int> Sort(IReadOnlyList<int> xs) => [.. new SortedSet<int>(xs)];
}
// end snippet
