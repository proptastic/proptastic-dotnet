// snippet: mstest-test
using static Proptastic.Properties;

[TestClass]
public class SortTests
{
    [TestMethod]
    public void Sort_keeps_size() =>
        ForAll(Lists(Integers())).Check(xs => Assert.AreEqual(xs.Count, Sort(xs).Count));

    /// <summary>A sort with a bug: a set drops repeated values.</summary>
    private static List<int> Sort(IReadOnlyList<int> xs) => [.. new SortedSet<int>(xs)];
}
// end snippet
